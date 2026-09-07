using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Services.Diary;

namespace WardlineAI.Api.Controllers.Diary;

// What the AI service last noticed in the caller's diary.
//
// Reads a stored row and nothing else. Analysis is deliberately asynchronous to
// everything the diary does — a save must never wait on it, and neither must a
// screen — so this endpoint never triggers an analysis and waits for it. Where a
// reading is missing or stale it asks for one in the background and answers with
// what is stored now, which for a new account is an honest "not enough data yet".
[ApiController]
[Route("diary-insights")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class DiaryInsightsController(
    DiaryInsightsService insights,
    DiaryInsightsQueue queue,
    ICurrentUser currentUser) : ControllerBase
{
    // Always 200, never 404.
    //
    // A person with no insights has not asked for something that does not exist:
    // they have a diary too short to say anything about, which is where everyone
    // starts and is a state the screen has words for. A 404 would make the
    // commonest case look like an error.
    [HttpGet]
    [ProducesResponseType<DiaryInsightsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Current(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var current = await insights.CurrentAsync(userId, cancellationToken);

        // Fire-and-forget in the truest sense: a bounded queue write that cannot
        // block, cannot fail the request, and is not awaited for a result. If the
        // queue is full the nightly sweep picks this person up instead.
        //
        // Asked for unconditionally rather than only when the row looks stale,
        // because whether it is stale is the service's judgement — it holds the
        // interval and the entry count — and duplicating that test here would be
        // two places to change and one to forget. A refresh that is not due costs
        // the worker one count query.
        queue.Enqueue(userId);

        return Ok(Describe(current));
    }

    // A person who has never been analysed gets the same shape as everyone else,
    // with the status that says so. The client renders one thing, not two.
    private static DiaryInsightsResponse Describe(DiaryInsights? current) =>
        current is null
            ? new DiaryInsightsResponse(
                DiaryInsightStatuses.NotEnoughData,
                [],
                EntryCount: 0,

                // Zero rather than a guess at the AI service's threshold. Nobody
                // has asked it yet, and this backend does not own that number —
                // inventing one here would be a promise about how much more
                // diary is needed that nothing has actually made.
                MinimumEntries: 0,
                GeneratedAt: null)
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
