# Requirements-Traceability Audit — TASK-033

Date: 2026-09-08. Scope: the finished state of Phases 1–10 (through
TASK-032), checked against the original Bulgarian product brief directly —
not against the TASK-001…TASK-033 breakdown, which is a lens someone else
already applied to that brief and could itself have narrowed scope along the
way.

**Method.** For every requirement in the brief: read the actual controllers,
services, AI-service modules, flow/seed data, and client pages that claim to
implement it — not just their names. Quoted the brief's own example wording
(the four AI-psychologist questions, the four parent-assistant questions, the
six First-Step actions, the six progress-tracking signals, the five
gamification mechanics) against the actual copy/logic in the repo. This is a
report, not a fix — no code changes were made in this pass.

**Result, in one line.** The clinical/algorithmic core (risk assessment,
First Step plan, diary + AI pattern analysis, risk prediction, crisis
detection) is solidly and faithfully built. The gaps cluster in three places:
**Friend mode is a stub** behind a real-looking label, **two of six
progress-tracking signals are permanently dead** (plus a third, motivation,
that was never modeled at all), and **gamification stops at the database
boundary** — a fully-built backend with almost no client surface. Safe
Mode's inactivity alert is detected correctly but never actually delivered.
Details and evidence below. The four brief-listed future-development items
are all cleanly, deliberately absent — see §10.

---

## Summary

| # | Requirement | Status | Notes |
|---|---|---|---|
| 1 | Core concept: anonymous, free, 24/7, encourages not forces | Implemented | |
| 2a | Mode: "Имам проблем" (problem) | Implemented | |
| 2b | Mode: "Аз съм родител" (parent) | Implemented | |
| 2c | Mode: "Приятел" (friend/peer) | **Missing** | Label and routing exist; chat and guidance are literal placeholder screens |
| 3a | AI psychologist: natural conversation | Partially implemented | Closed-menu decision tree, not free-text conversation |
| 3b | AI psychologist: never judges/criticizes/blames | Implemented | |
| 3c | AI psychologist: open, self-realization-guiding questions | Partially implemented | Every node is a closed multiple-choice prompt |
| 3d | AI psychologist: analyzes emotional state, adapts to mood | **Missing** | `emotion_tag` is a hardcoded constant, always `"neutral"` |
| 4 | AI parent assistant: the four example topics, calm guidance, recommends a specialist | Implemented | High-fidelity match to brief wording |
| 5a | Anonymity: no name/phone/email, anonymous profile | Implemented | |
| 5b | Personal data never shared without consent | Implemented | Narrow but complete — the only PII (trusted contacts) is consent-gated and never exported |
| 6 | AI risk assessment: six dimensions, produces a plan | Implemented | |
| 7a | First Step plan: concrete daily actions (not generic advice) | Implemented | |
| 7b | First Step plan: tasks adapt daily based on progress | Partially implemented | Adapts on real task-completion history; diary signal is a wired-but-empty stub |
| 8a | Recovery diary: mood, craving, used, trigger, what helped | Implemented | |
| 8b | AI diary pattern analysis, suggests coping strategies | Implemented | |
| 9a | Progress: substance-free days | Implemented | |
| 9b | Progress: mood | Implemented | |
| 9c | Progress: motivation | **Missing** | No field, no proxy, anywhere |
| 9d | Progress: completed tasks | Implemented | |
| 9e | Progress: sleep improvement | **Missing** | Column exists, permanently null, hidden in UI |
| 9f | Progress: physical activity | **Missing** | Column exists, permanently null, hidden in UI |
| 10a | Safe Mode: opt-in location sharing, user controls when/who | Implemented | |
| 10b | Safe Mode: notifies on SOS trigger | Implemented | Via the SOS pipeline, real SMS/email |
| 10c | Safe Mode: notifies after configured inactivity | **Missing** (detection only) | Breach is detected and logged; nothing is actually sent to anyone |
| 11a | SOS: notifies chosen trusted person | Implemented | |
| 11b | SOS: shows crisis center/specialist contacts | Implemented | |
| 11c | SOS: quick connection to national helplines | Partially implemented | Seeded data is US/UK/GLOBAL only — no Bulgarian number, no 112 |
| 12 | AI risk prediction: pattern-finding + avoidance strategies | Implemented | One detector (emotion-correlation) is dormant, downstream of finding 3d |
| 13 | Educational platform: five short/interactive formats, not articles | Implemented | |
| 14a | Gamification: badges | Partially implemented | Backend solid; client shows only the latest badge |
| 14b | Gamification: points | Partially implemented | Backend solid; **never shown anywhere in the client** |
| 14c | Gamification: missions | Partially implemented | Not a distinct system from "daily challenges" — see note |
| 14d | Gamification: progress levels | Partially implemented | Computed correctly; not displayed anywhere in the client |
| 14e | Gamification: daily challenges | Partially implemented | Backend rotates them correctly; **zero client integration** — no page, no service call |
| 15a | Future work: smartwatch integration | Deferred-as-designed | Cleanly absent; dead columns are intentional groundwork |
| 15b | Future work: emotion recognition + consent | Deferred-as-designed | Cleanly absent (see 3d) |
| 15c | Future work: video consultations | Deferred-as-designed | Zero traces anywhere |
| 15d | Future work: school-psychologist panel | Deferred-as-designed | Zero traces anywhere; no role system beyond anonymous session |

