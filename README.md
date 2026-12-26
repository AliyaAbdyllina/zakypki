# Система управления заявками на закупку материалов

**Студент:** Абдуллина Алия Илдаровна. **Группа:** ТРИС-3-23.

Система предназначена для отдела снабжения АО «Кукморский завод Металлопосуды»: сотрудник создаёт заявку, назначает специалиста, а специалист переводит свою заявку в работу и завершает или отменяет её. Назначение и смена статуса — отдельные действия. Текущее состояние — ЛР13 «Предзащита». Прикладной код ЛР12 сохранён; ЛР13 добавляет повторные проверки и документацию.

## Стек и окружение

| Компонент | Проверенная версия / требование |
|---|---|
| .NET SDK | 10.0.405, проект net10.0 |
| .NET / ASP.NET Core runtime | 10.0.16 |
| EF Core Design / dotnet-ef | 10.0.16; инструмент закреплён в dotnet-tools.json |
| Npgsql EF Core | 10.0.4 |
| JWT Bearer | 10.0.16 |
| PostgreSQL / psql | 17.12 |
| Node.js / npm | 26.13.1 / 11.20.0; ограничения Node указаны в frontend/package.json |
| Vue / Vue Router / Vite | 3.5.44 / 5.6.1 / 8.3.5 |
| Python | 3.11.5, для скриптов настройки и проверок |
| Playwright | 1.66.1, только для автоматической проверки браузера |

Команды рассчитаны на Windows PowerShell. Нужны Git, перечисленные инструменты, запущенный PostgreSQL и пользователь с правом создать отдельную учебную базу. Клиент psql должен быть в PATH либо в `C:\Program Files\PostgreSQL\17\bin`. При первом восстановлении пакетов нужен интернет. Для обычной работы достаточно браузера; Playwright нужен только для автотестов.

## 1. Получение проекта и зависимости

```powershell
git clone https://github.com/AliyaAbdyllina/zakypki.git
cd zakypki
dotnet tool restore
dotnet restore backend/backend.csproj
npm.cmd ci --prefix frontend
```

Все следующие команды, кроме отдельно указанного терминала frontend, выполняются из корня проекта.

## 2. Локальное подключение и JWT

Конфигурация читается из user-secrets или переменных окружения. В проекте уже указан UserSecretsId; повторный init не нужен. Реальные пароли, JWT и строки подключения в Git не добавляются.

[backend/appsettings.Development.json.example](backend/appsettings.Development.json.example) показывает структуру настроек backend: ConnectionStrings, Jwt, DemoUsers, Logging и AllowedHosts. В нём только публичные параметры локального стенда и плейсхолдеры `<POSTGRES_HOST>`, `<POSTGRES_USER>`, `<POSTGRES_PASSWORD>`, `<JWT_SIGNING_KEY>`, `<LOCAL_PASSWORD>`. Эти строки не являются рабочими учётными данными. Файл с расширением `.example` не загружается ASP.NET Core автоматически и не меняет действующее подключение.

Используйте пример как справочник ключей; не записывайте реальные значения в него или в отслеживаемый `appsettings.Development.json`. Для локального запуска Development задавайте секреты через user-secrets по инструкциям ниже либо через окружение процесса. В стандартной конфигурации Development переменные окружения переопределяют user-secrets, а user-secrets — значения appsettings. Ключ подписи JWT должен содержать не менее 32 байт; локальный скрипт создаёт случайный ключ. Issuer `zakypki-api`, Audience `zakypki-web` и срок 30 минут уже заданы в appsettings.json.

| Ключ конфигурации / user-secrets | Переменная окружения |
|---|---|
| `ConnectionStrings:Default` | `ConnectionStrings__Default` |
| `Jwt:SigningKey` | `Jwt__SigningKey` |
| `Jwt:Issuer` | `Jwt__Issuer` |
| `Jwt:Audience` | `Jwt__Audience` |
| `Jwt:ExpirationMinutes` | `Jwt__ExpirationMinutes` |
| `DemoUsers:supply.employee:Password` | `DemoUsers__supply.employee__Password` |
| `DemoUsers:supply.manager:Password` | `DemoUsers__supply.manager__Password` |
| `DemoUsers:purchasing.specialist.1:Password` | `DemoUsers__purchasing.specialist.1__Password` |
| `DemoUsers:purchasing.specialist.2:Password` | `DemoUsers__purchasing.specialist.2__Password` |

