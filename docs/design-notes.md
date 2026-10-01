# WardlineAI design notes (for the defense)

Scope: the Android client, `client/WardlineAI.Maui`. Sources: `docs/design-brief.md`, `docs/ui-inventory.md`, `docs/screens/README.md`, and the XAML and C# pages. Paths below are relative to `client/WardlineAI.Maui/`.

Everything here was checked against the code unless marked **unverified**. No usability study was done, so there are no user-testing claims in this document. The screenshots in `docs/screens/` come from an emulator running against a stand-in server, not the real backend (see the README there).

## 1. Design goals

1. Calm and warm: a flat teal and warm-grey palette, not neon and not clinical white.
2. One clear action per screen.
3. Large, forgiving touch targets (48dp or more).
4. Red means SOS and nothing else, and help is always one tap away.
5. Short, plain Bulgarian that never blames or alarms, with neutral wording instead of gendered forms.

## 2. Design decisions

| # | Decision | Why | Where it shows | Evidence |
|---|---|---|---|---|
| 1 | Red is used only for the SOS button. | A person in distress should be able to find the one urgent control by colour, and nothing else competes with it. | Floating SOS button on every screen with the overlay (e.g. `final-09`, `final-03`) | `App.xaml:24` (`Sos`), `:55-71` (button). A search of all `.cs` and `.xaml` files finds no other use of the `Sos` or `Danger` colours. `Danger` (`App.xaml:21`) is defined but **unused**. |
| 2 | The SOS button is global: one overlay template applied to every `ContentPage`. | Help should not depend on which screen you are on. | Every page except the SOS page itself, which removes the overlay (`SosPage.cs:20`) | `App.xaml:39-73` and `:75-78` |
| 3 | SOS has no extra taps: tap the button, the SOS page opens, tap one call button. No confirmation dialog in the code. | Fewer steps in a crisis. | `final-19-sos` | `App.xaml.cs:25-26` navigates directly. `SosPage.cs:34` draws the list at once from a bundled copy, then refreshes it from the API (`:45-48`). Call buttons are 64dp high with 20pt text (`:125-133`) and open the dialer (`:148`). The Bulgarian 112 entry is sorted first (`:96`). |
| 4 | Flat, calm palette: flat cards (1dp outline, no shadow), pill buttons, one primary colour. | Low visual noise. | All screens, e.g. `final-03-dashboard` | Tokens `App.xaml:11-25`, `Card` style `:135-145`, `NavBarHasShadow=False` `:210`. |
| 5 | The risk result avoids alarming colours: the level is written as words ("Умерен риск") plus a three-step meter in the primary teal. It is framed with "Това не е диагноза" and "Благодарим ти." If the level is high, a soft teal card points to SOS. | The result should inform, not frighten, and must not rely on colour alone. | `final-09-assessment-result` | `RiskAssessmentPage.cs:226` (comment "No red"), `:227-259` (meter, empty steps outlined in `InputBorder`), `:187-189`, `:192-214`. |
| 6 | State never depends on colour alone. A chosen option is filled and bold; a done task has a check mark and strikethrough; diary readings show the number next to the bar. | Colour-blind users and bright light. | `final-07` (selected option), `final-10` (plan), `final-12` and `final-14` (diary) | `SegmentedControl.cs:3-5, 61-62`; `RiskAssessmentPage.cs:373-383`; `ActionPlanPage.cs:142-169, 183`; `DiaryPage.cs:514-516, 620-621, 662`. |
| 7 | Layouts reserve room so the floating SOS button does not cover the main action. | The one always-visible control should not hide a primary button. | Disclaimer, mode selection, settings, assessment, diary save bar | Bottom padding 120 (`DisclaimerPage.cs:23`, `ModeSelectionPage.xaml:12`), 112 (`SettingsPage.xaml:13`, `RiskAssessmentPage.cs:35`), 96 (`ChatPage.cs:65`); `DiaryPage.cs:11, 169`. **Not everywhere:** in `final-03-dashboard` the SOS button sits over the right end of the "Чат" link card. Nothing is hidden there, but it is an overlap. |
| 8 | Crisis help is part of the chat screen: an always-visible banner above the conversation, and the backend's crisis pointer becomes its own card with a button. Both are teal, not red, and go to the same SOS page. | A conversation may turn serious at any point. | `final-15-chat`, `final-18-chat-crisis-pointer` | `ChatPage.cs:299-356` (banner, `MinimumHeightRequest = 48` at `:311`), `:412-442` (card), layout `:63-79`. The chat header also says it is an automated assistant (`ChatPage.cs:277`; the wording is in `ChatLabels`, which I did not read, so the text itself is **unverified**; the README describes it as "Автоматичен асистент, не човек и не специалист"). |
| 9 | Neutral Bulgarian wording. The welcome is "Добре дошли" (plural, no gender); the result says "Благодарим ти." | Avoids gendered forms like "добре дошъл/дошла". | `final-02-mode-selection`, `final-09` | `WelcomeLabels.cs:7`; `RiskAssessmentPage.cs:187`. Informal "ти" for Problem mode, formal "Вие" for Parent mode: `WelcomeLabels.cs:12` vs `:13`. See the exception in section 5. |

