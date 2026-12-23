# Task Tracker

Task Tracker — веб-приложение для небольших команд: участники объединяются в команды, создают проекты и ведут в них задачи. Приложение помогает хранить рабочий список задач вместе с исполнителями, сроками, статусами, метками и комментариями.

Проект предназначен для небольших рабочих и учебных команд, которым нужно координировать работу по проектам без отдельной системы управления задачами.

## Возможности

- Регистрация по адресу электронной почты, вход и выход из учётной записи.
- Создание команд и просмотр команд, в которых состоит пользователь.
- Добавление в команду уже зарегистрированных пользователей по электронной почте и удаление участников.
- Роли команды: `Owner` и `Member`; доступ зависит от роли и членства.
- Создание, изменение и удаление проектов команды.
- Создание, изменение и удаление задач проекта; назначение исполнителя из участников команды.
- Статусы задач: `ToDo`, `InProgress`, `InReview`, `Done`; можно указать срок выполнения.
- Добавление комментариев к задаче и их удаление.
- Создание командных меток, изменение их названия и цвета, назначение меток задачам.
- Поиск задач по заголовку и совместная фильтрация по проекту, статусу, исполнителю, метке и диапазону срока выполнения.
- Проверка членства и роли команды для защищённых операций; API возвращает `401 Unauthorized` и `403 Forbidden`, а не перенаправляет API-клиента на страницу входа.

## Скриншоты интерфейса

Ниже приведены скриншоты работающего приложения. Для страниц, требующих входа, использовались временная учётная запись и отдельная временная база SQLite; пользовательская база не использовалась.


| Страница                                                      | Скриншот                                                              |
| --------------------------------------------------------------------- | ----------------------------------------------------------------------------- |
| Авторизация                                                | ![Страница авторизации](docs/screenshots/login.png)        |
| Регистрация                                                | ![Страница регистрации](docs/screenshots/registration.png) |
| Команды пользователя                               | ![Список команд](docs/screenshots/teams.png)                      |
| Команда, её проекты, метки и участники | ![Страница команды](docs/screenshots/team.png)                 |
| Проект и список задач                               | ![Страница проекта](docs/screenshots/project.png)              |
| Задача, метка и комментарий                    | ![Страница задачи](docs/screenshots/task.png)                   |

## Технологический стек


| Категория       | Технология                        | Назначение                                                                                                 |
| ------------------------ | ------------------------------------------- | -------------------------------------------------------------------------------------------------------------------- |
| Бэкенд             | C#, .NET 10                                 | Язык и целевая платформа серверных проектов (`net10.0`).                       |
| Бэкенд             | ASP.NET Core 10                             | HTTP API, обработка запросов и раздача собранного фронтенда.             |
| Бэкенд             | ASP.NET Core Identity                       | Учётные записи, проверка паролей и схема аутентификации на cookie. |
| Бэкенд             | Entity Framework Core 10.0.16               | Модель данных, SQLite-доступ и миграции.                                                  |
| Фронтенд         | HTML и CSS                                 | HTML-шаблоны страниц и стили интерфейса.                                               |
| Фронтенд         | TypeScript 7.1.2                            | Клиентская логика приложения и обращения к API.                                 |
| Фронтенд         | Vite 8.4.5                                  | Сервер разработки и сборка фронтенда в каталог`wwwroot`.                     |
| База данных    | SQLite, EF Core SQLite 10.0.16              | Хранение данных приложения в файле базы данных.                              |
| Тестирование | xUnit 2.9.3, Microsoft.NET.Test.Sdk 17.14.1 | Запуск и описание тестов.                                                                       |
| Тестирование | Microsoft.AspNetCore.Mvc.Testing 10.0.16    | Интеграционные проверки API через`WebApplicationFactory`.                                 |
| Тестирование | SQLite in-memory                            | Изолированная база данных в тестах.                                                    |
| Тестирование | coverlet.collector 6.0.4                    | Пакет для сбора покрытия кода с помощью Coverlet.                                   |

