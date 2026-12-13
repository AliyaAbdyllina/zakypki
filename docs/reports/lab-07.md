# Лабораторная работа №7. Каркас Web API

| Поле | Значение |
|---|---|
| Дисциплина | Б1.В.ДЭ.01.02.02 · РИС и Web |
| Студент | Абдуллина Алия Илдаровна |
| Группа | ТРИС-3-23 |
| № лабораторной работы | 7 |
| Тема проекта | Система управления заявками на закупку материалов |

## 1. Цель работы

Создать в существующем репозитории каркас ASP.NET Core Web API, настроить его запуск по HTTP на порту 5000, добавить Swagger UI и служебные адреса `/health` и `/info`.

## 2. Используемые технологии

- C#;
- ASP.NET Core Web API;
- .NET 10;
- Swagger UI для просмотра OpenAPI-документа в Development;
- встроенный Dependency Injection (DI).

## 3. Структура backend

Backend находится в корне репозитория в папке `backend`, рядом с `frontend` и `docs`.

| Папка или файл | Назначение в текущей работе |
|---|---|
| `Controllers/` | Контроллеры API. Шаблонный `WeatherForecastController` сохранён; контроллера заявок нет. |
| `Services/` | Заготовки сервиса: интерфейс `ITicketService` и класс `TicketService`. Логика CRUD пока отсутствует. |
| `Models/` | Папка для моделей запросов и ответов в следующих этапах; сейчас содержит `.gitkeep`. |
| `Data/` | Папка для слоя доступа к данным в следующих этапах; сейчас содержит `.gitkeep`. |
| `Program.cs` | Регистрация контроллеров и сервиса, настройка OpenAPI/Swagger UI, middleware и маршрутов `/health` и `/info`. |
| `appsettings.json` | Общие настройки приложения и уровни логирования. |
| `appsettings.Development.json` | Настройки Development, включая фильтр Windows Event Log. |
| `Properties/launchSettings.json` | Профили запуска. HTTP-профиль задаёт адрес `http://localhost:5000` и среду `Development`. |

## 4. Порт и запуск

В профиле `http` файла `backend/Properties/launchSettings.json` установлен адрес `http://localhost:5000`. При запуске приложение выводит `Now listening on: http://localhost:5000` и `Hosting environment: Development`.

Команды запуска из корня репозитория:

```bash
cd backend
dotnet restore
dotnet run --launch-profile http
```

## 5. Swagger UI

В Development `Program.cs` публикует OpenAPI-документ по `/openapi/v1.json` и подключает Swagger UI к этому документу. Запрос к `/swagger` перенаправляется на `/swagger/index.html`; страница Swagger UI открывается успешно.

## 6. Служебные адреса

### `GET /health`

Возвращает HTTP 200 и текст `ok`. Этот адрес проверяет только доступность работающего процесса (liveness). Он не принимает данные заявки и не подтверждает, что заявка может быть создана или сохранена.

### `GET /info`

Возвращает JSON с полями `name`, `environment` и `lab`. При проверенном запуске в Development ответ содержал имя приложения `zakypki`, среду `Development` и пометку `ЛР7`.

## 7. Dependency Injection

В `backend/Services/ITicketService.cs` объявлен интерфейс `ITicketService`, а в `backend/Services/TicketService.cs` — его реализация `TicketService`. В `Program.cs` сервис зарегистрирован так:

```csharp
builder.Services.AddSingleton<ITicketService, TicketService>();
```

Это заготовка для будущей логики приложения. Сейчас сервис не реализует операции с заявками; контроллер заявок не создан. Регистрация через DI позволит в дальнейшем передавать сервис контроллеру, не создавая его вручную через `new`.

## 8. Проверки

| Проверка | Результат |
|---|---|
| `dotnet restore` | Успешно. |
| `dotnet build` | Успешно: 0 предупреждений и 0 ошибок. |
| `GET /health` | HTTP 200, тело `ok`. |
| `GET /info` | HTTP 200, корректный JSON с `name`, `environment` и `lab`. |
| `GET /openapi/v1.json` | HTTP 200, документ OpenAPI получен. |
| `GET /swagger` | Перенаправление на `/swagger/index.html`. |
| `GET /swagger/index.html` | HTTP 200, страница Swagger UI загружается. |
| `git diff --check` | Замечаний нет. |

### Различие между `/health` и созданием заявки

Успешный ответ `/health` означает только, что процесс запущен и отвечает на запрос. Он не доказывает работу POST, проверку данных заявки или сохранение заявок. Создание заявок на стороне backend запланировано на ЛР8.

## 9. Что не реализовывалось в ЛР7

- CRUD заявок и POST для создания заявок;
- подключение PostgreSQL;
- интеграция Vue-клиента с backend.

Эти части относятся к следующим этапам курса. Сейчас mock-заявки frontend хранятся в памяти браузера: добавленные заявки исчезают после обновления страницы, а две исходные демонстрационные заявки загружаются заново.

## 10. Вывод

Создан каркас ASP.NET Core Web API на .NET 10, настроены HTTP-профиль на порту 5000, Swagger UI в Development и служебные маршруты `/health` и `/info`. Сервисная заготовка зарегистрирована через DI как Singleton. Работа endpoint и Swagger UI проверена. Операции с заявками и PostgreSQL в этой лабораторной не подключались.

## 11. Адреса приложения

- Swagger UI: [http://localhost:5000/swagger](http://localhost:5000/swagger)
- Проверка доступности процесса: [http://localhost:5000/health](http://localhost:5000/health)
- Информация о приложении: [http://localhost:5000/info](http://localhost:5000/info)

## 12. Рекомендуемые скриншоты

Снимки экрана в отчёт не вставлены. При подготовке окончательной версии можно добавить:

1. терминал с `Now listening on: http://localhost:5000` и `Hosting environment: Development`;
2. Swagger UI, открытый по `/swagger/index.html`;
3. ответы `/health` и `/info`.
