namespace Testcontainers.Azurite;

/// <summary>
/// Provides the Azurite connection string.
/// </summary>
internal sealed class AzuriteConnectionStringProvider : ContainerConnectionStringProvider<AzuriteContainer, AzuriteConfiguration>
{
    /// <inheritdoc />
    public override string GetConnectionString(string name, ConnectionMode connectionMode = ConnectionMode.Host)
    {
        if (name != "blob" && name != "queue" && name != "table")
        {
            return base.GetConnectionString(name, connectionMode);
        }

        if (connectionMode != ConnectionMode.Host)
        {
            throw new DotNet.Testcontainers.Containers.ConnectionStringModeNotSupportedException(connectionMode, GetType());
        }

        var connectionString = name switch
        {
            "blob" => Container.GetBlobEndpoint(),
            "queue" => Container.GetQueueEndpoint(),
            "table" => Container.GetTableEndpoint(),
            _ => throw new DotNet.Testcontainers.Containers.ConnectionStringNameNotSupportedException(name, GetType()),
        };

        return GetRequiredConnectionString(connectionString, connectionMode);
    }

    /// <inheritdoc />
    protected override string GetHostConnectionString()
    {
        return Container.GetConnectionString();
    }
}