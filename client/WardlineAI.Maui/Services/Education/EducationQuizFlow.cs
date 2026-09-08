namespace WardlineAI.Maui.Services.Education;

// A quiz, as logic rather than as a screen — the same split QuestionnaireFlow
// makes for the risk questionnaire, and free of Microsoft.Maui types for the
// same reason: the test project links it in and walks a whole quiz on plain
// net10.0, which is the only way any of this gets tested without a device.
public sealed class EducationQuizFlow
{
    private readonly List<EducationQuizQuestion> _questions;
    private readonly Dictionary<int, int> _answers = [];

    public EducationQuizFlow(IReadOnlyList<EducationQuizQuestion> questions)
    {
        if (questions.Count == 0)
        {
            throw new ArgumentException("A quiz needs at least one question.", nameof(questions));
        }

        _questions = [.. questions];
    }

    public int Count => _questions.Count;

    public int CurrentIndex { get; private set; }

    public EducationQuizQuestion Current => _questions[CurrentIndex];

    // 1-based, for reading: "Стъпка 2 от 5".
    public int CurrentNumber => CurrentIndex + 1;

    public bool IsOnFirstQuestion => CurrentIndex == 0;

    public bool IsOnLastQuestion => CurrentIndex == Count - 1;

    public bool CanGoBack => !IsOnFirstQuestion;

    // Answering is required to move on — the same rule QuestionnaireFlow
    // follows, for the same reason: a quiz whose forward button works before
    // an answer is picked is a quiz that can be finished without taking it.
    public bool CanGoForward => IsAnswered(CurrentIndex);

    public bool IsComplete => Enumerable.Range(0, Count).All(IsAnswered);

    public int? SelectedOptionIndex => _answers.TryGetValue(CurrentIndex, out var value) ? value : null;

    private bool IsAnswered(int index) => _answers.ContainsKey(index);

    // Re-answering replaces the previous choice, the same as QuestionnaireFlow
    // — what makes going back and changing an answer work, and what keeps a
    // mis-tap from being permanent.
    public void Select(int optionIndex)
    {
        if (optionIndex >= 0 && optionIndex < Current.Options.Count)
        {
            _answers[CurrentIndex] = optionIndex;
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

    // How many answers matched their question's correct option. Callable
    // before the quiz is finished for a running count, though the viewer
    // only shows it once IsComplete.
    public int CorrectCount() =>
        _answers.Count(answer => _questions[answer.Key].CorrectIndex == answer.Value);
}