Настройте подключение к новой учебной базе `zakypki_lr10`. При другой учётной записи PostgreSQL замените Username:

```powershell
$pgPassword = Read-Host 'Пароль PostgreSQL для postgres' -AsSecureString
$pgPasswordText = [System.Net.NetworkCredential]::new('', $pgPassword).Password
$pgConnection = 'Host=127.0.0.1;Port=5432;Database=zakypki_lr10;Username=postgres;Password="' + $pgPasswordText.Replace('"', '""') + '"'
@{ 'ConnectionStrings:Default' = $pgConnection } | ConvertTo-Json | dotnet user-secrets set --project backend
Remove-Variable pgPassword,pgPasswordText,pgConnection
```

Введите четыре демонстрационных пароля скрытым вводом:

```powershell
python -B scripts/configure_auth.py --prompt
```

Скрипт сохраняет пароли длиной 12–128 символов и отсутствующий случайный ключ `Jwt:SigningKey` только в user-secrets вне репозитория. Значения не выводятся. Для автоматических проверок предусмотрен `--generate`: создаются только отсутствующие секреты, существующие не перезаписываются. Для ручного входа задайте известные вам пароли через `--prompt`.

Альтернатива — настройки только в окружении запускающего процесса: `ConnectionStrings__Default`, `Jwt__SigningKey` и четыре ключа `DemoUsers__<логин>__Password`. Для логина с точками точки сохраняются, например `DemoUsers__purchasing.specialist.1__Password`. Это тот же набор конфигурации, который потребляют API и проверочные скрипты. Не вставляйте реальные значения литералами в команды, файлы проекта или отчёты.

## 3. Учебная база, миграции и пользователи

```powershell
python -B scripts/lab10_db.py --create
dotnet build backend/backend.csproj --no-restore
dotnet ef database update --project backend --no-build -- --environment Development
dotnet run --project backend --no-build --launch-profile http -- --init-demo-users
```

Скрипт создания принимает только `zakypki_lr10` или отдельную `zakypki_lr12_test_<суффикс>`. Новая база создаётся, существующая база проекта с историей EF сохраняется. Непустую базу без истории EF скрипт не переиспользует. Для независимого развёртывания выберите новое разрешённое имя; чужие базы не используйте.

`InitialCreate` создаёт пять таблиц и начальные роли, статусы, материалы и пользователей. **`--init-demo-users` — обязательный этап настройки локальных паролей после миграции.** Команда берёт ваши пароли из user-secrets или окружения и сохраняет соответствующие стандартные хэши PasswordHasher ASP.NET Core Identity вместо учебных заглушек миграции. Она не запускает HTTP-сервер и не меняет заявки или роли. После каждого изменения локальных демонстрационных паролей обязательно повторите инициализацию.

В `db/seed.sql` для отдельной SQL-базы ЛР9 сохранены корректные хэши Identity от других случайных учебных паролей. Исходные пароли этого набора не сохраняются и не совпадают с действующими локальными паролями. Наличие хэшей в seed не заменяет обязательный `--init-demo-users` при настройке приложения. Ранее применённая миграция `InitialCreate` сохраняется без изменений.

Структурой базы приложения управляют миграции EF Core. Не выполняйте в ней `db/schema.sql` и `db/seed.sql`: они сохранены для отдельной ЛР9. Повторный `database update` не очищает данные. Последовательность номеров не сбрасывается после рестарта API.

Проверка согласованности модели:

```powershell
dotnet ef migrations has-pending-model-changes --project backend --no-build -- --environment Development
```

## 4. Frontend и CORS

```powershell
Copy-Item frontend/.env.example frontend/.env
```

Публичные значения:

```dotenv
VITE_USE_MOCK=false
VITE_API_BASE_URL=http://localhost:5000
```

Если свой `.env` уже существует, измените эти две строки, сохранив остальные настройки. После изменения перезапустите Vite. В сквозном режиме значение true для mock считается ошибкой конфигурации. Старый mock-модуль сохранён как материал ЛР6, рабочий клиент его не импортирует.

