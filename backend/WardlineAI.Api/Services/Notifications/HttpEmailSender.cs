using System.Net;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Notifications;

// Sends through Resend's HTTPS API (POST /emails, Bearer auth). The caller owns
// the retry policy: one call here is one attempt. Neither the API key nor an
// address is ever logged.
public sealed class HttpEmailSender(
    HttpClient httpClient, IOptions<EmailOptions> options, ILogger<HttpEmailSender> logger) : IEmailSender
{
    public async Task<bool> SendAsync(
        string emailAddress, string subject, string body, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        var request = new SendEmailRequest(settings.FromAddress, [emailAddress], subject, body);

        try
        {
            using var response = await httpClient.PostAsJsonAsync(settings.Endpoint, request, cancellationToken);

            // Resend documents 200 as the only success code.
            if (response.StatusCode == HttpStatusCode.OK)
            {
                return true;
            }

            logger.LogError("The email provider refused an SOS alert with {StatusCode}.", (int)response.StatusCode);

            return false;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            // TaskCanceledException is also how HttpClient reports a timeout;
            // only rethrow when the caller actually cancelled.
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            logger.LogError(exception, "The email provider could not be reached to send an SOS alert.");

            return false;
        }
    }
}

file sealed record SendEmailRequest(
    [property: JsonPropertyName("from")] string From,
    [property: JsonPropertyName("to")] string[] To,
    [property: JsonPropertyName("subject")] string Subject,
    [property: JsonPropertyName("text")] string Text);
