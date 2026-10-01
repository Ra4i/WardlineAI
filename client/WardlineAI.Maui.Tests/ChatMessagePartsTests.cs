namespace WardlineAI.Maui.Tests;

public class ChatMessagePartsTests
{
    private const string Pointer =
        "Ако си в непосредствена опасност, моля свържи се веднага на спешен номер 112.";

    [Fact]
    public void A_reply_with_the_pointer_as_its_last_paragraph_is_split()
    {
        var (body, pointer) = ChatMessageParts.Split($"Чувам те.\n\n{Pointer}");

        Assert.Equal("Чувам те.", body);
        Assert.Equal(Pointer, pointer);
    }

    [Fact]
    public void A_reply_that_is_only_the_pointer_has_an_empty_body()
    {
        var (body, pointer) = ChatMessageParts.Split(Pointer);

        Assert.Equal(string.Empty, body);
        Assert.Equal(Pointer, pointer);
    }

    [Fact]
    public void An_ordinary_reply_has_no_pointer_and_is_returned_untouched()
    {
        var (body, pointer) = ChatMessageParts.Split("Разбирам. Разкажи ми повече.");

        Assert.Equal("Разбирам. Разкажи ми повече.", body);
        Assert.Null(pointer);
    }

    [Fact]
    public void A_112_earlier_in_the_reply_does_not_make_the_last_paragraph_a_pointer()
    {
        var content = "Номерът 112 е за спешни случаи.\n\nКак си днес?";

        var (body, pointer) = ChatMessageParts.Split(content);

        Assert.Equal(content, body);
        Assert.Null(pointer);
    }

    [Fact]
    public void Trailing_whitespace_does_not_hide_the_pointer()
    {
        var (_, pointer) = ChatMessageParts.Split($"Чувам те.\n\n{Pointer}\n");

        Assert.Equal(Pointer, pointer);
    }
}
