namespace Testcontainers.Kong;

/// <summary>
/// Provides the Kong connection string.
/// </summary>
internal sealed class KongConnectionStringProvider : ContainerConnectionStringProvider<KongContainer, KongConfiguration>
{
    /// <inheritdoc />
    protected override string GetHostConnectionString()
    {
        return Container.GetProxyAddress();
    }
}