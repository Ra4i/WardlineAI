using System.Net;
using System.Net.Http.Headers;

namespace WardlineAI.Api.Tests;

public sealed record ObservedEmailRequest(
    HttpMethod Method, Uri Uri, AuthenticationHeaderValue? Authorization, string UserAgent, string Body);

// Plays the email provider: answers each request with the next scripted step and
// repeats the last step once the script runs out.
public sealed class ScriptedEmailHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _steps = new();
    private Func<HttpResponseMessage>? _last;

    public List<ObservedEmailRequest> Requests { get; } = [];

    public static ScriptedEmailHandler Always(HttpStatusCode status) => new ScriptedEmailHandler().Then(status);

    public ScriptedEmailHandler Then(HttpStatusCode status) =>
        Then(() => new HttpResponseMessage(status));

    public ScriptedEmailHandler ThenTimesOut() =>
        Then(() => throw new TaskCanceledException("The request timed out.", new TimeoutException()));

    public ScriptedEmailHandler ThenCannotConnect() =>
        Then(() => throw new HttpRequestException("No connection could be made."));

    private ScriptedEmailHandler Then(Func<HttpResponseMessage> step)
    {
        _steps.Enqueue(step);

        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(new ObservedEmailRequest(
            request.Method,
            request.RequestUri!,
            request.Headers.Authorization,
            request.Headers.UserAgent.ToString(),
            request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken)));

        if (_steps.TryDequeue(out var step))
        {
            _last = step;
        }

        return _last!();
    }
}
