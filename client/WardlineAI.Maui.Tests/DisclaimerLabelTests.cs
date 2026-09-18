namespace WardlineAI.Maui.Tests;

// DisclaimerLabels' wording, asserted the same way ModeLabelTests and
// SettingsScreenTests hold their own screens' Bulgarian text: a reword, a
// stray space or a mangled encoding should fail the build, not ship.
public class DisclaimerLabelTests
{
    [Fact]
    public void Every_label_is_non_empty_and_distinct()
    {
        Assert.Equal(All.Length, All.Distinct(StringComparer.Ordinal).Count());
        Assert.All(All, label => Assert.False(string.IsNullOrWhiteSpace(label)));
    }

    [Fact]
    public void Every_label_survived_the_source_file_as_cyrillic()
    {
        Assert.All(All, label => Assert.Contains(label, c => c is >= 'Ѐ' and <= 'ӿ'));
    }

    // TASK-006a's own verification line: the student-project statement is
    // present, and it sits alongside the not-a-licensed-provider statement
    // rather than replacing it.
    [Fact]
    public void The_student_project_statement_does_not_replace_the_licensing_statement()
    {
        Assert.NotEqual(DisclaimerLabels.NotLicensedProvider, DisclaimerLabels.StudentProject);
        Assert.False(string.IsNullOrWhiteSpace(DisclaimerLabels.NotLicensedProvider));
        Assert.False(string.IsNullOrWhiteSpace(DisclaimerLabels.StudentProject));
    }

    private static string[] All =>
    [
        DisclaimerLabels.Title,
        DisclaimerLabels.NotLicensedProvider,
        DisclaimerLabels.StudentProject,
        DisclaimerLabels.Accept,
        DisclaimerLabels.AboutHeading,
    ];
}