Версии указаны по файлам проектов и lock-файлу фронтенда.

## Архитектура

Решение состоит из четырёх проектов .NET и отдельного фронтенда. API реализовано на Minimal APIs: конечные точки регистрируются группами методов `Map...Endpoints`, а прикладная логика обработки данных находится в сервисах проекта API.

```mermaid
flowchart LR
    Frontend["Фронтенд<br/>HTML, CSS, TypeScript, Vite"]
    Api["TaskTracker.Api<br/>Minimal API и сервисы"]
    Core["TaskTracker.Core<br/>сущности и перечисления"]
    Infrastructure["TaskTracker.Infrastructure<br/>EF Core, Identity, миграции"]
    Database[("SQLite")]
    Tests["TaskTracker.Tests<br/>xUnit и WebApplicationFactory"]

    Frontend -->|"HTTP-запросы /api"| Api
    Api --> Core
    Api --> Infrastructure
    Infrastructure --> Core
    Infrastructure --> Database
    Tests -.->|"интеграционные проверки"| Api
    Tests -.-> Core
    Tests -.-> Infrastructure
```


| Компонент           | Ответственность                                                                                                                                                                                                                                                                                                                                               |
| ---------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `TaskTracker.Core`           | Сущности предметной области (`Team`, `Project`, `TaskItem` и другие) и перечисления статусов задач и ролей команды.                                                                                                                                                                                   |
| `TaskTracker.Infrastructure` | `ApplicationDbContext`, конфигурация Entity Framework Core, SQLite-провайдер, класс `ApplicationUser` и миграции Identity/EF Core.                                                                                                                                                                                                        |
| `TaskTracker.Api`            | HTTP API, контракты запросов и ответов, аутентификация, проверки доступа и сервисы команд, проектов, задач, комментариев и меток. Проект связывает Core и Infrastructure.                                                                                 |
| `TaskTracker.Tests`          | Тесты модели базы данных, конфигурации аутентификации и API; тестовый хост работает с SQLite in-memory.                                                                                                                                                                                                 |
| `frontend/`                  | Одностраничный интерфейс: маршрутизация и страницы команд, проектов и задач; API-клиент отправляет запросы в бэкенд. В режиме разработки запросы`/api` проксируются Vite, а production-сборка размещается в `wwwroot`. |

## Структура базы данных

Класс `ApplicationUser` наследуется от `IdentityUser<Guid>`, а контекст `ApplicationDbContext` — от `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`. Поэтому Identity использует таблицу `AspNetUsers` и стандартные таблицы ролей, claims, внешних входов и токенов. Прикладные таблицы называются по именам сущностей во множественном числе, как показано на диаграмме. Для стандартных таблиц Identity на диаграмме указаны ключи и связи с пользователями или ролями; остальные технические поля Identity не перечислены.

