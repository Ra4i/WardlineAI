using WardlineAI.Api.Entities.Profile;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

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

    [Fact]
    public void The_llms_own_reply_is_preserved_alongside_the_pointer()
    {
        var reply = CrisisSafety.EnsureCrisisPointer("Чувам те и не си сам.", crisisDetected: true, UserMode.Problem);

        Assert.StartsWith("Чувам те и не си сам.", reply, StringComparison.Ordinal);
        Assert.Contains("112", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_reply_still_yields_the_pointer_alone()
    {
        var reply = CrisisSafety.EnsureCrisisPointer(string.Empty, crisisDetected: true, UserMode.Problem);

        Assert.Equal(CrisisSafety.PsychologistPointer, reply);
    }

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
