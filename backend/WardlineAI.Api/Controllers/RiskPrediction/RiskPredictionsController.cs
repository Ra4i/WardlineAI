using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Services.RiskPrediction;

namespace WardlineAI.Api.Controllers.RiskPrediction;

[ApiController]
[Route("risk-predictions")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class RiskPredictionsController(RiskPredictionService predictions, ICurrentUser currentUser)
    : ControllerBase
{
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
                prediction: null,
                confidence: null,
                strategy: null,
                daysProvided: 0,

                minimumDays: 0,
                generatedAt: null)
            : new RiskPredictionsResponse(
                current.Status,
                current.Prediction,
                current.Confidence,
                current.Strategy,
                current.DaysProvided,
                current.MinimumDays,
                current.GeneratedAt);
}