```mermaid
erDiagram
    AspNetUsers {
        Guid Id PK
        string UserName
        string Email
    }
    AspNetRoles {
        Guid Id PK
        string Name
    }
    AspNetUserClaims {
        int Id PK
        Guid UserId FK
    }
    AspNetRoleClaims {
        int Id PK
        Guid RoleId FK
    }
    AspNetUserLogins {
        string LoginProvider PK
        string ProviderKey PK
        Guid UserId FK
    }
    AspNetUserRoles {
        Guid UserId PK, FK
        Guid RoleId PK, FK
    }
    AspNetUserTokens {
        Guid UserId PK, FK
        string LoginProvider PK
        string Name PK
    }
    Teams {
        Guid Id PK
        string Name
        string Description
        DateTime CreatedAt
    }
    TeamMembers {
        Guid Id PK
        Guid TeamId FK
        Guid UserId FK
        TeamRole Role
        DateTime JoinedAt
    }
    Projects {
        Guid Id PK
        Guid TeamId FK
        string Name
        string Description
        DateTime CreatedAt
    }
    TaskItems {
        Guid Id PK
        Guid ProjectId FK
        Guid AssigneeId FK
        Guid CreatedById FK
        string Title
        string Description
        TaskStatus Status
        DateTime DueDate
        DateTime CreatedAt
        DateTime UpdatedAt
    }
    Comments {
        Guid Id PK
        Guid TaskItemId FK
        Guid AuthorId FK
        string Content
        DateTime CreatedAt
    }
    Labels {
        Guid Id PK
        Guid TeamId FK
        string Name
        string Color
    }
    TaskLabels {
        Guid TaskItemId PK, FK
        Guid LabelId PK, FK
    }

    AspNetUsers ||--o{ AspNetUserClaims : claims
    AspNetRoles ||--o{ AspNetRoleClaims : claims
    AspNetUsers ||--o{ AspNetUserLogins : logins
    AspNetUsers ||--o{ AspNetUserRoles : roles
    AspNetRoles ||--o{ AspNetUserRoles : users
    AspNetUsers ||--o{ AspNetUserTokens : tokens
    AspNetUsers ||--o{ TeamMembers : membership
    Teams ||--o{ TeamMembers : members
    Teams ||--o{ Projects : projects
    Teams ||--o{ Labels : labels
    Projects ||--o{ TaskItems : tasks
    AspNetUsers o|--o{ TaskItems : assignee
    AspNetUsers ||--o{ TaskItems : creator
    TaskItems ||--o{ Comments : comments
    AspNetUsers ||--o{ Comments : author
    TaskItems ||--o{ TaskLabels : task_labels
    Labels ||--o{ TaskLabels : label_tasks
```

`TeamMember` связывает пользователя с командой; для пары `TeamId`/`UserId` настроен уникальный индекс. `TaskLabel` — таблица связи многие-ко-многим с составным первичным ключом из `TaskItemId` и `LabelId`. `TaskItem.AssigneeId` и `TaskItem.DueDate` допускают `NULL`; исполнитель должен состоять в команде проекта. Поля `TaskItem.CreatedById` и `Comment.AuthorId` ссылаются на `AspNetUsers`.

Удаление команды каскадно удаляет её членства, проекты и метки; удаление проекта — его задачи, а удаление задачи — комментарии и связи с метками. При удалении пользователя его членства удаляются, назначение задач очищается, а удаление пользователя, указанного автором задачи или комментария, ограничено внешними ключами.

`TeamRole` хранит роль участника команды (`Owner` или `Member`). Хотя Identity также создаёт таблицы ролей, проверки доступа в API выполняются по роли в `TeamMembers`, а не по глобальным ролям Identity.

## Авторизация и доступ

- ASP.NET Core Identity использует cookie-аутентификацию. Вход создаёт cookie приложения; регистрация через API только создаёт аккаунт, тогда как интерфейс после регистрации пытается автоматически выполнить вход.
- Параметры cookie: `HttpOnly=true`, `SameSite=Lax`, срок действия — 14 дней, включено скользящее продление. Для среды `Production` задан `SecurePolicy.Always`, для остальных сред — `SameAsRequest`. Вызов входа не помечает cookie постоянной (`isPersistent: false`).
- Защищённые конечные точки помечены `.RequireAuthorization()`. Регистрация и вход доступны без авторизации; выход и получение текущего пользователя требуют её.
- Прикладной доступ проверяется по членству пользователя в команде. Участник видит ресурсы своей команды; доступ к ресурсам чужой команды запрещён. Попытка доступа без учётных данных возвращает HTTP `401`, недостаток прав — `403`; API не перенаправляет эти ответы на страницу входа.
- `Owner` создаёт команду, назначает ей участников с ролью `Member`, управляет составом команды, создаёт и изменяет проекты и метки. Удалить последнего владельца нельзя.
- `Owner` и `Member` могут работать с задачами, комментариями и назначением меток в своей команде. Назначаемый исполнитель должен быть участником той же команды.

## API

