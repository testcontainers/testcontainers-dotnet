namespace Testcontainers.ClickHouse;

public abstract partial class ClickHouseContainerTest(ClickHouseContainerTest.ClickHouseDefaultFixture fixture)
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

    public class ClickHouseDefaultFixture(IMessageSink messageSink)
        : DbContainerFixture<ClickHouseBuilder, ClickHouseContainer>(messageSink)
    {
        protected override ClickHouseBuilder Configure()
            => new ClickHouseBuilder(TestSession.GetImageFromDockerfile());

        public override DbProviderFactory DbProviderFactory
            => ClickHouseConnectionFactory.Instance;
    }

    [UsedImplicitly]
    public class ClickHouseWaitForDatabaseFixture(IMessageSink messageSink)
        : ClickHouseDefaultFixture(messageSink)
    {
        protected override ClickHouseBuilder Configure()
            => base.Configure().WithWaitStrategy(Wait.ForUnixContainer().UntilDatabaseIsAvailable(DbProviderFactory));
    }

    [UsedImplicitly]
    public class ClickHouseGitHubIssue1836Fixture(IMessageSink messageSink)
        : ClickHouseDefaultFixture(messageSink)
    {
        // https://github.com/testcontainers/testcontainers-dotnet/issues/1836.
        protected override ClickHouseBuilder Configure()
            => base.Configure().WithPassword("Test;2026");
    }

    [UsedImplicitly]
    public sealed class ClickHouseDefaultConfiguration(ClickHouseDefaultFixture fixture)
        : ClickHouseContainerTest(fixture), IClassFixture<ClickHouseDefaultFixture>;

    [UsedImplicitly]
    public sealed class ClickHouseWaitForDatabaseConfiguration(ClickHouseWaitForDatabaseFixture fixture)
        : ClickHouseContainerTest(fixture), IClassFixture<ClickHouseWaitForDatabaseFixture>;

    [UsedImplicitly]
    public sealed class ClickHouseGitHubIssue1836Configuration(ClickHouseGitHubIssue1836Fixture fixture)
        : ClickHouseContainerTest(fixture), IClassFixture<ClickHouseGitHubIssue1836Fixture>;
}