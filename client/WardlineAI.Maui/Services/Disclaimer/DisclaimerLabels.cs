namespace WardlineAI.Maui.Services.Disclaimer;

// DisclaimerPage's wording, in Bulgarian like the rest of the UI. Same
// arrangement as PrivacyLabels and SettingsLabels: one source, bound from
// the page with x:Static or built straight into the page's own code, and
// asserted by a test without a device.
//
// The two statements below are deliberately separate constants rather than
// one paragraph: TASK-006a adds StudentProject alongside NotLicensedProvider
// rather than replacing it, and Settings shows both under one "About"
// heading with the same single acceptance already covering both.
public static class DisclaimerLabels
{
    public const string Title = "Преди да продължиш";

    public const string NotLicensedProvider =
        "WardlineAI не е лицензирана здравна или психологическа услуга. Не "
        + "поставя диагнози, не лекува и не замества преглед, консултация или "
        + "лечение от лекар, психолог, психиатър или друг лицензиран "
        + "специалист. При спешност се обади на 112 или потърси лицензиран "
        + "специалист незабавно.";

    // TASK-006a: added alongside NotLicensedProvider above, not instead of
    // it — one acceptance on DisclaimerPage covers both statements, and both
    // appear together again, read-only, in Settings.
    public const string StudentProject =
        "WardlineAI е студентски проект, създаден за образователни цели и за "
        + "портфолио. Не е търговски продукт, не се управлява от лицензирана "
        + "организация и не е преминал клиничен преглед.";

    public const string Accept = "Разбирам и приемам";

    // Settings' own heading for the section that repeats both statements
    // above — not a third statement, just where an existing user can read
    // them again after the one-time screen.
    public const string AboutHeading = "За приложението";
}
