# Navigation

Every screen in the client lives inside one Shell. Nothing instantiates a page
directly: navigation is by route string, which is what will let a push
notification (TASK-025) deep-link straight to a screen.

`client/WardlineAI.Maui/Services/AppRoutes.cs` is the catalog — every route the
app has, in one place. It is free of `Microsoft.Maui` types, so the test project
links it in as source and `NavigationTests` runs on plain net10.0 with no MAUI
workload. Alongside it, `Screen` names the *kinds* of screen a mode can offer
and `ScreenLabels` holds their Bulgarian titles, the same arrangement `ModeLabels`
uses for the mode names.

## Two shapes of route

The difference between them is the whole navigation model.

| | Declared | Detail |
| --- | --- | --- |
| Where | `ShellContent` in `AppShell.xaml` | `Routing.RegisterRoute`, from `RouteRegistrar` |
| Navigated as | `//route` — absolute, **replaces** the stack | `route` — relative, **pushes** onto it |
| What it is | the shell: pre-mode screens and each mode's tabs | a screen reachable from anywhere |

`//` is why a user cannot back-navigate into mode selection after choosing, and
why switching modes in Settings does not leave the old mode on the stack. A
pushed route is why SOS keeps the user's place instead of unwinding it.

## The pre-mode screens

`startup` and `mode-selection` belong to no mode, so neither sits in a tab bar
and both hide the shell chrome from their own XAML. `startup` is declared first
because Shell shows its first item, and startup is what decides where the app
actually opens — see [modes.md](modes.md).

## Tabs per mode

One `TabBar` per mode. A tab bar rather than a flyout because the tab set is the
mode's identity and should be visible without a gesture. Only one bar is ever
reachable: `GoToAsync("//<mode>-dashboard")` switches to it and replaces the
stack, so the modes cannot be tabbed between.

| Mode | Screens |
| --- | --- |
| Problem | Dashboard, Chat, Diary, Progress, Education, Gamification |
| Parent | Dashboard, Chat, Guidance, Education |
| Friend | Dashboard, Guidance, Education, Chat |

A tab's route is its mode plus its screen — `problem-chat`, `parent-chat`. Shell
needs a distinct route per `ShellContent` regardless, and here the split is real:
those two diverge into TASK-018's psychologist chat and TASK-020's parent
assistant, and each mode's guidance is written for a different reader. That is
also why the placeholders come from a `ContentTemplate` rather than from DI — a
template builds a fresh instance per `ShellContent`, so the two never become one
page in two places.

**Parent and friend offer the same four screen kinds in a different order.**
That is what the spec asks for, not an oversight, and it is recorded as its own
test (`Parent_and_friend_differ_in_order_not_membership`) so nobody has to
rediscover it. What a user sees is an ordered bar, so `NavigationTests` asserts
the three bars are distinct as *sequences*. Problem mode is the one whose
membership is genuinely its own: Diary, Progress and Gamification appear nowhere
else.

### Six screens, five tabs

Android's `BottomNavigationView` accepts at most five items and throws on a
sixth, so problem mode's Progress and Gamification share one bottom tab
("Напредък") as two top-tabs. They remain two separate routes; only the chrome
groups them. `No_mode_offers_more_screens_than_the_shell_can_show` is the
reminder that a seventh screen would need the same treatment.

## SOS

The hard requirement is that SOS is reachable from **every** screen, in every
mode, at any depth. Two decisions carry it:

1. **It is not a tab.** A tab belongs to one mode's bar and is covered as soon as
   the user pushes a page on top of it. `sos` is a registered detail route,
   pushed onto whatever stack is showing — so it resolves identically from a
   dashboard, a chat or a diary, without returning home first.

2. **The button is not on any page.** It lives in a `ControlTemplate` in
   `App.xaml`, applied to every `ContentPage` by an implicit style with
   `ApplyToDerivedTypes="True"`. No page opts in, so no page — including ones
   nobody has written yet — can forget. A `ToolbarItem` would have needed
   repeating per page and would have vanished wherever the navigation bar is
   hidden.

The single opt-out is `SosPage` itself, which clears its own `ControlTemplate`
rather than reading a flag: a local value outranks a style setter. If that
precedence ever changed, the failure would be a redundant button on the SOS
screen, never a missing one elsewhere — the right way round for a safety
control.

## An unknown route must not crash

Shell throws on a route it cannot resolve, and an exception out of a navigation
is an app crash on Android. Once deep links arrive from push notifications, the
route stops being a programming constant and becomes ordinary input.

So every navigation goes through `AppNavigator.GoAsync`, never
`Shell.GoToAsync`, and it refuses in two layers: `AppRoutes.IsKnown` rejects a
route nobody registered before Shell ever sees it, and a `try`/`catch` absorbs a
registered route that still fails to resolve — a deep link whose parameters a
page rejects, say. Either way the call returns `false` and the user stays where
they are. `AppRoutes.Normalise` is what lets `//sos` and `education-item?id=42`
both be recognised by their path.

## Keeping the catalog honest

Two facts cannot be unit tested, because the things they compare are
`Microsoft.Maui` types the test project deliberately cannot reference: that every
detail route has a page, and that every declared route really is a
`ShellContent` in the XAML. Both are checked in `RouteRegistrar` at construction
of `AppShell`, before the first frame, and throw naming the offending routes.

A route added to the catalog and forgotten in one of those two places therefore
fails loudly on first launch instead of surviving as a dead button someone finds
in QA. The comparison behind both checks — `AppRoutes.MissingFrom` — is pure, and
`NavigationTests` covers it, including that extra registrations do not mask a
missing one.

## Manual navigation checklist

The unit tests cover the catalog; these are the things only a device shows.
Everything below is still **unverified on device** — the build machine has no
emulator or attached Android device.

1. Fresh install: startup → mode selection. No tab bar, no navigation bar.
2. Choose each mode in turn (reinstall between) and confirm the tab bar that
   appears matches the table above, with Bulgarian titles.
3. Problem mode shows five bottom tabs, with Progress and Gamification as
   top-tabs under "Напредък". Nothing crashes on the sixth screen.
4. Back from a mode dashboard does not return to mode selection.
5. **SOS from Dashboard, from Chat, and from Diary** — the three the task names.
   Each opens the SOS placeholder, and Back returns to the tab it was pressed
   from, not to the dashboard.
6. SOS from a *pushed* screen (Dashboard → Settings → SOS): still one tap, and
   Back unwinds to Settings.
7. The SOS screen itself shows no floating SOS button.
8. Settings opens from all three dashboards and Back returns to the dashboard.
9. Relaunch: the stored mode's tab bar comes straight up, no mode selection.
10. Change mode in Settings: the tab bar changes to the new mode's, and Back does
    not reach the old one.
