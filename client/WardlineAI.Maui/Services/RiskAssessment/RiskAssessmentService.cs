using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.RiskAssessment;

public sealed class RiskAssessmentService(WardlineApiClient api)
{
    public async Task<IReadOnlyList<Question>> GetQuestionsAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await api.Http.GetFromJsonAsync<QuestionnaireResponse>(
            "/risk-assessment/questions", cancellationToken);

        return response?.Questions ?? [];
    }

    public async Task<SubmittedAssessmentResponse> SubmitAsync(
        SubmitAssessmentRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsJsonAsync(
            "/risk-assessment/submit", request, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await ReadAsync(response, cancellationToken);
    }

    public async Task<SubmittedAssessmentResponse> ScoreAsync(
        string assessmentId, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsync(
            $"/risk-assessment/{assessmentId}/score", content: null, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await ReadAsync(response, cancellationToken);
    }

    private static async Task<SubmittedAssessmentResponse> ReadAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadFromJsonAsync<SubmittedAssessmentResponse>(cancellationToken);

        return body?.AssessmentId is { Length: > 0 }
            ? body
            : throw new InvalidOperationException("The API did not return an assessment id.");
    }
}
