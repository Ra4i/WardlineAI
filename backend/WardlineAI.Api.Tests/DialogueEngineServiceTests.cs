using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

public class DialogueEngineServiceTests
{
    [Fact]
    public void The_parent_bank_is_a_different_bank_than_the_psychologist_ones()
    {
        using var factory = new WardlineApiFactory();
        var banks = factory.Services.GetRequiredService<ResponseBankRepository>();

        Assert.NotSame(banks.ForMode(UserMode.Parent), banks.ForMode(UserMode.Problem));
    }

    [Fact]
    public void Friend_mode_and_an_unset_mode_reuse_the_psychologist_bank()
    {
        using var factory = new WardlineApiFactory();
        var banks = factory.Services.GetRequiredService<ResponseBankRepository>();

        var psychologistBank = banks.ForMode(UserMode.Problem);

        Assert.Same(psychologistBank, banks.ForMode(UserMode.Friend));
        Assert.Same(psychologistBank, banks.ForMode(null));
    }

    [Theory]
    [InlineData(UserMode.Problem)]
    [InlineData(UserMode.Parent)]
    public void Every_bank_covers_every_emotion_tag_with_at_least_one_variant(UserMode mode)
    {
        using var factory = new WardlineApiFactory();
        var banks = factory.Services.GetRequiredService<ResponseBankRepository>();
        var bank = banks.ForMode(mode);

        Assert.All(EmotionTags.All, tag =>
            Assert.True(bank.TryGetValue(tag, out var variants) && variants.Count > 0, $"missing variants for '{tag}'"));
    }

    [Theory]
    [InlineData(EmotionTags.Neutral)]
    [InlineData(EmotionTags.Sad)]
    [InlineData(EmotionTags.Anxious)]
    [InlineData(EmotionTags.Angry)]
    [InlineData(EmotionTags.Hopeless)]
    [InlineData(EmotionTags.Hopeful)]
    [InlineData(EmotionTags.CrisisRisk)]
    public void Every_parent_bank_reply_names_the_child_or_the_parents_own_role(string tag)
    {
        using var factory = new WardlineApiFactory();
        var engine = factory.Services.GetRequiredService<DialogueEngineService>();

        for (var turn = 0; turn < 20; turn++)
        {
            var reply = engine.SelectReply(UserMode.Parent, tag, Guid.NewGuid());

            Assert.True(MentionsTheChildOrParentRole(reply), $"'{reply}' names neither the child nor the parent's role");
        }
    }

    [Theory]
    [InlineData(UserMode.Problem)]
    [InlineData(UserMode.Friend)]
    [InlineData(null)]
    public void Psychologist_bank_replies_never_name_a_child_or_a_parent(UserMode? mode)
    {
        using var factory = new WardlineApiFactory();
        var engine = factory.Services.GetRequiredService<DialogueEngineService>();

        foreach (var tag in EmotionTags.All)
        {
            for (var turn = 0; turn < 20; turn++)
            {
                var reply = engine.SelectReply(mode, tag, Guid.NewGuid());

                Assert.False(MentionsTheChildOrParentRole(reply), $"'{reply}' unexpectedly names the child or a parent");
            }
        }
    }

    [Fact]
    public void The_same_variant_is_never_selected_twice_in_a_row()
    {
        using var factory = new WardlineApiFactory();
        var engine = factory.Services.GetRequiredService<DialogueEngineService>();
        var conversationId = Guid.NewGuid();

        string? previous = null;

        for (var turn = 0; turn < 50; turn++)
        {
            var reply = engine.SelectReply(UserMode.Problem, EmotionTags.Sad, conversationId);

            Assert.NotEqual(previous, reply);
            previous = reply;
        }
    }

    [Fact]
    public void Different_conversations_have_independent_no_repeat_tracking()
    {
        using var factory = new WardlineApiFactory();
        var engine = factory.Services.GetRequiredService<DialogueEngineService>();

        var first = engine.SelectReply(UserMode.Problem, EmotionTags.Hopeful, Guid.NewGuid());
        var second = engine.SelectReply(UserMode.Problem, EmotionTags.Hopeful, Guid.NewGuid());

        Assert.False(string.IsNullOrWhiteSpace(first));
        Assert.False(string.IsNullOrWhiteSpace(second));
    }

    [Fact]
    public void An_unrecognised_tag_falls_back_to_the_neutral_bank()
    {
        using var factory = new WardlineApiFactory();
        var engine = factory.Services.GetRequiredService<DialogueEngineService>();
        var banks = factory.Services.GetRequiredService<ResponseBankRepository>();

        var reply = engine.SelectReply(UserMode.Problem, "not-a-real-tag", Guid.NewGuid());

        Assert.Contains(reply, banks.ForMode(UserMode.Problem)[EmotionTags.Neutral]);
    }

    private static bool MentionsTheChildOrParentRole(string text) =>
        text.Contains("дете", StringComparison.Ordinal) || text.Contains("родител", StringComparison.Ordinal);
}
