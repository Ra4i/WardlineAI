using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Services.Diary;

namespace WardlineAI.Api.Controllers.Diary;

[ApiController]
[Route("diary-insights")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class DiaryInsightsController(
    DiaryInsightsService insights,
    DiaryInsightsQueue queue,
    ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<DiaryInsightsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Current(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var current = await insights.CurrentAsync(userId, cancellationToken);

        queue.Enqueue(userId);

        return Ok(Describe(current));
    }

    private static DiaryInsightsResponse Describe(DiaryInsights? current) =>
        current is null
            ? new DiaryInsightsResponse(
                DiaryInsightStatuses.NotEnoughData,
                [],
                entryCount: 0,

                minimumEntries: DiaryInsightsAnalyzer.MinimumEntries,
                generatedAt: null)
            : new DiaryInsightsResponse(
                current.Status,
                [
                    .. current.Insights.Insights.Select(insight =>
                        new DiaryInsightResponse(insight.Kind, insight.Statement, insight.Strategy)),
                ],
                current.EntryCount,
                current.MinimumEntries,
                current.GeneratedAt);
}
