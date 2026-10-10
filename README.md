# WardlineAI

WardlineAI is a Bulgarian-language mobile companion app for people with a substance-use problem and for their parents. It combines a recovery diary, a personal action plan, a risk questionnaire, a rule-based chat companion and an always-available SOS screen. Users are anonymous: there are no accounts, and a user is identified only by a random GUID.

It is a school project, not a medical device. The app asks the user to accept a disclaimer on first launch, and it does not replace professional help.

## How it fits together

Four components, one repository:

| Component | Path | What it does |
| --- | --- | --- |
| Client | `client/WardlineAI.Maui` | .NET MAUI app (Android; iOS is a target framework but is not built in CI). |
| Backend API | `backend/WardlineAI.Api` | ASP.NET Core (.NET 10). Owns all data, authentication and business rules. |
| AI service | `ai-service` | Stateless FastAPI service. Never touches the database. |
| Database | `postgres` service in `docker-compose.yml` | PostgreSQL 16. Only the backend connects to it. |

- The client talks only to the backend, over HTTP (REST) and a SignalR hub at `/hubs/chat` for the chat. The address is compiled into the app (see [Point the client at the API](#5-point-the-client-at-the-api)).
- The backend talks to PostgreSQL through EF Core, and to the AI service over HTTP (`AiService__BaseUrl`). It sends a shared secret as an `X-Api-Key` header, and the AI service rejects every request without it (401) except `GET /health`. Calls time out after 10 seconds (`AiService__TimeoutSeconds`) and are retried once on a timeout, a connection failure or a 5xx; a 4xx is never retried.
- The AI service answers two kinds of request from the backend: `POST /classify-emotion` (tags a chat message with an emotion) and `POST /predict-risk-ml` (scores a user's recent history).
- The backend also runs scheduled background jobs (daily task adaptation, diary insights, progress roll-ups, risk prediction, daily challenges, safe-mode inactivity checks).

In Docker, only the backend publishes a port in `docker-compose.yml`. `docker-compose.override.yml` (loaded automatically by `docker compose up`) additionally publishes the Postgres and AI-service ports for local development.

## Prerequisites

- **Docker** with the Compose plugin. Needed to run the stack and for the backend tests that start a throwaway PostgreSQL (Testcontainers).
- **.NET SDK 10.0.303**, the version CI pins (`DOTNET_VERSION` in `.github/workflows/ci.yml`). Needed for the client and for running tests outside Docker.
- **Python 3.12**, only to run or test the AI service outside Docker.
- **For the client:** JDK 17, the Android workload (`dotnet workload install maui-android`), and an Android emulator or device. Building the iOS target additionally needs macOS with Xcode.

## Run it

### 1. Configure

```bash
cp .env.example .env
```

```powershell
Copy-Item .env.example .env
```

Open `.env` and replace every `CHANGE_ME`. Nothing in `.env.example` is a real secret, and `.env` is git-ignored.

| Variable | Purpose |
| --- | --- |
| `POSTGRES_USER`, `POSTGRES_DB` | Database user and name, created on the first start with an empty data volume. |
| `POSTGRES_PASSWORD` | Database password. Use hex (see below): it is placed inside a connection string. |
| `POSTGRES_PORT` | Host port for Postgres (local development only, from `docker-compose.override.yml`). |
| `API_PORT` | Host port for the API. The container listens on 8080. Default `5242` matches the client's built-in default. |
| `ASPNETCORE_ENVIRONMENT` | `Production` (default) or `Development`. Development also serves the API docs (see [Troubleshooting](#troubleshooting)). |
| `ALLOWED_HOSTS` | Host names the API answers to, separated by `;`, without ports. `*` (default) accepts any. If you restrict it, keep `localhost` in the list: the container health check calls it. |
| `FORWARDED_HEADERS_ENABLED` | `false` by default. Set to `true` only behind a reverse proxy that sets `X-Forwarded-For`/`X-Forwarded-Proto`, so per-IP rate limits (including the 10-per-minute limit on `POST /session`) see the real client. It trusts those headers from any sender, so use it only when the API is reachable solely through that proxy. |
| `JWT_SIGNING_KEY` | Signs session tokens. At least 32 characters; the API refuses to start otherwise. |
| `ENCRYPTION_KEY` | Encrypts sensitive fields (AES-GCM). Base64 that decodes to 32 bytes. |
| `AI_SERVICE_API_KEY` | Shared secret between the backend and the AI service (sent as `X-Api-Key`). At least 16 characters; both services refuse to start otherwise. |
| `AI_SERVICE_PORT` | Host port for the AI service (local development only, from the override file). |
| `WARDLINE_ENV` | Read by the AI service only when run outside Docker; Compose does not pass it on. |

Generate the four secrets:

```bash
openssl rand -hex 24       # POSTGRES_PASSWORD
openssl rand -base64 48    # JWT_SIGNING_KEY
openssl rand -base64 32    # ENCRYPTION_KEY
openssl rand -hex 32       # AI_SERVICE_API_KEY
```

```powershell
$b = New-Object byte[] 24; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); -join ($b | ForEach-Object { $_.ToString('x2') })   # POSTGRES_PASSWORD
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)                       # JWT_SIGNING_KEY
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)                       # ENCRYPTION_KEY
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); -join ($b | ForEach-Object { $_.ToString('x2') })   # AI_SERVICE_API_KEY
```

Keep `ENCRYPTION_KEY` safe: data encrypted with one key cannot be read with another.

### 2. Start the stack

```bash
docker compose up --build
```

This builds and starts PostgreSQL, the AI service and the backend. Each service has a health check, and the backend starts only after PostgreSQL and the AI service report healthy (`docker compose ps` shows the status). The backend checks itself with `dotnet WardlineAI.Api.dll --healthcheck <url>`, a small mode of the API, because the runtime image is not guaranteed to have curl or wget; the AI service uses a one-line Python `urllib` call.

To run exactly the production-like layout, with Postgres and the AI service not published to the host:

```bash
docker compose -f docker-compose.yml up --build
```

### 3. Database migrations

There is nothing to run by hand. The backend applies EF Core migrations itself on startup (`MigrateWardlineDatabaseAsync` in `Program.cs`), retrying up to 10 times, 2 seconds apart, while PostgreSQL is still starting. Look for `Database migrations are up to date.` in `docker compose logs backend`. Setting `Database__AutoMigrate=false` turns this off.

### 4. Check that it is up

```bash
curl http://localhost:5242/health     # backend, returns {"status":"ok"}
curl http://localhost:8001/health     # AI service
```

```powershell
Invoke-RestMethod http://localhost:5242/health
Invoke-RestMethod http://localhost:8001/health
```

Use your `API_PORT` and `AI_SERVICE_PORT` if you changed them. The AI service port is reachable from the host only with the override file, which `docker compose up` loads by default.

### 5. Point the client at the API

The API address is a build-time property, `WardlineApiBaseUrl`, in `client/WardlineAI.Maui/WardlineAI.Maui.csproj`. Its fallback is `http://192.168.0.3:5242`, so it almost certainly needs overriding. Either pass it per build:

```bash
dotnet build client/WardlineAI.Maui/WardlineAI.Maui.csproj -f net10.0-android -p:TargetFrameworks=net10.0-android -p:WardlineApiBaseUrl=http://<your-LAN-IP>:5242
```

or copy `client/WardlineAI.Maui/WardlineAI.Maui.csproj.user.example` to `WardlineAI.Maui.csproj.user` and edit the value (that file is git-ignored). The value is compiled into the app, so changing it needs a rebuild and redeploy. For an emulator, the csproj also suggests `adb reverse tcp:5242 tcp:5242` together with `http://localhost:5242`.

The app talks plain HTTP: `AndroidManifest.xml` allows cleartext traffic for local development. Running the app on an emulator from your IDE is untested here: no script or CI step covers it. On first launch the app creates an anonymous session.

### 6. Fill the app with demo data (optional)

For a demo you want a device that already has a risk assessment, a plan with some tasks done, three weeks of diary entries with a visible pattern, progress and insights. There is no endpoint for this (an anonymous API must not have one); it is a command that runs once from your machine and exits.

The flow: start the stack, **launch the app once** (it creates its anonymous user), run the seeder, then pull to refresh in the app.

The command needs three settings, set for this one shell session only (never write them to a file other than `.env`): the database, the **same** `ENCRYPTION_KEY` the API uses (diary notes are encrypted, so a different key makes them unreadable), and the explicit opt-in. With the default override file Postgres is published on `localhost:5432`; take the values from your `.env`.

```bash
export Demo__SeedEnabled=true
export Database__ConnectionString='Host=localhost;Port=5432;Database=<POSTGRES_DB>;Username=<POSTGRES_USER>;Password=<POSTGRES_PASSWORD>'
export Encryption__Key='<ENCRYPTION_KEY from .env>'
dotnet run --project backend/WardlineAI.Api -- seed-demo
```

```powershell
$env:Demo__SeedEnabled = "true"
$env:Database__ConnectionString = "Host=localhost;Port=5432;Database=<POSTGRES_DB>;Username=<POSTGRES_USER>;Password=<POSTGRES_PASSWORD>"
$env:Encryption__Key = "<ENCRYPTION_KEY from .env>"
dotnet run --project backend/WardlineAI.Api -- seed-demo
```

Options, after `--`:

| Option | Meaning |
| --- | --- |
| *(none)* | Seed the only active user. Refuses if more than one exists, and lists the newest ones. |
| `--user-id <guid>` | Seed that user (use it when the database has several). |
| `--reset` | First delete that user's assessments, plans and tasks, diary entries, progress snapshots, insights, risk forecast, points and badges, then re-create everything. Without it the command refuses if any of that already exists. |

What it creates for the user (mode set to Problem): one moderate risk assessment and its generated action plan (some tasks done), 21 diary entries ending today with short fictional Bulgarian notes and a craving spike on Fridays, a progress snapshot per day, the diary insights the app derives from them, and the points and badges the normal rules award. Everything goes through the same services as the API, so encryption is applied. Dates are relative to now and all choices come from a fixed random seed, so a re-run gives the same data. The risk forecast needs the AI service; if it is not reachable the command says so and skips it. The command prints counts and the user id, never a token, key or connection string.

It refuses unless `Demo__SeedEnabled` is exactly `true`, so it cannot run by accident. Unset it afterwards (`unset Demo__SeedEnabled`, or `Remove-Item Env:Demo__SeedEnabled`). If it prints `Seeding failed (...)`, check that the database is reachable and migrated (start the app once) and that the key matches.

## Tests

Backend (Docker must be running; the schema and migration tests start their own PostgreSQL):

```bash
dotnet restore backend/WardlineAI.Api/WardlineAI.Api.csproj
dotnet restore backend/WardlineAI.Api.Tests/WardlineAI.Api.Tests.csproj
dotnet build backend/WardlineAI.Api.Tests/WardlineAI.Api.Tests.csproj -c Release --no-restore
dotnet test backend/WardlineAI.Api.Tests/WardlineAI.Api.Tests.csproj -c Release --no-build
```

To skip the tests that need Docker:

```bash
dotnet test backend/WardlineAI.Api.Tests/WardlineAI.Api.Tests.csproj \
  --filter "FullyQualifiedName!~SchemaTests&FullyQualifiedName!~MigrationReversibilityTests"
```

AI service:

```bash
cd ai-service
python -m venv .venv
source .venv/bin/activate    # Windows: .venv\Scripts\activate
pip install -r requirements-dev.txt
ruff check .
ruff format --check .
pytest -q
```

Client logic (plain .NET, no MAUI workloads needed):

```bash
dotnet test client/WardlineAI.Maui.Tests/WardlineAI.Maui.Tests.csproj
```

Building the Android app (what CI does):

```bash
dotnet workload install maui-android
dotnet build client/WardlineAI.Maui/WardlineAI.Maui.csproj -c Release -f net10.0-android -p:TargetFrameworks=net10.0-android
```

CI (`.github/workflows/ci.yml`) runs the backend, AI service and client jobs on every pull request and on pushes to `main`. See [CONTRIBUTING.md](CONTRIBUTING.md) for more.

## Project layout

```
backend/
  WardlineAI.Api/          ASP.NET Core API, EF Core migrations, Dockerfile
  WardlineAI.Api.Tests/    backend tests
ai-service/
  app/                     FastAPI application
  models/                  trained model artifacts (.joblib) and their metrics
  training/                scripts that train and evaluate the models
  tests/                   pytest suite
client/
  WardlineAI.Maui/         .NET MAUI app
  WardlineAI.Maui.Tests/   tests for the client's plain-.NET logic
docker-compose.yml           production-like stack
docker-compose.override.yml  local-development ports (loaded automatically)
.env.example                 configuration template
CONTRIBUTING.md
```

## Limitations

- **The chat is rule-based.** Replies come from a hand-written reply bank in the backend (`backend/WardlineAI.Api/Data/DialogueResponses/*.json`, chosen by `DialogueEngineService`), not from a generative model. It repeats itself over a long conversation and cannot follow a thread. This is deliberate: every sentence the app can say was written and reviewed in advance.
- **The AI service is used for two things only:** tagging a message's emotion, and predicting risk.
- **The emotion classifier** is trained on a small, hand-curated Bulgarian dataset.
- **The risk model is trained on synthetic data.** Its labels come from a hand-written heuristic, not from real outcomes, so its output is a rough indication and must not be read as an assessment of any real person. Details: [ai-service/README.md](ai-service/README.md).
- **If the AI service is down or too slow,** the app keeps working: after the one retry the backend keeps the last stored risk forecast and the chat falls back to its neutral reply bank. The 10-second default timeout is short for a host that cold-starts the AI service; raise `AiService__TimeoutSeconds` there.
- **Some screens are switched off in code:** Friend mode (`AppModes.FriendModeEnabled`) and the Gamification tab (`AppFeatures.GamificationEnabled`).
- **Android is the tested target.** CI builds Android only; iOS builds locally on a Mac but is not guarded by CI.
- **Local development uses cleartext HTTP** between the app and the API; a deployed setup would need HTTPS and a matching change in `AndroidManifest.xml`.

## Troubleshooting

- **The backend container keeps restarting.** Run `docker compose logs backend`. Configuration is validated at startup, and an `OptionsValidationException` names the setting. For example, a `JWT_SIGNING_KEY` shorter than 32 characters ("must be a string or array type with a minimum length of '32'"), or an empty `JWT_SIGNING_KEY`, `ENCRYPTION_KEY` or `AI_SERVICE_API_KEY` ("field is required"). The AI service container also exits at start with `AI_SERVICE_API_KEY is missing or shorter than 16 characters`; see `docker compose logs ai-service`. Fix `.env` and run `docker compose up` again. A `ENCRYPTION_KEY` that is still `CHANGE_ME`, is not base64, or does not decode to 16, 24 or 32 bytes is refused the same way, and the message includes the command to generate a valid one.
- **`The database is not accepting connections yet (attempt n of 10)`** in the backend log is the startup retry; it stops once PostgreSQL is ready.
- **Changing `POSTGRES_PASSWORD` has no effect, and the backend cannot log in.** PostgreSQL reads `POSTGRES_USER`, `POSTGRES_PASSWORD` and `POSTGRES_DB` only when the data volume (`postgres-data`) is first created. Either put the original password back in `.env`, or run `docker compose down -v` and start again. **`down -v` deletes the volume, so it destroys the local database.**
- **A port is already in use.** Change `API_PORT`, `POSTGRES_PORT` or `AI_SERVICE_PORT` in `.env`.
- **`/scalar/v1` or `/openapi/v1.json` returns 404.** The API docs are served only when `ASPNETCORE_ENVIRONMENT=Development`. Set it in `.env` and restart the backend.
- **The app cannot reach the API.** The address is compiled in: check `WardlineApiBaseUrl` and `API_PORT` agree, rebuild and redeploy the app after changing either, and make sure the emulator or device can reach that address.
- **`/health` on port 8001 does not answer** after `docker compose -f docker-compose.yml up`. That layout does not publish the AI service; use plain `docker compose up`.
