"""Real Vue -> API -> PostgreSQL acceptance scenario; selected non-secret evidence."""
import argparse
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

from configure_auth import read_auth_secrets
from lab10_db import Database, ROOT
from verify_lab10 import Api

UI = 'http://localhost:5173'
API = 'http://localhost:5000'


def safe_record(data):
    keys = ('id', 'number', 'title', 'description', 'materialId', 'status', 'createdByUserId', 'assigneeUserId', 'assigneeFullName', 'createdAt')
    return {key: data[key] for key in keys if key in data}


class EndToEnd:
    def __init__(self, screenshots=True, label='main', lab=12):
        self.lab = lab
        self.db = Database()
        self.private = read_auth_secrets()
        self.api = Api()
        self.vite = None
        self.screenshots = screenshots
        self.result = {'label': label, 'database': self.db.name, 'network': [], 'screenshots': []}
        self.opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))

    def cors(self):
        results = []
        for origin in [UI, 'http://127.0.0.1:5173', 'http://localhost:5174', 'https://example.invalid']:
            request = urllib.request.Request(API + '/api/purchase-requests', method='OPTIONS', headers={
                'Origin': origin, 'Access-Control-Request-Method': 'POST',
                'Access-Control-Request-Headers': 'authorization,content-type'})
            with self.opener.open(request, timeout=10) as response:
                allowed = response.headers.get('Access-Control-Allow-Origin')
                assert response.status == 204
                assert allowed == UI if origin == UI else allowed is None
                assert response.headers.get('Access-Control-Allow-Credentials') is None
                results.append({'origin': origin, 'status': response.status, 'allowed_origin': allowed})
        self.result['cors'] = results

    def sql_record(self, request_id):
        return json.loads(self.db.scalar(f'SELECT row_to_json(t) FROM (SELECT id,number,title,status,assignee_user_id FROM purchase_requests WHERE id={int(request_id)}) t;'))

    def forbid_other_specialist(self, request_id):
        login = urllib.request.Request(API+'/api/auth/login', method='POST', headers={'Content-Type': 'application/json'},
            data=json.dumps({'login': 'purchasing.specialist.2', 'password': self.private['DemoUsers:purchasing.specialist.2:Password']}).encode('utf-8'))
        with self.opener.open(login, timeout=15) as response:
            token = json.loads(response.read())['accessToken']
        request = urllib.request.Request(API+f'/api/purchase-requests/{int(request_id)}/status', method='PATCH',
            headers={'Content-Type': 'application/json', 'Authorization': 'Bearer '+token}, data=b'{"status":"Closed"}')
        try:
            response = self.opener.open(request, timeout=15)
        except urllib.error.HTTPError as error:
            response = error
        with response:
            assert response.status == 403, 'Other specialist must not change this request'
        self.result['other_specialist'] = {'actor_id': 6, 'request_id': request_id, 'http_status': 403}

    def capture(self, page, row, filename, title, evidence):
        row.locator('td').first.scroll_into_view_if_needed()
        assert self.result['created']['number'] in row.inner_text()
        assert f"ID: {self.result['created']['id']}" in row.inner_text()
        if not self.screenshots:
            return
        # This is explicitly a verification panel, not a simulated DevTools window.
        # Values come from captured real responses or an independent psql SELECT.
        page.evaluate('''({title, evidence}) => {
            document.querySelector('#lab12-evidence')?.remove();
            const box=document.createElement('aside');box.id='lab12-evidence';
            Object.assign(box.style,{position:'fixed',right:'12px',top:'12px',width:'440px',maxHeight:'85vh',overflow:'auto',
                zIndex:'9999',background:'#fff',border:'2px solid #1f3a5f',padding:'16px',boxShadow:'0 2px 8px #777',font:'14px sans-serif'});
            const heading=document.createElement('strong');heading.textContent=title;box.append(heading);
            const note=document.createElement('p');note.textContent='Проверочная панель: фактические данные; секретные заголовки не показаны.';box.append(note);
            const pre=document.createElement('pre');pre.textContent=JSON.stringify(evidence,null,2);pre.style.whiteSpace='pre-wrap';pre.style.overflowWrap='anywhere';box.append(pre);
            document.body.append(box);
        }''', {'title': title, 'evidence': evidence})
        try:
            image = ROOT/'docs/reports/img'/filename.replace('lab-12-', f'lab-{self.lab}-')
            image.parent.mkdir(parents=True, exist_ok=True)
            page.screenshot(path=str(image))
            self.result['screenshots'].append(str(image.relative_to(ROOT)).replace('\\', '/'))
        finally:
            page.evaluate("document.querySelector('#lab12-evidence')?.remove()")

    def run(self):
        for port in [5000, 5173]:
            try:
                connection = socket.create_connection(('localhost', port), timeout=.3)
            except OSError:
                continue
            connection.close()
            raise RuntimeError(f'Port {port} is occupied; stop that server manually')
        sys.path.insert(0, str(ROOT/'backend/obj/lab11-python'))
        from playwright.sync_api import sync_playwright, expect
        try:
            self.result['first_api_pid'] = self.api.start()
            self.cors()
            self.vite = subprocess.Popen([shutil.which('node'), str(ROOT/'frontend/node_modules/vite/bin/vite.js')], cwd=ROOT/'frontend',
                                         stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                         creationflags=subprocess.CREATE_NO_WINDOW if os.name == 'nt' else 0)
            for _ in range(150):
                if self.vite.poll() is not None:
                    raise RuntimeError('Vite exited before startup')
                try:
                    self.opener.open(UI, timeout=1).close()
                    break
                except urllib.error.URLError:
                    time.sleep(.1)
            with sync_playwright() as playwright:
                cached = Path(os.environ.get('LOCALAPPDATA', str(Path.home()/'.cache')))/'ms-playwright/chromium-1260/chrome-win64/chrome.exe'
                browser = playwright.chromium.launch(headless=True, **({'executable_path': str(cached)} if cached.exists() else {}))
                try:
                    self.result['browser_version'] = browser.version
                    page = browser.new_page(viewport={'width': 1366, 'height': 1000})
                    def observe(response):
                        if response.url.startswith(API+'/api/') or response.url.startswith(UI+'/api/'):
                            self.result['network'].append({'method': response.request.method, 'url': response.url, 'status': response.status,
                                'allowed_origin': response.headers.get('access-control-allow-origin'),
                                'has_bearer': response.request.headers.get('authorization', '').startswith('Bearer ')})
                    page.on('response', observe)
                    page.goto(UI + '/login')
                    def login(login_name):
                        page.locator('#login').fill(login_name)
                        page.locator('#password').fill(self.private[f'DemoUsers:{login_name}:Password'])
                        with page.expect_response(lambda response: response.url == API+'/api/auth/login' and response.request.method == 'POST') as response:
                            page.locator('form button[type=submit]').click()
                        assert response.value.status == 200
                        page.wait_for_url(UI + '/')
                        page.locator('table').wait_for()
                    login('supply.employee')
                    page.get_by_role('link', name='Создать заявку', exact=True).click()
                    title = f'Сквозная проверка ЛР{self.lab} (' + self.result['label'] + ')'
                    page.get_by_label('Заголовок, 5–80 символов').fill(title)
                    page.get_by_label('Материал', exact=True).select_option('2')
                    page.get_by_label('Описание, 10–500 символов').fill('Заявка создана в Vue, назначена сотрудником и передана в работу специалисту.')
                    with page.expect_response(lambda response: response.url == API+'/api/purchase-requests' and response.request.method == 'POST') as response:
                        page.get_by_role('button', name='Создать', exact=True).click()
                    assert response.value.status == 201
                    created = response.value.json()
                    assert created['status'] == 'New' and created['createdByUserId'] == 1 and created['assigneeUserId'] is None
                    self.result['created'] = safe_record(created)
                    request_id = created['id']
                    page.wait_for_url(UI + '/')
                    row = page.locator(f'tr[data-request-id="{request_id}"]')
                    expect(row.locator('.status-New')).to_be_visible()
                    self.capture(page, row, 'lab-12-created.png', 'POST 201: создание через Vue',
                                 {'method': 'POST', 'url': response.value.url, 'status': response.value.status, 'response': safe_record(created)})
                    self.result['table_layout'] = page.locator('.table-wrap').evaluate('(element) => ({clientWidth:element.clientWidth,scrollWidth:element.scrollWidth})')
                    row.get_by_label('Исполнитель '+created['number'], exact=True).select_option('5')
                    with page.expect_response(lambda response: response.url == API+f'/api/purchase-requests/{request_id}/assignee' and response.request.method == 'PATCH') as response:
                        row.get_by_role('button', name='Назначить', exact=True).click()
                    assigned = response.value.json()
                    assert response.value.status == 200 and assigned['status'] == 'New' and assigned['assigneeUserId'] == 5
                    expect(row.locator('td').nth(4)).to_have_text(assigned['assigneeFullName'])
                    self.result['assigned'] = safe_record(assigned)
                    self.capture(page, row, 'lab-12-assigned.png', 'PATCH 200: назначение сотрудником',
                                 {'method': 'PATCH', 'url': response.value.url, 'status': 200, 'response': safe_record(assigned)})
                    previous_token = page.evaluate("JSON.parse(sessionStorage.getItem('zakypki.session')).accessToken")
                    page.get_by_role('button', name='Выйти', exact=True).click()
                    page.wait_for_url('**/login')
                    assert page.evaluate("sessionStorage.getItem('zakypki.session')") is None
                    old_request = urllib.request.Request(API+f'/api/purchase-requests/{request_id}', headers={'Authorization': 'Bearer '+previous_token})
                    with self.opener.open(old_request, timeout=10) as old_response:
                        self.result['logout_old_token_status'] = old_response.status
                    del previous_token
                    login('purchasing.specialist.1')
                    row = page.locator(f'tr[data-request-id="{request_id}"]')
                    expect(row.get_by_role('button', name='В работу', exact=True)).to_be_visible()
                    with page.expect_response(lambda response: response.url == API+f'/api/purchase-requests/{request_id}/status' and response.request.method == 'PATCH') as response:
                        row.get_by_role('button', name='В работу', exact=True).click()
                    progressed = response.value.json()
                    assert response.value.status == 200 and progressed['status'] == 'InProgress' and progressed['id'] == request_id
                    expect(row.locator('.status-InProgress')).to_be_visible()
                    self.result['in_progress'] = safe_record(progressed)
                    self.forbid_other_specialist(request_id)
                    self.capture(page, row, 'lab-12-in-progress.png', 'PATCH 200: назначенный специалист начал работу',
                                 {'method': 'PATCH', 'url': response.value.url, 'status': 200, 'response': safe_record(progressed)})
                    sql = self.sql_record(request_id)
                    assert sql == {'id': request_id, 'number': created['number'], 'title': created['title'], 'status': 'InProgress', 'assignee_user_id': 5}
                    self.result['sql_before_restart'] = sql
                    self.capture(page, row, 'lab-12-sql.png', 'PostgreSQL: независимый SELECT через psql',
                                 {'sql': f'SELECT id,number,title,status,assignee_user_id FROM purchase_requests WHERE id={request_id};', 'result': sql})
                    self.api.stop()
                    page.reload()
                    page.get_by_role('alert').wait_for()
                    self.result['outage_ui'] = {'message': page.get_by_role('alert').inner_text(),
                        'retry_buttons': page.get_by_role('button', name=re.compile('Повтор|Обновить')).count()}
                    self.result['second_api_pid'] = self.api.start()
                    assert self.result['second_api_pid'] != self.result['first_api_pid']
                    page.reload()
                    expect(row.locator('.status-InProgress')).to_be_visible()
                    with page.expect_response(lambda response: response.url == API+f'/api/purchase-requests/{request_id}' and response.request.method == 'GET') as response:
                        after = page.evaluate("id => import('/src/api/tickets.js').then(module => module.getTicket(id))", request_id)
                    assert response.value.status == 200 and safe_record(after) == safe_record(progressed)
                    self.result['after_restart'] = safe_record(after)
                    self.result['sql_after_restart'] = self.sql_record(request_id)
                    assert self.result['sql_after_restart'] == sql
                    self.capture(page, row, 'lab-12-after-restart.png', 'GET 200 после полной остановки и запуска API',
                                 {'method': 'GET', 'url': response.value.url, 'status': 200, 'response': safe_record(after)})
                    for phase in ['created', 'assigned', 'in_progress', 'after_restart']:
                        assert self.result[phase]['id'] == request_id and self.result[phase]['number'] == created['number']
                    assert all(item['url'].startswith(API+'/api/') for item in self.result['network'])
                    # Playwright does not expose Chromium preflights as page responses.
                    # The independent OPTIONS checks above verify preflight explicitly.
                    assert self.result['cors'][0]['status'] == 204 and self.result['cors'][0]['allowed_origin'] == UI
                    assert all(item['allowed_origin'] == UI for item in self.result['network'])
                    self.result['preflight_verified_separately'] = True
                    assert all(item['has_bearer'] for item in self.result['network'] if item['method'] in ['PATCH', 'GET'])
                    self.result['pass'] = True
                finally:
                    browser.close()
        finally:
            if self.vite:
                self.vite.terminate()
                self.vite.wait(timeout=10)
            self.api.stop()
        output = ROOT/f'backend/obj/lab{self.lab}-e2e-results.json'
        output.write_text(json.dumps(self.result, ensure_ascii=False, indent=2), encoding='utf-8')
        return self.result


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--no-screenshots', action='store_true')
    parser.add_argument('--label', default='main')
    args = parser.parse_args()
    result = EndToEnd(not args.no_screenshots, args.label).run()
    print(json.dumps({key: value for key, value in result.items() if key != 'network'}, ensure_ascii=False, indent=2))
