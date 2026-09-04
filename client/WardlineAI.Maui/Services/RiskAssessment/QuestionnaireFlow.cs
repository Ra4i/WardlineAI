namespace WardlineAI.Maui.Services.RiskAssessment;

// The multi-step questionnaire, as logic rather than as a screen: which question
// is showing, what has been answered, whether Back and Next are available, and
// what gets posted at the end.
//
// Free of Microsoft.Maui types on purpose, like DashboardPresenter — the test
// project links it in and walks a whole questionnaire on plain net10.0, which is
// the only way any of this gets tested without a device.
//
// **In-progress state lives here and nowhere else.** There is no server-side
// draft and no local persistence: answers exist in this object until the user
// finishes, and leaving the questionnaire discards them. Resumable assessments
// are deliberately not implemented — a half-finished questionnaire about
// someone's drug use and mental state is not a thing to leave lying around, and
// the spec allows either choice as long as it is documented.
public sealed class QuestionnaireFlow
{
    private readonly List<Question> _questions;
    private readonly Dictionary<string, int> _answers = new(StringComparer.Ordinal);

    public QuestionnaireFlow(IReadOnlyList<Question> questions)
    {
        // A questionnaire with no questions has no first step, so every
        // property below would have to be written twice — once for the real
        // case and once for a state the caller should never have built. The
        // caller checks for an empty set and shows the error state instead.
        if (questions.Count == 0)
        {
            throw new ArgumentException("A questionnaire needs at least one question.", nameof(questions));
        }

        _questions = [.. questions];
    }

    public int Count => _questions.Count;

    public int CurrentIndex { get; private set; }

    public Question Current => _questions[CurrentIndex];

    // 1-based, for reading: "Въпрос 3 от 12".
    public int CurrentNumber => CurrentIndex + 1;

    // 0..1, for a ProgressBar. Counts the question being answered as done, so
    // the bar is never empty on the first step and is full on the last.
    public double Progress => (double)CurrentNumber / Count;

    public bool IsOnFirstQuestion => CurrentIndex == 0;

    public bool IsOnLastQuestion => CurrentIndex == Count - 1;

    public bool CanGoBack => !IsOnFirstQuestion;

    // Answering is required to move on: the API rejects a submission with a gap
    // in it, so letting someone skip forward would only produce a 400 at the
    // end, several questions later than the actual problem.
    public bool CanGoForward => IsAnswered(Current);

    public bool IsComplete => _questions.TrueForAll(IsAnswered);

    public int? SelectedValue => SelectedValueFor(Current);

    public int? SelectedValueFor(Question question) =>
        _answers.TryGetValue(question.Id, out var value) ? value : null;

    private bool IsAnswered(Question question) => _answers.ContainsKey(question.Id);

    // Re-answering replaces the previous choice rather than adding to it, which
    // is what makes going back and changing an answer work.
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

    // Built in the questionnaire's own order rather than the order the user
    // happened to answer in, so a submission reads the way the screen did.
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
