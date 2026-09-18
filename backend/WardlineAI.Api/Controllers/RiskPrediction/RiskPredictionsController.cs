using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Services.RiskPrediction;

namespace WardlineAI.Api.Controllers.RiskPrediction;

// What the AI service last forecast from the caller's diary, chat and task
// history.
//
// Reads a stored row and nothing else — unlike DiaryInsightsController, this
// does not even ask for a background refresh: TASK-021 has no on-demand path
// at all, only the nightly sweep, so a forecast is only ever as fresh as the
// last time that ran. A reading that is missing or stale answers with what is
// stored now, which for a new account is an honest "not enough data yet".
[ApiController]
[Route("risk-predictions")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class RiskPredictionsController(RiskPredictionService predictions, ICurrentUser currentUser)
    : ControllerBase
{
    // Always 200, never 404 — the same reasoning as DiaryInsightsController.
    [HttpGet]
    [ProducesResponseType<RiskPredictionsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Current(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var current = await predictions.CurrentAsync(userId, cancellationToken);

        return Ok(Describe(current));
    }

    private static RiskPredictionsResponse Describe(RiskPredictions? current) =>
        current is null
            ? new RiskPredictionsResponse(
                RiskPredictionStatuses.NotEnoughData,
                [],
                entryCount: 0,

                // Zero rather than a guess at the AI service's threshold —
                // nobody has been forecast for yet, and this backend does not
                // own that number.
                minimumEntries: 0,
                generatedAt: null)
            : new RiskPredictionsResponse(
                current.Status,
                [
                    .. current.Predictions.Predictions.Select(prediction =>
                        new RiskPredictionResponse(prediction.Kind, prediction.Statement, prediction.Strategy)),
                ],
                current.EntryCount,
                current.MinimumEntries,
                current.GeneratedAt);
}
