"""Repeat LR1 acceptance, observe known limits and retain secret-free evidence."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import time
import urllib.error
import urllib.request

from lab10_db import ROOT
from verify_lab12 import API, EndToEnd


class Predefense(EndToEnd):
    def __init__(self, screenshots=True, label='main'):
        super().__init__(screenshots, label, lab=13)
        self.result.update(sql_by_phase={}, security=[])

    def call(self, method, path, expected, body=None, token=None):
        headers = {}
        if token:
            headers['Authorization'] = 'Bearer ' + token
        if body is not None:
            headers['Content-Type'] = 'application/json'
        request = urllib.request.Request(API + path, method=method, headers=headers,
            data=json.dumps(body).encode() if body is not None else None)
        try:
            response = self.opener.open(request, timeout=15)
        except urllib.error.HTTPError as error:
            response = error
        with response:
            raw = response.read().decode('utf-8')
            assert response.status == expected, (method, path, response.status, expected)
            return json.loads(raw) if raw and 'json' in response.headers.get('Content-Type', '') else raw

    def login_token(self, login):
        return self.call('POST', '/api/auth/login', 200, {
            'login': login, 'password': self.private[f'DemoUsers:{login}:Password']})['accessToken']

    def security_check(self, label, method, path, expected, body=None, token=None):
        response = self.call(method, path, expected, body, token)
        # Explicit whitelist: never retain request headers, tokens or passwords.
        safe = {key: value for key, value in response.items()
                if key in ('type', 'title', 'status', 'detail', 'errors')} if isinstance(response, dict) else response
        self.result['security'].append({'check': label, 'method': method, 'path': path,
                                       'http_status': expected, 'response': safe})

    def capture(self, page, row, filename, title, evidence):
        request_id = self.result['created']['id']
        phase = filename.removeprefix('lab-12-').removesuffix('.png')
        if phase in ('created', 'assigned', 'in-progress'):
            sql = self.sql_record(request_id)
            state = self.result[{'created': 'created', 'assigned': 'assigned', 'in-progress': 'in_progress'}[phase]]
            assert sql['status'] == state['status'] and sql['assignee_user_id'] == state['assigneeUserId']
            assert sql['id'] == request_id and sql['number'] == state['number']
            self.result['sql_by_phase'][phase] = sql
            evidence = dict(evidence, independent_psql=sql)
        if phase == 'created':
            assert '<html' in self.call('GET', '/swagger/index.html', 200).lower()
            spec = self.call('GET', '/openapi/v1.json', 200)
            paths = spec['paths']
            assert not any('weatherforecast' in p.lower() for p in paths)
            assert all(p in paths for p in ('/api/auth/login', '/api/materials', '/api/users',
                '/api/purchase-requests', '/api/purchase-requests/{id}',
                '/api/purchase-requests/{id}/assignee', '/api/purchase-requests/{id}/status'))
            self.result['swagger'] = {'ui_status': 200, 'openapi_status': 200,
                                      'paths': sorted(paths), 'weatherforecast_present': False}
        if phase == 'assigned':
            before = self.sql_record(request_id)
            self.security_check('other specialist New -> InProgress', 'PATCH',
                f'/api/purchase-requests/{request_id}/status', 403, {'status': 'InProgress'},
                self.login_token('purchasing.specialist.2'))
            assert self.sql_record(request_id) == before
        if phase == 'in-progress':
            before = self.sql_record(request_id)
            valid = {'title': 'Predefense request', 'materialId': 2, 'description': 'A valid test description.'}
            self.security_check('POST without JWT', 'POST', '/api/purchase-requests', 401, valid)
            self.security_check('invalid title', 'POST', '/api/purchase-requests', 400,
                dict(valid, title='x'), self.login_token('supply.employee'))
            assert self.db.scalar('SELECT count(*) FROM purchase_requests WHERE id=2147483647;') == '0'
            self.security_check('missing request', 'GET', '/api/purchase-requests/2147483647', 404,
                token=self.login_token('supply.employee'))
            self.security_check('InProgress -> New forbidden', 'PATCH',
                f'/api/purchase-requests/{request_id}/status', 409, {'status': 'New'},
                self.login_token('purchasing.specialist.1'))
            assert self.sql_record(request_id) == before
            super().capture(page, row, 'lab-13-access.png', 'ЛР13: фактические отказы API',
                            {'checks': self.result['security'], 'independent_psql_unchanged': before})
        super().capture(page, row, filename, title, evidence)

    def run(self):
        started = time.monotonic()
        result = super().run()
        result['automated_seconds'] = round(time.monotonic() - started, 2)
        result['human_rehearsal'] = False
        result['checked_at_utc'] = time.strftime('%Y-%m-%dT%H:%M:%SZ', time.gmtime())
        assert result['logout_old_token_status'] == 200
        assert result['table_layout']['scrollWidth'] > result['table_layout']['clientWidth']
        assert 'Failed to fetch' in result['outage_ui']['message'] and result['outage_ui']['retry_buttons'] == 0
        # Scan the serialized evidence privately before writing; values never printed.
        text = json.dumps(result, ensure_ascii=False, indent=2)
        for value in list(self.private.values()) + [self.db._connection, self.db._password]:
            if isinstance(value, str) and len(value) >= 8:
                assert value not in text, 'Secret evidence rejected'
        (ROOT/'backend/obj/lab13-e2e-results.json').write_text(text, encoding='utf-8')
        return result


def measure_list():
    """Read-only local NFR-2 probe: render the existing complete list three times."""
    check = Predefense(screenshots=False)
    rows = int(check.db.scalar('SELECT count(*) FROM purchase_requests;'))
    assert rows >= 100, 'Use an existing test dataset with at least 100 records; none are inserted here'
    sys.path.insert(0, str(ROOT/'backend/obj/lab11-python'))
    from playwright.sync_api import sync_playwright, expect
    times = []
    try:
        check.api.start()
        check.vite = subprocess.Popen([shutil.which('node'), str(ROOT/'frontend/node_modules/vite/bin/vite.js')],
            cwd=ROOT/'frontend', stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
            creationflags=subprocess.CREATE_NO_WINDOW if os.name == 'nt' else 0)
        for _ in range(150):
            try:
                check.opener.open('http://localhost:5173', timeout=1).close()
                break
            except urllib.error.URLError:
                time.sleep(.1)
        with sync_playwright() as playwright:
            cached = Path(os.environ.get('LOCALAPPDATA', str(Path.home()/'.cache')))/'ms-playwright/chromium-1260/chrome-win64/chrome.exe'
            browser = playwright.chromium.launch(headless=True, **({'executable_path': str(cached)} if cached.exists() else {}))
            try:
                page = browser.new_page(viewport={'width': 1366, 'height': 1000})
                page.goto('http://localhost:5173/login')
                page.locator('#login').fill('supply.employee')
                page.locator('#password').fill(check.private['DemoUsers:supply.employee:Password'])
                page.locator('form button[type=submit]').click()
                expect(page.locator('tbody tr')).to_have_count(rows)
                for _ in range(3):
                    started = time.monotonic()
                    page.reload()
                    expect(page.locator('tbody tr')).to_have_count(rows)
                    times.append(round(time.monotonic() - started, 3))
            finally:
                browser.close()
    finally:
        if check.vite:
            check.vite.terminate()
            check.vite.wait(timeout=10)
        check.api.stop()
    result = {'rows': rows, 'reload_to_all_rows_seconds': times, 'limit_seconds': 2,
              'warm_local_browser': True, 'new_records_inserted': 0, 'pass': max(times) < 2}
    (ROOT/'backend/obj/lab13-list-results.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
    assert result['pass'], 'List rendering exceeded 2 seconds'
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--no-screenshots', action='store_true')
    parser.add_argument('--label', default='main')
    parser.add_argument('--measure-list', action='store_true', help='Read-only timed list check; requires >=100 existing rows')
    args = parser.parse_args()
    result = measure_list() if args.measure_list else Predefense(not args.no_screenshots, args.label).run()
    print(json.dumps({key: value for key, value in result.items() if key != 'network'}, ensure_ascii=False, indent=2))
