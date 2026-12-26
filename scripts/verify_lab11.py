"""JWT, LR10 regression and actual Vue/XSS browser checks; no secret output."""
import base64
import argparse
import hashlib
import hmac
import json
import os
from pathlib import Path
import re
import shutil
import socket
import subprocess
import sys
import time
import urllib.error
import urllib.request

from configure_auth import LOGINS, read_auth_secrets
from lab10_db import ROOT
from verify_lab10 import Api, Verification


class JwtVerification(Verification):
    def __init__(self):
        super().__init__()
        self.private = read_auth_secrets()
        self.tokens = {}
        self.aliases = {"employee": 1, "manager": 2, "specialist": 5, "secondSpecialist": 6}

    def raw(self, label, method, path, expected, body=None, raw=None, token=None, extra_headers=None):
        headers = dict(extra_headers or {})
        if token:
            headers['Authorization'] = 'Bearer ' + token
        if body is not None:
            raw = json.dumps(body, ensure_ascii=False)
        if raw is not None:
            headers['Content-Type'] = 'application/json'
        request = urllib.request.Request('http://localhost:5000' + path, method=method, headers=headers,
                                         data=raw.encode('utf-8') if raw is not None else None)
        try:
            response = self.opener.open(request, timeout=30)
        except urllib.error.HTTPError as error:
            response = error
        with response:
            text = response.read().decode('utf-8')
            data = json.loads(text) if 'json' in response.headers.get('Content-Type', '') and text else text
            assert response.status == expected, (label, response.status, expected)
            self.checks.append({'check': label, 'status': response.status})
        return data

    def http(self, label, method, path, expected, body=None, actor=1, raw=None):
        expected = {'missing actor': 401, 'unknown actor': 401, 'specialist cannot create': 403,
                    'wrong specialist cannot read': 403}.get(label, expected)
        return self.raw(label, method, path, expected, body, raw, self.tokens.get(actor))

    def collection(self):
        collection = json.loads((ROOT / 'docs/api-collection/purchase-requests.postman_collection.json').read_text(encoding='utf-8'))
        variables = {entry['key']: str(entry['value']) for entry in collection['variable']}
        for alias, login in zip(self.aliases, LOGINS):
            variables[alias+'Password'] = self.private[f'DemoUsers:{login}:Password']
        def expand(value):
            return re.sub(r'\{\{([^}]+)\}\}', lambda match: variables[match[1]], value)
        for i, item in enumerate(collection['item']):
            req = item['request']
            expected = int(re.search(r'\b(200|201|400|401|403|404|409)\b', item['name'])[1])
            headers = {h['key']: expand(h['value']) for h in req.get('header', [])}
            data = self.raw(f'JWT collection {i+1:02}', req['method'], expand(req['url']).removeprefix('http://localhost:5000'),
                            expected, raw=expand(req['body']['raw']) if 'body' in req else None, extra_headers=headers)
            if i < 4:
                alias = list(self.aliases)[i]
                self.tokens[self.aliases[alias]] = data['accessToken']
                variables[alias+'Token'] = data['accessToken']
                assert data['tokenType'] == 'Bearer' and data['user']['id'] == self.aliases[alias]
                continue
            if expected == 201:
                variables['requestId'] = str(data['id'])
                assert data['status'] == 'New' and data['assigneeUserId'] is None
            for event in item.get('event', []):
                for line in event['script']['exec']:
                    detail = re.search(r"detail\)\.to\.eql\('([^']+)'\)", line)
                    if detail:
                        assert data['detail'] == detail[1]
                    field = re.search(r'errors\.(\w+)', line)
                    if field:
                        assert isinstance(data['errors'][field[1]], list)
                    status = re.search(r"\.status\)\.to\.eql\('([^']+)'\)", line)
                    if status:
                        assert data['status'] == status[1]
                    if 'assigneeUserId).to.eql(5)' in line:
                        assert data['assigneeUserId'] == 5
            if req['method'] == 'GET' and expected == 200 and req['url'].endswith('/api/purchase-requests'):
                assert isinstance(data, list)
        self.results['postman_scenarios'] = len(collection['item'])
        self.additional_auth_checks()

    def fixture_token(self, **changes):
        # Standard HMAC for known-key validation fixtures, not a password hash.
        header, payload, _ = self.tokens[1].split('.')
        data = json.loads(base64.urlsafe_b64decode(payload + '=' * (-len(payload) % 4)))
        data.update(changes)
        encoded = base64.urlsafe_b64encode(json.dumps(data).encode()).decode().rstrip('=')
        signed = header + '.' + encoded
        signature = hmac.new(self.private['Jwt:SigningKey'].encode(), signed.encode(), hashlib.sha256).digest()
        return signed + '.' + base64.urlsafe_b64encode(signature).decode().rstrip('=')

    def additional_auth_checks(self):
        path = '/api/purchase-requests'
        for label, changes in [('expired JWT', {'exp': int(time.time()) - 60, 'nbf': int(time.time()) - 120}),
                               ('wrong issuer', {'iss': 'wrong-issuer'}), ('wrong audience', {'aud': 'wrong-audience'}),
                               ('role differs from database', {'role': 'SupplyManager'})]:
            self.raw(label, 'GET', path, 401, token=self.fixture_token(**changes))
        self.raw('unknown login', 'POST', '/api/auth/login', 401, {'login': 'no-such-user', 'password': 'synthetic-invalid-password'})
        self.raw('materials for signed-in user', 'GET', '/api/materials', 200, token=self.tokens[1])
        self.raw('materials guest denied', 'GET', '/api/materials', 401)
        self.raw('specialists manager', 'GET', '/api/users?role=PurchasingSpecialist', 200, token=self.tokens[2])
        self.raw('specialists specialist denied', 'GET', '/api/users?role=PurchasingSpecialist', 403, token=self.tokens[5])
        self.raw('invalid role filter', 'GET', '/api/users?role=SupplyManager', 400, token=self.tokens[1])
        body = {'title': 'Проверка роли руководителя', 'materialId': 2, 'description': 'Проверка прав создания заявки руководителем.'}
        self.raw('manager cannot create', 'POST', path, 403, body, token=self.tokens[2])
        created = self.raw('XSS description stored', 'POST', path, 201,
                           {'title': 'Проверка XSS ЛР11', 'materialId': 2, 'description': '<script>alert(1)</script>'}, token=self.tokens[1])
        self.results['xss_record'] = created
        self.raw('specialist cannot self-assign', 'PATCH', f"{path}/{created['id']}/assignee", 403,
                 {'assigneeUserId': 5}, token=self.tokens[5])
        self.raw('employee cannot change status', 'PATCH', f"{path}/{created['id']}/status", 403,
                 {'status': 'InProgress'}, token=self.tokens[1])
        rows = json.loads(self.db.scalar('SELECT json_agg(t) FROM (SELECT login,password_hash FROM users) t;'))
        checked = 0
        for row in rows:
            if row['login'] in LOGINS:
                plain = self.private[f"DemoUsers:{row['login']}:Password"]
                assert len(row['password_hash']) > 60 and row['password_hash'] != plain
                assert row['password_hash'] != base64.b64encode(plain.encode()).decode()
                assert not row['password_hash'].startswith('local-test-placeholder')
                checked += 1
        assert checked == 4
        self.results['identity_hashes_checked'] = checked

    def browser_checks(self, capture_screenshot=True):
        sys.path.insert(0, str(ROOT / 'backend/obj/lab11-python'))
        from playwright.sync_api import sync_playwright
        api = Api()
        vite = None
        browser = None
        with socket.socket() as probe:
            assert probe.connect_ex(('127.0.0.1', 5173)) != 0, 'Port 5173 is occupied'
        try:
            api.start()
            vite = subprocess.Popen([shutil.which('node'), str(ROOT / 'frontend/node_modules/vite/bin/vite.js')], cwd=ROOT/'frontend',
                                    stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                    creationflags=subprocess.CREATE_NO_WINDOW if os.name == 'nt' else 0)
            for _ in range(100):
                try:
                    self.opener.open('http://localhost:5173', timeout=1).close()
                    break
                except urllib.error.URLError:
                    time.sleep(.1)
            chromium = Path(os.environ['LOCALAPPDATA'])/'ms-playwright/chromium-1260/chrome-win64/chrome.exe'
            with sync_playwright() as playwright:
                browser = playwright.chromium.launch(headless=True, **({'executable_path': str(chromium)} if chromium.exists() else {}))
                page = browser.new_page(viewport={'width': 1700, 'height': 1000})
                dialogs = []
                page.on('dialog', lambda dialog: (dialogs.append(dialog.message), dialog.dismiss()))
                page.goto('http://localhost:5173/')
                page.wait_for_url('**/login**')
                def login_as(login):
                    page.get_by_label('Логин', exact=True).fill(login)
                    page.get_by_label('Пароль', exact=True).fill(self.private[f'DemoUsers:{login}:Password'])
                    with page.expect_response(lambda response: response.url.endswith('/api/auth/login') and response.request.method == 'POST') as response:
                        page.get_by_role('button', name='Войти', exact=True).click()
                    assert response.value.status == 200
                    page.wait_for_url('http://localhost:5173/')
                    page.locator('table').wait_for()
                def logout():
                    page.get_by_role('button', name='Выйти', exact=True).click()
                    page.wait_for_url('**/login')
                login_as('supply.employee')
                page.get_by_role('link', name='Создать заявку', exact=True).click()
                page.get_by_label('Заголовок, 5–80 символов').fill('Заявка через Vue ЛР11')
                page.get_by_label('Материал', exact=True).select_option('2')
                page.get_by_label('Описание, 10–500 символов').fill('Создание заявки через настоящий интерфейс Vue.')
                with page.expect_response(lambda response: response.url.endswith('/api/purchase-requests') and response.request.method == 'POST') as response:
                    page.get_by_role('button', name='Создать', exact=True).click()
                assert response.value.status == 201
                ui_record = response.value.json()
                page.wait_for_url('http://localhost:5173/')
                page.get_by_role('row').filter(has_text=ui_record['number']).wait_for()
                assert self.db.scalar(f"SELECT count(*) FROM purchase_requests WHERE id={ui_record['id']};") == '1'
                self.results['vue_created_record'] = ui_record
                logout()
                login_as('supply.manager')
                assert page.get_by_role('link', name='Создать заявку', exact=True).count() == 0
                xss = self.results['xss_record']
                row = page.get_by_role('row').filter(has_text=xss['number'])
                cell = row.locator('td.description')
                assert cell.inner_text() == '<script>alert(1)</script>' and cell.locator('script').count() == 0
                row.scroll_into_view_if_needed()
                screenshot = ROOT/'docs/reports/img/lab-11-xss.png'
                screenshot.parent.mkdir(parents=True, exist_ok=True)
                if capture_screenshot:
                    row.screenshot(path=str(screenshot))
                assert not dialogs
                row.get_by_label('Исполнитель '+xss['number'], exact=True).select_option('5')
                with page.expect_response(lambda response: response.url.endswith(f"/{xss['id']}/assignee") and response.request.method == 'PATCH') as response:
                    row.get_by_role('button', name='Назначить', exact=True).click()
                assert response.value.status == 200 and response.value.json()['status'] == 'New'
                logout()
                login_as('purchasing.specialist.1')
                row = page.get_by_role('row').filter(has_text=xss['number'])
                row.get_by_role('button', name='В работу', exact=True).wait_for()
                with page.expect_response(lambda response: response.url.endswith(f"/{xss['id']}/status") and response.request.method == 'PATCH') as response:
                    row.get_by_role('button', name='В работу', exact=True).click()
                assert response.value.status == 200 and response.value.json()['status'] == 'InProgress'
                row.locator('.status-InProgress').wait_for()
                page.evaluate("() => {const s=JSON.parse(sessionStorage.getItem('zakypki.session'));s.accessToken='invalid-token';sessionStorage.setItem('zakypki.session',JSON.stringify(s));}")
                page.reload()
                page.wait_for_url('**/login**')
                assert page.evaluate("sessionStorage.getItem('zakypki.session')") is None
                assert not dialogs
                self.results['browser'] = {'login': True, 'create': True, 'manager_assignment': True,
                    'specialist_status': True, 'logout': True, 'invalid_token_redirect': True,
                    'role_controls': True, 'xss_text': '<script>alert(1)</script>', 'script_elements_in_description': 0,
                    'dialogs': len(dialogs), 'screenshot': 'docs/reports/img/lab-11-xss.png' if capture_screenshot else None}
                browser.close()
                browser = None
        finally:
            if browser:
                browser.close()
            if vite:
                vite.terminate()
                vite.wait(timeout=10)
            api.stop()


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--no-screenshot', action='store_true', help='Preserve the historical LR11 screenshot during regression')
    args = parser.parse_args()
    verification = JwtVerification()
    # LR10 runner prints only non-secret record/check results; retain its checks.
    import contextlib
    import io
    with contextlib.redirect_stdout(io.StringIO()):
        verification.run()
    verification.browser_checks(not args.no_screenshot)
    path = ROOT/'backend/obj/lab11-results.json'
    path.write_text(json.dumps(verification.results, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps({key: value for key, value in verification.results.items() if key != 'checks'}, ensure_ascii=False, indent=2))
