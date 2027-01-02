namespace Testcontainers.AzureSql;

/// <summary>
/// Provides the AzureSql connection string.
/// </summary>
internal sealed class AzureSqlConnectionStringProvider : ContainerConnectionStringProvider<AzureSqlContainer, AzureSqlConfiguration>
{
    /// <inheritdoc />
    protected override string GetHostConnectionString()
    {
        return Container.GetConnectionString();
    }
}