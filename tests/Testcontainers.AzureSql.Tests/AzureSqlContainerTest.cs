namespace Testcontainers.AzureSql;

public abstract class AzureSqlContainerTest(AzureSqlContainerTest.AzureSqlDefaultFixture fixture)
{
    // # --8<-- [start:UseAzureSqlContainer]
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
        Assert.True(0L.Equals(execResult.ExitCode), $"Stdout: {execResult.Stdout}\nStderr: {execResult.Stderr}");
        Assert.Empty(execResult.Stderr);
    }
    // # --8<-- [end:UseAzureSqlContainer]

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task CreatesTableInConfiguredDatabase()
    {
        // Given
        const string scriptContent = "CREATE TABLE dbo.Employee (EmployeeID INT PRIMARY KEY CLUSTERED);";

        using var command = fixture.CreateCommand("SELECT DB_NAME() FROM sys.Tables WHERE Name = 'Employee' AND SCHEMA_ID = SCHEMA_ID('dbo');");

        // When
        var execResult = await fixture.Container.ExecScriptAsync(scriptContent, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.True(0L.Equals(execResult.ExitCode), $"Stdout: {execResult.Stdout}\nStderr: {execResult.Stderr}");

        var database = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // Then
        Assert.Equal(fixture.Database, database);
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task ExecScriptWithEncodingReturnsSuccessful()
    {
        // Given
        const string expectedValue = "Grüße";

        // Unless sqlcmd gets the code page of the script content, it reads the
        // script as UTF-8 and corrupts the Latin-1 encoded characters.
        const string scriptContent = "CREATE TABLE dbo.EncodingTest (Value NVARCHAR(16)); INSERT INTO dbo.EncodingTest VALUES (N'" + expectedValue + "');";

        using var command = fixture.CreateCommand("SELECT Value FROM dbo.EncodingTest;");

        // When
        var execResult = await fixture.Container.ExecScriptAsync(scriptContent, Encoding.Latin1, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.True(0L.Equals(execResult.ExitCode), $"Stdout: {execResult.Stdout}\nStderr: {execResult.Stderr}");

        var actualValue = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // Then
        Assert.Equal(expectedValue, actualValue);
    }

    public class AzureSqlDefaultFixture : IAsyncLifetime
    {
        private DbDataSource _dataSource;

        public AzureSqlContainer Container { get; private set; }

        public DbProviderFactory DbProviderFactory
            => SqlClientFactory.Instance;

        public virtual string Database
            => AzureSqlBuilder.DefaultDatabase;

        protected virtual AzureSqlBuilder Configure()
            => new AzureSqlBuilder(TestSession.GetImageFromDockerfile());

        public async ValueTask InitializeAsync()
        {
            Container = Configure().Build();

            await Container.StartAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            _dataSource = DbProviderFactory.CreateDataSource(
                Container.GetConnectionString());
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (_dataSource != null)
                {
                    await _dataSource.DisposeAsync()
                        .ConfigureAwait(true);
                }
            }
            finally
            {
                if (Container != null)
                {
                    await Container.DisposeAsync()
                        .ConfigureAwait(true);
                }
            }
        }

        public DbConnection CreateConnection()
            => _dataSource.CreateConnection();

        public DbCommand CreateCommand(string commandText)
            => _dataSource.CreateCommand(commandText);
    }

    [UsedImplicitly]
    public class AzureSqlWaitForDatabaseFixture
        : AzureSqlDefaultFixture
    {
        protected override AzureSqlBuilder Configure()
            => base.Configure().WithWaitStrategy(Wait.ForUnixContainer().UntilDatabaseIsAvailable(DbProviderFactory));
    }

    [UsedImplicitly]
    public class AzureSqlCustomDatabaseFixture
        : AzureSqlDefaultFixture
    {
        protected override AzureSqlBuilder Configure()
            => base.Configure().WithDatabase(Database);

        public override string Database
            => "MyDatabase";
    }

    [UsedImplicitly]
    public class AzureSqlWaitForCustomDatabaseFixture
        : AzureSqlDefaultFixture
    {
        protected override AzureSqlBuilder Configure()
            => base.Configure().WithDatabase(Database).WithWaitStrategy(Wait.ForUnixContainer().UntilDatabaseIsAvailable(DbProviderFactory));

        public override string Database
            => "MyDatabase";
    }

    [UsedImplicitly]
    public sealed class AzureSqlDefaultConfiguration(AzureSqlDefaultFixture fixture)
        : AzureSqlContainerTest(fixture), IClassFixture<AzureSqlDefaultFixture>;

    [UsedImplicitly]
    public sealed class AzureSqlWaitForDatabaseConfiguration(AzureSqlWaitForDatabaseFixture fixture)
        : AzureSqlContainerTest(fixture), IClassFixture<AzureSqlWaitForDatabaseFixture>;

    [UsedImplicitly]
    public sealed class AzureSqlCustomDatabaseConfiguration(AzureSqlCustomDatabaseFixture fixture)
        : AzureSqlContainerTest(fixture), IClassFixture<AzureSqlCustomDatabaseFixture>;

    [UsedImplicitly]
    public sealed class AzureSqlWaitForCustomDatabaseConfiguration(AzureSqlWaitForCustomDatabaseFixture fixture)
        : AzureSqlContainerTest(fixture), IClassFixture<AzureSqlWaitForCustomDatabaseFixture>;
}