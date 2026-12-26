"""Reproduce README in a source-only temporary copy and a new PostgreSQL DB."""
import datetime
import json
import os
from pathlib import Path
import secrets
import shutil
import subprocess
import sys
import tempfile
import time
import uuid
import xml.etree.ElementTree as ET

from configure_auth import LOGINS
from lab10_db import Database, ROOT


def main(lab=12):
    assert lab in (12, 13)
    original = Database()
    name = 'zakypki_lr12_test_' + datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%d') + '_' + uuid.uuid4().hex[:8]
    assert original.run(f"SELECT count(*) FROM pg_database WHERE datname='{name}';", database='postgres')[0] == '0'
    copy = Path(tempfile.mkdtemp(prefix=f'zakypki-lr{lab}-clean-'))
    tracked = subprocess.check_output(['git', 'ls-files', '-z'], cwd=ROOT).decode('utf-8').split('\0')
    untracked = subprocess.check_output(['git', 'ls-files', '--others', '--exclude-standard', '-z'], cwd=ROOT).decode('utf-8').split('\0')
    sources = sorted({value for value in tracked + untracked if value})
    for relative in sources:
        source = ROOT/relative
        if not source.is_file():
            continue
        assert not set(source.relative_to(ROOT).parts) & {'bin', 'obj', 'node_modules', '.git', '__pycache__'}
        assert source.name != '.env'
        target = copy/relative
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, target)
    assert not (copy/'backend/obj').exists() and not (copy/'backend/bin').exists()
    assert not (copy/'frontend/node_modules').exists() and not (copy/'frontend/.env').exists()
    project = copy/'backend/backend.csproj'
    xml = ET.parse(project)
    new_secret_id = str(uuid.uuid4())
    xml.find('.//UserSecretsId').text = new_secret_id
    xml.write(project, encoding='utf-8', xml_declaration=False)
    secret_base = Path(os.environ['APPDATA'])/'Microsoft/UserSecrets' if os.name == 'nt' else Path.home()/'.microsoft/usersecrets'
    assert not (secret_base/new_secret_id/'secrets.json').exists()
    def quote(value):
        return '"' + value.replace('"', '""') + '"'
    connection = ('Host=' + quote(original.env['PGHOST']) + ';Port=' + original.env['PGPORT']
                  + ';Database=' + name + ';Username=' + quote(original.env['PGUSER'])
                  + ';Password=' + quote(original.env['PGPASSWORD']))
    env = os.environ.copy()
    for key in list(env):
        if key.startswith(('ConnectionStrings__', 'Jwt__', 'DemoUsers__')):
            del env[key]
    key = secrets.token_urlsafe(48)
    env.update(ConnectionStrings__Default=connection, Jwt__SigningKey=key,
               ASPNETCORE_ENVIRONMENT='Development', DOTNET_ENVIRONMENT='Development', PYTHONIOENCODING='utf-8')
    private_values = [connection, original._connection, original._password, key]
    for login in LOGINS:
        password = secrets.token_urlsafe(24)
        env[f'DemoUsers__{login}__Password'] = password
        private_values.append(password)
    shutil.copy2(copy/'frontend/.env.example', copy/'frontend/.env')
    logs = []
    results = {'database': name, 'copy_directory': str(copy), 'source_files': len(sources),
               'initial_generated_directories_absent': True, 'independent_user_secrets_id': True,
               'secret_configuration': 'process environment only; no secrets file in copy', 'commands': []}
    def run(label, command, timeout=180):
        started = time.monotonic()
        process = subprocess.run(command, cwd=copy, env=env, capture_output=True, timeout=timeout)
        output = process.stdout.decode('utf-8', errors='replace') + process.stderr.decode('utf-8', errors='replace')
        for value in private_values:
            if value:
                output = output.replace(value, '<redacted>')
        logs.append(label + '\n' + output)
        results['commands'].append({'step': label, 'exit_code': process.returncode, 'seconds': round(time.monotonic()-started, 2)})
        print(label + ': exit ' + str(process.returncode), flush=True)
        if process.returncode:
            (ROOT/f'backend/obj/lab{lab}-clean-execution.log').write_text('\n'.join(logs), encoding='utf-8')
            print(output[-4000:])
            raise RuntimeError('Clean reproduction failed at ' + label)
    run('Restore local dotnet tools', ['dotnet', 'tool', 'restore'])
    run('Restore backend packages', ['dotnet', 'restore', 'backend/backend.csproj'])
    run('Install frontend from lockfile', [shutil.which('npm.cmd') or shutil.which('npm'), 'ci', '--prefix', 'frontend'])
    run('Configure auth from explicit environment', [sys.executable, '-B', 'scripts/configure_auth.py', '--generate'])
    run('Create new isolated database', [sys.executable, '-B', 'scripts/lab10_db.py', '--create'])
    run('Build backend', ['dotnet', 'build', 'backend/backend.csproj', '--no-restore'])
    run('Apply EF migrations', ['dotnet', 'ef', 'database', 'update', '--project', 'backend', '--no-build', '--', '--environment', 'Development'])
    run('Verify initial LR9 constraints', [sys.executable, '-B', 'scripts/lab10_db.py', '--checks'])
    run('Initialize demo password hashes', ['dotnet', 'run', '--project', 'backend', '--no-build', '--launch-profile', 'http', '--', '--init-demo-users'])
    run('Check EF model', ['dotnet', 'ef', 'migrations', 'has-pending-model-changes', '--project', 'backend', '--no-build', '--', '--environment', 'Development'])
    run('Build frontend', [shutil.which('npm.cmd') or shutil.which('npm'), 'run', 'build', '--prefix', 'frontend'])
    run('Install browser test library', [sys.executable, '-m', 'pip', 'install', '--target', 'backend/obj/lab11-python', 'playwright==1.66.1'])
    run('Real UI scenario and API restart in clean copy', [sys.executable, '-X', 'utf8', '-B', f'scripts/verify_lab{lab}.py', '--no-screenshots', '--label', 'clean'], timeout=240)
    results['end_to_end'] = json.loads((copy/f'backend/obj/lab{lab}-e2e-results.json').read_text(encoding='utf-8'))
    assert results['end_to_end']['pass'] and results['end_to_end']['database'] == name
    results['pass'] = True
    (ROOT/f'backend/obj/lab{lab}-clean-execution.log').write_text('\n'.join(logs), encoding='utf-8')
    (ROOT/f'backend/obj/lab{lab}-clean-results.json').write_text(json.dumps(results, ensure_ascii=False, indent=2), encoding='utf-8')
    print('Clean copy deployment and UI scenario: PASS. No existing databases were removed.', flush=True)
    print('Separate test database: ' + name, flush=True)


if __name__ == '__main__':
    main()
