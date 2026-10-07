# WardlineAI design brief

Scope: the global design foundation for `client/WardlineAI.Maui`. Tokens and component styles live in `client/WardlineAI.Maui/App.xaml`. This sprint changes presentation only.

## a. Principles

- Calm and warm. Not gamer-neon, not hospital-white.
- One primary action per screen.
- Large, forgiving touch targets: at least 48dp.
- Red is reserved for SOS only.
- Plain, short Bulgarian copy.
- Never blame or alarm the user.
- Problem mode addresses the user with informal "ти"; Parent mode with formal "Вие".
- Avoid gendered Bulgarian forms (no "добре дошъл/добре дошла", no "готов/готова"). Use neutral phrasing.

## b. Color tokens

| Key in App.xaml | Value | Use |
|---|---|---|
| Background | #F7F5F0 | page background |
| Surface | #FFFFFF | cards, nav bar, tab bar, inputs |
| Primary | #2F6F6B | primary action, links, selected tab (existing key, value changed) |
| PrimaryDark | #1F4F4C | pressed state |
| PrimarySoft | #E3EFEC | chips, soft highlights |
| Accent | #E0A458 | highlights; dark text only |
| Text | #1F2933 | body text |
| TextMuted | #5B6770 | captions, placeholders |
| Border | #E3DFD6 | card outlines (decorative, see contrast note) |
| InputBorder | #7A8791 | added: boundary of input fields, passes 3:1 |
| Danger | #C0392B | SOS only, white text |
| Success | #3A7D44 | positive state |

