using System.Collections.Concurrent;

namespace WardlineAI.Api.Tests;

// A fake ISmsSender whose result on each call is scripted in advance — the
// mock provider TASK-025's own tests ask for: success, transient-failure-
// then-retry-success, and permanent failure are all just different scripts.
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

        // Once the script runs out, further calls fail — a test should size
        // its script to cover every attempt it expects to happen.
        return Task.FromResult(_results.TryDequeue(out var result) && result);
    }
}
