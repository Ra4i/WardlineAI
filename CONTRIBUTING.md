# Contributing to WardlineAI

WardlineAI is three parts in one repository:

| Part | Path | Stack |
| --- | --- | --- |
| Backend API | `backend/` | ASP.NET Core (.NET 10), EF Core, PostgreSQL |
| AI service | `ai-service/` | FastAPI (Python), stateless |
| Client | `client/` | .NET MAUI (Android + iOS) |

The backend owns the database. The AI service never connects to PostgreSQL.

## Prerequisites

- .NET SDK **10.0.303** (the version CI pins)
- Python **3.12**
- Docker — the backend schema and migration tests start a throwaway PostgreSQL
  container via Testcontainers
- For the client: the MAUI workloads and a JDK 17 for Android
  (`dotnet workload install maui-android`); the iOS target framework
  additionally needs macOS with Xcode

## Running the tests

### Backend

```bash
dotnet restore backend/WardlineAI.Api/WardlineAI.Api.csproj
dotnet restore backend/WardlineAI.Api.Tests/WardlineAI.Api.Tests.csproj
dotnet build backend/WardlineAI.Api.Tests/WardlineAI.Api.Tests.csproj -c Release --no-restore
dotnet test backend/WardlineAI.Api.Tests/WardlineAI.Api.Tests.csproj -c Release --no-build
```

Docker must be running. To skip the tests that need it:

```bash
dotnet test backend/WardlineAI.Api.Tests/WardlineAI.Api.Tests.csproj \
  --filter "FullyQualifiedName!~SchemaTests&FullyQualifiedName!~MigrationReversibilityTests"
```

### AI service

```bash
cd ai-service
python -m venv .venv
source .venv/bin/activate    # Windows: .venv\Scripts\activate
pip install -r requirements-dev.txt

ruff check .
ruff format --check .
pytest -q
```

### Client

The session logic is plain .NET and has its own test project, which needs no
MAUI workloads and runs anywhere:

```bash
dotnet test client/WardlineAI.Maui.Tests/WardlineAI.Maui.Tests.csproj
```

It links the session sources in with `<Compile Include>` rather than referencing
the app project, because `WardlineAI.Maui` only targets `net10.0-android` and
`net10.0-ios`. Anything you add under `client/WardlineAI.Maui/Services/` that
should be testable this way must stay free of `Microsoft.Maui` types — the
platform-specific pieces (`SecureSessionStore`, `ApiOptions`) do not.

Building the app itself does need the workloads. Android, which is what CI
builds and what runs on any OS:

```bash
dotnet workload install maui-android
dotnet build client/WardlineAI.Maui/WardlineAI.Maui.csproj \
  -c Release -f net10.0-android -p:TargetFrameworks=net10.0-android
```

`-p:TargetFrameworks` is not redundant with `-f`: the latter scopes the build but
not the restore, which still evaluates `net10.0-ios` and fails without the iOS
workload.

Both target frameworks together, which needs macOS with a working Xcode:

```bash
dotnet workload restore client/WardlineAI.Maui.sln
dotnet build client/WardlineAI.Maui.sln -c Release
```

To check by hand that a session survives a restart, run the API
(`docker compose up`), launch the app, note the GUID on the start screen, then
force-quit and relaunch: the same GUID means the stored token was reused. See
[docs/authentication.md](docs/authentication.md).

## Test environment separation

Tests must never reach a development or production database. Two files enforce
this, and both are committed — neither holds a real secret.

**`backend/WardlineAI.Api/appsettings.Test.json`** is the configuration for the
`Test` environment. `WardlineApiFactory` runs in that environment by default and
layers this file on top even for the few tests that boot the API as
`Development` or `Production` to assert environment-specific behaviour. Its
connection string points at an unreachable host on purpose: a test that opens a
connection should fail loudly rather than quietly hit your dev database. Tests
that genuinely need PostgreSQL start their own container instead.

**`ai-service/.env.test`** is loaded by `ai-service/tests/conftest.py` before
anything imports the app, with `override=True` so your own exported variables
cannot leak into a test run. It sets `WARDLINE_ENV=test` and clears
`DATABASE_URL`. The AI service is stateless: if `DATABASE_URL` is set, startup
raises rather than proceeding.

Your own local configuration goes in `.env` (see `.env.example`) and
`appsettings.Development.json`. Neither is read during a test run.

## Authentication

The app is anonymous end to end: `POST /session` creates a user row with no
identity fields and returns a bearer token carrying only that user's GUID.
[docs/authentication.md](docs/authentication.md) covers the token's claims, its
90-day reissue-on-use lifetime, and the rule that nothing derived from user
content may ever be added to a JWT payload.

## The three modes

Users choose one of three journeys, which drives their dashboard and the AI
persona. [docs/modes.md](docs/modes.md) covers the enum, the CHECK constraint
behind it, the `/profile` endpoints, and the rule that the Bulgarian UI labels
live only in `ModeLabels.cs`.

## Navigation

Every client screen lives inside one Shell and is reached by route string, never
by instantiating a page. [docs/navigation.md](docs/navigation.md) covers the
route catalog in `AppRoutes.cs`, the difference between the absolute `//route`
form and a pushed one, why each mode gets its own tab bar, how the SOS button
reaches every screen without any page opting in, and the two startup assertions
that stop the catalog and the shell from drifting apart.

Two rules are worth knowing before you add a screen: navigate through
`AppNavigator`, never `Shell.GoToAsync` — an unresolvable route is a crash on
Android — and add the route to `AppRoutes` *and* to either `AppShell.xaml` or
`RouteRegistrar`, or the app will refuse to start and tell you which you missed.

## Dashboards

Each mode's home screen is built from one card component with four states —
loading, loaded, placeholder, error. [docs/dashboards.md](docs/dashboards.md)
covers what each mode shows, why a failed backend call disables exactly one card
and nothing else, and the two tests that stop a dashboard from linking at a
route the shell does not have.

One rule is enforced by a test rather than by review: a card for a feature that
does not exist yet is a `Placeholder`, never a `Loaded` zero. **Never fake
numbers** — no non-`Loaded` card value may parse as a number.

## Preferences

Notifications, safe-mode default, app lock and language live on `users.preferences`
as `jsonb` — typed all the way through, never arbitrary JSON.
[docs/preferences.md](docs/preferences.md) covers the documented shape, how to add
a preference, why unknown keys are a 400, and the two client behaviours that are
easy to get wrong.

## CI

[`.github/workflows/ci.yml`](.github/workflows/ci.yml) runs three jobs —
`backend`, `ai-service`, `client` — on every pull request and on pushes to
`main`. All three must be green before merging.

The .NET SDK and Python versions are pinned in the workflow's `env` block so a
runner image update cannot change what a green run means. Bump them there and in
the prerequisites above together.

**iOS is deliberately not built in CI.** The hosted macOS runners' Xcode SDK is
broken for our iOS target (`actool` / `MacOSX.sdk` not found), so the `client`
job runs on `ubuntu-latest` and builds `net10.0-android` only. iOS still builds
locally on a Mac, and remains a target framework of the project — it is just
unguarded by CI, so breakage there will surface on a developer's machine rather
than in a pull request. Restoring iOS coverage means getting a macOS runner with
a usable Xcode, not changing the project.

CI needs no secrets, and nothing in the workflow depends on a local path — if a
job passes only on your machine, that is the bug.
