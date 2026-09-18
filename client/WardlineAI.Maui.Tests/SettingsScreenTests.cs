
namespace WardlineAI.Maui.Tests;

// The Settings screen's wording and field order.
//
// SettingsPage itself is XAML and needs a device, but the two things the
// product spec pins about it do not: the labels are constants, and the order is
// readable from the markup. Both are asserted here rather than eyeballed, for
// the reason ModeLabelTests gives — a reword or a mangled encoding should fail
// the build, not ship.
public class SettingsScreenTests
{
    // ---- Wording ------------------------------------------------------------

    [Theory]
    [InlineData(SettingsLabels.Title, "Настройки")]
    [InlineData(SettingsLabels.Mode, "Режим")]
    [InlineData(SettingsLabels.Language, "Език")]
    [InlineData(SettingsLabels.Notifications, "Известия")]
    [InlineData(SettingsLabels.SafeMode, "Стартирай в безопасен режим")]
    [InlineData(SettingsLabels.AppLock, "Заключване на приложението")]
    public void Every_field_label_is_the_bulgarian_wording(string actual, string expected)
    {
        Assert.Equal(expected, actual, StringComparer.Ordinal);
    }

    // The same guard ModeLabelTests uses: a mojibake build still produces
    // distinct, non-empty strings — just Latin ones.
    [Fact]
    public void Every_label_survived_the_source_file_as_cyrillic()
    {
        Assert.All(All, label => Assert.Contains(label, c => c is >= 'Ѐ' and <= 'ӿ'));
    }

    [Fact]
    public void No_label_is_left_in_english()
    {
        // The strings this screen used to carry. Named individually rather than
        // checked for "any Latin text" so the test says what regressed.
        string[] replaced =
        [
            "Settings", "Mode", "Notifications", "Start in Safe Mode", "App lock", "App Lock", "Language",
        ];

        Assert.All(All, label => Assert.DoesNotContain(label, replaced, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void Every_field_has_a_label_of_its_own()
    {
        Assert.Equal(All.Length, All.Distinct(StringComparer.Ordinal).Count());
    }

    // Failure messages are what a person reads when something goes wrong, so
    // they are held to the same standard as the labels.
    [Fact]
    public void Failure_messages_are_bulgarian_too()
    {
        string[] messages =
        [
            SettingsLabels.LoadFailed,
            SettingsLabels.SaveFailed,
            SettingsLabels.ModeChangeFailed,
            SettingsLabels.ModeSavedButScreenFailed,
            SettingsLabels.Retry,
        ];

        Assert.All(messages, message => Assert.Contains(message, c => c is >= 'Ѐ' and <= 'ӿ'));
        Assert.Equal(messages.Length, messages.Distinct(StringComparer.Ordinal).Count());
    }

    // The mode options are ModeLabels' business, not this screen's — asserted
    // here only because the spec pins them to the Settings picker specifically.
    [Fact]
    public void The_mode_picker_offers_the_three_spec_labels_unchanged()
    {
        Assert.Equal(
            ["Имам проблем", "Аз съм родител", "Приятел"],
            AppModes.All.Select(ModeLabels.For));
    }

    // ---- Field order --------------------------------------------------------

    // Mode, Language, Notifications, Safe Mode, App Lock — the product
    // requirement, read off the markup that actually decides it.
    [Fact]
    public void The_fields_are_in_the_order_the_spec_requires()
    {
        var xaml = Xaml();

        string[] fields = ["Mode", "Language", "Notifications", "SafeMode", "AppLock"];

        var positions = fields.Select(field =>
        {
            // The closing brace pins the whole binding, so "SettingsLabels.Mode}"
            // cannot match inside "SettingsLabels.SafeMode}".
            var at = xaml.IndexOf($"SettingsLabels.{field}}}", StringComparison.Ordinal);

            Assert.True(at >= 0, $"SettingsPage.xaml does not bind SettingsLabels.{field}.");

            return at;
        }).ToList();

        Assert.Equal(positions.Order(), positions);
    }

    [Fact]
    public void The_labels_are_bound_rather_than_typed_into_the_markup()
    {
        var xaml = Xaml();

        // Every label reaches the screen through SettingsLabels, so the
        // constants above are the wording rather than a second copy of it.
        Assert.All(All, label => Assert.DoesNotContain(label, xaml, StringComparison.Ordinal));
    }

    [Fact]
    public void The_screen_still_offers_a_retry_after_a_failure()
    {
        // The difference between a retryable error and a dead label. Asserted
        // on the markup because the handler behind it needs a device.
        var xaml = Xaml();

        Assert.Contains("x:Name=\"RetryButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnRetryClicked\"", xaml, StringComparison.Ordinal);
        Assert.Contains("SettingsLabels.Retry}", xaml, StringComparison.Ordinal);
    }

    // TASK-006a: the same two disclaimer statements DisclaimerPage shows once
    // are also readable here, read-only, so a returning user is not the only
    // one who never sees them again.
    [Fact]
    public void The_screen_repeats_both_disclaimer_statements_read_only()
    {
        var xaml = Xaml();

        Assert.Contains("SettingsLabels.About}", xaml, StringComparison.Ordinal);
        Assert.Contains("DisclaimerLabels.NotLicensedProvider}", xaml, StringComparison.Ordinal);
        Assert.Contains("DisclaimerLabels.StudentProject}", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void The_about_heading_is_bulgarian_and_distinct_from_the_other_fields()
    {
        Assert.Contains(SettingsLabels.About, c => c is >= 'Ѐ' and <= 'ӿ');
        Assert.DoesNotContain(SettingsLabels.About, All, StringComparer.Ordinal);
    }

    private static string[] All =>
    [
        SettingsLabels.Title,
        SettingsLabels.Mode,
        SettingsLabels.Language,
        SettingsLabels.Notifications,
        SettingsLabels.SafeMode,
        SettingsLabels.AppLock,
    ];

    // Copied next to the test assembly by the project file.
    private static string Xaml()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "SettingsPage.xaml");

        Assert.True(File.Exists(path), $"SettingsPage.xaml was not copied to {path}.");

        return File.ReadAllText(path);
    }
}