## 3. Accessibility actually implemented

**Contrast.** The ratios come from the table in `docs/design-brief.md` (section h). The colours in that table match the tokens in `App.xaml:11-25`. I recomputed these with the WCAG formula and got the same numbers: Text on Background 13.54, TextMuted on Background 5.33, White on Primary 5.82, White on Sos 5.62, InputBorder on Surface 3.68, Border on Background 1.22.

| Pair | Ratio | Needed | Notes |
|---|---|---|---|
| Text on Background | 13.54:1 | 4.5 | |
| TextMuted on Background / Surface / PrimarySoft | 5.33 / 5.80 / 4.93 | 4.5 | captions, placeholders |
| White on Primary | 5.82:1 | 4.5 | primary buttons |
| White on Sos | 5.62:1 | 4.5 | SOS button |
| InputBorder on Surface | 3.68:1 | 3 | input boundary (`App.xaml:20`, `InputFrame` `:162-172`) |
| Border on Background | 1.22:1 | 3 | **fails, by design**: decorative card outline, not a control boundary |

Two things to say plainly. First, the unfilled cells of the diary meter use `Border` (`DiaryPage.cs:529`), so they fail 3:1; the written number ("3/5") carries the information. Second, white on `SafeModeBanner` (`App.xaml:25`, text at `:49-52`) is not in the brief; I computed 5.13:1, but it is not in the documented table.

**Tap targets (48dp).** The base size is the `MinTouch = 48` token (`App.xaml:37`).

| Control | Size | Where |
|---|---|---|
| Every `Button` (implicit style) | min height 48 | `App.xaml:106, 108` |
| Entry / Editor | min height 48 | `App.xaml:179, 186` |
| List item card | min height 48 | `App.xaml:148` |
| Floating SOS button | 56×56 | `App.xaml:66-67` |
| SOS call buttons | min height 64 | `SosPage.cs:130` |
| Assessment options | min height 56 | `RiskAssessmentPage.cs:385` |
| Diary choice cells | height 52 | `SegmentedControl.cs:8, 40` |
| Diary tag chips | min height 48 | `DiaryPage.cs:653` |
| Plan task check control | 48×48 | `ActionPlanPage.cs:149-150` |
| Chat crisis banner | min height 48 | `ChatPage.cs:311` |
| Settings rows | min height 56 | `SettingsPage.xaml:46, 55, 64` |
| Mode cards | min height 96 | `ModeCard.xaml:16` |
| Dashboard link rows | min height 56 | `DashboardCardView.cs:86` |

Unverified: the width of the craving cells (11 values in 6 columns, `DiaryPage.cs:8`) is about 50dp on a 360dp-wide screen by my arithmetic, but I did not measure it on a device. The `Switch` size in Settings and the Shell tab bar and nav bar sizes are platform defaults and were not checked. No screen was tested with a screen reader.

**Semantic descriptions.**

| Control | File and line |
|---|---|
| Floating SOS button, "Спешна помощ" | `App.xaml:58` |
| Mode cards (title and description) | `Controls/ModeCard.xaml.cs:73` |
| Dashboard link rows | `Controls/DashboardCardView.cs:110` |
| Diary choice cells, including "selected" | `Controls/SegmentedControl.cs:64-66` |
| Diary meters and chips | `Pages/Diary/DiaryPage.cs:546, 666` |
| Chat crisis banner | `Pages/Chat/ChatPage.cs:349` |
| Plan tasks, done or not done | `Pages/ActionPlan/ActionPlanPage.cs:214` |
| Education cards | `Pages/Education/EducationPage.cs:161` |
| Heading level 1 | `Pages/Disclaimer/DisclaimerPage.cs:16`, `Pages/Profile/ModeSelectionPage.xaml:17` (only these two pages) |

**Other.** Body text is 16 and captions 13 (`App.xaml:27-30`). The text is not scalable beyond what the OS gives by default; I did not test large system font sizes (**unverified**).

## 4. Intentionally not done

