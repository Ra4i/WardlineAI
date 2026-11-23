# WardlineAI

WardlineAI is a Bulgarian-language mobile companion app for people with a substance-use problem and for their parents. It combines a recovery diary, a personal action plan, a risk questionnaire, a chat companion (a local Bulgarian language model, with a hand-written reply bank as fallback) and an always-available "Help now" screen behind the SOS button. Users are anonymous: there are no accounts, and a user is identified only by a random GUID.

It is a school project, not a medical device. The app asks the user to accept a disclaimer on first launch, and it does not replace professional help.

## How it fits together

Five components, one repository:

| Component | Path | What it does |
| --- | --- | --- |
| Client | `client/WardlineAI.Maui` | .NET MAUI app (Android; iOS is a target framework but is not built in CI). |
| Backend API | `backend/WardlineAI.Api` | ASP.NET Core (.NET 10). Owns all data, authentication and business rules. |
| AI service | `ai-service` | Stateless FastAPI service. Never touches the database. |
| Local LLM | `ollama` service in `docker-compose.yml` | Ollama running BgGPT 3.0 (INSAIT). Only the AI service talks to it. |
| Database | `postgres` service in `docker-compose.yml` | PostgreSQL 16. Only the backend connects to it. |

- The client talks only to the backend, over HTTP (REST) and a SignalR hub at `/hubs/chat` for the chat. The address is compiled into the app (see [Point the client at the API](#5-point-the-client-at-the-api)).
- The backend talks to PostgreSQL through EF Core, and to the AI service over HTTP (`AiService__BaseUrl`). It sends a shared secret as an `X-Api-Key` header, and the AI service rejects every request without it (401) except `GET /health`. Calls time out after 10 seconds (`AiService__TimeoutSeconds`) and are retried once on a timeout, a connection failure or a 5xx; a 4xx is never retried.
- The AI service answers the backend's `POST /classify-emotion` (tags a chat message with an emotion), `POST /predict-risk-ml` (scores a user's recent history), and the chat's `POST /chat` (streams a reply from the local model) and `POST /summarize` (folds older messages into a conversation's rolling summary). It builds every prompt from the request alone; the backend sends the conversation window, the summary and the user's app context with each turn (see [The chat](#the-chat)).
- The backend also runs scheduled background jobs (daily task adaptation, diary insights, progress roll-ups, risk prediction, daily challenges).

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
| `LLM_BASE_URL` | Where the AI service finds Ollama. Default `http://ollama:11434` (the Compose service); `http://host.docker.internal:11434` for a native Ollama with a GPU. Optional. |
| `LLM_CHAT_MODEL`, `LLM_SUMMARY_MODEL` | The Ollama models for chat replies and summaries. Both default to BgGPT 4B (`hf.co/INSAIT-Institute/BgGPT-Gemma-3-4B-IT-GGUF:Q4_K_M`). Optional. |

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

**The demo setup, with an NVIDIA GPU** (what the chat is tested on):

```bash
docker compose -f docker-compose.yml -f docker-compose.override.yml -f docker-compose.gpu.yml up --build
```

