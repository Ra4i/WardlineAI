using System.Collections.Concurrent;

namespace WardlineAI.Api.Tests;

public sealed class ScriptedSmsSender : ISmsSender
{
    private readonly ConcurrentQueue<bool> _results;

    public ScriptedSmsSender(params bool[] results) => _results = new ConcurrentQueue<bool>(results);

    public int Attempts { get; private set; }

    public List<string> RecipientNumbers { get; } = [];

    public static ScriptedSmsSender AlwaysSucceeds() => new(true);

    public static ScriptedSmsSender AlwaysFails(int attempts) => new([.. Enumerable.Repeat(false, attempts)]);

    public static ScriptedSmsSender FailsThenSucceeds(int failuresBeforeSuccess) =>
        new([.. Enumerable.Repeat(false, failuresBeforeSuccess), true]);

    public Task<bool> SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
    {
        Attempts++;
        RecipientNumbers.Add(phoneNumber);

        return Task.FromResult(_results.TryDequeue(out var result) && result);
    }
}
