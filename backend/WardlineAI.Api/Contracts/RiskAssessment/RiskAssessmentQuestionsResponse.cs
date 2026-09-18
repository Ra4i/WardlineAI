namespace WardlineAI.Api.Contracts.RiskAssessment;

// The questionnaire as the client renders it. The client holds no copy of the
// wording, so editing the bank in the database changes the app without shipping
// a new build — which is the whole point of storing it as data.
public sealed class RiskAssessmentQuestionsResponse : IEquatable<RiskAssessmentQuestionsResponse>
{
    // What a submission for this set must satisfy: every one of these ids, and
    // nothing else. Sent so the client can validate before it posts rather than
    // discovering a gap in a 400.
    public IReadOnlyList<QuestionResponse> Questions { get; init; }

    public RiskAssessmentQuestionsResponse(IReadOnlyList<QuestionResponse> questions)
    {
        Questions = questions;
    }

    public bool Equals(RiskAssessmentQuestionsResponse? other) =>
        other is not null
        && EqualityComparer<IReadOnlyList<QuestionResponse>>.Default.Equals(Questions, other.Questions);

    public override bool Equals(object? obj) => Equals(obj as RiskAssessmentQuestionsResponse);

    public override int GetHashCode() => HashCode.Combine(Questions);

    public override string ToString() => $"RiskAssessmentQuestionsResponse {{ Questions = {Questions} }}";

    public static bool operator ==(RiskAssessmentQuestionsResponse? left, RiskAssessmentQuestionsResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskAssessmentQuestionsResponse? left, RiskAssessmentQuestionsResponse? right) => !(left == right);
}

public sealed class QuestionResponse : IEquatable<QuestionResponse>
{
    public string Id { get; init; }
    public string Dimension { get; init; }
    public string Prompt { get; init; }
    public string Kind { get; init; }
    public IReadOnlyList<QuestionOptionResponse> Options { get; init; }

    public QuestionResponse(string id, string dimension, string prompt, string kind, IReadOnlyList<QuestionOptionResponse> options)
    {
        Id = id;
        Dimension = dimension;
        Prompt = prompt;
        Kind = kind;
        Options = options;
    }

    public bool Equals(QuestionResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Id, other.Id)
        && EqualityComparer<string>.Default.Equals(Dimension, other.Dimension)
        && EqualityComparer<string>.Default.Equals(Prompt, other.Prompt)
        && EqualityComparer<string>.Default.Equals(Kind, other.Kind)
        && EqualityComparer<IReadOnlyList<QuestionOptionResponse>>.Default.Equals(Options, other.Options);

    public override bool Equals(object? obj) => Equals(obj as QuestionResponse);

    public override int GetHashCode() => HashCode.Combine(Id, Dimension, Prompt, Kind, Options);

    public override string ToString() =>
        $"QuestionResponse {{ Id = {Id}, Dimension = {Dimension}, Prompt = {Prompt}, Kind = {Kind}, Options = {Options} }}";

    public static bool operator ==(QuestionResponse? left, QuestionResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(QuestionResponse? left, QuestionResponse? right) => !(left == right);
}

public sealed class QuestionOptionResponse : IEquatable<QuestionOptionResponse>
{
    public int Value { get; init; }
    public string Label { get; init; }

    public QuestionOptionResponse(int value, string label)
    {
        Value = value;
        Label = label;
    }

    public bool Equals(QuestionOptionResponse? other) =>
        other is not null
        && EqualityComparer<int>.Default.Equals(Value, other.Value)
        && EqualityComparer<string>.Default.Equals(Label, other.Label);

    public override bool Equals(object? obj) => Equals(obj as QuestionOptionResponse);

    public override int GetHashCode() => HashCode.Combine(Value, Label);

    public override string ToString() => $"QuestionOptionResponse {{ Value = {Value}, Label = {Label} }}";

    public static bool operator ==(QuestionOptionResponse? left, QuestionOptionResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(QuestionOptionResponse? left, QuestionOptionResponse? right) => !(left == right);
}