---

## 1. Core concept

**Anonymous, free, 24/7 initial support that encourages — not forces — an
eventual step toward professional help.**

**Status: Implemented.**

- `POST /session` (`SessionController.cs`) creates a user row with no
  identity fields at all; see §5 for the full column list. No payment/billing
  code exists anywhere in the repo.
- The chat's `professional_help` node (`ai-service/app/data/psychologist_flow.json`)
  reads: *"Говоренето с психолог, терапевт или консултант е важна стъпка и е
  напълно нормално да поискаш такава помощ. Искаш ли да продължим разговора
  междувременно?"* — a recommendation with an explicit offer to keep going,
  not a gate or a forced handoff. No code path blocks app use pending
  professional contact.
- Nothing in the backend or AI service is time-gated; both are always-on
  services.

---

## 2. Three modes

**"Имам проблем" (person at risk), "Аз съм родител" (parent), "Приятел"
(friend/peer) — three genuinely distinct modes, not one screen with a label
swap.**

**Status: Problem and Parent — Implemented. Friend — Missing.**

Files: `backend/WardlineAI.Api/Entities/Profile/UserMode.cs`,
`backend/WardlineAI.Api/Services/Chat/ChatContracts.cs` (`ChatPersonas.ForMode`),
`client/WardlineAI.Maui/Services/AppMode.cs`,
`client/WardlineAI.Maui/AppShell.xaml`, `client/WardlineAI.Maui/Pages/Placeholders.cs`.

The three modes exist as a real enum with matching client labels (`"Имам
проблем"`, `"Аз съм родител"`, `"Приятел"` — exact match to the brief) and
each gets its own tab set and dashboard cards. Problem and Parent are both
backed by real, distinct chat flows and distinct dashboard content — see §3
and §4.

**Friend mode is not actually built.** Server-side, persona resolution
explicitly folds it into the psychologist persona:

```csharp
// Friend mode and an unset mode both fall back to the psychologist
// persona — TASK-020 only adds a parent flow, not a friend one.
public static string ForMode(UserMode? mode) => mode switch
{
    UserMode.Parent => Parent,
    _ => Psychologist,
};
```

There is no `friend_flow.json` — only `psychologist_flow.json` and
`parent_flow.json` exist. Client-side, `friend-chat` and `friend-guidance`
both route to `Placeholders.ChatPage`/`Placeholders.GuidancePage`, which
render only a title and the literal string `"Placeholder — content arrives
with {owner}"` (owners: `"TASK-018"`, `"TASK-029"` — tasks that shipped
Problem/Parent content, never a Friend-specific one). This is a real,
labeled UI element a user can tap into today and find an empty placeholder
behind — not a hidden or disabled feature.

