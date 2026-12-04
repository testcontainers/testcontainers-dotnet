namespace Testcontainers.MariaDb;

public abstract class MariaDbContainerTest(MariaDbContainerTest.MariaDbDefaultFixture fixture)
{
    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public void ConnectionStateReturnsOpen()
    {
        // Given
        using DbConnection connection = fixture.CreateConnection();

        // When
        connection.Open();

        // Then
        Assert.Equal(ConnectionState.Open, connection.State);
        Assert.Equal(fixture.Container.GetConnectionString(), fixture.Container.GetConnectionString(ConnectionMode.Host));
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task ExecScriptReturnsSuccessful()
    {
        // Given
        const string scriptContent = "SELECT 1;";

        // When
        var execResult = await fixture.Container.ExecScriptAsync(scriptContent, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // Then
        Assert.True(0L.Equals(execResult.ExitCode), execResult.Stderr);
        Assert.Empty(execResult.Stderr);
    }

    public class MariaDbDefaultFixture(IMessageSink messageSink)
        : DbContainerFixture<MariaDbBuilder, MariaDbContainer>(messageSink)
    {
        protected override MariaDbBuilder Configure()
            => new MariaDbBuilder(TestSession.GetImageFromDockerfile());

        public override DbProviderFactory DbProviderFactory
            => MySqlConnectorFactory.Instance;
    }

    [UsedImplicitly]
    public class MariaDbWaitForDatabaseFixture(IMessageSink messageSink)
        : MariaDbDefaultFixture(messageSink)
    {
        protected override MariaDbBuilder Configure()
            => base.Configure().WithWaitStrategy(Wait.ForUnixContainer().UntilDatabaseIsAvailable(DbProviderFactory));
    }

    [UsedImplicitly]
    public class MariaDbGitHubIssue1836Fixture(IMessageSink messageSink)
        : MariaDbDefaultFixture(messageSink)
    {
        // https://github.com/testcontainers/testcontainers-dotnet/issues/1836.
        protected override MariaDbBuilder Configure()
            => base.Configure().WithPassword("Test;2026");
    }

    [UsedImplicitly]
    public sealed class MariaDbDefaultConfiguration(MariaDbDefaultFixture fixture)
        : MariaDbContainerTest(fixture), IClassFixture<MariaDbDefaultFixture>;

    [UsedImplicitly]
    public sealed class MariaDbWaitForDatabaseConfiguration(MariaDbWaitForDatabaseFixture fixture)
        : MariaDbContainerTest(fixture), IClassFixture<MariaDbWaitForDatabaseFixture>;

    [UsedImplicitly]
    public sealed class MariaDbGitHubIssue1836Configuration(MariaDbGitHubIssue1836Fixture fixture)
        : MariaDbContainerTest(fixture), IClassFixture<MariaDbGitHubIssue1836Fixture>;
}