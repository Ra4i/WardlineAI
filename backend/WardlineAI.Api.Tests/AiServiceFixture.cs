using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace WardlineAI.Api.Tests;

public sealed class AiServiceFixture : IAsyncLifetime
{
    private const ushort ContainerPort = 8001;

    // The container refuses to start without a key; tests that point the API at
    // it must send the same one (AiService:ApiKey).
    public const string ApiKey = "end-to-end-test-ai-service-api-key";

    private IContainer _container = null!;

    public string BaseUrl => $"http://{_container.Hostname}:{_container.GetMappedPublicPort(ContainerPort)}";

    public async Task InitializeAsync()
    {
        var image = new ImageFromDockerfileBuilder()
            .WithDockerfileDirectory(FindAiServiceDirectory())
            .WithDockerfile("Dockerfile")
            .Build();

        await image.CreateAsync();

        _container = new ContainerBuilder(image)
            .WithEnvironment("AI_SERVICE_API_KEY", ApiKey)
            .WithPortBinding(ContainerPort, true)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(request => request.ForPath("/health").ForPort(ContainerPort)))
            .Build();

        await _container.StartAsync();
    }

    // InitializeAsync can fail before _container is assigned — the image build
    // needs pip to reach PyPI, and a proxy or TLS-scanning antivirus breaks it.
    // Disposing null then threw a NullReferenceException, which xUnit reported
    // as a collection cleanup failure on every test in the collection and
    // buried the build error that actually caused them.
    public async Task DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    private static string FindAiServiceDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "ai-service")))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            throw new InvalidOperationException(
                "Could not locate the ai-service directory above " + AppContext.BaseDirectory);
        }

        return Path.Combine(directory.FullName, "ai-service");
    }
}

[CollectionDefinition(nameof(EndToEndCollection))]
public class EndToEndCollection : ICollectionFixture<PostgresFixture>, ICollectionFixture<AiServiceFixture>;