**This deviation is not one of the brief's four listed future-development
items** (§10), so it does not qualify as a deliberate deferral — it reads as
scope that quietly narrowed during task decomposition (TASK-020 explicitly
scoped itself to "adds a parent flow, not a friend one").

---

## 3. AI psychologist (24/7)

**Status: natural conversation — Partially implemented. Never
judges/criticizes/blames — Implemented. Open, self-realization-guiding
questions — Partially implemented. Emotional-state analysis / mood
adaptation — Missing.**

Files: `ai-service/app/chat_flow.py`, `ai-service/app/data/psychologist_flow.json`,
`backend/WardlineAI.Api/Hubs/ChatHub.cs`.

The module docstring is explicit about the actual design: *"WardlineAI calls
no external model anywhere, so every turn of either conversation is a lookup
into a hand-written flow rather than anything generated."* This is a real,
deliberate architectural choice (no LLM in the app at all), but it means the
brief's "natural conversation" and "open, self-realization-guiding
questions" read differently in practice than they may have been intended.

Every single node in `psychologist_flow.json` pairs its `bot_message` with a
closed set of 2–4 pre-written button options — there is no free-text path
through the ordinary conversation. Sample nodes:

- Start (`mood_check`): *"Как се чувстваш днес?"* → `"Добре съм"` /
  `"Тежко ми е"` / `"Не знам как да го опиша"`
- `reason_check`: *"Какво те кара да посегнеш към наркотиците?"* → four
  fixed options
- `worry_check`: *"Какво най-много те тревожи?"* → four fixed options
- `support_check`: *"Имаш ли човек, на когото вярваш?"* → yes/no

