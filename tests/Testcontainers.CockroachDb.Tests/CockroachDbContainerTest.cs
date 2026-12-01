namespace Testcontainers.CockroachDb;

public abstract class CockroachDbContainerTest(CockroachDbContainerTest.CockroachDbDefaultFixture fixture)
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

    public class CockroachDbDefaultFixture(IMessageSink messageSink)
        : DbContainerFixture<CockroachDbBuilder, CockroachDbContainer>(messageSink)
    {
        protected override CockroachDbBuilder Configure()
            => new CockroachDbBuilder(TestSession.GetImageFromDockerfile());

        public override DbProviderFactory DbProviderFactory
            => NpgsqlFactory.Instance;
    }

    [UsedImplicitly]
    public class CockroachDbWaitForDatabaseFixture(IMessageSink messageSink)
        : CockroachDbDefaultFixture(messageSink)
    {
        protected override CockroachDbBuilder Configure()
            => base.Configure().WithWaitStrategy(Wait.ForUnixContainer().UntilDatabaseIsAvailable(DbProviderFactory));
    }

    [UsedImplicitly]
    public class CockroachDbGitHubIssue1836Fixture(IMessageSink messageSink)
        : CockroachDbDefaultFixture(messageSink)
    {
        // https://github.com/testcontainers/testcontainers-dotnet/issues/1836.
        protected override CockroachDbBuilder Configure()
            => base.Configure().WithPassword("Test;2026");
    }

    [UsedImplicitly]
    public sealed class CockroachDbDefaultConfiguration(CockroachDbDefaultFixture fixture)
        : CockroachDbContainerTest(fixture), IClassFixture<CockroachDbDefaultFixture>;

    [UsedImplicitly]
    public sealed class CockroachDbWaitForDatabaseConfiguration(CockroachDbWaitForDatabaseFixture fixture)
        : CockroachDbContainerTest(fixture), IClassFixture<CockroachDbWaitForDatabaseFixture>;

    [UsedImplicitly]
    public sealed class CockroachDbGitHubIssue1836Configuration(CockroachDbGitHubIssue1836Fixture fixture)
        : CockroachDbContainerTest(fixture), IClassFixture<CockroachDbGitHubIssue1836Fixture>;
}