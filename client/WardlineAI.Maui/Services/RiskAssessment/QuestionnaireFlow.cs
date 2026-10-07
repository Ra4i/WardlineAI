namespace WardlineAI.Maui.Services.RiskAssessment;

public sealed class QuestionnaireFlow
{
    private readonly List<Question> _questions;
    private readonly Dictionary<string, int> _answers = new(StringComparer.Ordinal);

    public QuestionnaireFlow(IReadOnlyList<Question> questions)
    {
        if (questions.Count == 0)
        {
            throw new ArgumentException("A questionnaire needs at least one question.", nameof(questions));
        }

        _questions = [.. questions];
    }

    public int Count => _questions.Count;

    public int CurrentIndex { get; private set; }

    public Question Current => _questions[CurrentIndex];

    public int CurrentNumber => CurrentIndex + 1;

    public double Progress => (double)CurrentNumber / Count;

    public bool IsOnFirstQuestion => CurrentIndex == 0;

    public bool IsOnLastQuestion => CurrentIndex == Count - 1;

    public bool CanGoBack => !IsOnFirstQuestion;

    public bool CanGoForward => IsAnswered(Current);

    public bool IsComplete => _questions.TrueForAll(IsAnswered);

    public int? SelectedValue => SelectedValueFor(Current);

    public int? SelectedValueFor(Question question) =>
        _answers.TryGetValue(question.Id, out var value) ? value : null;

    private bool IsAnswered(Question question) => _answers.ContainsKey(question.Id);

    public void Select(int value)
    {
        if (Current.Options.Any(option => option.Value == value))
        {
            _answers[Current.Id] = value;
        }
    }

    public bool Back()
    {
        if (!CanGoBack)
        {
            return false;
        }

        CurrentIndex--;
        return true;
    }

    public bool Forward()
    {
        if (!CanGoForward || IsOnLastQuestion)
        {
            return false;
        }

        CurrentIndex++;
        return true;
    }

    public SubmitAssessmentRequest BuildSubmission()
    {
        if (!IsComplete)
        {
            throw new InvalidOperationException("The questionnaire is not finished.");
        }

        return new SubmitAssessmentRequest(
            [.. _questions.Select(question => new SubmittedAnswer(question.Id, _answers[question.Id]))]);
    }
}