Vue обращается **напрямую** к `http://localhost:5000/api`, без Vite proxy. API разрешает CORS только для `http://localhost:5173`, методов GET/POST/PATCH и заголовков Authorization/Content-Type. JWT передаётся в Bearer-заголовке; cookies не используются. Открывайте frontend именно через localhost: origin `http://127.0.0.1:5173` не разрешён. Wildcard источников не используется.

## 5. Запуск в отдельных терминалах

Первый терминал, из корня проекта:

```powershell
dotnet run --project backend --no-build --launch-profile http
```

Второй терминал:

```powershell
cd frontend
npm.cmd run dev
```

| Узел | Адрес |
|---|---|
| Vue | http://localhost:5173/login |
| API | http://localhost:5000 |
| Swagger UI | http://localhost:5000/swagger |
| Liveness | http://localhost:5000/health |
| PostgreSQL | 127.0.0.1:5432, либо адрес локальной конфигурации |

Порты 5000 и 5173 должны быть свободны. `/health` проверяет процесс API, а не сохранённые данные. Для проверки БД выполните вход и GET заявок.

## 6. Учебные логины и демонстрация

| Логин | Роль |
|---|---|
| supply.employee | Сотрудник: создаёт и назначает |
| supply.manager | Руководитель: назначает |
| purchasing.specialist.1 | Специалист 1: работает со своими назначенными заявками |
| purchasing.specialist.2 | Специалист 2: работает со своими назначенными заявками |

Пароли — значения, локально заданные на шаге 2. JWT хранится в sessionStorage; выход и 401 очищают клиентское состояние. Права и HTTP-коды: [матрица ролей](docs/role-matrix.md), [контракт API](docs/api-contract.md).

1. Войти как `supply.employee`, выбрать материал и создать заявку с корректными полями.
2. Записать ID и номер из строки списка; в Network проверить POST на порт 5000, код 201 и те же id/number в Response. Не публиковать пароль входа или заголовок Authorization.
3. В этой строке выбрать специалиста 1 и нажать «Назначить». Исполнитель должен появиться, статус остаться New.
4. Выйти, войти как `purchasing.specialist.1`, найти ту же заявку и нажать «В работу».
5. Проверить InProgress, ID и номер в UI/HTTP и независимом SELECT по этому ID.
6. Полностью остановить API, снова запустить его и обновить список. Те же ID, номер, исполнитель и статус должны сохраниться.

SQL выполняйте через psql с локальной аутентификацией или парольным приглашением, не вставляя пароль в команду. Замените значение после знака равенства своим числовым ID:

```sql
SELECT id, number, title, status, assignee_user_id
FROM purchase_requests
WHERE id = 1;
```

## 7. Сборки, линтеры и автопроверки

```powershell
dotnet build backend/backend.csproj --no-restore
npm.cmd run build --prefix frontend
cd frontend
.\node_modules\.bin\oxlint.cmd .
.\node_modules\.bin\eslint.cmd . --no-fix --no-cache
cd ..
```

Для браузерных проверок подготовьте Playwright в игнорируемом каталоге:

```powershell
python -m pip install --target backend/obj/lab11-python playwright==1.66.1
$env:PYTHONPATH = (Resolve-Path backend/obj/lab11-python).Path
python -m playwright install chromium
```

Остановите свои API/Vite. Из корня проекта:

```powershell
python -X utf8 -B scripts/verify_lab12.py
```

Скрипт проходит обязательный сценарий через настоящий UI, сохраняет пять скриншотов и технические результаты в игнорируемом `backend/obj/lab12-e2e-results.json`. Проверяются прямые запросы, CORS, совпадение ID/номера, SQL и полный рестарт API. При фиксации запросов используется отдельная явно подписанная проверочная панель с выбранными полями фактических ответов; пароли и JWT в неё не попадают. Учебные заявки остаются в БД, удаление не выполняется.

Регрессия JWT и предыдущих API-сценариев:

```powershell
python -X utf8 -B scripts/verify_lab11.py --no-screenshot
```

Проверка развёртывания в новой source-only копии с отдельной тестовой БД:

```powershell
python -X utf8 -B scripts/reproduce_lab12.py
```