**Without a GPU** (everything works, but the chat often falls back to its reply bank; see [Local chat model](#local-chat-model)):

```bash
docker compose up --build
```

Either builds and starts PostgreSQL, Ollama, the AI service and the backend. Then, once, pull the chat model into Ollama's volume (about 2.5 GB; it stays there across restarts):

```bash
docker compose exec ollama ollama pull hf.co/INSAIT-Institute/BgGPT-Gemma-3-4B-IT-GGUF:Q4_K_M
```

Until it is pulled the chat answers from its reply bank, and `docker compose logs ai-service` says so, with this command. With the GPU file, `docker compose logs ollama` shows `CUDA0` buffers once the model is loaded; if it does not, Ollama is on the CPU. See [Local chat model](#local-chat-model) for the larger model.

Each service has a health check, and the backend starts only after PostgreSQL and the AI service report healthy (`docker compose ps` shows the status). The backend checks itself with `dotnet WardlineAI.Api.dll --healthcheck <url>`, a small mode of the API, because the runtime image is not guaranteed to have curl or wget; the AI service uses a one-line Python `urllib` call.

To run exactly the production-like layout, with Postgres and the AI service not published to the host:

```bash
docker compose -f docker-compose.yml up --build
```

### 3. Database migrations

There is nothing to run by hand. The backend applies EF Core migrations itself on startup (`MigrateWardlineDatabaseAsync` in `Program.cs`), retrying up to 10 times, 2 seconds apart, while PostgreSQL is still starting. Look for `Database migrations are up to date.` in `docker compose logs backend`. Setting `Database__AutoMigrate=false` turns this off.

The same step encrypts any chat content written before chat encryption existed (`ChatContentBackfill`, see [What is stored, and how](#what-is-stored-and-how)). It runs before the app serves a request, logs a count, and does nothing on a database that has none.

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

The command needs three settings, set for this one shell session only (never write them to a file other than `.env`): the database, the **same** `ENCRYPTION_KEY` the API uses (diary notes and chat content are encrypted, so a different key makes them unreadable), and the explicit opt-in. With the default override file Postgres is published on `localhost:5432`; take the values from your `.env`.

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

## Accounts: anonymous by default, optionally named

**Anonymous is the default and nothing about it has changed.** `POST /session`
creates a user whose only identity is a GUID and returns a token carrying that
GUID and nothing else. No name, no phone, no email. A user who never asks for an
account keeps all three credential columns null for good, and no endpoint
behaves differently for them.

On top of that there is an **optional** username and password, for the one thing
anonymity cannot give you: the same data on a second device.

| Endpoint | What it does |
| --- | --- |
| `POST /account/claim` | Needs the existing anonymous token. Attaches a username and password to **the caller's current user**, so every conversation, diary entry and plan stays under the same GUID. `409 username_taken` if the name is taken, `409 credentials_already_set` if that user already has credentials. |
| `POST /auth/login` | Username and password in, a token for that account's GUID out — the same claims `POST /session` issues, so nothing downstream can tell the two apart. |
| `GET /account` | The caller's user id, and their username if they have one. |

In the app: **„Запази акаунта“** in Settings claims a name, and **„Вход“** on the
first screen (below the three modes, never instead of them) logs in. Neither is
on the path a new user takes, and the login screen offers **„Продължи без
акаунт“** so it can always be left without one.

### There is no password reset, by design

The app collects no email address and no phone number, so there is nothing that
could prove an account belongs to anyone. Adding a reset would mean collecting
one, which is the opposite of the point.

**A forgotten password means losing access to that account.** The data is not
deleted — it is still under that GUID — but nobody can reach it again, including
us. The claim screen says so, in those words, *before* it asks for a password,
and the login screen repeats it so nobody hunts for a "forgot password" link
that does not exist. For the jury's accounts, the way back is to run the seed
command again with a new password (below).

### How the credentials are stored and checked

- **Passwords** go through ASP.NET Core Identity's `PasswordHasher<User>`, which
  is in the ASP.NET Core shared framework — no new dependency and no hand-rolled
  crypto. Its `IdentityV3` format is PBKDF2-HMAC-SHA512 with a cryptographically
  random 16-byte salt per password, and it records the PRF, iteration count and
  salt length in the payload, so raising the count never strands an existing
  account: an old hash still verifies and is re-hashed on the next successful
  login. `Accounts:PasswordIterationCount` is **210,000** (OWASP's current figure
  for this PRF; the framework's own default is 100,000). Verified rather than
  assumed — `AccountHashingTests` reads the format back byte by byte.
- **Usernames** are stored twice: `users.username` keeps what was typed, for
  display, and `users.normalized_username` is what is matched and carries a
  unique index, filtered to the rows that have one so the anonymous majority is
  not in it. Normalization is trim → NFC → invariant lower-case → NFC, so case
  and padding never make a second account. 3–32 characters of Latin or Cyrillic
  letters, digits and `. _ -`; anything else is refused.
- **Password policy** is length only: 8 to 128 characters, no composition rules,
  and nothing is trimmed.
- **A check constraint** makes the three columns all-or-none, so "a username
  nobody can log into" is a state the database refuses.

### Brute force

Every failed login gets **one** status code and **one** message, whether the
username is unknown, the password is wrong, or the account is locked out. For an
unknown username the API still verifies the given password against a decoy hash,
so the response costs the same and the timing says nothing either. A username
that could never exist (wrong characters, wrong length) fails identically to one
that merely does not — otherwise the shape of the namespace would leak.

Two limits, because one is not enough:

| Keyed on | Setting | Default |
| --- | --- | --- |
| Client IP | `RateLimiting:LoginPermitLimit` / `LoginWindowSeconds` | 10 per 5 min |
| Normalized username | `Accounts:LoginAttemptsPerUsername` / `LoginUsernameWindowSeconds` | 10 per 5 min |
| Username being claimed | `Accounts:ClaimAttemptsPerUsername` / `ClaimUsernameWindowSeconds` | 5 per 5 min |

The per-IP half is an ASP.NET Core rate-limiting policy and is defeated by
anyone with more than one address; the per-username half is keyed on the one
thing an attacker cannot change without giving up on the account they are
after, and it counts attempts **whether or not that account exists**. On top of
it, consecutive failures on a username bring an escalating lockout
(`Accounts:LockoutAfterFailures`, 5 → one minute, then ×4 each further block, up
to an hour), also keyed on the name whether or not it is real. Behind Caddy,
`ForwardedHeaders__Enabled` is what makes the per-IP half see the real client
rather than Caddy.

The claim endpoint's `409` is an existence oracle by construction, and anyone
can mint a token at `POST /session`; the per-username claim limit is what makes
walking the namespace slow rather than impossible.

Passwords, hashes and tokens are never logged. The request log holds method,
path and status only, and the credential request type overrides `ToString()` to
say nothing rather than print its own fields.

### The jury's three test accounts

The competition asks for a test account per main role, so `seed-jury` creates
exactly three — one per mode, with that mode already selected:

```bash
dotnet run --project backend/WardlineAI.Api -- seed-jury
```

All six values come from environment variables and nowhere else: the command
refuses unless every one is set, refuses a password that fails the policy or a
username that fails it, and never prints a password. It is idempotent — a second
run with a new password is how a password is changed, and the account keeps its
id and everything demonstrated with it. The variable names and the exact
`docker compose run` line for the production overlay are in
[.env.production.example](.env.production.example); no compose change is needed.

Through Compose, the command is `backend seed-jury` — **not** `backend dotnet
WardlineAI.Api.dll seed-jury`. The image's `ENTRYPOINT` is already `dotnet
WardlineAI.Api.dll`, so whatever follows the service name is appended to it as
arguments; writing the command out again makes `dotnet` the first argument, the
app decides this is not a one-off command, and it starts the web host instead
of seeding anything.

Like `seed-demo`, it runs before the web host and so does **not** apply
migrations. Start the backend once first; if the schema is behind, the command
says so instead of half-running.

### The administrator

Education content is data, so adding an article or fixing a typo in the
Education tab should not need a new build. Out of the box the tab shows only the
drug A–Z (see below); anything else appears once an admin publishes it here. `seed-admin` creates the one account
that can do it from a browser:

```bash
dotnet run --project backend/WardlineAI.Api -- seed-admin
```

Both values come from `WARDLINE_ADMIN_USERNAME` and `WARDLINE_ADMIN_PASSWORD`
and nowhere else, with the same rules as `seed-jury`: it refuses unless both are
set, refuses a username or password that fails the policy, never prints a
password, and is idempotent — a second run with a new password is how the
password is changed, and pointing it at an existing ordinary account is how that
account becomes the admin, keeping its id and its data. There is no sign-up and
no "promote" endpoint; this command is the only thing in the codebase that ever
writes the admin role, and `POST /account/claim` has no role field to send.

The page is at `/admin`, served by the API itself as three static files with no
framework and no third-party script. Log in there with the admin's username and
password; the token is held in memory only, so closing the tab ends the session.
Anyone may load the page, but only an admin token gets anything out of the
`/admin/education` API behind it — a normal account's token gets a 403.

Admin tokens last **60 minutes**, not the 90 days an app session gets
(`Jwt:AdminTokenLifetimeMinutes`). They are the only tokens that can change what
every user reads and the only ones that sit in a browser, and an admin has a
password to log back in with. When one expires the page says so and keeps the
form open, so nothing being written is lost.

The drug A–Z ("Азбука на наркотиците") is listed there but read-only: those rows
are rewritten from the bundled `substances.json` on every startup, so an edit
would be reverted on the next restart. Edit that file and redeploy instead.

> **Note:** Friend mode is switched off in the client
> (`AppModes.FriendModeEnabled`), so the friend account logs in and lands on
> mode selection rather than a friend dashboard. The backend account is correct;
> the screens behind it are the unfinished ones listed under
> [Limitations](#limitations).

## The chat

A turn runs through these layers, in order (`ChatTurnOrchestrator`):

1. **The message is stored on arrival.** The reply is stored once, after it has streamed in full.
2. **Deterministic safety checks, before any model.** `CrisisKeywords` (Bulgarian, English and Latin-script phrases about suicide, self-harm and overdose) answers with a reviewed reply and the 112 pointer without calling the AI service at all. `HarmInfoKeywords` (Bulgarian and English patterns for dosing, obtaining, mixing, making or hiding drugs, and passing drug tests) answers with a fixed refusal that still points to 112 and the national helpline. Neither request ever reaches the model.
3. **The local model answers everything else** (BgGPT via Ollama, through the AI service's `POST /chat`). It gets the conversation's rolling summary, every message the summary does not cover yet, in order (always the last `Chat:HistoryWindow`, 20, and at most `Chat:MaxPromptMessages`, 60; the AI service drops the oldest only if they no longer fit `num_ctx`), and a context of the user's own app data: risk level (low/moderate/high only), today's open tasks, a 7-day diary aggregate (average mood and craving, days used, preset trigger tags), diary insights, the recent emotion trend, the days-without-use streak and the risk forecast. Only aggregates and preset tags are sent, never a diary note or a tag the user typed. A parent or friend gets none of it. The system prompt answers ordinary questions briefly, declines long work like essays, replies in the user's language (Bulgarian by default) and holds the hard limits above regardless of role-play.
4. **The reply bank is the fallback.** If Ollama is down, the model is not pulled, or no first token arrives within `Chat:FirstTokenTimeoutSeconds` (30), the hand-written bank (`backend/WardlineAI.Api/Data/DialogueResponses/*.json`) answers. If a reply breaks off mid-stream, the client shows its calm error card and only the user's message is kept.
5. **The crisis pointer is enforced in code** on every crisis-flagged turn, whatever the model said (`CrisisSafety`).

**Memory.** Each persona keeps its own conversation, and reopening the chat, or restarting the app, resumes it; "Нов разговор" starts a fresh one. Once more than `Chat:SummarizeThreshold` (10) messages have fallen out of the window unsummarized, a background worker folds the oldest of them, always ending on a reply, into `conversations.encrypted_summary` (`POST /summarize`, about 200 words, facts only). The AI service refuses a reply that is not a summary: one that goes on with the transcript, or talks to the user instead of about them. A failed or refused summary changes nothing: `conversations.summary_up_to` stays put, those messages are still sent with every turn, and the next turn tries again, at most `Chat:SummarizeMaxAttempts` (3) times in a row; after that the conversation is not summarized again until the API restarts. Summaries are written after the reply, in the background, but Ollama answers one request at a time, so a turn sent while one is being written waits for it (7.9 s at most in the measured run below). The summary is encrypted at rest, like the messages it is made from (below).

### What is stored, and how

Chat content is encrypted at rest with the same `ENCRYPTION_KEY` and the same
AES-GCM service as diary notes (`IEncryptionService`; blob layout
`[key version | nonce | GCM tag | ciphertext]`).

| Column | Holds |
| --- | --- |
| `messages.encrypted_content` (`bytea`) | What was said, encrypted. |
| `messages.contains_crisis_pointer` (`boolean`) | Whether that reply ended with the 112 pointer. |
| `conversations.encrypted_summary` (`bytea`) | The rolling summary, encrypted. |

`ChatService` is the only place chat content is encrypted or decrypted;
everything above it works with `StoredMessage`, which already holds plaintext,
so no caller can read a message off an entity and write it back unencrypted.

Two consequences worth knowing:

- **Nothing filters or searches on content in SQL any more.** The crisis
  pointer's cooldown used to read the last replies and test their text; it
  reads `contains_crisis_pointer` instead, which also means the cooldown holds
  for a message that cannot be decrypted. The summary worker reads a decrypted
  range rather than filtering in the database.
- **A wrong key is a loud failure, not an empty chat.** A key version the data
  was not written with, or a corrupted row, raises `DecryptionException`; the
  app shows its calm "could not load" card with a retry and keeps the
  conversation on disk. `ENCRYPTION_KEY` and `Encryption:KeyVersion` must match
  what the data was written with.

**The plaintext columns are still there.** `messages.content` and
`conversations.summary` are kept, nullable and empty, so this release can be
rolled back; nothing writes them. On startup, after the migration and before
the first request, `ChatContentBackfill` encrypts every row written before this
change, in batches of 200, and nulls the plaintext as it goes. It is
idempotent — it only touches rows whose encrypted column is null and whose
plaintext is not — so a repeat, or an interrupted run, is safe, and it logs
counts only, never a message. It is tied to `Database__AutoMigrate` for the
same reason the migration is.

> **Follow-up:** once a release with the encrypted columns has been running and
> no rollback is wanted, drop `messages.content` and `conversations.summary` in
> their own migration, along with the plaintext fallback in
> `ChatService.Decrypted`/`SummaryOf` and `ChatContentBackfill` itself. Until
> then both columns must stay nullable.

### Local chat model

The default model is **BgGPT 3.0, 4B** (INSAIT, Gemma 3 based, Q4_K_M, a 2.5 GB download). Every request sets `num_ctx` (8192; Ollama's own default is small, and an overlong prompt silently loses its start, the system prompt first), `temperature` (0.4), `num_predict` (350) and `keep_alive` (`30m`). The AI service also trims the oldest history itself to fit `num_ctx`, using a characters-per-token estimate measured on this model. At startup it checks the model is pulled, warns if not, and loads it once so the first chat is not a cold start.

- **Use the GPU.** `docker-compose.gpu.yml` gives the `ollama` service the NVIDIA GPU; it needs an NVIDIA driver and Docker able to pass the GPU through (Docker Desktop with the WSL 2 backend on Windows, the NVIDIA Container Toolkit on Linux). On an 8 GB card the whole 4B model runs on the GPU; see the measurements below. On the CPU alone the prompt is read far more slowly, so a long conversation can miss the 30-second first-token deadline, and those turns fall back to the reply bank.
- **Or a native Ollama.** Install Ollama on the host (on Windows, from ollama.com), pull the model there with `ollama pull hf.co/INSAIT-Institute/BgGPT-Gemma-3-4B-IT-GGUF:Q4_K_M`, and set `LLM_BASE_URL=http://host.docker.internal:11434` in `.env`. The `ollama` container can then stay stopped: `docker compose up --scale ollama=0`.
- **Upgrade: BgGPT 12B.** Better Bulgarian and better at following the prompt's rules, for a 7.3 GB download (Q4_K_M). Its weights alone are 7.3 GB, so on an 8 GB card expect part of it to run on the CPU, and slower; it has not been measured here. Pull `hf.co/INSAIT-Institute/BgGPT-Gemma-3-12B-IT-GGUF:Q4_K_M` and set `LLM_CHAT_MODEL` (and, if you like, `LLM_SUMMARY_MODEL`) to it.
- Every option above is an environment variable on the AI service (`LLM_NUM_CTX`, `LLM_TEMPERATURE`, `LLM_NUM_PREDICT`, `LLM_KEEP_ALIVE`, …); see `ai-service/app/config.py`.

**Measured on the demo setup:** an RTX 3050 (8 GB) under Docker Desktop (WSL 2, a 7.7 GiB VM), the 4B model, a user filled with `seed-demo`, and a 32-turn Bulgarian conversation through the chat hub, 3 seconds between turns. The model answered every turn, and the conversation was summarized three times (12 messages each, all three accepted). The prompt sizes below are the tokens llama-server actually evaluated, so a turn that reuses the prompt cache shows far fewer than it sent: the first turn evaluated 872, the largest 6,099 (turn 23, just before the third summary shortened the prompt), the last 3,989, and the cheapest only 18.

| | |
| --- | --- |
| First token, median / slowest | 1.3 s / 8.7 s |
| Whole reply, slowest | 14.3 s |
| Turns that fell back to the reply bank | 0 of 32 |
| Reading the prompt (2,000+ tokens) / writing the reply | 2,260–2,680 / 53–56 tokens a second |
| GPU memory (llama-server's own figure) | 2,928 MiB: 2,368 MiB weights, 392 MiB context, 168 MiB compute; 35 of 35 layers on the GPU |
| Ollama container RAM at turns 1 / 16 / 32 | 4.38 / 4.78 / 4.34 GiB |

The three slowest first tokens: turns 29 (8.7 s) and 23 (7.7 s) were each sent while a summary was being written and waited for it, because Ollama answers one request at a time; turn 6 (6.7 s) was a one-off stall, its prompt read at 156 tokens a second instead of the usual 1,500 or more. The RAM is held by the two caps on the `ollama` service in `docker-compose.yml`: the prompt cache peaked at 987 MiB of its 1,024 MiB and at most 3 of the 4 context checkpoints (116 MiB each) were in use, so the container stayed between 4.27 and 5.07 GiB of the VM's 7.7 GiB for the whole run, with the loaded model itself accounting for 2.7 GiB of that. `docker compose logs ollama` shows both caps at startup: `prompt cache is enabled, size limit: 1024 MiB` and `context checkpoints enabled, max = 4`.

## Demo day

Four PowerShell scripts in `scripts/`, for running the demo on a venue network
you cannot trust. Each one takes `-ProjectName` (default `wardlineai`), stops at
the first failure with a message you can act on, reads credentials from `.env`,
and prints no secrets.

| Script | What it does |
| --- | --- |
| `demo-setup.ps1` | Starts the stack **without building**, waits for health, makes sure the model is there (restoring it from `demo-backups/ollama-models.tgz` if the volume is empty, pulling only as a last resort), and sends one warm-up request so the first real message is not a cold load. `-Rebuild` builds the images, which needs the network. |
| `demo-seed.ps1` | Fills the phone's own user with demo data. |
| `demo-backup.ps1` | `pg_dump`s the database to a timestamped file and tars the model volume, both into `demo-backups/`. |
| `demo-restore.ps1` | Restores the newest dump (or `-DumpPath`) and the model tarball. Confirms first, stops the backend for the restore, starts everything after. |

`demo-backups/` is git-ignored: dumps and the 2.5 GB model tarball are never
committed. Copy that folder onto a USB stick as well — this machine's Docker
data has been wiped once already, and a wipe takes the volumes with it.

**Seeding the phone's user.** The app creates its own anonymous user the first
time it runs, so the demo data has to land on that one. `demo-seed.ps1` picks
the newest user that has a **mode** set: `POST /session` creates a user without
one, so a user created by `curl` or by a health check cannot be chosen by
accident, while the app sets a mode as soon as you pick one on the first
screen. If more than one user has a mode, the script lists them and asks before
touching anything. `-UserId <guid>` skips the search.

### The night before

```powershell
./scripts/demo-setup.ps1
```

Then on the phone: clear the app data (Android: App info → Storage → Clear
data) so it starts a new session, open the app, and choose **„Имам проблем“**
on the first screen. Any mode makes the user findable, but pick that one: the
seeded data is a person in recovery, and `seed-demo` sets that mode anyway, so
choosing it keeps the app from switching modes under you mid-demo. Back on the
machine:

```powershell
./scripts/demo-seed.ps1
./scripts/demo-backup.ps1
```

Pull to refresh in the app and check the dashboard is full. The backup is what
makes the venue safe: after it, nothing you need is only inside a Docker volume.

### At the venue

```powershell
./scripts/demo-setup.ps1
```

That is all it should take — no network, because the images and the model are
already on the machine. If something is broken:

```powershell
./scripts/demo-restore.ps1
```

**Two caveats about restoring.** Both are about keys in `.env`, and both mean
the same thing: do not change `.env` between the night before and the venue.

- `JWT_SIGNING_KEY` — the phone's session stays valid only while this is
  unchanged. Restoring the database does not reissue tokens: with the same key
  the app keeps its session and the restored data is its own, and with a
  different key the app is a user that no longer exists, so you have to clear
  its data, choose a mode and seed again.
- `ENCRYPTION_KEY` — diary notes and chat content are encrypted with it, so a
  restore into a stack running a different key leaves the rows there but the
  notes, messages and summaries unreadable. The dump holds the ciphertext, not the key; nothing in
  `demo-backups/` can recover it.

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
docker-compose.yml           production-like stack (incl. the Ollama service)
docker-compose.override.yml  local-development ports (loaded automatically)
docker-compose.gpu.yml       Ollama on the NVIDIA GPU (the demo setup)
.env.example                 configuration template
CONTRIBUTING.md
```

## Limitations

- **The chat model is small.** BgGPT 4B is a 4-billion-parameter model: it can be wrong about facts, and it follows its rules well but not perfectly. That is why the riskiest requests (crisis, harm information) are caught by deterministic checks before the model, and why the crisis pointer is added in code. The harm-info filter favours precision: a request phrased around its patterns reaches the model, whose system prompt carries the same limits.
- **The fallback chat is rule-based.** When the model cannot answer, replies come from the hand-written reply bank, which repeats itself and cannot follow a thread.
- **The emotion classifier** is trained on a small, hand-curated Bulgarian dataset.
- **The risk model is trained on synthetic data.** Its labels come from a hand-written heuristic, not from real outcomes, so its output is a rough indication and must not be read as an assessment of any real person. Details: [ai-service/README.md](ai-service/README.md).
- **If the AI service or Ollama is down or too slow,** the app keeps working: after the one retry the backend keeps the last stored risk forecast and the chat falls back to its reply bank. The 10-second default timeout is short for a host that cold-starts the AI service; raise `AiService__TimeoutSeconds` there.
- **Some screens are switched off in code:** Friend mode (`AppModes.FriendModeEnabled`) and the Gamification tab (`AppFeatures.GamificationEnabled`). The jury's friend account therefore logs in to mode selection rather than a friend dashboard.
- **There is no password reset,** and there will not be one while the app collects no email address: a forgotten password means losing access to that account. Optional accounts exist only so the same data can be reached from a second device; anonymous use needs no password at all and cannot be locked out of anything. See [Accounts](#accounts-anonymous-by-default-optionally-named).
- **Account lockouts live in memory,** like the chat rate limiter, because there is one API process behind Caddy. A restart or a deploy forgets every lockout and every failed-attempt count. The per-IP and per-username rate limits are unaffected within their windows, but a determined attacker gains a clean slate from any restart.
- **Android is the tested target.** CI builds Android only; iOS builds locally on a Mac but is not guarded by CI.
- **Local development uses cleartext HTTP** between the app and the API; a deployed setup would need HTTPS and a matching change in `AndroidManifest.xml`.

## Troubleshooting

- **The backend container keeps restarting.** Run `docker compose logs backend`. Configuration is validated at startup, and an `OptionsValidationException` names the setting. For example, a `JWT_SIGNING_KEY` shorter than 32 characters ("must be a string or array type with a minimum length of '32'"), or an empty `JWT_SIGNING_KEY`, `ENCRYPTION_KEY` or `AI_SERVICE_API_KEY` ("field is required"). The AI service container also exits at start with `AI_SERVICE_API_KEY is missing or shorter than 16 characters`; see `docker compose logs ai-service`. Fix `.env` and run `docker compose up` again. A `ENCRYPTION_KEY` that is still `CHANGE_ME`, is not base64, or does not decode to 16, 24 or 32 bytes is refused the same way, and the message includes the command to generate a valid one.
- **`The database is not accepting connections yet (attempt n of 10)`** in the backend log is the startup retry; it stops once PostgreSQL is ready.
- **Changing `POSTGRES_PASSWORD` has no effect, and the backend cannot log in.** PostgreSQL reads `POSTGRES_USER`, `POSTGRES_PASSWORD` and `POSTGRES_DB` only when the data volume (`postgres-data`) is first created. Either put the original password back in `.env`, or run `docker compose down -v` and start again. **`down -v` deletes the volume, so it destroys the local database.**
- **`failed to get console: The handle is invalid` from a build.** BuildKit's default progress display redraws itself with control codes and wants a console; it does not get one when the output is captured, which is what the demo scripts do. They now build with `docker compose --progress plain` (a top-level flag, before the subcommand) and set `BUILDKIT_PROGRESS=plain`. Add the same flag if you hit this running compose from a script or a CI job of your own.
- **A port is already in use.** Change `API_PORT`, `POSTGRES_PORT` or `AI_SERVICE_PORT` in `.env`.
- **`/scalar/v1` or `/openapi/v1.json` returns 404.** The API docs are served only when `ASPNETCORE_ENVIRONMENT=Development`. Set it in `.env` and restart the backend.
- **The app cannot reach the API.** The address is compiled in: check `WardlineApiBaseUrl` and `API_PORT` agree, rebuild and redeploy the app after changing either, and make sure the emulator or device can reach that address.
- **`/health` on port 8001 does not answer** after `docker compose -f docker-compose.yml up`. That layout does not publish the AI service; use plain `docker compose up`.
- **The chat only ever answers with the same few lines.** It is on its reply bank: the model is not reachable. `docker compose logs ai-service` names the cause: `does not have the chat model` (pull it, see [Start the stack](#2-start-the-stack)) or `Ollama is not reachable` (check `LLM_BASE_URL`). On a CPU, slow first tokens do the same; see [Local chat model](#local-chat-model).
