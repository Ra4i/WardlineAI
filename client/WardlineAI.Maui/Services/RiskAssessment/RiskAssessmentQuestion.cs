namespace WardlineAI.Maui.Services.RiskAssessment;

// Mirrors the API's risk-assessment contracts.
//
// There is deliberately no copy of the questionnaire in the client — not the
// wording, not the options, not even how many questions there are. All of it
// arrives from GET /risk-assessment/questions, which is what lets the question
// bank be edited in the database without shipping a new build.

public sealed class QuestionnaireResponse : IEquatable<QuestionnaireResponse>
{
    public IReadOnlyList<Question> Questions { get; init; }

    public QuestionnaireResponse(IReadOnlyList<Question> questions)
    {
        Questions = questions;
    }

    public bool Equals(QuestionnaireResponse? other) =>
        other is not null
        && EqualityComparer<IReadOnlyList<Question>>.Default.Equals(Questions, other.Questions);

    public override bool Equals(object? obj) => Equals(obj as QuestionnaireResponse);

    public override int GetHashCode() => HashCode.Combine(Questions);

    public override string ToString() => $"QuestionnaireResponse {{ Questions = {Questions} }}";

    public static bool operator ==(QuestionnaireResponse? left, QuestionnaireResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(QuestionnaireResponse? left, QuestionnaireResponse? right) => !(left == right);
}

public sealed class Question : IEquatable<Question>
{
    public string Id { get; init; }

    // Carried through but never interpreted here: scoring is the AI service's
    // job. The client shows the question and sends back the chosen value.
    public string Dimension { get; init; }

    public string Prompt { get; init; }

    // "scale" or "choice". Both are answered by picking one option, so both
    // render the same way today; the field exists so a later kind that needs
    // different chrome does not need a contract change.
    public string Kind { get; init; }

    public IReadOnlyList<QuestionOption> Options { get; init; }

    public Question(string id, string dimension, string prompt, string kind, IReadOnlyList<QuestionOption> options)
    {
        Id = id;
        Dimension = dimension;
        Prompt = prompt;
        Kind = kind;
        Options = options;
    }

    public bool Equals(Question? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Id, other.Id)
        && EqualityComparer<string>.Default.Equals(Dimension, other.Dimension)
        && EqualityComparer<string>.Default.Equals(Prompt, other.Prompt)
        && EqualityComparer<string>.Default.Equals(Kind, other.Kind)
        && EqualityComparer<IReadOnlyList<QuestionOption>>.Default.Equals(Options, other.Options);

    public override bool Equals(object? obj) => Equals(obj as Question);

    public override int GetHashCode() => HashCode.Combine(Id, Dimension, Prompt, Kind, Options);

    public override string ToString() =>
        $"Question {{ Id = {Id}, Dimension = {Dimension}, Prompt = {Prompt}, Kind = {Kind}, Options = {Options} }}";

    public static bool operator ==(Question? left, Question? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(Question? left, Question? right) => !(left == right);
}

public sealed class QuestionOption : IEquatable<QuestionOption>
{
    public int Value { get; init; }
    public string Label { get; init; }

    public QuestionOption(int value, string label)
    {
        Value = value;
        Label = label;
    }

    public bool Equals(QuestionOption? other) =>
        other is not null
        && EqualityComparer<int>.Default.Equals(Value, other.Value)
        && EqualityComparer<string>.Default.Equals(Label, other.Label);

    public override bool Equals(object? obj) => Equals(obj as QuestionOption);

    public override int GetHashCode() => HashCode.Combine(Value, Label);

    public override string ToString() => $"QuestionOption {{ Value = {Value}, Label = {Label} }}";

    public static bool operator ==(QuestionOption? left, QuestionOption? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(QuestionOption? left, QuestionOption? right) => !(left == right);
}

// The whole questionnaire, posted once. Note what is absent: the dimension.
// The API looks that up from the bank rather than trusting what a client claims
// its own answer measures.
public sealed class SubmitAssessmentRequest : IEquatable<SubmitAssessmentRequest>
{
    public IReadOnlyList<SubmittedAnswer> Answers { get; init; }

