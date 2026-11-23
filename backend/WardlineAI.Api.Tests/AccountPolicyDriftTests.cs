using WardlineAI.Api.Configuration;
using ClientAccountLabels = WardlineAI.Maui.Services.Account.AccountLabels;
using ClientPolicy = WardlineAI.Maui.Services.Account.AccountPolicy;

namespace WardlineAI.Api.Tests;

// The client checks a username and password before sending them, so there are
// two copies of one rule. A rule that drifts rejects a name the API would have
// accepted, or -- worse -- lets one through that the API then refuses after the
// user has already chosen a password. The client's own source is linked into
// this project (see the .csproj) so the two can be held against each other.
public class AccountPolicyDriftTests
{
    private static readonly AccountOptions Server = new();

    [Fact]
    public void The_two_agree_on_the_username_length_limits()
    {
        Assert.Equal(ClientPolicy.MinUsernameLength, Server.MinUsernameLength);
        Assert.Equal(ClientPolicy.MaxUsernameLength, Server.MaxUsernameLength);
    }

    [Fact]
    public void The_two_agree_on_the_password_length_limits()
    {
        Assert.Equal(ClientPolicy.MinPasswordLength, Server.MinPasswordLength);
        Assert.Equal(ClientPolicy.MaxPasswordLength, Server.MaxPasswordLength);
    }

    [Fact]
    public void The_client_never_offers_a_username_longer_than_the_column()
    {
        Assert.True(ClientPolicy.MaxUsernameLength <= UsernamePolicy.MaxStoredLength);
    }

    // Every code point either side would have to decide on, one at a time,
    // across both allowed blocks and the punctuation around them.
    [Fact]
    public void The_two_allow_exactly_the_same_characters()
    {
        var disagreements = new List<string>();

        foreach (var code in Enumerable.Range(0, 0x0530))
        {
            var character = (char)code;

            if (UsernamePolicy.IsAllowed(character) != ClientPolicy.IsAllowed(character))
            {
                disagreements.Add($"U+{code:X4}");
            }
        }

        Assert.True(
            disagreements.Count == 0,
            "The server and the client disagree about these characters: "
            + string.Join(", ", disagreements));
    }

    [Theory]
    // Accepted by both.
    [InlineData("ivan")]
    [InlineData("Иван")]
    [InlineData("  Иван  ")]
    [InlineData("ivan_petrov")]
    [InlineData("ivan-petrov.1")]
    [InlineData("abc")]
    [InlineData("a1_")]
    // Refused by both.
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]
    [InlineData("ivan petrov")]
    [InlineData("ivan@example.com")]
    [InlineData("ivan!")]
    [InlineData("...")]
    [InlineData("___")]
    [InlineData("ivané")]
    [InlineData("中文")]
    [InlineData("iv​an")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void The_two_reach_the_same_verdict_on_a_username(string username)
    {
        var serverAccepts = UsernamePolicy.TryNormalize(
            username, Server.MinUsernameLength, Server.MaxUsernameLength, out _, out _, out _);

        var clientAccepts = ClientPolicy.CheckUsername(username) == ClientPolicy.UsernameProblem.None;

        Assert.Equal(serverAccepts, clientAccepts);
    }

    [Theory]
    [InlineData("12345678")]
    [InlineData("a good long password")]
    [InlineData("        ")]
    [InlineData("")]
    [InlineData("1234567")]
    public void The_two_reach_the_same_verdict_on_a_password(string password)
    {
        var serverAccepts = PasswordPolicy.IsAcceptable(
            password, Server.MinPasswordLength, Server.MaxPasswordLength, out _);

        var clientAccepts = ClientPolicy.CheckPassword(password) == ClientPolicy.PasswordProblem.None;

        Assert.Equal(serverAccepts, clientAccepts);
    }

    [Fact]
    public void The_two_agree_at_the_exact_password_length_boundaries()
    {
        foreach (var length in new[] { 7, 8, 9, 127, 128, 129 })
        {
            var password = new string('a', length);

            Assert.Equal(
                PasswordPolicy.IsAcceptable(
                    password, Server.MinPasswordLength, Server.MaxPasswordLength, out _),
                ClientPolicy.CheckPassword(password) == ClientPolicy.PasswordProblem.None);
        }
    }

    [Fact]
    public void The_two_normalize_the_display_form_the_same_way()
    {
        foreach (var username in new[] { "ivan", "  Иван  ", "\tIvan\n", "André", "André" })
        {
            Assert.Equal(
                UsernamePolicy.Display(username), ClientPolicy.Display(username), StringComparer.Ordinal);
        }
    }

    // The screen shows one message for every failed login. It has to be the one
    // the API would have sent, because the API's is what a jury member sees if
    // the app ever shows the body instead of its own copy.
    [Fact]
    public void The_login_failure_message_is_word_for_word_the_one_the_api_sends()
    {
        Assert.Equal(
            AccountService.LoginFailedMessage, ClientAccountLabels.LoginFailed, StringComparer.Ordinal);
    }

    // Three usernames the app will accept and the API will too, so the jury
    // accounts cannot be seeded under names the app refuses to type.
    [Theory]
    [InlineData("jury.problem")]
    [InlineData("jury_parent")]
    [InlineData("jury-friend")]
    [InlineData("журито1")]
    public void A_name_fit_for_a_jury_account_is_accepted_by_both(string username)
    {
        Assert.True(
            UsernamePolicy.TryNormalize(
                username, Server.MinUsernameLength, Server.MaxUsernameLength, out _, out _, out var problem),
            problem);

        Assert.Equal(ClientPolicy.UsernameProblem.None, ClientPolicy.CheckUsername(username));
    }
}
