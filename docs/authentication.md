# Anonymous authentication

WardlineAI has no sign-up, no password and no profile. The entire identity model
is one opaque GUID, issued on first launch and stored in the device keystore.
This is deliberate: someone in an abusive situation should be able to use the app
without producing a single piece of information that could identify them, and
without a credential that a partner with access to their inbox could reset.

## The flow

```
first launch          POST /session   ->  201 { sessionToken, userId, expiresAt }
every launch after    GET  /session   ->  200 { sessionToken, userId, expiresAt }   (token reissued)
                                          401                                       (token dead -> POST /session)
every other call      Authorization: Bearer <sessionToken>
```

`POST /session` inserts a row into `users` and returns a token for it. Every
identity column on that row — `email`, `password_hash`, `display_name`,
`phone_number`, `date_of_birth` — is left null. The migration `AnonymousUsers`
made `email` and `password_hash` nullable for exactly this reason; they remain in
the schema for a future opt-in "claim your account" flow and are unused today.

## What is in the token

Nothing but the user's GUID and the standard timing claims:

| Claim | Value |
| --- | --- |
| `sub` | the anonymous user's GUID |
| `jti` | a per-token GUID |
| `iat`, `nbf`, `exp` | issued-at, not-before, expiry |
| `iss`, `aud` | `WardlineAI` |

A JWT payload is signed, not encrypted: anyone holding the token can read every
claim in it. Nothing derived from user content — a mode, a risk level, a
display name — may be added here. `SessionEndpointTests` asserts the exact claim
set, so adding one fails the build.

The signing key comes from the `Jwt:SigningKey` configuration section
(`JWT_SIGNING_KEY` in the environment), is validated at startup to be at least 32
characters, and is never hardcoded. Rotating it invalidates every outstanding
token; clients recover on their own by creating a new session, but they lose
access to the history attached to the old GUID, so rotate only in response to a
suspected key compromise.

## Lifetime: reissue-on-use

Tokens last **90 days** (`Jwt:TokenLifetimeDays`).

There is no refresh token and no silent background refresh. Instead, every
successful `GET /session` returns a token valid for a further full 90 days, and
the client calls it once at launch. An app opened even occasionally therefore
never expires; one untouched for three months starts a new anonymous session.

This is the deliberate trade-off: because there is no account to recover, an
expired token means the user's history is unreachable. A long lifetime plus
reissue-on-use keeps that from happening to anyone still using the app, while
still bounding how long a token lifted off a lost device stays valid.

Old tokens are not revoked when a new one is issued — they simply run out their
original 90 days. Revocation would need server-side token state, which is not
worth it until there is a "sign out everywhere" feature to justify it.

## Reading the current user

Server-side, behind the `AnonymousSession` policy:

```csharp
// In a controller:
Guid userId = User.GetUserId();

// Anywhere else, via DI:
public sealed class SomeService(ICurrentUser currentUser)
{
    public Guid UserId => currentUser.RequireUserId();
}
```

`ICurrentUser.RequireUserId()` throws `UnauthorizedException` — a 401 in the
standard error shape — rather than a `NullReferenceException` if it is ever
reached on an unauthenticated request.

`AddWardlineAuthentication` registers the `AnonymousSession` policy and also sets
it as the default policy, so a bare `[Authorize]` means "a valid session token".
Endpoints are open unless they say `[Authorize]`; `/health` and `POST /session`
stay open.

## Error shape

A missing, expired, malformed or wrongly-signed token produces **401** with the
same body as every other error, never a 500:

```json
{ "error": { "code": "unauthorized", "message": "Authentication is required." } }
```

The bearer handler answers 401 with an empty body; `UseWardlineStatusCodeResponses`,
registered above `UseAuthentication`, fills in the standard shape.
`IncludeErrorDetails` is off, so the `WWW-Authenticate` header does not explain
which check failed.

## Never log the token

`RequestLoggingMiddleware` logs method, path, status and duration — no headers,
no bodies, no query strings — so the token cannot reach a log through the
request pipeline. On the client it is written only to the platform keystore via
`SecureSessionStore`, never to `Preferences` and never to a log line. Keep it
that way: a token is a bearer credential for a user's entire history.

## Client behaviour

- `SessionService.InitializeAsync()` runs at launch. It reads the keystore,
  refreshes the token through `GET /session`, and only creates a new session if
  there is nothing stored or the API rejected what was.
- `SessionAuthenticationHandler` attaches the bearer header to every request made
  through `WardlineApiClient`, and retries **once** with a freshly created
  session if a call comes back 401.
- `SessionClient` deliberately has no authentication handler: it is how a token
  is obtained, so putting one in front of it would be a cycle.

`client/WardlineAI.Maui.Tests` covers this against a fake API, including the
restart case — a new `SessionService` over the same store must not create a
second session.