- **Dark mode.** The light theme is forced (`App.xaml.cs:12-13`). The palette was checked for contrast only in light mode, and a second palette would need its own check. Out of scope for this sprint (`docs/design-brief.md`, section g).
- **Friend mode.** Switched off with `FriendModeEnabled = false` (`Services/AppMode.cs:20`). The mode-selection button is hidden (`Pages/Profile/ModeSelectionPage.xaml.cs:14`). The code is hidden, not removed: the button is still in `ModeSelectionPage.xaml:50` and the tab set in `AppShell.xaml:65-81` (`docs/ui-inventory.md`, "Hidden, not removed"). Its screens were placeholders and are not part of the demo. The inventory records this decision but not a specific reason beyond that; the reason given here is that the screens were unfinished.
- **iOS.** The project lists `net10.0-ios` as a target (`WardlineAI.Maui.csproj:4`), but all captures and the screenshot protocol are Android emulator only (`docs/design-brief.md`, section j). Nothing was built, run or checked on iOS, so no iOS claims are made.

## 5. Known gaps (say these before the jury finds them)

- **The offline SOS list is not Bulgarian.** The bundled fallback is US/UK numbers in English (`Services/Safety/CrisisResourcesService.cs:7-37`) and has no Bulgarian entry. It is shown when the API is unreachable, which is when SOS matters most. `final-19` looks right only because the stub server returned the real seed data, and even there the 988 and Samaritans cards are in English.
- **One gendered form remains.** `Services/Privacy/PrivacyLabels.cs:14` has "сам(а) въведеш". A grep for other gendered forms found nothing else, but it was a pattern search, not a full copy review (**unverified**).
- **Formal "Вие" for Parent mode is visible in one string** that I found (`WelcomeLabels.cs:13`). Whether the rest of Parent mode (including backend-supplied text) is consistent is **unverified**. The mode-selection screen shows "ти" and "Вие" side by side, because it comes before the choice.
- **Hard-coded purple and old colours** remain in a few C# controls, per `docs/design-brief.md` "Known gaps" (`Controls/Charts/ChartTheme.cs:4`; `DashboardCardView` card values at size 14). The chat user bubble is now `Primary` (`ChatPage.cs:400`), so that item in the brief is out of date.
- **English strings** remain on startup and mode-selection error paths (`docs/ui-inventory.md`), and "Още няма данни" fills several cards on a fresh account (`final-03`).
- **Gamification ("Постижения") is a static placeholder**; do not open it in the demo (`docs/ui-inventory.md`).

## 6. Two-minute demo order

About 7 seconds per screen for 17 screens; skip the ones in brackets if time runs short. Files are in `docs/screens/`.

| # | Screen (file) | Caption |
|---|---|---|
| 1 | `final-01-disclaimer` | First screen says what the app is not: no licensed provider, a student project. |
| 2 | `final-02-mode-selection` | Two big cards, no name, phone or email needed. |
| 3 | `final-03-dashboard` | One highlighted next step, then calm cards. The red SOS button is the only red. |
| 4 | `final-06-assessment-question` | One question per screen, progress bar, "no right or wrong answers". |
| 5 | `final-07-assessment-selected` | The chosen answer is filled and bold, not just a different colour. |
| 6 | `final-09-assessment-result` | The result is words plus a teal meter, and "this is not a diagnosis". |
| 7 | `final-10-plan` | Tasks grouped by Today and later; a done task has a check mark and strikethrough. |
| 8 | `final-11-diary-form` | Large choice cells with labelled ends; Save is dimmed until the form is complete. |
| 9 | `final-13-diary-saved` | A quiet "Записано." confirmation above the Save button. |
| 10 | `final-14-diary-list` | Each reading is shown as a number and a bar. |
| 11 | `final-15-chat` | The assistant says it is automated; the crisis shortcut stays on screen. |
| 12 | `final-18-chat-crisis-pointer` | A crisis reply gets its own card with a button to SOS. |
| 13 | `final-19-sos` | One tap from anywhere; the Bulgarian 112 comes first, big call buttons. |
| 14 | `final-20-parent-dashboard` | Parent mode: same design, different cards (assistant, safe mode, trusted contact). |
| 15 | `final-22-contacts-consent` | A trusted contact is told what they will receive before anything is added. |
| 16 | `final-26-progress` | Streak, mood trend and task completion over 7, 30 or 90 days. |
| 17 | `final-27-settings` | Mode, language and three toggles; Privacy is one button away (`final-28-privacy` if asked). |

[`final-04`, `final-05`, `final-08`, `final-12`, `final-16`, `final-17`, `final-21`, `final-23` to `final-25` are spare screens for questions.]

Before presenting: the demo needs the real backend or the stand-in server, otherwise the SOS page shows the English US/UK fallback (section 5) and the dashboard cards show "Още няма данни".
