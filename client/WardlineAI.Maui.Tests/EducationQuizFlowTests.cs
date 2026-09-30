using System.Text.Json;

namespace WardlineAI.Maui.Tests;

public class EducationQuizFlowTests
{
    [Fact]
    public void A_flow_starts_on_the_first_question_unanswered()
    {
        var flow = Flow();

        Assert.Equal(0, flow.CurrentIndex);
        Assert.Equal(1, flow.CurrentNumber);
        Assert.True(flow.IsOnFirstQuestion);
        Assert.False(flow.IsOnLastQuestion);
        Assert.Null(flow.SelectedOptionIndex);
    }

    [Fact]
    public void An_empty_quiz_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new EducationQuizFlow([]));
    }

    [Fact]
    public void An_unanswered_question_blocks_moving_on()
    {
        var flow = Flow();

        Assert.False(flow.CanGoForward);
        Assert.False(flow.Forward());
        Assert.Equal(0, flow.CurrentIndex);

        flow.Select(0);

        Assert.True(flow.CanGoForward);
        Assert.True(flow.Forward());
        Assert.Equal(1, flow.CurrentIndex);
    }

    [Fact]
    public void The_first_question_has_nothing_to_go_back_to()
    {
        var flow = Flow();

        Assert.False(flow.CanGoBack);
        Assert.False(flow.Back());
        Assert.Equal(0, flow.CurrentIndex);
    }

    [Fact]
    public void Re_answering_a_question_replaces_the_previous_choice()
    {
        var flow = Flow();

        flow.Select(1);
        Assert.Equal(1, flow.SelectedOptionIndex);

        flow.Select(0);
        Assert.Equal(0, flow.SelectedOptionIndex);
    }

    [Fact]
    public void An_out_of_range_selection_is_ignored()
    {
        var flow = Flow();

        flow.Select(99);

        Assert.Null(flow.SelectedOptionIndex);
        Assert.False(flow.CanGoForward);
    }

    [Fact]
    public void Is_complete_only_once_every_question_is_answered()
    {
        var flow = Flow();

        Assert.False(flow.IsComplete);

        flow.Select(0);
        flow.Forward();
        Assert.False(flow.IsComplete);

        flow.Select(1);
        Assert.True(flow.IsComplete);
    }

    [Fact]
    public void Correct_count_matches_only_the_right_answers()
    {
        var flow = Flow();

        flow.Select(0);
        flow.Forward();
        flow.Select(0);

        Assert.Equal(1, flow.CorrectCount());
    }

    [Fact]
    public void An_untouched_quiz_has_a_zero_score()
    {
        var flow = Flow();

        Assert.Equal(0, flow.CorrectCount());
    }

    [Fact]
    public void A_perfect_run_scores_every_question()
    {
        var flow = Flow();

        flow.Select(0);
        flow.Forward();
        flow.Select(1);

        Assert.Equal(2, flow.CorrectCount());
    }

    [Fact]
    public void Parses_every_well_formed_question_from_the_bodys_json()
    {
        using var document = JsonDocument.Parse(
            """{"questions":[{"prompt":"P1","options":["A","B"],"correctIndex":0}]}""");

        var questions = EducationQuizQuestion.ParseAll(document.RootElement);

        Assert.Single(questions);
        Assert.Equal("P1", questions[0].Prompt);
        Assert.Equal(["A", "B"], questions[0].Options);
        Assert.Equal(0, questions[0].CorrectIndex);
    }

    [Fact]
    public void A_missing_questions_property_parses_as_empty_rather_than_throwing()
    {
        using var document = JsonDocument.Parse("""{"somethingElse":true}""");

        var questions = EducationQuizQuestion.ParseAll(document.RootElement);

        Assert.Empty(questions);
    }

    [Fact]
    public void A_malformed_question_is_skipped_rather_than_failing_the_whole_quiz()
    {
        using var document = JsonDocument.Parse(
            """
            {"questions":[
                {"prompt":"Missing options and correctIndex"},
                {"prompt":"Good one","options":["A","B"],"correctIndex":1}
            ]}
            """);

        var questions = EducationQuizQuestion.ParseAll(document.RootElement);

        Assert.Single(questions);
        Assert.Equal("Good one", questions[0].Prompt);
    }

    private static EducationQuizFlow Flow() => new(
    [
        new EducationQuizQuestion("Q1", ["A", "B"], 0),
        new EducationQuizQuestion("Q2", ["A", "B"], 1),
    ]);
}