Маршруты определены в Minimal API endpoint-группах проекта `TaskTracker.Api`. Кроме указанных путей, в API нет отдельного `GET /api/tasks/{taskId}`: интерфейс загружает список задач проекта и находит в нём открытую задачу.


| Группа                    | Основные маршруты                                                                                            | Назначение                                                                                                                                                                                                                                                                              |
| ------------------------------- | ---------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Аутентификация    | `POST /api/auth/register`, `POST /api/auth/login`, `POST /api/auth/logout`, `GET /api/auth/me`                               | Регистрация, вход, выход и получение текущего пользователя.                                                                                                                                                                                     |
| Команды                  | `GET /api/teams`, `POST /api/teams`, `GET /api/teams/{teamId}`                                                               | Список доступных пользователю команд, создание команды и просмотр её данных. Создатель становится её`Owner`.                                                                                                |
| Участники команд | `GET /api/teams/{teamId}/members`, `POST /api/teams/{teamId}/members`, `DELETE /api/teams/{teamId}/members/{userId}`         | Просмотр состава, добавление зарегистрированного пользователя по email и удаление участника. Изменение состава доступно владельцу.                                                   |
| Проекты                  | `GET` и `POST /api/teams/{teamId}/projects`, `PUT` и `DELETE /api/projects/{projectId}`                                    | Просмотр проектов участниками команды; создание, изменение и удаление — владельцем команды. Удаление проекта каскадно удаляет его задачи и связанные данные. |
| Задачи                    | `GET` и `POST /api/projects/{projectId}/tasks`, `GET /api/tasks`, `PUT` и `DELETE /api/tasks/{taskId}`                     | Список задач проекта, их создание, изменение, удаление и поиск среди доступных задач.                                                                                                                                       |
| Комментарии          | `GET` и `POST /api/tasks/{taskId}/comments`, `DELETE /api/comments/{commentId}`                                             | Просмотр комментариев к задаче, добавление и удаление комментария участником команды.                                                                                                                                   |
| Метки                      | `GET` и `POST /api/teams/{teamId}/labels`, `PUT /api/labels/{labelId}`                                                      | Просмотр меток участниками команды; создание и изменение меток владельцем.                                                                                                                                                        |
| Метки задач           | `GET /api/tasks/{taskId}/labels`, `POST /api/tasks/{taskId}/labels/{labelId}`, `DELETE /api/tasks/{taskId}/labels/{labelId}` | Просмотр, назначение и снятие связи метки с задачей. Сама метка при снятии не удаляется.                                                                                                                                  |

`GET /api/tasks` принимает необязательные query-параметры `projectId`, `status`, `assigneeId`, `labelId`, `dueDateFrom`, `dueDateTo` и `search`. Указанные фильтры объединяются; текстовый поиск выполняется по заголовку задачи.

## Установка и запуск

### Требования

- .NET 10 SDK.
- Node.js, поддерживаемый используемой версией Vite: `20.19+` или `22.12+`, и npm.
- Для применения миграций — инструмент `dotnet-ef` версии 10.0.16.

### Подготовка и запуск бэкенда

Все команды этого подраздела выполняются из корня репозитория. Строка подключения по умолчанию — `Data Source=tasktracker.db` из `src/TaskTracker.Api/appsettings.json`. Для первого запуска EF Core создаёт или обновляет эту SQLite-базу при применении миграций.

Если инструмент EF Core ещё не установлен:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.16
```

Примените миграции и запустите API по HTTPS-профилю:

```powershell
dotnet ef database update --project .\src\TaskTracker.Infrastructure --startup-project .\src\TaskTracker.Api
dotnet run --project .\src\TaskTracker.Api --launch-profile https
```

Профиль `https` использует `https://localhost:7211` и `http://localhost:5073`. Конкретный путь к базе можно переопределить переменной окружения `ConnectionStrings__DefaultConnection`; при миграции и запуске приложения задавайте одно и то же значение.

### Фронтенд в режиме разработки

В другом терминале из корня репозитория:

