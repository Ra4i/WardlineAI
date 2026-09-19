using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace WardlineAI.Api.Tests;

// A real, containerized instance of the Python AI service (see
// ai-service/Dockerfile), built from source and started fresh for the
// end-to-end suite.
//
// Every other test file in this project stands the AI service in with
// FakeAiService, on purpose — see FakeAiService's own header for why that is
// the right boundary for a feature-level test. TASK-033 asks for something
// different: what is left in this Python service by now (diary analysis,
// rule-based and trained risk prediction, emotion classification) is its own
// stateless logic with no external model behind it either — scoring, plan
// generation and task adaptation moved to this backend's own ScoringService,
// PlanGeneratorService and TaskAdaptationLogic, and chat's own reply now
// comes from an in-house dialogue engine (see DialogueEngineService) rather
// than any model at all — so there is no external model to mock here and
// nothing stops these end-to-end tests
// from making real HTTP calls to the real service. Doing so is what actually
// proves the C#/Python boundary works, rather than proving each side agrees
// with a hand-written stand-in for the other.
public sealed class AiServiceFixture : IAsyncLifetime
{
    private const ushort ContainerPort = 8001;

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
            .WithPortBinding(ContainerPort, true)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(request => request.ForPath("/health").ForPort(ContainerPort)))
            .Build();

        await _container.StartAsync();
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();

    // Walks up from the test assembly's own output directory until it finds
    // the repo's ai-service folder, so this resolves the same way whether
    // the suite runs via `dotnet test` or from an IDE's own working
    // directory — neither of which is the repo root.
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

// Shared by every end-to-end test class: one throwaway PostgreSQL container
// and one containerized AI service, both live for the whole suite rather
// than per test, since both take real time to start.
[CollectionDefinition(nameof(EndToEndCollection))]
public class EndToEndCollection : ICollectionFixture<PostgresFixture>, ICollectionFixture<AiServiceFixture>;
