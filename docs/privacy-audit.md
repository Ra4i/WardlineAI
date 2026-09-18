# Privacy & Anonymity Audit — TASK-031

Date: 2026-09-08. Scope: every backend endpoint, the SignalR chat hub, request
logging, the client's storage/telemetry surface, and the AI service boundary —
run against the finished state of Phases 2–9 (including TASK-032's rate
limiting and encryption work), as the task requires.

**Method.** For every controller: read every response contract under
`Contracts/**`, every `Log*` call site, and every place a request touches
something outside this backend (the AI service, the client). Checked each
against one question: *could this let someone tie an account's activity to a
real person's identity, beyond the anonymous session GUID they already
chose to create?*

**Result.** One real gap, now fixed (see below). Everything else already
matched the guarantee. No finding below was left unresolved.

---

## 1. Backend endpoints

Every endpoint's response is scoped to the caller's own `userId` (read from
the bearer token, never from the request) and contains nothing about the
caller beyond that opaque GUID and content they themselves created.

| Route | Method | Response carries | Finding |
|---|---|---|---|
| `/session` | POST, GET | `userId` (own), token, expiry | OK |
| `/profile` | GET, PATCH `/mode`, DELETE | `userId` (own), mode | OK |
| `/preferences` | GET, PATCH | notification/language/lock preferences | OK |
| `/risk-assessment/questions` | GET | question bank (no user data) | OK |
| `/risk-assessment/submit` | POST | assessment id, score, level | OK |
| `/risk-assessment/{id}/score` | POST | score, level | OK |
| `/action-plans/*` | GET, POST | plan/task content the user's own answers generated | OK |
| `/action-plan-tasks/{id}/*` | PATCH | task completion state | OK |
| `/diary-entries` | POST, GET, PATCH | the user's own diary content | OK |
| `/diary-insights` | GET | AI-derived patterns from the user's own diary | OK |
| `/progress` | GET | the user's own snapshots | OK |
| `/risk-predictions` | GET | the user's own forecast | OK |
| `/gamification/points`, `/badges`, `/challenges` | GET | the user's own points/badges/challenges | OK |
| `/education` | GET | content library (no user data) | OK |
| `/crisis-resources` | GET | public hotline directory — a phone number here is a public service line, not personal data | OK |
| `/trusted-contacts` | POST, GET, GET `/{id}`, PATCH, DELETE | **the one place real PII exists by design** — a trusted contact's name/phone/email, entered by the user, decrypted only in the response to the owning caller | OK — see §4 below |
| `/safe-mode/*` | GET, POST, PATCH | activation state, threshold, a cached lat/long | OK — see §5 |
| `/sos-events` | POST | event id, notification status | OK |
| `/hubs/chat` — `GetHistory`, `GetCurrentTurn`, `SendMessage` | (SignalR) | the user's own conversation | OK — see §6 |

No response anywhere includes an IP address, a device identifier, a
User-Agent string, or any field named or shaped like one. Confirmed by
reading every `Contracts/**/*.cs` record and grepping the whole backend for
`RemoteIpAddress|UserAgent|DeviceId|IPAddress` — the only match is described
in §3.

## 2. Logging

`RequestLoggingMiddleware` logs exactly four fields per request: HTTP
method, path, status code, and duration. No body, no query string, no
header, no IP. Every other `Log*` call site in the backend (~70, grepped in
full) interpolates only opaque identifiers already scoped to the request
(`{UserId}`, `{PlanId}`, `{SosEventId}`, `{ConnectionId}`) or the same
method/path/status — never a name, address, or device identifier.

**IP retention.** The one place an IP is touched at all: the rate limiter's
partition-key fallback (`ServiceCollectionExtensions.AddWardlineRateLimiting`,
TASK-032), used only for `POST /session` — the sole route with no token yet.
It is read into an in-memory rate-limit counter and **never logged, never
persisted, never returned in any response.** Retention is therefore
"however long that in-process counter's window is" (seconds to a few
minutes, per `RateLimitingOptions`), not indefinite, and it never leaves
memory.

**Nothing else in this deployment logs an IP.** `Microsoft.AspNetCore`'s log
category is set to `Warning` in every `appsettings*.json` — below the level
at which Kestrel's own per-connection logging would appear — and no
`UseHttpLogging`/`AddHttpLogging`/W3C logging middleware is registered
anywhere. `docker-compose.yml` defines exactly `postgres`, `ai-service` and
`backend`; there is no reverse proxy or access-log-producing layer in front
of Kestrel in this repository. A production deployment that puts one in
front of it (a load balancer, a CDN) would introduce IP retention this
document does not cover — worth a line in that deployment's own runbook,
not something this codebase can promise on its host's behalf.

## 3. The gap found, and the fix

