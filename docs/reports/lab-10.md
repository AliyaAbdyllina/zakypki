# Отчёт по лабораторной работе № 10

| Поле | Значение |
|---|---|
| Дисциплина | Б1.В.ДЭ.01.02.02 · РИС и Web |
| Студент | Абдуллина Алия Илдаровна |
| Группа | ТРИС-3-23 |
| Тема работы | EF Core и PostgreSQL |
| Тема проекта | Система управления заявками на закупку материалов |
| Дата проверки | 24.12.2026 |

## 1. Цель работы

Перевести backend с хранения заявок в памяти на PostgreSQL через EF Core. Сохранить структуру исправленной ЛР9, контракт API и правила обработки заявок ЛР8. Проверить, что созданная заявка, назначенный исполнитель и статус остаются после полного перезапуска API.

Основание: [методичка ЛР10](https://martitrofan.github.io/ris-web-labs-2026/#/labs/10/method), модель ЛР2 и результаты ЛР9 после Issue #6 и #8. Шаблон погодного API, удалённый по Issue #5, не восстановлен.

## 2. Установка пакетов и настройка подключения

Проверены и использованы следующие версии:

| Компонент | Версия |
|---|---|
| .NET SDK | 10.0.405 |
| .NET и ASP.NET Core runtime | 10.0.16 |
| Целевая платформа backend | net10.0 |
| Microsoft.EntityFrameworkCore.Design | 10.0.16 |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 |
| Локальный dotnet-ef | 10.0.16 |
| PostgreSQL и psql | 17.12 |

Провайдер Npgsql 10.0.4 рассчитан на net10.0 и EF Core от 10.0.15 до 11.0.0, не включая 11.0.0. Установленные версии совместимы. `dotnet-ef` закреплён в корневом `dotnet-tools.json`, поэтому на другом компьютере достаточно выполнить `dotnet tool restore`. Design-пакет имеет `PrivateAssets=all`.

Команды установки из корня проекта:

```powershell
dotnet tool install dotnet-ef --version 10.0.16
dotnet add backend/backend.csproj package Microsoft.EntityFrameworkCore.Design --version 10.0.16
dotnet add backend/backend.csproj package Npgsql.EntityFrameworkCore.PostgreSQL --version 10.0.4
dotnet ef --version
```

Строка подключения читается по ключу `ConnectionStrings:Default` из user-secrets. Секрет настроен локально; `UserSecretsId` находится в csproj, само значение хранится вне репозитория. В `appsettings.json` оставлено пустое значение ключа. Для переменных окружения предусмотрено имя `ConnectionStrings__Default`. Пароль, полная рабочая строка подключения и содержимое user-secrets в отчёт не включаются.

Для ЛР10 создана новая база `zakypki_lr10`. Существующие базы и данные ЛР9 не удалялись. Первоначальный доступ проверен отдельным подключением через psql без вывода секретов. В README приведён ввод пароля через `Read-Host -AsSecureString`, без записи значения в историю команд.

## 3. Соответствие модели C# схеме PostgreSQL

Использованы существующие классы `User`, `Material`, `PurchaseRequest`. В `User` добавлены `Login` и `PasswordHash`, в заявку — навигационные свойства. Для справочников добавлены `Role` и `RequestStatus`.

| Свойство C# | Таблица и столбец | PostgreSQL | NULL | Ключ / ограничение |
|---|---|---|---|---|
| `Role.Code` | `roles.code` | varchar(20) | нет | PK, CHECK трёх кодов ролей |
| `RequestStatus.Code` | `statuses.code` | varchar(10) | нет | PK, CHECK четырёх статусов |
| `User.Id` | `users.id` | integer identity | нет | PK |
| `User.Login` | `users.login` | varchar(256) | нет | UNIQUE, CHECK непустоты |
| `User.FullName` | `users.full_name` | varchar(256) | нет | CHECK непустоты |
| `User.PasswordHash` | `users.password_hash` | varchar(1024) | нет | CHECK непустоты |
| `User.Role` | `users.role` | varchar(20) | нет | FK → roles.code |
| `Material.Id` | `materials.id` | integer identity | нет | PK |
| `Material.Name` | `materials.name` | varchar(256) | нет | UNIQUE, CHECK непустоты |
| `PurchaseRequest.Id` | `purchase_requests.id` | integer identity | нет | PK |
| `PurchaseRequest.Number` | `purchase_requests.number` | varchar(13) | нет | UNIQUE, CHECK непустоты |
| `PurchaseRequest.Title` | `purchase_requests.title` | varchar(80) | нет | CHECK 5–80 после btrim |
| `PurchaseRequest.Description` | `purchase_requests.description` | varchar(500) | нет | CHECK 10–500 и не только пробелы |
| `PurchaseRequest.MaterialId` | `purchase_requests.material_id` | integer | нет | CHECK > 0, FK → materials.id |
| `PurchaseRequest.Status` | `purchase_requests.status` | varchar(10) | нет | FK → statuses.code |
| `PurchaseRequest.CreatedByUserId` | `purchase_requests.created_by_user_id` | integer | нет | CHECK > 0, FK → users.id |
| `PurchaseRequest.AssigneeUserId` | `purchase_requests.assignee_user_id` | integer | да | CHECK NULL или > 0, FK → users.id |
| `PurchaseRequest.CreatedAt` | `purchase_requests.created_at` | timestamp with time zone | нет | DEFAULT CURRENT_TIMESTAMP |

Размеры строк соответствуют согласованной модели ЛР9. Длина номера 13 покрывает `ЗК-` и до 10 цифр положительного C# `int`. `DateTimeOffset` сохраняется с UTC-смещением 0. Навигации `Material`, `CreatedBy` и `Assignee` не создают отдельных колонок: используются перечисленные внешние ключи.

Сохранены пять первичных ключей, пять внешних ключей, три UNIQUE и 12 CHECK предметной схемы. Внешние ключи используют NO ACTION. Отдельные обязательные индексы `purchase_requests_status_idx(status)` и `purchase_requests_material_id_idx(material_id)` сохранены. EF также создал индексы внешних ключей по исполнителю, создателю и роли пользователя.

## 4. Создание DbContext

В `backend/Data/AppDbContext.cs` определены наборы `Users`, `Materials`, `PurchaseRequests`, `Roles`, `Statuses`. Через Fluent API явно заданы таблицы, колонки, типы PostgreSQL, размеры, обязательность, ключи, связи, CHECK и обязательные индексы.

Регистрация в `Program.cs`:

```csharp
var connectionString = builder.Configuration.GetConnectionString("Default");
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<ITicketService, TicketService>();
```

Перед регистрацией проверяется, что настройка не пуста. Контекст и сервис имеют время жизни scoped. Singleton-хранилище удалено. Параметры запросов с чувствительными значениями не включаются в логирование EF.

Для нумерации описана последовательность `purchase_request_number_seq` типа integer со стартом 5. Она учитывает четыре демонстрационные заявки. Для identity пользователей, материалов и заявок старт установлен соответственно в 7, 3 и 5, чтобы новые записи не пересекались с явными ID из seed.

## 5. Создание и применение миграций

Выполнены команды:

```powershell
dotnet build backend/backend.csproj --no-restore
dotnet ef migrations add InitialCreate --project backend --no-build -- --environment Development
dotnet build backend/backend.csproj --no-restore
dotnet ef migrations has-pending-model-changes --project backend --no-build -- --environment Development
python -B scripts/lab10_db.py --create
dotnet ef database update --project backend --no-build -- --environment Development
python -B scripts/lab10_db.py --checks
```

Созданы файлы `20261224202502_InitialCreate.cs`, соответствующий Designer и `AppDbContextModelSnapshot.cs`. Миграция после применения вручную не редактировалась. Проверка модели вывела `No changes have been made to the model since the last migration.` Применение миграции завершилось с кодом 0.

В PostgreSQL подтверждены пять предметных таблиц и служебная `__EFMigrationsHistory`. В истории записано:

```text
20261224202502_InitialCreate | 10.0.16
```

Начальные данные включены в миграцию через `HasData`. EF упорядочил вставки по зависимостям: справочники до пользователей и заявок. Сразу после миграции получено 3 роли, 4 статуса, 4 пользователя, 2 материала, 4 заявки; в каждом статусе по одной заявке. В `password_hash` находятся только учебные заглушки ЛР9, а не реальные пароли или готовая система входа.

На схеме, созданной EF, прошли все 99 проверок ЛР9: длины, NOT NULL, PK, FK, UNIQUE, CHECK, индексы и результаты запросов. Проверочный скрипт адаптирует только условие имени базы и исключает служебную историю EF из подсчёта предметных ключей; исходный `db/checks.sql` не изменён. Все тестовые изменения строк откатились. Эти проверки начального seed выполняются до добавления новых заявок через API.

`db/schema.sql` и `db/seed.sql` не выполнялись в `zakypki_lr10`. Исходные SQL-файлы ЛР9 сохранены без изменений. Отличия EF-инфраструктуры от ЛР9: история миграций, последовательность номеров, старт identity после seed и три дополнительных индекса FK. Типы и ограничения пяти таблиц сохранены.

## 6. Переход от хранения в памяти к EF Core

`TicketService` получает `AppDbContext` через DI. Чтение выполняется LINQ-запросами с `AsNoTracking`, `ToArrayAsync` и `SingleOrDefaultAsync`. DTO формируются проекцией с соединением материала и исполнителя. Пользователь для учебного `X-User-Id` также читается из таблицы `users`; статические справочники в памяти удалены.

POST проверяет существование материала в БД, получает номер через `nextval`, создаёт заявку и вызывает `SaveChangesAsync`. Выдача следующего значения последовательности атомарна для разных соединений и не зависит от процесса API. UNIQUE на номере остаётся второй проверкой. Ошибка PostgreSQL `23505` по `purchase_requests_number_key` преобразуется в HTTP 409. Пропуски в последовательностях после отклонённых вставок допустимы; номер не обязан совпадать с ID.

Оба PATCH проверяют прежние роли и переходы и сохраняют изменения через `SaveChangesAsync`. Назначение не меняет статус. Поля статуса и исполнителя настроены как concurrency tokens: при конкурирующем изменении EF возвращает конфликт, который сервис преобразует в 409.

Маршруты, DTO, формат JSON, валидация полей и допустимые переходы ЛР8 сохранены. JWT и настоящая аутентификация не добавлялись; учебный заголовок остаётся временным решением. DELETE отсутствует. Frontend не изменён и продолжает использовать mock.

## 7. Результаты проверки API

Проверки выполнялись к API на `http://localhost:5000` скриптом `scripts/verify_lab10.py`. Сценарии существующей Postman-коллекции воспроизведены HTTP-запросами Python; Postman Runner не запускался. Зафиксированный полный прогон завершился успешно: **59 HTTP-проверок**, включая все 15 сценариев коллекции.

| Проверка | Фактический результат |
|---|---|
| POST корректной заявки | 201, серверные ID и номер; запись сохранена в PostgreSQL |
| GET списка | 200, массив из БД |
| GET по ID / неизвестный ID | 200 / 404 |
| PATCH assignee | 200, исполнитель 5 сохранён, статус остался New |
| PATCH status | 200 для разрешённых действий; 409 для запрещённых переходов, отсутствующего или чужого исполнителя |
| Проверки коллекции ЛР8 | Все 15 сценариев прошли; проверены коды, поля ответов и сообщения ошибок |
| Валидация | 400: короткий и длинный заголовок, неизвестный, строковый, дробный и нулевой materialId, описание из пробелов или длиннее 500, строковый assigneeUserId, неизвестный статус, некорректный JSON |
| Проверка роли | Специалист не создаёт заявки; отказ 409, как в ЛР8 |
| Учебный заголовок | Отсутствующий и неизвестный пользователь — 400 |
| Список специалиста | 200; в каждой возвращённой заявке исполнитель совпадает с текущим специалистом |
| Назначение после New | 409 |
| Параллельное создание | 20 POST с 8 рабочими потоками, все 201; 20 разных ID и номеров, число уникальных номеров подтверждено SELECT |
| Конфликт номера | На время одной проверки последовательность направлена на существующий номер; получен 409. Положение последовательности восстановлено по максимальному сохранённому номеру |
| Ошибка подключения | В отдельном процессе API переменная окружения направила подключение на недоступный порт. Получен безопасный 500 ProblemDetails без строки подключения, пароля и stack trace. Основной сервер PostgreSQL не останавливался |
| Swagger и служебные адреса | HTTP 200; погодного шаблона и DELETE в OpenAPI нет |

После нескольких проверочных запусков в `purchase_requests` осталось 50 учебных записей, включая исходный seed. Тестовые заявки не удалялись. Процессы API, запущенные скриптом, остановлены.

## 8. Результаты рестарт-теста

В зафиксированном прогоне POST создал заявку `id=30`. После назначения специалиста 5 она переведена в `InProgress`. Первый процесс API имел PID 28704. Он полностью остановлен; перед новым запуском проверено освобождение порта. Новый процесс получил PID 32708.

| Поле | Ответ POST | Перед остановкой API | GET после нового запуска | Отдельный SELECT |
|---|---|---|---|---|
| id | 30 | 30 | 30 | 30 |
| number | ЗК-29 | ЗК-29 | ЗК-29 | ЗК-29 |
| title | Рестарт-тест ЛР10: закупка материала | Рестарт-тест ЛР10: закупка материала | Рестарт-тест ЛР10: закупка материала | Рестарт-тест ЛР10: закупка материала |
| status | New | InProgress | InProgress | InProgress |
| исполнитель | NULL | 5 | 5 | 5 |

Полные JSON-ответы до остановки и после запуска совпали, включая дату создания, материал и имя исполнителя. Дата создания в ответе: `2026-12-24T20:31:43.600927+00:00`.

Наличие записи независимо подтверждено в PostgreSQL:

```sql
SELECT id, number, title, status, assignee_user_id
FROM purchase_requests
WHERE id = 30;
```

Фактическая строка:

```text
30 | ЗК-29 | Рестарт-тест ЛР10: закупка материала | InProgress | 5
```

После рестарта следующий POST также завершился 201: `id=52`, `number=ЗК-50`, `status=New`. Перезапуск не сбросил ни данные заявки, ни нумерацию.

## 9. Пример LINQ-запроса и соответствующего SQL-запроса

Пример чтения новых заявок с названием материала; фильтр приведён для сопоставления LINQ и SQL, отдельный маршрут API для него не добавлялся:

```csharp
var requests = await db.PurchaseRequests
    .AsNoTracking()
    .Where(request => request.Status == PurchaseRequestStatuses.New)
    .OrderByDescending(request => request.CreatedAt)
    .Select(request => new
    {
        request.Id,
        request.Number,
        request.Title,
        MaterialName = request.Material.Name
    })
    .ToListAsync(cancellationToken);
```

Эквивалентный SQL:

```sql
SELECT pr.id, pr.number, pr.title, m.name AS material_name
FROM purchase_requests AS pr
JOIN materials AS m ON m.id = pr.material_id
WHERE pr.status = 'New'
ORDER BY pr.created_at DESC;
```

Условие и сортировка выполняются в PostgreSQL. В память приложения загружается результат выборки, а не исходная таблица для дальнейшей фильтрации.

## 10. Вывод

Backend использует PostgreSQL через EF Core. Пять таблиц согласованы с исправленной ЛР9, а структура и начальные данные создаются миграцией. Создание заявки, назначение и смена статуса сохраняются в БД. Проверки подтвердили прежнее поведение API, уникальность номеров при параллельных запросах, ответ 409 при конфликте и сохранение одной и той же заявки после перезапуска процесса.

Сборка завершилась без ошибок и предупреждений, миграция применена, проверка расхождений модели прошла. ЛР11 и подключение frontend к реальному API в этой работе не выполнялись.
