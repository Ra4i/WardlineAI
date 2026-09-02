# Dashboards

The first real screen each mode sees after selection, and the one that lights up
incrementally as later tasks land. There is one page class and one card
component behind all three.

## One card, four states

Everything on every dashboard is a `DashboardCard`: a title, a value and an
action. The card carries its own state, and `DashboardCardView` draws whatever
the card says and decides nothing.

| State | Shows | Action |
| --- | --- | --- |
| `Loading` | a spinner — **never** a value | the card's own |
| `Loaded` | real data from a real endpoint | the card's own |
| `Placeholder` | "Още не е налично · TASK-0NN" | the card's own |
| `Error` | "Няма връзка със сървъра." | **retry** |

The split matters: `DashboardCard` and `DashboardPresenter` are free of
`Microsoft.Maui` types, so the test project links them in and asserts every
transition on plain net10.0 with no workload. `DashboardCardView` is the only
part that needs a device, and it holds no logic worth testing.

`Placeholder` is a fourth state rather than a `Loaded` card with a stand-in
string, and that is what makes **never fake numbers** enforceable rather than a
convention. `No_card_on_any_dashboard_shows_a_number_it_does_not_have` walks
every card on every dashboard and fails if any non-`Loaded` value parses as a
number — so a well-meaning "show 0 until TASK-016 lands" fails the build. A
placeholder also names the task that will fill it in: on a build where half the
dashboard is stubbed, which half is what a reader needs to know.

## What each mode shows

Only the first card is fed by a real endpoint (`GET /profile`). Everything else
is either a quick link or a labelled stub.

| Mode | Cards |
| --- | --- |
| Problem | Режим · Серия дни (TASK-016) · Следваща стъпка (TASK-012) · Последна значка (TASK-026) · Чат · Дневник · Обучение · SOS |
| Parent | Режим · Доверен контакт (TASK-022) · Безопасен режим (TASK-023) · Асистент за родители · Насоки |
| Friend | Режим · Как да помогна на приятел · Обучение · Разговор за подкрепа |

The profile card comes first so a failed load is the first thing on screen
rather than something the user has to scroll to find. It shows the mode the API
returned, not the one the page was built for: if those ever disagree, the card
reports what is actually stored.

Problem mode carries an SOS card even though TASK-008 already put a floating SOS
button on every screen in the app. The redundancy is deliberate — the spec asks
for it, and a second route to crisis help costs nothing.

## A failure is not a blank screen

When `GET /profile` fails, **only the profile card fails.** It shows the error
and offers a retry; every other card on the page keeps working.

That is not just tidiness. Quick links need no backend — a `DashboardCard.Link`
is `Loaded` from the moment it is built — and one of the ones still standing on
the problem dashboard is the route to SOS. Disabling the page because a profile
lookup timed out would take crisis help down with the network.

Stubs are left alone by a failure too: a feature that does not exist yet has not
failed, and marking it as an error would send someone hunting a network problem
that isn't there.

## Not breaking the navigation shell

Every card's action is an `AppRoutes` constant, and two tests guard the seam
with TASK-008:

- `Every_card_points_at_a_route_the_shell_knows` — a card pointing at an
  unregistered route would be refused by `AppNavigator` and the button would
  silently do nothing, which is exactly the kind of bug that survives to QA.
- `A_dashboard_never_links_into_another_modes_tabs` — parent and friend share
  screen kinds but never routes, so a copy-paste that sends a friend into the
  parent tab bar fails the build.

## Manual checklist

Unverified on device — the build machine has no emulator or attached Android
device.

1. Each mode's dashboard shows the card set in the table above, and the nav bar
   names the mode.
2. Cold start with the API reachable: the Режим card resolves from a spinner to
   the mode's Bulgarian label. No card ever flashes a number.
3. Stop the API and cold-start: the Режим card shows the connection error with
   "Опитай отново". The rest of the page still renders and every other button
   still navigates.
4. Restart the API and press "Опитай отново": the card recovers without leaving
   the page.
5. Every card's action lands on the right screen, and Back returns to the
   dashboard.
6. The last card is not hidden behind the floating SOS button.
