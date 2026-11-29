namespace Testcontainers.PostgreSql;

public sealed class PostgreSqlConnectionStringTest
{
    [Theory]
    [InlineData("password")]
    [InlineData("Test;2026")]
    [InlineData(" leading")]
    [InlineData("trailing ")]
    [InlineData("Test=2026")]
    [InlineData("Test\"2026")]
    [InlineData("Test'2026")]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task ConnectionStringPreservesPassword(string password)
    {
        // Given
        await using var container = new PostgreSqlBuilder(TestSession.GetImageFromDockerfile())
            .WithPassword(password)
            .Build();

        await container.StartAsync(TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // When
        var connectionString = container.GetConnectionString();
        var connectionStringBuilder = new NpgsqlConnectionStringBuilder(connectionString);

        // Then
        Assert.Equal(password, connectionStringBuilder.Password);
    }
}
