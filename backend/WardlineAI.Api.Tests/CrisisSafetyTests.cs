using WardlineAI.Api.Entities.Profile;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

// TASK-019's hard rule, tested independent of any LLM or network call: a
// reply CrisisKeywords flags as crisis-risk always carries a pointer to 112,
// whatever the reply otherwise said. Ported from the guarantee ai-service's
// former crisis_support/parent_crisis flow nodes made structurally, now
// enforced here — see CrisisSafety's own header for why appending
// unconditionally, rather than checking whether the reply already mentions
// something like it, is the version of this rule that cannot be talked out
// of running.
public class CrisisSafetyTests
{
    [Fact]
    public void An_ordinary_reply_is_returned_unchanged()
    {
        var reply = CrisisSafety.EnsureCrisisPointer("Радвам се да го чуя.", crisisDetected: false, UserMode.Problem);

        Assert.Equal("Радвам се да го чуя.", reply);
    }

    [Theory]
    [InlineData(UserMode.Problem)]
    [InlineData(UserMode.Parent)]
    [InlineData(UserMode.Friend)]
    public void A_crisis_reply_always_names_the_emergency_number(UserMode mode)
    {
        var reply = CrisisSafety.EnsureCrisisPointer("Чувам те.", crisisDetected: true, mode);

        Assert.Contains("112", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void A_crisis_reply_always_offers_a_way_to_continue()
    {
        var reply = CrisisSafety.EnsureCrisisPointer("Чувам те.", crisisDetected: true, UserMode.Problem);

        Assert.Contains("продължим да говорим", reply, StringComparison.Ordinal);
    }

    // The original text is not discarded — the pointer is appended to it,
    // not swapped in for it.
    [Fact]
    public void The_llms_own_reply_is_preserved_alongside_the_pointer()
    {
        var reply = CrisisSafety.EnsureCrisisPointer("Чувам те и не си сам.", crisisDetected: true, UserMode.Problem);

        Assert.StartsWith("Чувам те и не си сам.", reply, StringComparison.Ordinal);
        Assert.Contains("112", reply, StringComparison.Ordinal);
    }

    // The safety net: even with nothing from the LLM at all (it could not be
    // reached), the pointer alone is still a usable, complete reply.
    [Fact]
    public void An_empty_reply_still_yields_the_pointer_alone()
    {
        var reply = CrisisSafety.EnsureCrisisPointer(string.Empty, crisisDetected: true, UserMode.Problem);

        Assert.Equal(CrisisSafety.PsychologistPointer, reply);
    }

    // Deliberately different wording for a parent, addressed to them about
    // their child rather than to the at-risk person themselves.
    [Fact]
    public void The_parent_pointer_differs_from_the_psychologist_pointer()
    {
        Assert.NotEqual(CrisisSafety.PointerFor(UserMode.Parent), CrisisSafety.PointerFor(UserMode.Problem));
    }

    [Theory]
    [InlineData(UserMode.Problem)]
    [InlineData(UserMode.Friend)]
    [InlineData(null)]
    public void Every_mode_but_parent_gets_the_psychologist_pointer(UserMode? mode)
    {
        Assert.Equal(CrisisSafety.PsychologistPointer, CrisisSafety.PointerFor(mode));
    }

    [Fact]
    public void Parent_mode_gets_the_parent_pointer_naming_the_child()
    {
        Assert.Equal(CrisisSafety.ParentPointer, CrisisSafety.PointerFor(UserMode.Parent));
        Assert.Contains("детето", CrisisSafety.ParentPointer, StringComparison.Ordinal);
    }
}
