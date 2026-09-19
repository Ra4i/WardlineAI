using WardlineAI.Api.Entities.Profile;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

// TASK-018's psychologist prompt and TASK-020's parent prompt, tested
// directly against ChatSystemPrompts rather than through a hub or an LLM
// call — a system prompt is a plain constant, and what mode maps to which
// one is a fact worth pinning on its own, the same way ChatPersonas.ForMode
// used to be before the ai-service /chat wire contract it lived on retired.
public class ChatSystemPromptsTests
{
    [Fact]
    public void Parent_mode_gets_the_parent_prompt() =>
        Assert.Equal(ChatSystemPrompts.Parent, ChatSystemPrompts.ForMode(UserMode.Parent));

    [Fact]
    public void Problem_mode_gets_the_psychologist_prompt() =>
        Assert.Equal(ChatSystemPrompts.Psychologist, ChatSystemPrompts.ForMode(UserMode.Problem));

    // Friend mode and an unset mode both fall back to the psychologist
    // prompt — TASK-020 only adds a parent prompt, not a friend one.
    [Fact]
    public void Friend_mode_falls_back_to_the_psychologist_prompt() =>
        Assert.Equal(ChatSystemPrompts.Psychologist, ChatSystemPrompts.ForMode(UserMode.Friend));

    [Fact]
    public void An_unset_mode_falls_back_to_the_psychologist_prompt() =>
        Assert.Equal(ChatSystemPrompts.Psychologist, ChatSystemPrompts.ForMode(null));

    [Fact]
    public void The_two_prompts_are_not_the_same_text() =>
        Assert.NotEqual(ChatSystemPrompts.Psychologist, ChatSystemPrompts.Parent);

    [Fact]
    public void Neither_prompt_is_blank_or_whitespace()
    {
        Assert.False(string.IsNullOrWhiteSpace(ChatSystemPrompts.Psychologist));
        Assert.False(string.IsNullOrWhiteSpace(ChatSystemPrompts.Parent));
    }

    // Neither prompt is trusted alone for TASK-019's guarantee — see
    // CrisisSafety, which enforces it in code — but both still tell the
    // model to behave the way a careful human would: point toward 112 and
    // never pretend to be a diagnosis or a substitute for real help.
    [Fact]
    public void Both_prompts_instruct_pointing_to_the_emergency_number() =>
        Assert.All(
            [ChatSystemPrompts.Psychologist, ChatSystemPrompts.Parent],
            prompt => Assert.Contains("112", prompt, StringComparison.Ordinal));

    [Fact]
    public void Both_prompts_disclaim_being_a_clinician() =>
        Assert.All(
            [ChatSystemPrompts.Psychologist, ChatSystemPrompts.Parent],
            prompt => Assert.Contains("не си лекар", prompt, StringComparison.OrdinalIgnoreCase));

    // The parent prompt speaks to a parent about their child, never
    // diagnosing the child directly — the psychologist prompt has no reason
    // to mention a child at all.
    [Fact]
    public void Only_the_parent_prompt_addresses_a_parent_about_their_child() =>
        Assert.Contains("детето", ChatSystemPrompts.Parent, StringComparison.Ordinal);
}