Existing keys kept: `White`, `Sos` (#C62828, unchanged, used by the SOS overlay), `SafeModeBanner`.
All proposed values passed the contrast check unchanged; nothing was adjusted. `InputBorder` is the only addition, because `Border` is too faint to be the boundary of an input (see the table in section h).

## c. Typography

Default app font; no new font packages. MAUI has no semibold without a font file, so "semibold" is rendered as bold.

| Style key | Size | Weight |
|---|---|---|
| TitleLabel | 24 | bold |
| HeadingLabel | 18 | bold |
| BodyLabel (also the implicit Label style) | 16 | regular |
| CaptionLabel | 13 | regular, TextMuted |

Body never below 16, captions never below 13. Size tokens: `FontTitle`, `FontHeading`, `FontBody`, `FontCaption`.

## d. Spacing and shape

- Spacing scale: 4 / 8 / 12 / 16 / 24 / 32 (`Space4` … `Space32`).
- Card radius 12. Buttons radius 24 (pill). Input radius 12.
- Cards are flat: 1dp border, no shadow.
- Minimum touch size: `MinTouch` = 48.

## e. Components

| Component | Style key | Notes |
|---|---|---|
| PrimaryButton | `PrimaryButton` | also the implicit style for every `Button` |
| SecondaryButton | `SecondaryButton` | Surface fill, Primary text and border |
| TextButton | `TextButton` | transparent, Primary text |
| SosButton | `SosButton` | mirrors the floating SOS button; the overlay in App.xaml is untouched and does not use it |
| Card | `Card` | `Border`, Surface, 1dp Border stroke, radius 12 |
| Chip | `Chip` | `Border`, PrimarySoft, pill. Display-only tag; a tappable choice should be a SecondaryButton |
| Entry / Editor | `InputEntry`, `InputEditor` | also implicit. Wrap in `InputFrame` (`Border`) for a visible 3:1 boundary |
| ProgressBar | `AppProgressBar` | also implicit |
| List item | `ListItem` | `Card` with 16,12 padding and a 48dp minimum height |

Also styled implicitly: `Label`, `ActivityIndicator`, `Switch`, `CheckBox`, `ContentPage` background, and `Shell` (nav bar and tab bar, using Surface, Primary and TextMuted).

## f. Icons

No new packages. Use simple self-made SVG files in `Resources/Images` (MAUI converts them) or existing assets. No emoji as icons. `Resources/Images` does not exist yet; create it with the first icon.

## g. Theme

Light theme is forced: `UserAppTheme = AppTheme.Light` in the `App` constructor, `client/WardlineAI.Maui/App.xaml.cs`. Dark mode is out of scope for this sprint. The Android `colors.xml` (`Platforms/Android/Resources/values`) was aligned with Primary so system-drawn controls are not purple. The launcher icon and splash colour in the `.csproj` (`#512BD4`) are not changed.

## h. Accessibility

- Contrast at least 4.5:1 for body text, 3:1 for large text and UI components.
- Every tappable control at least 48dp.
- Keep or add `SemanticProperties.Description` / `Hint` on icon-only controls.

Contrast, computed by a script (WCAG relative luminance):

| Foreground | Background | Ratio | Needed | Result |
|---|---|---|---|---|
| Text #1F2933 | Background #F7F5F0 | 13.54:1 | 4.5:1 | PASS |
| Text #1F2933 | Surface #FFFFFF | 14.76:1 | 4.5:1 | PASS |
| Text #1F2933 | PrimarySoft #E3EFEC | 12.52:1 | 4.5:1 | PASS |
| TextMuted #5B6770 | Background #F7F5F0 | 5.33:1 | 4.5:1 | PASS |
| TextMuted #5B6770 | Surface #FFFFFF | 5.80:1 | 4.5:1 | PASS |
| TextMuted #5B6770 | PrimarySoft #E3EFEC | 4.93:1 | 4.5:1 | PASS |
| White | Primary #2F6F6B | 5.82:1 | 4.5:1 | PASS |
| White | PrimaryDark #1F4F4C | 9.21:1 | 4.5:1 | PASS |
| White | Danger #C0392B | 5.44:1 | 4.5:1 | PASS |
| White | Sos #C62828 | 5.62:1 | 4.5:1 | PASS |
| White | Success #3A7D44 | 5.00:1 | 4.5:1 | PASS |
| Text #1F2933 | Accent #E0A458 | 6.76:1 | 4.5:1 | PASS |
| Primary #2F6F6B | Background #F7F5F0 | 5.34:1 | 4.5:1 | PASS |
| Primary #2F6F6B | Surface #FFFFFF | 5.82:1 | 4.5:1 | PASS |
| Primary #2F6F6B | PrimarySoft #E3EFEC | 4.94:1 | 4.5:1 | PASS |
| PrimaryDark #1F4F4C | PrimarySoft #E3EFEC | 7.81:1 | 4.5:1 | PASS |
| Success #3A7D44 | Surface #FFFFFF | 5.00:1 | 4.5:1 | PASS |
| Success #3A7D44 | Background #F7F5F0 | 4.59:1 | 4.5:1 | PASS |
| Primary #2F6F6B | Background #F7F5F0 | 5.34:1 | 3:1 | PASS |
| InputBorder #7A8791 | Surface #FFFFFF | 3.68:1 | 3:1 | PASS |
| InputBorder #7A8791 | Background #F7F5F0 | 3.38:1 | 3:1 | PASS |
| Border #E3DFD6 | Background #F7F5F0 | 1.22:1 | 3:1 | FAIL, by design |
| Border #E3DFD6 | Surface #FFFFFF | 1.33:1 | 3:1 | FAIL, by design |

`Border` is a decorative card outline, not the boundary of a control, so it is not held to 3:1. Input fields use `InputBorder` instead.

## i. Edit rules

The design-prompts file named in the task ("Rules that apply to every design prompt") was not found in the repository, so the text below is **not** copied verbatim. It is the four rules as given in the task, and must be replaced with the original wording when that file is available.

- Presentation only.
- Emulator only.
- SOS untouched.
- Bulgarian labels exact.

## j. Screenshot protocol

1. Run `adb devices`. Require exactly one emulator; otherwise stop.
2. Build and run on the emulator the project's documented way (`CONTRIBUTING.md`): `dotnet build client/WardlineAI.Maui/WardlineAI.Maui.csproj -c Release -f net10.0-android -p:TargetFrameworks=net10.0-android`. Note that `WardlineApiBaseUrl` is compiled in; see the comment in the `.csproj` and `adb reverse`.
3. Navigate with `adb shell uiautomator dump` plus `adb shell input tap`, finding elements by text or AutomationId in the dump. Do not modify the app to make navigation easier. If a screen cannot be reached in 3 attempts, skip it and say so.
4. Capture with `adb shell screencap -p /sdcard/s.png`, then `adb pull /sdcard/s.png docs/screens/<name>.png`. Never use shell redirection for binary output; it corrupts PNGs on Windows.
5. Open each PNG and review against the checklist: cut-off or overlapping text, contrast, tap targets, inconsistent spacing, leftover placeholder text, empty-state quality.
6. Fix and re-capture, at most two rounds.
7. Report file paths, what was fixed, what is still wrong.

adb: `C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe` (verified present).

## Known gaps after the global pass

Pages build their UI in C# with hard-coded values, which global styles cannot override. Not changed this sprint:

- `Controls/DashboardCardView.cs` and several pages use the stroke `#40808080` rather than the `Card` style, and a 14 size for card values (below the 16 body minimum).
- `Pages/Chat/ChatPage.cs:245` colours user chat bubbles `#512BD4` (old purple). `Controls/Charts/ChartTheme.cs:4` also uses `#512BD4`.
- English strings listed in `docs/ui-inventory.md` are untouched.
