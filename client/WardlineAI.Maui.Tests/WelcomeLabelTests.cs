using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

public class WelcomeLabelTests
{
    [Fact]
    public void Anonymity_line_names_what_is_not_needed()
    {
        Assert.Contains("име", WelcomeLabels.Anonymity);
        Assert.Contains("телефон", WelcomeLabels.Anonymity);
        Assert.Contains("имейл", WelcomeLabels.Anonymity);
    }

    [Fact]
    public void Parent_description_uses_formal_address_and_problem_description_informal()
    {
        Assert.Contains("Вас", WelcomeLabels.ParentDescription);
        Assert.Contains("те ", WelcomeLabels.ProblemDescription);
    }

    [Fact]
    public void Retry_label_is_unchanged()
    {
        Assert.Equal("Опитай отново", WelcomeLabels.Retry);
    }
}