This is closer to a decision tree than a natural, open conversation — the
questions are the *topic* of a psychologist-style conversation, but the
answer format is multiple choice throughout, not free text a person types
and elaborates on. **Never judges/criticizes/blames** does hold up: every
quoted node reads as calm and supportive, and the crisis node
(`crisis_support`) is warm and non-alarmist (*"Чувам те и това, което
споделяш, звучи много сериозно. Не си сам/сама в това."*).

**Emotional-state analysis and mood-adapted responses do not exist.**
`emotion_tag` is a hardcoded constant:

```python
EMOTION_PLACEHOLDER: Final[str] = "neutral"
```

returned unconditionally on every turn (`chat_flow.py:231,247`), regardless
of what free text the user actually sends. The module docstring says so
outright: *"DOES NOT IMPLEMENT: the full emotion taxonomy (TASK-019) —
emotion_tag is a placeholder here."* Free text is used for exactly one
thing — crisis-keyword substring matching (`_is_crisis`) — never for
sentiment/mood classification, and no response's wording or tone changes
based on anything the user typed beyond that crisis check. Since this gap
was explicitly and repeatedly flagged in the code's own comments as a
placeholder for a not-yet-built feature (rather than presented as done), it
borders on a deliberate deferral — but it is not one of the brief's four
named future-development items, so it is reported here as a gap against a
current, in-scope requirement rather than folded into §10.

---

## 4. AI parent assistant

**Status: Implemented — high-fidelity match to the brief.**

File: `ai-service/app/data/parent_flow.json`.

The start node's four menu options are, almost verbatim, the brief's four
example topics:

> *"Синът ми се прибира много късно"*, *"Как да разговарям с него, без да
> се караме?"*, *"Кога да потърся специалист?"*, *"Какво не трябва да
> казвам?"*

And each leads to substantive, on-topic guidance:

- **Late nights as a warning sign** (`late_nights`): explicitly says a
  late night alone isn't automatically alarming, but a *pattern* combined
  with mood/friend-group/school/sleep changes is worth a conversation, "not
  an accusation."
  \n
- **How to talk without fighting** (`talking_calmly`): concrete technique —
  pick a calm moment, lead with an observation rather than an accusation
  ("Забелязах, че напоследък се прибираш по-късно" vs. "Защо закъсняваш
  непрекъснато?"), listen more than talk.
- **When to see a specialist** (`when_specialist`/`seek_specialist`): a
  concrete checklist (sudden behavior/sleep changes, isolation, grades
  dropping, physical marks, missing money/items, self-disclosure of use) and
  says not to wait if immediate danger is suspected; recommends starting
  with the child's own doctor for a referral.
- **What not to say** (`what_not_to_say`): explicitly lists labels
  ("наркоман"), ultimatums, guilt-tripping, and comparisons to other
  children as things to avoid, plus minimizing what the child shares.

Same closed-menu structural note as §3 applies (options, not free text), but
here it matches the brief's own four-question framing closely, so it reads
as a faithful implementation rather than a narrowing.

---

## 5. Anonymity

**Status: Implemented.**

Files: `backend/WardlineAI.Api/Entities/User.cs`,
`backend/WardlineAI.Api/Migrations/20260902211153_RemoveUserIdentityColumns.cs`,
`backend/WardlineAI.Api/Controllers/Session/SessionController.cs`,
`backend/WardlineAI.Api/Controllers/Safety/TrustedContactsController.cs`,
`client/WardlineAI.Maui/Services/Safety/IConsentStore.cs`.

The `users` table carries exactly `id, mode, preferences, is_active,
deleted_at, created_at, updated_at` — confirmed against the current EF model
snapshot. Notably, an *earlier* migration originally added `email`,
`password_hash`, `display_name`, `phone_number`, `date_of_birth`, and a
later migration explicitly drops all five: *"these five columns were
nullable placeholders for an opt-in identity flow, and a column that exists
is a column something eventually writes to."* This reads as the team
actively correcting course toward the brief's anonymity requirement, not
drifting away from it.

`POST /session` creates this identity-free row and returns a bearer token;
`GET /session` reissues one. There is no sign-up, login, or profile beyond
mode + preferences.

The one place real personal data is stored by design — trusted-contact
name/phone/email, for the SOS feature — is encrypted at rest
(`IEncryptionService`, checked in `TrustedContactsController.cs`) and gated
by a dedicated consent screen before a first contact can be added
(`TrustedContactConsentPage`, `IConsentStore`), whose copy is scoped
precisely to what that consent covers: *"stating exactly what adding a
contact enables and nothing more: notified on SOS, and able to see a
location only while Safe Mode is on — never a general 'share your data'
consent."* No endpoint publishes, exports, or shares a trusted contact's
data anywhere; every trusted-contacts operation is scoped to
`currentUser.RequireUserId()`.

---

## 6. AI risk assessment

**Status: Implemented.**

Files: `backend/WardlineAI.Api/Entities/RiskAssessment/RiskDimension.cs`,
`backend/WardlineAI.Api/Data/SeedData.cs`, `ai-service/app/scoring.py`,
`ai-service/app/scoring_config.py`.

All six dimensions from the brief exist under matching names, called out in
the code's own comment as *"straight from the product spec"*:
`SubstanceUseFrequency`, `MentalState`, `FamilyEnvironment`,
`SchoolProblems`, `SocialContacts`, `DepressiveSymptoms` — two seeded
questions each. Scoring is a real weighted algorithm (weights renormalized
over whichever dimensions were actually answered, 0–100 score, banded into
low/moderate/high at 30/60), not a placeholder. A scored assessment feeds
directly into First Step plan generation (§7).

---

## 7. "Първата крачка" (First Step) plan

**Status: concrete daily actions — Implemented. Daily adaptation —
Partially implemented.**

Files: `ai-service/app/plan_templates.py`, `ai-service/app/planning.py`,
`ai-service/app/adaptation.py`,
`backend/WardlineAI.Api/Services/ActionPlan/TaskAdaptationService.cs`.

The template library's own docstring states the standard directly: *"'Върви
пеша една спирка по-рано' is a task. 'Reduce substance dependency' is
not."* All six of the brief's example action kinds exist as real templates:

| Brief example | Template | Copy |
|---|---|---|
| Talk to someone today | `talk-to-one-person` | *"Говори с един човек днес"* |
| Avoid certain places | `avoid-one-place` | *"Избягай от едно място тази седмица"* |
| Change your routine | `change-your-route` | *"Смени маршрута си днес"* |
| 20 min of exercise | `move-20-minutes` | *"Раздвижи се 20 минути"* |
| Task of the day | `one-school-task` | *"Свърши едно училищно задължение"* |
| Keep a diary | `write-three-lines` | *"Запиши три реда в дневника"* |

Tasks are spread one-per-day and dated from generation.

**Adaptation is real but partial.** A nightly job re-evaluates each active
plan (gated at ≥20h since its last run, so effectively daily) using the
user's *actual* task-completion history — `adaptation.py` computes a real
completion rate and picks a genuine advance/steady/reinforce direction from
it. However, the diary half of the intended signal is a wired-but-empty
stub:

```python
# NOT IMPLEMENTED YET ... Left empty on purpose.
```

`_diary_adjustment` always returns `0`/`None` — diary content (mood,
craving, triggers) currently has no influence on how the plan adapts, only
task-completion does. This is explicitly commented as intentional
groundwork for a follow-up rather than a hidden gap, but it is a real,
present-tense narrowing of "tasks adapt daily based on progress" — today
that means task progress only, not the fuller behavioral picture the diary
also captures.

---

## 8. Recovery diary

**Status: Implemented.**

Files: `backend/WardlineAI.Api/Entities/Diary/JournalEntry.cs`,
`ai-service/app/insights.py`, `ai-service/app/insight_config.py`.

All five brief-required fields exist on the entry
(`Mood`, `Craving`, `UsedToday`, `Triggers`, `WhatHelped`, plus a free-text
`Note`). AI pattern analysis is real, multi-entry statistics, not a
superficial pass — four detectors: a weekday craving spike (median
comparison), a recurring trigger tag, a mood trend (first-half vs.
second-half average), and a repeated "what helped." Requires ≥7 entries
before claiming anything (`not_enough_data` below that). Per-trigger
strategy text is curated for 8 common Bulgarian trigger words (стрес,
самота, скука, компания, конфликт, умора, пари, тъга) with a sensible
generic fallback for anything else a user types. Caps at 3 insights per
analysis, strongest first.

---

## 9. Progress tracking

**Status: Partially implemented — 3 of 6 signals real, 1 never modeled, 2
permanently dead.**

Files: `backend/WardlineAI.Api/Entities/Progress/ProgressSnapshot.cs`,
`backend/WardlineAI.Api/Services/Progress/ProgressRollupService.cs`,
`client/WardlineAI.Maui/Pages/Progress/ProgressPage.cs`,
`client/WardlineAI.Maui/Services/Progress/ProgressCalculations.cs`.

| Brief signal | Column | Ever populated? | Shown in client? |
|---|---|---|---|
| Substance-free days | `UsedToday` (streak derived client-side) | Yes, from diary | Yes — `StreakSection`, always shown |
| Mood | `Mood` | Yes, averaged from diary | Yes — `MoodSection` |
| Motivation | *(none)* | — | — |
| Completed tasks | `TasksCompleted`/`TasksTotal` | Yes, from action-plan tasks | Yes — `CompletionSection` |
| Sleep improvement | `SleepHours` | **Never** | Hidden (section only renders if data exists) |
| Physical activity | `ActivityMinutes` | **Never** | Hidden (same guard) |

There is no field, proxy, or code path for "motivation" anywhere in the
repo — not merely unpopulated, never modeled at all.

`SleepHours`/`ActivityMinutes` exist as real nullable columns, flow all the
way through the DTO and the client's chart code, and are explicitly
documented as intentionally untouched by the nightly rollup:

```csharp
// SleepHours and ActivityMinutes are deliberately untouched here: the
// rollup owns the diary and task columns, not these, so a value a
// future manual-entry feature stored is never overwritten by a sweep
// that has no signal of its own to offer for them.
```

**No manual-entry endpoint exists either** — there is no `POST`/`PUT` on
`/progress` or anywhere else that lets a user type in their own sleep hours
or activity minutes. This matters for scoping: the code comments frame
these two columns as groundwork for the brief's *smartwatch* future-work
item (§10a), but the brief's Progress Tracking bullet asks for these two
signals as a **current** feature (self-reported or otherwise), with
device/wearable *auto-sync* as the enhancement. Since neither a manual nor
an automatic path exists today, this does not cleanly qualify as
"deferred-as-designed" under the smartwatch item — it is reported here as a
gap against the in-scope requirement, with a cross-reference to §10a where
the *automatic* half of the same gap is a legitimate, brief-sanctioned
deferral.

---

## 10. Safe Mode

**Status: opt-in location sharing, user control — Implemented. Notify on
SOS — Implemented. Notify after inactivity — detection Implemented,
delivery Missing.**

Files: `backend/WardlineAI.Api/Controllers/Safety/SafeModeController.cs`,
`backend/WardlineAI.Api/Services/Safety/SafeModeInactivityService.cs`,
`backend/WardlineAI.Api/Services/Notifications/LoggingAlertService.cs`,
`backend/WardlineAI.Api/Configuration/SafeModeOptions.cs`.

Activation requires the user to pick at least one existing trusted contact
and lets them set their own inactivity threshold (clamped 5–1440 minutes,
default 60); only the authenticated owner can activate/deactivate. A
location ping is the only thing that resets the inactivity clock, which is
a sensible, minimal heartbeat design matching "user controls when it's
active."

The inactivity **sweep** genuinely runs continuously (every
`PollIntervalMinutes`, default 1) and correctly detects a real breach:

```csharp
var breached = candidates
    .Where(status => status.LastActivityAt!.Value.AddMinutes(status.InactivityThresholdMinutes) <= now)
    .ToList();
```

But the actual delivery on a breach is a stub that only logs:

```csharp
public Task SendInactivityAlertAsync(Guid userId, CancellationToken cancellationToken = default)
{
    logger.LogWarning(
        "Safe Mode inactivity alert due for user {UserId}. "
        + "No delivery channel exists yet — see TASK-025.",
        userId);
    return Task.CompletedTask;
}
```

Nobody's trusted contact is actually notified when a Safe Mode session goes
silent past its threshold — the code comment is explicit that this is a
deliberate, temporary stub (*"push delivery... is entirely TASK-025's to
build"*), and worth noting: even the plumbing isn't fully there yet either —
`IAlertService.SendInactivityAlertAsync` takes only a `userId`, not a
target contact, so the `SafeModeContact` "designated contacts" join table
it should eventually notify isn't read by anything today. This is a
meaningful gap against a safety-critical requirement in the brief (worth
flagging above the general severity of most other findings here), and is
distinct from — but adjacent to — the real, working SOS delivery path (§11),
which does send genuine SMS/email today.

---

## 11. SOS button

**Status: notifies trusted contact — Implemented. Shows crisis
contacts — Implemented. Quick national-helpline connection — Partially
implemented.**

Files: `backend/WardlineAI.Api/Controllers/Safety/SosEventsController.cs`,
`backend/WardlineAI.Api/Services/Safety/SosNotificationService.cs`,
`backend/WardlineAI.Api/Controllers/Safety/CrisisResourcesController.cs`,
`backend/WardlineAI.Api/Data/SeedData.cs`.

Triggering SOS notifies every trusted contact on file (ordered by priority)
via real SMS with an email fallback, with retries — this is genuinely wired,
not a stub, and works with zero contacts configured too (event still logged,
`NotApplicable` rather than blocking).

`GET /crisis-resources` serves real, structured contact data (phone, URL,
region) — but the **seeded data is not localized**: the four seeded
resources are 988 Suicide & Crisis Lifeline (US), Crisis Text Line (US),
Samaritans (UK), and the IASP global directory (no phone number). There is
no Bulgaria-region entry and no `112` (the number the chat flow's own crisis
node tells users to call) anywhere in the structured `CrisisResource` seed
data — a Bulgarian user tapping through to "crisis resources" from the SOS
screen today would see US/UK hotlines they cannot meaningfully use, not the
"quick connection to national helplines" the brief asks for. This is a
content/localization gap, not a missing mechanism — the feature works
exactly as designed, it's just seeded with the wrong country's data for this
product's actual audience.

---

## 12. AI risk prediction

**Status: Implemented**, with one detector effectively dormant as a
downstream consequence of §3's emotion-tag gap.

Files: `ai-service/app/risk_prediction.py`,
`ai-service/app/risk_prediction_config.py`,
`backend/WardlineAI.Api/Services/RiskPrediction/RiskPredictionService.cs`.

Both of the brief's own named examples are concretely detectable: a
Friday-specific craving spike (median-based, ≥3 Friday entries, ≥1.5-point
delta from overall median) and a trigger-correlation detector that directly
covers `"конфликт"` (conflict) among its curated strategies. A third
detector correlates chat `emotion_tag` with craving — real code, but since
`emotion_tag` is always `"neutral"` (§3), this detector has no real signal
to find today; it will start working the moment a real emotion taxonomy is
built, with no changes needed here. A fourth correlates task-completion with
craving. Requires ≥14 diary entries before predicting anything. Runs only
on a nightly sweep (by design, never on-demand), and reaches the client only
as a single "strongest prediction" line on the Dashboard card — there is no
dedicated prediction/forecast page a user can browse multiple findings on.

---

## 13. Educational platform

**Status: Implemented.**

Files: `backend/WardlineAI.Api/Entities/Education/EducationalContentType.cs`,
`backend/WardlineAI.Api/Data/SeedData.cs`,
`client/WardlineAI.Maui/Pages/Education/EducationItemPage.cs`.

Exactly five content types exist, matching the brief and explicitly
excluding long-form articles: `Video`, `Story`, `Simulation`, `Quiz`,
`Testimonial` — a repo-wide search for "article" in backend/client source
turns up nothing. One seeded example per type, each rendered by a dedicated
short-form viewer (a few short paragraphs for Story, a branching
prompt-and-choice walk for Simulation, one question per screen for Quiz with
real client-side scoring, a quote+author line for Testimonial). Video opens
via the device's external handler rather than an in-app player — functional,
but worth noting as a smaller deviation from a fully native experience.

---

## 14. Gamification

**Status: Partially implemented — solid backend, thin client.**

Files: `backend/WardlineAI.Api/Entities/Gamification/*`,
`backend/WardlineAI.Api/Services/Gamification/*`,
`client/WardlineAI.Maui/Pages/Dashboard/DashboardPage.cs`,
`client/WardlineAI.Maui/Services/Gamification/GamificationService.cs`.

All five mechanics exist server-side and are real, not placeholders:

- **Badges** — 5 seeded (first journal entry, 7-day streak, first plan
  completed, used SOS, added a trusted contact), condition-evaluated for
  real.
- **Points** — awarded on real events: task completed (+10), diary entry
  (+5), assessment completed (+20).
- **Progress levels** — computed from cumulative points, 5 named tiers
  (Начало → Пример за вдъхновение).
- **Missions / daily challenges** — 5 templates, genuinely rotated: up to 3
  per day per user, randomly selected excluding yesterday's picks, assigned
  by a nightly job with an idempotent on-read fallback.

**Note on "missions" vs. "daily challenges":** the brief lists these as two
separate bullet points; the implementation treats them as exactly the same
underlying feature (`ChallengeTemplate`/`DailyChallengeAssignment`, no
separate `Mission` entity anywhere). This may be a reasonable design
simplification, but it is a real interpretive narrowing worth surfacing
rather than assuming was intended.

**The client gap is the more significant finding.** There is no dedicated
Gamification/Achievements/Challenges page anywhere in the client. What
actually reaches the user:

- Badges: only the *latest* badge, as a small Dashboard card plus a one-time
  "Нова значка!" toast the first time it's newly seen on-device. No full
  badge list/gallery.
- Points and levels: the client service method to fetch them
  (`GetPointsAsync`) exists but **is never called anywhere** — a repo-wide
  search confirms zero call sites outside its own definition. A user has no
  way to see their point total or level today.
- Daily challenges: the backend endpoint (`GET /gamification/challenges`)
  and contract exist, but **there is no client service method or page that
  calls it at all** — zero matches for `GetChallengesAsync`,
  `/gamification/challenges`, or `ChallengeResponse` anywhere under
  `client/`. A user's diary entries and task completions silently satisfy
  challenge conditions server-side, but the user is never shown that a
  challenge existed, what it asked for, or that they completed it.

So while the brief's "all five" mechanics are genuinely built and correct
where they're reachable, three of the five (points, levels, daily
challenges) are effectively invisible to an actual user of the shipped app
today.

---

## 15. Future work (should be cleanly absent)

**Status: all four — Deferred-as-designed. No half-building found.**

### 15a. Smartwatch integration for sleep/pulse/activity

No sensor, Bluetooth, HealthKit/Health Connect, or wearable-SDK code
anywhere; no relevant permissions declared in either the Android manifest
or iOS `Info.plist` (only `INTERNET`/location, for the unrelated Safe Mode
feature). The only trace is the `SleepHours`/`ActivityMinutes` columns
discussed in §9 — explicitly commented as future groundwork for this exact
feature, and never populated by anything today. This is intentional,
documented schema scaffolding, not a partial implementation of the
smartwatch feature itself.

### 15b. Emotion recognition from free-text messages, with explicit consent if ever built

No ML/NLP model, library, or external sentiment API anywhere in
`ai-service` (checked `requirements.txt` and all code). As detailed in §3,
`emotion_tag` is a hardcoded `"neutral"` constant — this is a real gap
against a current requirement (mood-adaptive responses), but it also means
there is, correctly, no "emotion recognition" feature to have a missing
consent flow around yet. The only consent screen in the whole repo covers
sharing SOS/location data with a trusted contact — unrelated, and not
mistakenly extended to cover data it wasn't meant to.

### 15c. Video consultations with specialists

Zero matches for any video-calling, telehealth, or specialist-booking
mechanism anywhere in the three trees. The adjacent, easily-confused
features that do exist — a plan task nudging a parent to "contact a
specialist" (inert copy text), the parent chat flow's `seek_specialist`
dialogue node (more canned text), and the Education library's `Video`
content type (a pre-recorded, seeded URL opened via the device's external
handler) — were checked individually and are unrelated to live
consultations.

### 15d. School-psychologist panel with anonymized trend statistics

No second role or institutional access level exists anywhere — every
backend endpoint carries exactly one authorization policy
(`AnonymousSession`), and the `User` entity has no role/type beyond that.
"Panel"/"trend" hits in the codebase are all individual end-user UI
(`DiaryInsightsPanel`, per-user mood trends) scoped to that one anonymous
account's own data, not cross-user aggregation for any institutional
audience. `EducationalContentController`'s own comment confirms there is no
admin-facing surface at all yet: *"the library is rows, curated... by seed
data and, later, plain SQL rather than an admin API this MVP does not need
yet."*
