namespace Testcontainers.Tests;

[Collection(nameof(ReusableResourceTest))]
public sealed class ReusableResourceWaitStrategyTest : IAsyncLifetime
{
    private readonly ContainerBuilder _containerBuilder;

    private readonly IContainer _container;

    public ReusableResourceWaitStrategyTest()
    {
        _containerBuilder = new ContainerBuilder(CommonImages.Alpine)
            .WithEntrypoint("/bin/sh", "-c")
            .WithCommand("echo . >> /tmp/runs && sleep 2 && echo \"Ready $(grep -c . /tmp/runs)\" && trap : TERM INT; sleep infinity & wait")
            .WithLabel(Guid.NewGuid().ToString("D"), Guid.NewGuid().ToString("D"))
            .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Ready"))
            .WithReuse(true);

        _container = _containerBuilder.Build();
    }

    public async ValueTask InitializeAsync()
    {
        await using var previousRun = _containerBuilder.Build();

        await previousRun.StartAsync()
            .ConfigureAwait(false);

        // The log cut-off has whole-second precision. Stop the previous run at
        // least one second after it logged its message.
        await Task.Delay(TimeSpan.FromSeconds(1))
            .ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        // We do not want to leak resources, but `WithCleanUp(true)` cannot be used
        // alongside `WithReuse(true)`. As a workaround, we set the `SessionId` using
        // reflection afterward to delete the container.
        _container.AsDynamic()._configuration.SessionId = ResourceReaper.DefaultSessionId;
        return _container.DisposeAsync();
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task UntilMessageIsLoggedIgnoresMessagesOfPreviousRun()
    {
        // When
        await _container.StartAsync(TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        var (stdout, _) = await _container.GetLogsAsync(ct: TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // Then
        Assert.Contains("Ready 2", stdout);
    }
}
