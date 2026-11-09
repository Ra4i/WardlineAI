using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Extensions;

public static class ChatEncryptionExtensions
{
    // Runs ChatContentBackfill once at startup, between the migration and the
    // first request. Tied to Database:AutoMigrate for the same reason the
    // migration is: a deployment that manages its own schema also decides when
    // its data is rewritten.
    //
    // A failure here is fatal on purpose. The alternative is serving a
    // conversation whose older half is still plaintext, which is the state this
    // change exists to end.
    public static async Task EncryptExistingChatContentAsync(
        this WebApplication app, CancellationToken cancellationToken = default)
    {
        var logger = app.Services
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(ChatEncryptionExtensions).FullName!);

        if (!app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value.AutoMigrate)
        {
            logger.LogInformation(
                "Database:AutoMigrate is off; not encrypting existing chat content. "
                + "Run it deliberately before serving traffic.");

            return;
        }

        await using var scope = app.Services.CreateAsyncScope();

        await scope.ServiceProvider
            .GetRequiredService<ChatContentBackfill>()
            .RunAsync(cancellationToken);
    }
}
