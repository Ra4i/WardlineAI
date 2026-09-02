# The three modes

Every user picks one of three journeys on first launch. The choice drives which
dashboard they land on and, later, which persona the AI service answers with, so
it is a closed enum end to end — never free text.

| Enum | Wire / column value | UI label (Bulgarian, exact) |
| --- | --- | --- |
| `Problem` | `problem` | Имам проблем |
| `Parent` | `parent` | Аз съм родител |
| `Friend` | `friend` | Приятел |

The labels are the product spec's wording. They live in one place —
`client/WardlineAI.Maui/Services/ModeLabels.cs` — and the XAML binds to them with
`{x:Static}` rather than repeating the strings. `ModeLabelTests` asserts them
character by character, so a reword, a stray space or a file saved in the wrong
encoding fails the build instead of shipping.

## Backend

`users.mode` is a nullable `character varying(16)` holding the wire value, with

```sql
CHECK (mode IS NULL OR mode IN ('problem', 'parent', 'friend'))
```

The column stores text rather than an integer so it stays readable in a psql
session, and the CHECK constraint means the closed set holds even for a write
that bypasses EF entirely — `SchemaTests` proves that by inserting `'sibling'`
straight over the connection and expecting SQLSTATE 23514.

| Endpoint | Behaviour |
| --- | --- |
| `GET /profile` | `{ "userId": "...", "mode": "problem" \| null }` |
| `PATCH /profile/mode` | Body `{ "mode": "problem" }`; returns the updated profile |

Both require a session token. `PATCH` binds `mode` as a **string**, not as the
enum, so an unrecognised value reaches the controller and fails validation with
a message naming the three allowed values — a 400 in the standard error shape —
rather than being rejected by the JSON deserialiser with whatever wording it
happens to produce. Parsing is case-sensitive: `"Problem"` is a 400, so a client
sending the wrong casing is corrected immediately instead of discovering the
inconsistency later.

A rejected update changes nothing; a previously stored mode survives it.

## Client

`StartupRouter` decides where the app opens:

```
session token  ->  GET /profile  ->  mode is null  ->  //mode-selection
                                     mode is set   ->  //<mode>-dashboard
```

Mode lives on the server, so it survives a reinstall, not just a restart — there
is no local copy to go stale. Mode selection is therefore shown exactly once.

`ProfileService.SetModeAsync` is the single mode-change call, and it returns the
route to navigate to rather than leaving each caller to consult `AppRoutes`.
Settings (TASK-007) calls the same method: there is no separate "change" path.
It trusts the mode the API echoes back rather than the one it sent, so if the
API ever normalises a value, navigation follows the stored truth.

Routes live in `AppRoutes` and use Shell's absolute `//route` form, which
replaces the navigation stack — a user cannot back-navigate into mode selection
after choosing. `AppRoutes` is the whole app's route catalog, not just the mode
dashboards; see [navigation.md](navigation.md).

Each dashboard is the first tab of its mode's tab bar, and the tab set differs
per mode — see [navigation.md](navigation.md). What the three actually show, and
which of it is real data versus a labelled stub, is in
[dashboards.md](dashboards.md).
