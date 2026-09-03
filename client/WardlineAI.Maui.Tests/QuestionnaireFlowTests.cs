using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// The multi-step questionnaire as logic: stepping, the progress indicator, back
// navigation, and what a finished run posts. The page draws this and adds
// nothing to it, so everything worth asserting about the flow is here.
public class QuestionnaireFlowTests
{
    [Fact]
    public void A_flow_starts_on_the_first_question()
    {
        var flow = Flow();

        Assert.Equal(0, flow.CurrentIndex);
        Assert.Equal(1, flow.CurrentNumber);
        Assert.Equal("q1", flow.Current.Id);
        Assert.True(flow.IsOnFirstQuestion);
        Assert.False(flow.IsOnLastQuestion);
    }

    // An empty bank has no first step. The caller shows the error state rather
    // than a questionnaire with nothing on it.
    [Fact]
    public void An_empty_questionnaire_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new QuestionnaireFlow([]));
    }

    [Fact]
    public void The_progress_indicator_runs_from_the_first_step_to_full()
    {
        var flow = Flow();

        // Never empty on the first question: the step being answered counts.
        Assert.Equal(1d / 3d, flow.Progress, 6);

        Answer(flow, 0);
        Assert.Equal(2d / 3d, flow.Progress, 6);

        Answer(flow, 0);
        Assert.Equal(1d, flow.Progress, 6);
        Assert.True(flow.IsOnLastQuestion);
    }

    [Fact]
    public void The_step_counter_reads_as_the_screen_shows_it()
    {
        var flow = Flow();
        Answer(flow, 0);

        Assert.Equal(2, flow.CurrentNumber);
        Assert.Equal(3, flow.Count);
    }

    // The rule the Next button enforces: the API rejects a submission with a
    // gap, so a skip would only surface as a 400 several questions later.
    [Fact]
    public void An_unanswered_question_blocks_moving_on()
    {
        var flow = Flow();

        Assert.False(flow.CanGoForward);
        Assert.False(flow.Forward());
        Assert.Equal(0, flow.CurrentIndex);

        flow.Select(1);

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
    public void Back_returns_to_the_previous_question_with_its_answer_showing()
    {
        var flow = Flow();
        flow.Select(2);
        flow.Forward();

        Assert.True(flow.Back());
        Assert.Equal("q1", flow.Current.Id);
        Assert.Equal(2, flow.SelectedValue);
    }

    // What back-navigation is for: changing an answer already given, and having
    // the change be the one that gets submitted.
    [Fact]
    public void An_answer_changed_after_going_back_replaces_the_first_one()
    {
        var flow = Flow();
        flow.Select(0);
        flow.Forward();
        flow.Back();
        flow.Select(2);

        Assert.Equal(2, flow.SelectedValue);

        // Forward without re-answering q1, so what reaches the submission is
        // the changed answer rather than a fresh one.
        flow.Forward();
        Answer(flow, 0);
        flow.Select(0);

        var answer = Assert.Single(flow.BuildSubmission().Answers, a => a.QuestionId == "q1");
        Assert.Equal(2, answer.Value);
    }

    [Fact]
    public void An_unanswered_question_has_no_selection()
    {
        var flow = Flow();

        Assert.Null(flow.SelectedValue);

        flow.Select(1);

        Assert.Equal(1, flow.SelectedValue);
    }

    // Nothing on the screen can produce a value the question does not offer, but
    // the flow refuses one anyway rather than storing an answer the API would
    // reject at the end of the run.
    [Fact]
    public void A_value_the_question_does_not_offer_is_ignored()
    {
        var flow = Flow();

        flow.Select(99);

        Assert.Null(flow.SelectedValue);
        Assert.False(flow.CanGoForward);
    }

    [Fact]
    public void The_last_question_has_nowhere_further_to_go()
    {
        var flow = Flow();
        Answer(flow, 0);
        Answer(flow, 0);
        flow.Select(1);

        Assert.True(flow.IsOnLastQuestion);
        Assert.False(flow.Forward());
        Assert.Equal(2, flow.CurrentIndex);
    }

    [Fact]
    public void A_run_is_complete_only_when_every_question_is_answered()
    {
        var flow = Flow();

        Answer(flow, 0);
        Answer(flow, 1);

        Assert.False(flow.IsComplete);

        flow.Select(1);

        Assert.True(flow.IsComplete);
    }

    // Answering out of order — forward, back, change — still submits one answer
    // per question in the questionnaire's own order.
    [Fact]
    public void A_submission_carries_every_answer_in_the_questionnaires_order()
    {
        var flow = Flow();
        Answer(flow, 2);
        Answer(flow, 1);
        flow.Select(1);

        var submission = flow.BuildSubmission();

        Assert.Equal(["q1", "q2", "q3"], submission.Answers.Select(answer => answer.QuestionId));
        Assert.Equal([2, 1, 1], submission.Answers.Select(answer => answer.Value));
    }

    [Fact]
    public void An_unfinished_questionnaire_cannot_be_submitted()
    {
        var flow = Flow();
        flow.Select(1);

        Assert.Throws<InvalidOperationException>(() => flow.BuildSubmission());
    }

    // The client does not label its own answers: the API looks the dimension up
    // from the bank, because a client that could label them could mislabel them.
    [Fact]
    public void A_submission_does_not_claim_what_an_answer_measures()
    {
        var flow = Flow();
        Answer(flow, 0);
        Answer(flow, 0);
        flow.Select(0);

        var properties = typeof(SubmittedAnswer).GetProperties().Select(property => property.Name);

        Assert.DoesNotContain("Dimension", properties);
    }

    // The client holds no copy of the questionnaire, so a bank it has never seen
    // before walks exactly the same.
    [Fact]
    public void A_questionnaire_the_client_has_never_seen_walks_the_same()
    {
        var flow = new QuestionnaireFlow(
        [
            new Question("new-1", "school_problems", "Нов въпрос?", "choice",
                [new QuestionOption(7, "Да"), new QuestionOption(9, "Не")]),
        ]);

        Assert.Equal(1, flow.Count);
        Assert.True(flow.IsOnLastQuestion);

        flow.Select(9);

        Assert.True(flow.IsComplete);
        Assert.Equal(9, Assert.Single(flow.BuildSubmission().Answers).Value);
    }

    private static QuestionnaireFlow Flow() => new(
    [
        new Question("q1", "substance_use_frequency", "Колко често?", "scale",
            [new QuestionOption(0, "Никога"), new QuestionOption(1, "Рядко"), new QuestionOption(2, "Често")]),
        new Question("q2", "mental_state", "Как се чувстваш?", "scale",
            [new QuestionOption(0, "Добре"), new QuestionOption(1, "Тежко")]),
        new Question("q3", "depressive_symptoms", "Тъжно ли ти е?", "choice",
            [new QuestionOption(0, "Не"), new QuestionOption(1, "Да")]),
    ]);

    private static void Answer(QuestionnaireFlow flow, int value)
    {
        flow.Select(value);
        flow.Forward();
    }
}
