using System.Net.Http.Json;

namespace WardlineAI.Maui.Services;

// The two calls the questionnaire makes. Same arrangement as ProfileService:
// requests go through WardlineApiClient, so the session token is attached by the
// pipeline and nothing here touches it.
public sealed class RiskAssessmentService(WardlineApiClient api)
{
    public async Task<IReadOnlyList<Question>> GetQuestionsAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await api.Http.GetFromJsonAsync<QuestionnaireResponse>(
            "/risk-assessment/questions", cancellationToken);

        // An empty questionnaire is not something to render as a page with no
        // questions on it — the caller turns this into the error state.
        return response?.Questions ?? [];
    }

    // Everything at once, at the end. Returns the created assessment's id.
    public async Task<string> SubmitAsync(
        SubmitAssessmentRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsJsonAsync(
            "/risk-assessment/submit", request, cancellationToken);

        response.EnsureSuccessStatusCode();

        var submitted = await response.Content.ReadFromJsonAsync<SubmittedAssessmentResponse>(cancellationToken);

        return submitted?.AssessmentId
            ?? throw new InvalidOperationException("The API did not return an assessment id.");
    }
}