    public SubmitAssessmentRequest(IReadOnlyList<SubmittedAnswer> answers)
    {
        Answers = answers;
    }

    public bool Equals(SubmitAssessmentRequest? other) =>
        other is not null
        && EqualityComparer<IReadOnlyList<SubmittedAnswer>>.Default.Equals(Answers, other.Answers);

    public override bool Equals(object? obj) => Equals(obj as SubmitAssessmentRequest);

    public override int GetHashCode() => HashCode.Combine(Answers);

    public override string ToString() => $"SubmitAssessmentRequest {{ Answers = {Answers} }}";

    public static bool operator ==(SubmitAssessmentRequest? left, SubmitAssessmentRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(SubmitAssessmentRequest? left, SubmitAssessmentRequest? right) => !(left == right);
}

public sealed class SubmittedAnswer : IEquatable<SubmittedAnswer>
{
    public string QuestionId { get; init; }
    public int Value { get; init; }

    public SubmittedAnswer(string questionId, int value)
    {
        QuestionId = questionId;
        Value = value;
    }

    public bool Equals(SubmittedAnswer? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(QuestionId, other.QuestionId)
        && EqualityComparer<int>.Default.Equals(Value, other.Value);

    public override bool Equals(object? obj) => Equals(obj as SubmittedAnswer);

    public override int GetHashCode() => HashCode.Combine(QuestionId, Value);

    public override string ToString() => $"SubmittedAnswer {{ QuestionId = {QuestionId}, Value = {Value} }}";

    public static bool operator ==(SubmittedAnswer? left, SubmittedAnswer? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(SubmittedAnswer? left, SubmittedAnswer? right) => !(left == right);
}

// What came back from a submission, or from a retry of its scoring.
//
// Scored is what the page branches on rather than testing Score for null: "not
// scored yet" is a state the user is shown and can retry from, and inferring it
// from an absent field would make a parsing change look like a pending score.
public sealed class SubmittedAssessmentResponse : IEquatable<SubmittedAssessmentResponse>
{
    public string AssessmentId { get; init; }
    public bool Scored { get; init; }
    public int? Score { get; init; }
    public string? Level { get; init; }

    public SubmittedAssessmentResponse(string assessmentId, bool scored, int? score, string? level)
    {
        AssessmentId = assessmentId;
        Scored = scored;
        Score = score;
        Level = level;
    }

    public bool Equals(SubmittedAssessmentResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(AssessmentId, other.AssessmentId)
        && EqualityComparer<bool>.Default.Equals(Scored, other.Scored)
        && EqualityComparer<int?>.Default.Equals(Score, other.Score)
        && EqualityComparer<string?>.Default.Equals(Level, other.Level);

    public override bool Equals(object? obj) => Equals(obj as SubmittedAssessmentResponse);

    public override int GetHashCode() => HashCode.Combine(AssessmentId, Scored, Score, Level);

    public override string ToString() =>
        $"SubmittedAssessmentResponse {{ AssessmentId = {AssessmentId}, Scored = {Scored}, Score = {Score}, Level = {Level} }}";

    public static bool operator ==(SubmittedAssessmentResponse? left, SubmittedAssessmentResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(SubmittedAssessmentResponse? left, SubmittedAssessmentResponse? right) => !(left == right);
}

// The three levels the AI service can return. Spelled here only so the page can
// put a Bulgarian word on one — nothing in the client decides what a level
// means, and an unrecognised one is shown as "not ready" rather than guessed at.
public static class RiskLevels
{
    public const string Low = "low";
    public const string Moderate = "moderate";
    public const string High = "high";

    public static string? LabelFor(string? level) => level switch
    {
        Low => "Нисък риск",
        Moderate => "Умерен риск",
        High => "Висок риск",
        _ => null,
    };
}