```powershell
Copy-Item .\frontend\.env.example .\frontend\.env
Set-Location .\frontend
npm ci
npm run dev
```

Vite запускает интерфейс по адресу `http://localhost:5173` и проксирует `/api` на `https://localhost:7211`. Адрес прокси бэкенда настраивается через `TASKTRACKER_API_PROXY` в `frontend/.env`. При такой схеме отдельная настройка CORS не нужна. `VITE_API_BASE_URL` по умолчанию пустой, поэтому клиент использует относительные URL того же источника; при отдельном размещении API потребуется указать базовый URL и разрешить на бэкенде соответствующий источник и передачу учётных данных.

### Сборка и запуск готового приложения

Vite собирает фронтенд в `src/TaskTracker.Api/wwwroot`. При публикации ASP.NET Core включает эти статические файлы в каталог публикации, раздаёт их и направляет остальные маршруты интерфейса на `index.html`. Для работы приложения не требуется отдельно запускать Vite.

Пример ниже создаёт отдельный путь к SQLite-файлу, применяет миграции, собирает frontend, публикует API и запускает опубликованное ASP.NET Core-приложение. Выполняйте команды в одном сеансе PowerShell, чтобы переменная подключения использовалась и при миграции, и при запуске:

```powershell
New-Item -ItemType Directory -Force .\data | Out-Null
$dbPath = Join-Path (Resolve-Path .\data).Path 'tasktracker.db'
$env:ConnectionStrings__DefaultConnection = "Data Source=$dbPath"

dotnet ef database update --project .\src\TaskTracker.Infrastructure --startup-project .\src\TaskTracker.Api

Push-Location .\frontend
npm ci
npm run build
Pop-Location

dotnet publish .\src\TaskTracker.Api -c Release -o .\publish
Push-Location .\publish
dotnet .\TaskTracker.Api.dll --urls http://localhost:5000
Pop-Location
```

Пример запускает сборку Release по адресу `http://localhost:5000` для локальной проверки. Для рабочего окружения настройте HTTPS и сертификат: в среде `Production` cookie помечается как `Secure`. Для другого рабочего каталога, отдельного терминала или сервера задайте `ConnectionStrings__DefaultConnection` с тем же путём к SQLite-файлу перед запуском.

## Тестирование

Тесты находятся в `tests/TaskTracker.Tests` и используют xUnit, `WebApplicationFactory<Program>` и SQLite in-memory. Интеграционные проверки охватывают регистрацию, вход и выход, cookie и ответы `401`/`403`; проверки модели — ключи, связи, каскадное удаление и временные метки; проверки API — команды и их участников, проекты, задачи, поиск и фильтрацию, комментарии, метки и их назначение.

Запуск из корня репозитория:

```powershell
dotnet test .\tests\TaskTracker.Tests\TaskTracker.Tests.csproj
```

При подготовке этой документации выполнена команда `dotnet test .\tests\TaskTracker.Tests\TaskTracker.Tests.csproj --no-restore`: **76 пройдено, 0 ошибок, 0 пропущено**.

## Структура репозитория

```text
TaskTracker.slnx
src/
  TaskTracker.Api/
    Contracts/             Контракты запросов и ответов
    Endpoints/             HTTP-маршруты Minimal API
    Services/              Логика операций и проверка доступа
  TaskTracker.Core/
    Entities/              Сущности предметной области
    Enums/                 Статусы задач и роли команд
  TaskTracker.Infrastructure/
    Data/                  ApplicationDbContext и миграции
    Identity/              ApplicationUser
tests/
  TaskTracker.Tests/       Тесты модели, авторизации и API
frontend/
  src/
    api/                   HTTP-клиент и типы API
    app/                   Состояние и маршрутизация
    pages/                 Страницы команд, проектов и задач
    styles/                Стили интерфейса
    templates/             HTML-шаблоны
  package.json             Скрипты и frontend-зависимости
docs/
  screenshots/             Скриншоты реального интерфейса
```
