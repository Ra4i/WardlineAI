namespace WardlineAI.Maui.Services.Education;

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

    public int CurrentNumber => CurrentIndex + 1;

    public bool IsOnFirstQuestion => CurrentIndex == 0;

    public bool IsOnLastQuestion => CurrentIndex == Count - 1;

    public bool CanGoBack => !IsOnFirstQuestion;

    public bool CanGoForward => IsAnswered(CurrentIndex);

    public bool IsComplete => Enumerable.Range(0, Count).All(IsAnswered);

    public int? SelectedOptionIndex => _answers.TryGetValue(CurrentIndex, out var value) ? value : null;

    private bool IsAnswered(int index) => _answers.ContainsKey(index);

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

    public int CorrectCount() =>
        _answers.Count(answer => _questions[answer.Key].CorrectIndex == answer.Value);
}
