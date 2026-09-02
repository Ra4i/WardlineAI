# Preferences

Per-user settings, stored on `users.preferences` as `jsonb`. This layer **stores
and exposes values only** — actually sending a notification (TASK-025) or
actually defaulting to safe mode (TASK-023) belongs to the features that own
those behaviours.

## The shape

```json
{
  "notificationsEnabled": true,
  "safeModeDefault": false,
  "appLockEnabled": false,
  "language": "bg"
}
```

Those are the defaults, and they are the column default too:

```sql
preferences jsonb NOT NULL
  DEFAULT '{"notificationsEnabled":true,"safeModeDefault":false,"appLockEnabled":false,"language":"bg"}'::jsonb
```

The column is `NOT NULL`, so a new user starts on the documented shape rather
than on `null` that every reader would have to handle. The `UserPreferences`
migration backfills existing rows before adding the constraint — `SET NOT NULL`
fails outright if any row still holds null, and Npgsql does not backfill on its
own.

## jsonb, but never arbitrary JSON

`users.preferences` is typed all the way through: `User.Preferences` is a
`UserPreferences` record, mapped to `jsonb` with an EF value converter. The only
thing ever written to the column is a serialised `UserPreferences`, so a feature
reading `safeModeDefault` gets a bool, not whatever a client happened to send.

Two details worth knowing:

- The converter carries an explicit `ValueComparer`. Without one EF compares
  `UserPreferences` instances by reference and would miss changes.
- Property names are pinned with `[JsonPropertyName]` rather than left to a
  naming policy, so the stored keys and the wire keys cannot drift apart if MVC's
  JSON options are ever reconfigured.

**Adding a preference** means adding a property to `UserPreferences` with a
default. Rows written before it existed simply lack the key and pick up that
default, so no backfill is needed for additive changes.

## Endpoints

Both require a session token.

| Endpoint | Behaviour |
| --- | --- |
| `GET /preferences` | Always the complete set — a caller should not have to know the defaults |
| `PATCH /preferences` | Partial: absent keys mean "leave alone", not "reset". Returns the complete set |

`PATCH` binds to `UpdatePreferencesRequest`, whose properties are all nullable —
that is what makes a partial update possible, so a client toggling one switch
cannot clobber a preference changed on another device.

### Rejections (all 400, in the standard error shape)

| Body | Why |
| --- | --- |
| `{"colourScheme": "dark"}` | Unknown key |
| `{"notificationsEnable": false}` | Misspelled key — surfaced, not silently dropped |
| `{"notificationsEnabled": "yes"}` | Wrong value type |
| `{"language": "de"}` | Unsupported language |

Unknown keys are rejected by `[JsonUnmappedMemberHandling(Disallow)]` on the
request type: System.Text.Json throws, MVC turns that into a model-state error,
and the standard 400 comes back. A misspelled key is a client bug worth
surfacing rather than a change to drop on the floor.

`{}` is accepted and changes nothing.

## Language

Supported values live in `Languages.All` and are currently `bg` (default) and
`en`. Parsing is case-sensitive: `"BG"` is a 400.

> **Assumption worth confirming.** The spec pins the default to `bg` but does not
> say which other languages ship. `en` is here so the constrained-set validation
> has something to constrain; if the product supports a different set, change
> `Languages.All` and `Languages.DisplayNameOf` — nothing else needs to move.

Picker display names are deliberately untranslated (`Български`, `English`): a
language picker should show each option in the language it names, whatever the
current UI language is.

## Client

`PreferencesService` is the whole surface: `GetAsync` on load, `UpdateAsync` per
change. `PreferencesUpdate` omits null properties from the request body, so only
the changed key goes on the wire — there is a test asserting exactly that.

`SettingsPage` writes each change straight through rather than batching behind a
Save button, so a value is never held only in the UI. Two behaviours in there are
easy to get wrong:

- **The `_binding` guard.** Assigning a `Switch.IsToggled` or a
  `Picker.SelectedIndex` raises the same event a tap does. Without the guard,
  binding the loaded values would PATCH every one of them straight back.
- **Rebinding from the response, not the request.** A refused change must not
  leave the control showing the value that failed to save; on an error the page
  re-reads from the API.
