namespace WardlineAI.Maui.Services.RiskAssessment;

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

    public string Dimension { get; init; }

    public string Prompt { get; init; }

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
