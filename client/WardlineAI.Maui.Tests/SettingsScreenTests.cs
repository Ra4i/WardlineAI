
namespace WardlineAI.Maui.Tests;

public class SettingsScreenTests
{
    [Theory]
    [InlineData(SettingsLabels.Title, "Настройки")]
    [InlineData(SettingsLabels.Mode, "Режим")]
    [InlineData(SettingsLabels.Language, "Език")]
    [InlineData(SettingsLabels.Notifications, "Известия")]
    [InlineData(SettingsLabels.AppLock, "Заключване на приложението")]
    public void Every_field_label_is_the_bulgarian_wording(string actual, string expected)
    {
        Assert.Equal(expected, actual, StringComparer.Ordinal);
    }

    [Fact]
    public void Every_label_survived_the_source_file_as_cyrillic()
    {
        Assert.All(All, label => Assert.Contains(label, c => c is >= 'Ѐ' and <= 'ӿ'));
    }

    [Fact]
    public void No_label_is_left_in_english()
    {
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

    [Fact]
    public void The_mode_picker_offers_the_three_spec_labels_unchanged()
    {
        Assert.Equal(
            ["Имам проблем", "Аз съм родител", "Приятел"],
            AppModes.All.Select(ModeLabels.For));
    }

    // "Стартирай в безопасен режим" saved a preference nothing read, so it
    // promised behaviour the app never had. The server field stays; the toggle is gone.
    [Fact]
    public void There_is_no_start_in_safe_mode_toggle_because_nothing_acts_on_it()
    {
        var xaml = Xaml();

        Assert.DoesNotContain("SafeModeSwitch", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("OnSafeModeToggled", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Стартирай в безопасен режим", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void The_fields_are_in_the_order_the_spec_requires()
    {
        var xaml = Xaml();

        string[] fields = ["Mode", "Language", "Notifications", "AppLock"];

        var positions = fields.Select(field =>
        {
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

        Assert.All(All, label => Assert.DoesNotContain(label, xaml, StringComparison.Ordinal));
    }

    [Fact]
    public void The_screen_still_offers_a_retry_after_a_failure()
    {
        var xaml = Xaml();

        Assert.Contains("x:Name=\"RetryButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnRetryClicked\"", xaml, StringComparison.Ordinal);
        Assert.Contains("SettingsLabels.Retry}", xaml, StringComparison.Ordinal);
    }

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
        SettingsLabels.AppLock,
    ];

    private static string Xaml()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "SettingsPage.xaml");

        Assert.True(File.Exists(path), $"SettingsPage.xaml was not copied to {path}.");

        return File.ReadAllText(path);
    }
}
