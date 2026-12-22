# AuthService

Заготовка микросервисного стека AuthService: .NET 10 backend, PostgreSQL, Next.js frontend и Nginx.

Сервис реализует регистрацию и аутентификацию пользователей через ASP.NET Core Identity и защищённую cookie-сессию. В репозитории также есть демонстрационная feature, инфраструктурные проекты и готовый dev-стек.

## Быстрый запуск

Требования: Docker Desktop, .NET SDK 10 и Node.js для локальной разработки.

Скопируйте `.env.example` в `.env` и задайте `JWT_SIGNING_KEY` случайным секретом длиной не менее 32 байт. Затем из корня репозитория выполните:

```powershell
docker compose up --build
```

Для сборки backend-образа нужны переменные `GITHUB_USER` и `GITHUB_PAT`: Shared-пакеты загружаются из GitHub Packages. PAT должен иметь право `read:packages` и не должен добавляться в Git.

После запуска:

- frontend: <http://localhost>;
- health check через Nginx: <http://localhost/api/health>;
- Swagger backend: <http://localhost:8080/swagger/index.html>.

Остановка стека:

```powershell
docker compose down
```

Остановка с удалением локального тома PostgreSQL:

```powershell
docker compose down -v
```

## Как устроен запуск

`postgres` запускает PostgreSQL и становится healthy после `pg_isready`.

`migrations` запускает `/app/efbundle` после готовности PostgreSQL. Это отдельный one-shot контейнер: он применяет EF Core migrations и завершается с кодом 0.

`authservice` стартует только после успешного завершения контейнера миграций.

`frontend` запускает Next.js в режиме разработки на порту 3000 с поддержкой HMR.

`nginx` является единой точкой входа на порту 80: `/api/*` направляется в backend с удалением префикса `/api`, остальные запросы — во frontend.

## Локальная разработка

Backend:

```powershell
dotnet restore
dotnet build
dotnet test
```

Чтобы включить интеграционный тест параллельного снятия роли Admin, задай перед `dotnet test` переменную `AUTHSERVICE_TEST_POSTGRES` со строкой подключения к тестовому PostgreSQL. Пользователю PostgreSQL нужно право создавать базы. Тест создаёт отдельную базу со случайным именем и удаляет её при завершении. Без переменной тест пропускается.

Frontend:

```powershell
Set-Location src/frontend
npm ci
npm run dev
```

Проверки frontend:

```powershell
npm run lint
npm run build
```

## Структура проекта

```text
src/
├── backend/
│   ├── AuthService.Api/                     # HTTP API, controllers, middleware, Swagger
│   ├── AuthService.Application/             # Vertical Slice features и Wolverine handlers
│   ├── AuthService.Contracts/               # DTO и контракты API
│   ├── AuthService.Domain/                  # Domain layer
│   └── AuthService.Infrastructure.Postgres/ # EF Core DbContext и migrations
└── frontend/                                # Next.js App Router + TypeScript + FSD
    ├── app/
    ├── widgets/
    ├── features/
    ├── entities/
    └── shared/

tests/
├── AuthService.UnitTests/
└── AuthService.IntegrationTests/

infra/nginx/nginx.conf       # Dev reverse proxy
Dockerfile.backend           # Backend и efbundle image
Dockerfile.frontend          # Frontend dev image
docker-compose.yml           # PostgreSQL, migrations, API, frontend, Nginx
Directory.Build.props        # Общие настройки компилятора и analyzers
Directory.Packages.props     # Центральное управление версиями NuGet
global.json                  # Фиксация .NET SDK
nuget.config                 # NuGet.org и GitHub Packages
```

## Конфигурация и секреты

Конфигурация backend загружается по слоям:

1. `appsettings.json` — общие безопасные значения;
2. `appsettings.{Environment}.json` — настройки окружения;
3. переменные окружения — финальные значения и секреты.

Файл `.env.example` хранится в Git как шаблон. Файл `.env` игнорируется и должен содержать только локальные значения.

### Первый администратор

Зарегистрируйте аккаунт и подтвердите владение им и его адресом через доверенного оператора. Встроенного подтверждения почты пока нет, поэтому после проверки оператор с доступом к базе выставляет `email_confirmed` у проверенной записи в `auth.users`.

