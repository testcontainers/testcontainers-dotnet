namespace Testcontainers.AzureSql;

public sealed class AzureSqlLifecycleTest
{
    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task RepeatedStartPreservesDatabase()
    {
        // Given
        var ct = TestContext.Current.CancellationToken;

        await using var container = new AzureSqlBuilder(TestSession.GetImageFromDockerfile())
            .WithDatabase("LifecycleDatabase")
            .Build();

        await container.StartAsync(ct)
            .ConfigureAwait(true);

        var containerId = container.Id;

        await SeedDatabaseAsync(container, ct)
            .ConfigureAwait(true);

        // When
        await container.StartAsync(ct)
            .ConfigureAwait(true);

        // Then
        Assert.Equal(containerId, container.Id);

        await AssertDatabaseAsync(container, ct)
            .ConfigureAwait(true);
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task RestartPreservesDatabase()
    {
        // Given
        var ct = TestContext.Current.CancellationToken;

        await using var container = new AzureSqlBuilder(TestSession.GetImageFromDockerfile())
            .WithDatabase("LifecycleDatabase")
            .Build();

        await container.StartAsync(ct)
            .ConfigureAwait(true);

        var containerId = container.Id;

        await SeedDatabaseAsync(container, ct)
            .ConfigureAwait(true);

        // When
        await container.StopAsync(ct)
            .ConfigureAwait(true);

        await container.StartAsync(ct)
            .ConfigureAwait(true);

        // Then
        Assert.Equal(containerId, container.Id);

        await AssertDatabaseAsync(container, ct)
            .ConfigureAwait(true);
    }

    private static async Task SeedDatabaseAsync(
        AzureSqlContainer container,
        System.Threading.CancellationToken ct)
    {
        const string script = "CREATE TABLE dbo.LifecycleTest (Id INT PRIMARY KEY); INSERT INTO dbo.LifecycleTest VALUES (1852);";

        var result = await container.ExecScriptAsync(script, ct)
            .ConfigureAwait(true);

        Assert.True(0L.Equals(result.ExitCode), $"Stdout: {result.Stdout}\nStderr: {result.Stderr}");
        Assert.Empty(result.Stderr);
    }

    private static async Task AssertDatabaseAsync(
        AzureSqlContainer container,
        System.Threading.CancellationToken ct)
    {
        var connectionString = new SqlConnectionStringBuilder(container.GetConnectionString())
        {
            Pooling = false,
        };

        await using var connection = new SqlConnection(connectionString.ConnectionString);

        await connection.OpenAsync(ct)
            .ConfigureAwait(true);

        using var databaseCommand = connection.CreateCommand();
        databaseCommand.CommandText = "SELECT DB_NAME();";

        var database = await databaseCommand.ExecuteScalarAsync(ct)
            .ConfigureAwait(true);

        Assert.Equal("LifecycleDatabase", database);

        using var dataCommand = connection.CreateCommand();
        dataCommand.CommandText = "SELECT Id FROM dbo.LifecycleTest;";

        var value = await dataCommand.ExecuteScalarAsync(ct)
            .ConfigureAwait(true);

        Assert.Equal(1852, value);

        var result = await container.ExecScriptAsync("SELECT 1;", ct)
            .ConfigureAwait(true);

        Assert.True(0L.Equals(result.ExitCode), $"Stdout: {result.Stdout}\nStderr: {result.Stderr}");
        Assert.Empty(result.Stderr);
    }
}