Она восстанавливает инструменты и зависимости, создаёт уникальную `zakypki_lr12_test_<суффикс>`, применяет миграцию и повторяет UI-сценарий с рестартом. Копия получает отдельный UserSecretsId; секреты задаются только через окружение процесса. Исходные `.env`, bin, obj и node_modules не копируются. Системные SDK, PostgreSQL, кеши пакетов и установленный браузер могут использоваться. Команды и результаты без секретов сохраняются в игнорируемые `backend/obj/lab12-clean-results.json` и `lab12-clean-execution.log`. Отдельная база сохраняется, существующие базы не удаляются.

## 8. Приёмка, ограничения и история

[Три критерия ЛР1](docs/acceptance-check.md), [известные ограничения](docs/known-defects.md), [отчёт ЛР12](docs/reports/lab-12.md), [чек-лист предзащиты](docs/predefense-check.md), [пояснительная записка](docs/kursovaya-zapiska.md), [отчёт ЛР13](docs/reports/lab-13.md).

Повторная проверка ЛР13 использует те же настройки, зависимости и свободные порты. Исторические изображения ЛР11–ЛР12 сохраняются; новые результаты записываются отдельно:

```powershell
python -X utf8 -B scripts/verify_lab13.py
python -X utf8 -B scripts/verify_lab11.py --no-screenshot
python -X utf8 -B scripts/reproduce_lab13.py
```

Первый скрипт повторяет три критерия на одной новой заявке через Vue, проверяет Swagger, 400/401/403/404/409 и SQL на каждом этапе, полностью перезапускает API. Сохраняет шесть скриншотов ЛР13 и измеряет длительность автоматического прогона. Это не репетиция устного выступления. Последний скрипт выполняет новое развёртывание в отдельной копии и уникальной БД с разрешённым префиксом `zakypki_lr12_test_`: имя совместимо с защитой скрипта создания базы и не обозначает повторное использование старой БД. Секреты копии передаются через окружение процесса. Подробные технические результаты остаются в игнорируемом `backend/obj/lab13-*.json`; отобранные проверенные доказательства сохранены в [docs/reports/evidence](docs/reports/evidence/).

Дополнительный замер НФТ-2 без записи данных: `python -X utf8 -B scripts/verify_lab13.py --measure-list`. Он требует не менее 100 уже существующих учебных записей и трижды измеряет перезагрузку Vue до отображения всех строк. В новой базе с четырьмя начальными заявками этот необязательный замер не запускайте. API/Vite перед ним также должны быть остановлены.

JWT — единственный способ входа, срок 30 минут. Cookie-вход, регистрация, восстановление пароля, отзыв ранее выданных JWT, DELETE, реальные закупки и бухгалтерия не реализуются. Обходы фактически выявленных ограничений перечислены в known-defects; три ограничения ЛР12 повторно проверены и оставлены открытыми. Дополнительные функции и косметические доработки в ЛР13 не добавлялись.

| ЛР | Материал |
|---|---|
| 1 | [Предложение](docs/project-proposal.md), [требования](docs/lab-01-requirements.md) |
| 2 | [Архитектура](docs/architecture.md), [модель](docs/data-model.md), [API](docs/api-contract.md), [матрица требований](docs/requirements-matrix.md) |
| 3 | [Отчёт](docs/reports/lab-03.md) |
| 4 | [Отчёт](docs/reports/lab-04.md) |
| 5 | [Отчёт](docs/reports/lab-05.md) |
| 6 | [Отчёт](docs/reports/lab-06.md) |
| 7 | [Отчёт](docs/reports/lab-07.md), включая исправление погодного шаблона |
| 8 | [Отчёт](docs/reports/lab-08.md), [JWT-коллекция](docs/api-collection/purchase-requests.postman_collection.json) |
| 9 | [Отчёт](docs/reports/lab-09.md), db/schema.sql, seed.sql, queries.sql, checks.sql |
| 10 | [Отчёт](docs/reports/lab-10.md), backend/Migrations |
| 11 | [Отчёт](docs/reports/lab-11.md), [матрица ролей](docs/role-matrix.md) |
| 12 | [Отчёт](docs/reports/lab-12.md), [приёмка](docs/acceptance-check.md), [дефекты](docs/known-defects.md) |
| 13 | [Отчёт](docs/reports/lab-13.md), [чек-лист](docs/predefense-check.md), [записка](docs/kursovaya-zapiska.md) |

Отчёты предыдущих работ описывают соответствующие этапы. Для текущего запуска применяйте этот README, а не исторические команды с mock или X-User-Id.
