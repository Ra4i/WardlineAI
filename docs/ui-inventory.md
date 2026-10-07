# Client UI inventory

Date: 2026-09-30. Scope: `client/WardlineAI.Maui`, after the Friend-mode, Parent-Guidance and DiaryEntryPage cleanup. Read-only audit: nothing listed here was fixed. The app was not run, so "real data" means the page loads from a service/API, not that it was seen working (UNVERIFIED).

Status key: **Data** = loads from a service; **Empty** = has an empty/failed state; **Static** = fixed text, no data; **Placeholder** = unfinished.

## Tab screens

| Screen | File | Shows | Status | Reachable from |
|---|---|---|---|---|
| Problem dashboard | `Pages/Dashboard/DashboardPage.cs`, cards in `Services/Dashboard/DashboardPresenter.cs:160-180` | Cards: chat, streak, risk prediction, risk assessment, next step, latest badge, education, diary, profile, SOS | Data + Empty ("Още няма данни", `Services/Dashboard/DashboardCard.cs:16`) | Problem tab 1 |
| Parent dashboard | same file, `DashboardPresenter.cs:176-185` | Cards: profile, trusted contact, safe mode, parent assistant | Data + Empty | Parent tab 1 |
| Problem chat | `Pages/Chat/ChatPage.cs` (abstract; Problem and Parent subclasses) | SignalR chat with history, SOS action (`:208`) | Data + failed/retry states | Problem and Parent chat tabs |
| Diary | `Pages/Diary/DiaryPage.cs` | Entry form, list, insights, offline drafts | Data + Empty ("Още няма записи.", `Services/Diary/DiaryLabels.cs:46`) | Problem tab 3 |
| Progress ("Статистика") | `Pages/Progress/ProgressPage.cs` | Streak, mood trend, task completion, sleep/activity chart | Data + Empty (`Services/Progress/ProgressLabels.cs:26,28`) | Problem Growth tab |
| **Gamification ("Постижения")** | `Pages/Gamification/GamificationPage.cs`, `Services/Gamification/GamificationPanel.cs` | Title plus one fixed line: "Още няма данни. Значки и точки ще се появят тук…" (`Services/Gamification/GamificationLabels.cs:8`). No service is called. | **Static / placeholder** | Problem Growth tab (`AppShell.xaml:38-40`) |
| Education list | `Pages/Education/EducationPage.cs` | Content list per mode | Data + Empty ("Засега няма материали…") | Problem and Parent education tabs |

## Detail screens (pushed routes)

| Screen | File | Shows | Status | Reached from |
|---|---|---|---|---|
| SOS | `Pages/Safety/SosPage.cs` | Crisis resources, SOS trigger | Data, falls back to bundled list | Global SOS button (`App.xaml.cs:17-18`), chat, Problem dashboard |
| Settings | `Pages/Preferences/SettingsPage.xaml(.cs)` | Mode, language, notifications, Safe Mode, app lock, privacy button | Data + error/retry | Dashboard card only (`DashboardPresenter.cs`) |
| Privacy | `Pages/Privacy/PrivacyPage.cs` | What is and is not collected | Static text | Settings button |
| Risk assessment | `Pages/RiskAssessment/RiskAssessmentPage.cs` | Questionnaire and result | Data + error | Dashboard, Action plan |
| Action plan | `Pages/ActionPlan/ActionPlanPage.cs` | Plan tasks; "Още нямаш план." when none (`:91`) | Data + Empty | Dashboard, Risk assessment |
| Education item | `Pages/Education/EducationItemPage.cs` | Video/story/quiz/simulation | Data + "Материалът не е наличен." | Education list |
| Trusted contacts | `Pages/Safety/TrustedContactsPage.cs` | Contact list and form | Data + error | Dashboard |
| Trusted contact consent | `Pages/Safety/TrustedContactConsentPage.cs` | Consent text | Static | `Services/Safety/TrustedContactsFlow.cs` |
| Safe Mode | `Pages/Safety/SafeModePage.cs` | Activate, threshold, contacts | Data + error | Dashboard |

## Start-up screens

| Screen | File | Status |
|---|---|---|
| Startup | `Pages/Session/StartupPage.xaml(.cs)` | Static status + retry |
| Disclaimer | `Pages/Disclaimer/DisclaimerPage.cs` | Static |
| Mode selection | `Pages/Profile/ModeSelectionPage.xaml(.cs)` | Shows "Имам проблем" and "Аз съм родител" only while `AppModes.FriendModeEnabled` is false |

## Hidden, not removed

- Friend mode (`Services/AppMode.cs`, `FriendModeEnabled = false`): tabs, dashboard, Friend chat and guidance placeholders are still in `AppShell.xaml` and `Pages/Placeholders.cs`. Not reachable: hidden in mode selection and Settings, and a stored Friend mode is sent back to mode selection (`Services/StartupRouter.cs`).
- `GuidancePage` (`Pages/Placeholders.cs`) is now used only by the Friend tab set.

## Leftover or non-Bulgarian user-facing strings

| String | Where | Note |
|---|---|---|
| "Your choice was saved, but that screen could not be opened." | `Pages/Profile/ModeSelectionPage.xaml.cs:33` | English |
| "Could not save your choice. Please try again." | `Pages/Profile/ModeSelectionPage.xaml.cs:38` | English |
| "Could not open the app's first screen." | `Pages/Session/StartupPage.xaml.cs:42` | English |
| "Starting an anonymous session…" | `Pages/Session/StartupPage.xaml:18` | English |
| Friend chat: "Още няма данни. Чатът за приятели ще се появи скоро…" | `Services/Chat/FriendChatLabels.cs:8` | Hidden mode only |
| Guidance: "Още няма данни. Тук ще намериш съвети…" | `Services/Guidance/GuidanceLabels.cs:8` | Hidden mode only now |
| "Още няма данни" | `Services/Dashboard/DashboardCard.cs:16` | Legitimate empty state, but reads as unfinished on a fresh demo account |

No "TASK-0xx" strings remain in the client after the DiaryEntryPage removal (grep of `Pages`, `Services`, `Controls`). The only remaining "Placeholder" hits are Entry placeholder-text properties, not placeholder screens.

## Other findings (not changed)

1. **Gamification tab is an empty screen on the main Problem path.** The backend has badges, points and challenges, but this page shows a fixed message and calls no service.
2. **Bundled crisis-resource fallback is US/UK only** (`Services/Safety/CrisisResourcesService.cs:13-35`): 988 (US), Crisis Text Line 741741 (US), Samaritans (UK), IASP. None works in Bulgaria. The fallback is used when the API is unreachable, which is exactly when SOS matters. The backend has a Bulgaria resource migration, but the client fallback does not.
3. **Those fallback resources are in English**, in a Bulgarian-language app.
4. Settings is reachable only from a dashboard card, not from a tab (UNVERIFIED that no other entry exists beyond the grep above).
5. Progress shows a "Сън и активност" section only if data exists (`ProgressPage.cs:133`); the requirements audit says sleep and activity signals have no data source (per `docs/requirements-audit.md`, not re-verified here).
6. `PrivacyPage` makes claims (for example "no IP retention", `PrivacyLabels.NoIpRetention`) that were not cross-checked against the backend in this audit. UNVERIFIED.
7. The Android manifest allows cleartext HTTP (`Platforms/Android/AndroidManifest.xml:6`), already recorded in `docs/tournament-readiness-plan.md`.
