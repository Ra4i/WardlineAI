namespace WardlineAI.Api.Tests;

public sealed class ScriptedEmailSender(bool result = false) : IEmailSender
{
    public int Attempts { get; private set; }

    public List<string> RecipientAddresses { get; } = [];

    public Task<bool> SendAsync(
        string emailAddress, string subject, string body, CancellationToken cancellationToken = default)
    {
        Attempts++;
        RecipientAddresses.Add(emailAddress);

        return Task.FromResult(result);
    }
}
