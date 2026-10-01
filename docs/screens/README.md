# Final screenshot set

The demo path of the Android client, captured on one emulator (1080x2400) from a clean install, in the order a viewer would walk through it. The files `d1-*` to `d8-*` are the per-step design captures and are not part of this set.

The server behind these captures was a throwaway stand-in, not the real backend. Its data is made up for layout testing: the diary entries, progress charts, the chat replies and the plan tasks. The crisis resources are three of the five entries in the real seed data (988, Samaritans and the Bulgarian 112 entry). The stub listed 112 last, as the seed data does, to show the client putting it first. All app text is the app's own.

| File | Screen | What it shows |
|---|---|---|
| `final-01-disclaimer.png` | Disclaimer | First screen of a fresh install: not a licensed service, student project, one accept button. |
| `final-02-mode-selection.png` | Mode selection | "Имам проблем" / "Аз съм родител" cards, privacy note ("Не са нужни име, телефон или имейл"). |
| `final-03-dashboard.png` | Dashboard (Problem mode), top | Next step (highlighted), streak, risk prediction and latest badge cards. Cards without data say "Още няма данни". |
| `final-04-dashboard-bottom.png` | Dashboard, bottom | Link cards: chat, diary, education, risk assessment, mode and settings, SOS. |
| `final-05-plan-empty.png` | Action plan, no plan yet | Empty state with a single button to the questionnaire. |
| `final-06-assessment-question.png` | Risk assessment, question 1 | Progress bar, question, four options, Назад disabled. |
| `final-07-assessment-selected.png` | Risk assessment, option picked | Selected option filled and bold, Напред enabled. |
| `final-08-assessment-last-question.png` | Risk assessment, last question | Primary button reads "Изпрати". |
| `final-09-assessment-result.png` | Risk assessment, result | Level in words ("Умерен риск") plus a three-segment meter, "not a diagnosis" line, button to the plan. |
| `final-10-plan.png` | Action plan | Tasks grouped "Днес" and "По-нататък тази седмица", round check circles. |
| `final-11-diary-form.png` | Diary, empty form | Mood 1-5 and craving 0-10 segmented controls with end labels, used-today Да / Не, trigger chips, sticky "Запази" (dimmed until complete). |
| `final-12-diary-form-filled.png` | Diary, filled form | Selected cells filled and bold, values shown next to headings, chosen chips outlined. |
| `final-13-diary-saved.png` | Diary, after saving | Calm "Записано." confirmation above the save button; form reset. |
| `final-14-diary-list.png` | Diary, entry list | Cards with date, "Употреби" / "Без употреба", numeric mood and craving readings with a dot bar. |
| `final-15-chat.png` | Chat | Assistant header ("Автоматичен асистент, не човек и не специалист"), crisis-resources shortcut, history, composer. |
| `final-16-chat-reply.png` | Chat, after a message | A user bubble and a finished assistant reply. |
| `final-17-chat-streaming.png` | Chat, reply in progress | Typing indicator "Асистентът пише…" while the reply streams. |
| `final-18-chat-crisis-pointer.png` | Chat, crisis pointer | Reply with the emergency-number pointer in a highlighted card and a "Виж кризисни ресурси" button. |
| `final-19-sos.png` | SOS | Bulgarian 112 entry first, then the other resources, each with a large call button. See the known issue below. |
| `final-20-parent-dashboard.png` | Dashboard (Parent mode) | Parent assistant, safe mode, trusted contact and mode cards. |
| `final-21-contacts-empty.png` | Trusted contacts, empty | One friendly line and a hint, "Добави контакт" button. |
| `final-22-contacts-consent.png` | Trusted contact consent | What the contact is told and the location note, before the first contact is added. |
| `final-23-contact-form.png` | Trusted contact form | Name, phone, optional email and relationship, in framed fields. |
| `final-24-contact-form-filled.png` | Trusted contact form, filled | Same form with a name and number entered. |
| `final-25-contacts-list.png` | Trusted contacts, with one contact | Contact card with Редактирай / Изтрий. |
| `final-26-progress.png` | Progress ("Статистика") | 7 / 30 / 90 day segmented selector, streak, mood trend line, task completion bars. |
| `final-27-settings.png` | Settings | Mode and language in one card, three toggles in another, privacy button, about card. |
| `final-28-privacy.png` | Privacy and data | What is and is not kept, account deletion button. |