Задайте `BOOTSTRAP_ADMIN_EMAIL` в `.env` для Docker Compose или `BootstrapAdmin__Email` в окружении API при локальном запуске. При следующем запуске сервис выдаст `Admin` активному аккаунту с подтверждённым адресом, если администраторов ещё нет. Если аккаунт отсутствует или ещё не подтверждён, сервис запустится с предупреждением. После успешного назначения удалите параметр из конфигурации.

## Cookie-аутентификация Identity

Пользователи и проверка пароля управляются ASP.NET Core Identity. После успешного входа backend выдаёт браузеру cookie схемы `Identity.Application`. Cookie содержит защищённый authentication ticket с claims пользователя; браузер отправляет её на последующие запросы. Frontend не сохраняет пароль, токен или cookie в `localStorage`, `sessionStorage` или JavaScript-переменных.

### Auth API

| Endpoint | Поведение |
| --- | --- |
| `POST /auth/register` | Создаёт аккаунт через Identity. После регистрации cookie не выдаётся; пользователь переходит на `/login`. |
| `POST /auth/login` | Проверяет email и пароль с защитой lockout. По умолчанию выдаёт Identity-cookie. С `?useJwt=true` возвращает `accessToken` и `expiresAt` в JSON и выдаёт refresh в HttpOnly-cookie. Неизвестный email и неверный пароль возвращают одинаковый ответ. |
| `GET /auth/me` | Возвращает данные пользователя при действующей cookie или заголовке `Authorization: Bearer <token>`. Без действующей аутентификации отвечает `401`. |
| `POST /auth/logout` | Требует действующую cookie, завершает сессию и возвращает `200`. |

Ограничение доступа возвращает `403`; API не перенаправляет запросы на HTML-страницу входа. Cookie содержит claims `sub`, `email`, `name` и `security_stamp`. `security_stamp` позволяет Identity отзывать ранее выданные сессии, например после смены пароля.

### Параметры cookie и пароля

- Срок жизни persistent cookie — 7 дней; sliding expiration продлевает срок при активности пользователя.
- `HttpOnly` запрещает JavaScript читать cookie.
- `SameSite=Lax` ограничивает отправку cookie в межсайтовых запросах и снижает риск CSRF.
- В `Development` cookie работает по локальному HTTP. В остальных окружениях установлен `Secure`, поэтому требуется HTTPS.
- Пароль должен быть не короче 8 символов и соответствовать требованиям Identity: заглавная и строчная буквы, цифра и не буквенно-цифровой символ. Email должен быть уникальным.

### Поток запроса и same-origin в Docker

Frontend отправляет запросы на относительные URL `/api/auth/...` с `credentials: "include"`. В Docker Compose браузер обращается к одному origin — `http://localhost`; Nginx передаёт `/api/*` сервису backend, удаляя префикс `/api`. Поэтому браузер получает и отправляет cookie для того же origin, а frontend и API не требуют отдельной настройки CORS.

При локальном запуске Next.js rewrite направляет `/api/*` на адрес `BACKEND_URL` (по умолчанию `http://localhost:8080`; для backend на другом порту задайте, например, `BACKEND_URL=http://localhost:5287`). Браузер по-прежнему обращается к frontend origin, а Next.js проксирует запрос к backend.

Compose-файл предназначен для разработки и запускает API с `ASPNETCORE_ENVIRONMENT=Development` по HTTP. Для production необходимо завершать TLS на внешнем reverse proxy и запускать API в окружении `Production`, чтобы cookie получала флаг `Secure`. Production TLS-конфигурация Nginx в этом репозитории не задаётся.

`UseAuthentication()` должен выполняться до `UseAuthorization()`. Первый middleware восстанавливает principal из cookie и назначает его в `HttpContext.User`; второй применяет правила `[Authorize]` и использует настроенные для API ответы `401` и `403`.

## Архитектурные правила

- Бизнес-ошибки возвращаются через Result/Error pattern, а не через исключения.
- Необработанные исключения обрабатываются глобальным middleware.
- Serilog пишет request ID, trace ID, маршрут, статус и длительность запроса.
- Health check проверяет доступность PostgreSQL через EF Core.
- Миграции не выполняются при старте API — только отдельным контейнером `migrations`.
- Wolverine используется как dispatcher для command/query handlers.