**Finding:** `User.DeletedAt` and the FK-restricted "soft-deleted, never
hard-deleted" convention already existed throughout the schema, but no
endpoint ever *wrote* it, and the JWT bearer pipeline — self-contained and
stateless by design — never checked it. A deleted account's existing
session token would have kept authenticating every request until it expired
on its own multi-week lifetime, regardless of deletion.

**Fix:**
- `DELETE /profile` (new) sets `DeletedAt` and `IsActive = false`.
- `AddWardlineAuthentication`'s `JwtBearerEvents.OnTokenValidated` (new)
  queries whether the token's subject still has a live, non-deleted row, on
  every authenticated request — controllers and the `/hubs/chat` SignalR
  connection alike, since both go through the same bearer handler. A token
  whose account is gone fails authentication outright, the same 401 shape
  as an expired or forged one.

This is the one place this backend's authentication pipeline is no longer
fully stateless — a deliberate, documented trade (one extra database read
per authenticated request) against the alternative of "delete my data"
being a promise the token itself could keep ignoring.

**What "deleted" means, stated once:** retained, not purged. The row stays
— every table with a foreign key to `users` is configured
`OnDelete(DeleteBehavior.Restrict)`, so a hard delete was never an option
without first tearing down that convention across the whole schema — but
nothing about the account is reachable again: every read scoped to that
user id now finds a row whose own session can no longer authenticate, and
every *new* session is impossible (there is no login to re-obtain a session
for a deleted account; sessions are anonymous and unforgeable to any but
their own holder). This document is the place that decision is recorded, so
the Privacy screen's own wording can match it exactly rather than
improvising a claim of its own.

## 4. Trusted contacts — the one real-PII table

`trusted_contacts.encrypted_{name,phone_number,email}` are AES-256-GCM
ciphertext (TASK-030), decrypted only inside `TrustedContactsController`
and only into the response for the caller who owns the row —
`SosNotificationService` decrypts the same way, only to place the actual
notification TASK-025 exists to send. No other code path ever reads these
columns. A raw database query (confirmed by
`TrustedContactsEndpointTests.Stored_contact_info_is_encrypted_and_reads_back_correctly`)
returns ciphertext, not the plaintext name or number.

## 5. Safe Mode location — reviewed, not changed

`SafeModeLocation` stores one cached `(latitude, longitude)` row per user,
overwritten in place rather than accumulated as history, and deleted when
Safe Mode deactivates (TASK-023's own retention rule). This is real,
sensitive data, but its safety story is retention-shaped (no history to
leak, gone the moment the feature is off) rather than encryption-shaped —
it was never in TASK-030's scope, and bringing it into scope now would mean
changing the column type and every read path for a feature whose actual
risk (a real-time location snapshot, opt-in, short-lived) is already
addressed by how briefly it exists. Flagged here as reviewed and
deliberately unchanged, not overlooked.

## 6. The AI service boundary

`AiServiceClient`'s six request shapes (`ScoreRiskRequest`,
`AdaptTasksRequest`, `AnalyzeDiaryRequest`, `GeneratePlanRequest`,
`PredictRiskRequest`, `ChatTurnRequest`) were read in full. **None of them
carries a `userId` or any other identifier.** The Python AI service receives
assessment answers, diary content, task-completion records, and chat
text/persona/node ids — never a key it could use to correlate two calls as
the same person, even within its own logs. The backend is the only place
that maps a GUID to content, and it never forwards that mapping.

## 7. Client — telemetry, storage, device identifiers

- **No analytics/crash-reporting SDK.** `WardlineAI.Maui.csproj`'s package
  list is exactly `Microsoft.AspNetCore.SignalR.Client`,
  `Microsoft.Extensions.Http`, `Microsoft.Maui.Controls` — no AppCenter,
  Sentry, Firebase, Application Insights, or Crashlytics. Grepped the whole
  client for `Analytics|Telemetry|Crashes|AppCenter` — no matches.
- **No device identifier is ever read.** Grepped for `DeviceInfo\.`,
  `Android.Provider.Settings`, `AdvertisingId` — no matches anywhere.
- **No ad hoc logging.** Grepped for `Console.Write`, `Debug.Write`,
  `Trace` — no matches; nothing on the client writes request/response
  content anywhere it could be captured.
- **On-device storage** (`SecureSessionStore`) holds exactly two values,
  both behind the platform keystore: the bearer token and the account's own
  GUID. The only other `Preferences`-backed values anywhere in the client
  are a single consent boolean (TASK-022's "has this device's owner
  consented to storing trusted-contact info") and a set of already-seen
  badge codes — neither is an identifier.
- `AndroidManifest.xml` requests exactly `INTERNET` and the two location
  permissions Safe Mode needs — no analytics permission or metadata block.

## 8. Outcome

No unresolved finding. The one real gap (§3) is fixed, tested
(`ProfileEndpointTests`: soft-delete, idempotent delete, a deleted user's
token failing every subsequent request, an invalid/missing token, data
retained rather than cascaded away), and documented here so the Privacy
screen's wording is built from this file rather than from a separate,
driftable claim.
