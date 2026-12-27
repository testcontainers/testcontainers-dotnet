namespace Testcontainers.Kong;

/// <inheritdoc cref="DockerContainer" />
[PublicAPI]
public sealed class KongContainer : DockerContainer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="KongContainer" /> class.
    /// </summary>
    /// <param name="configuration">The container configuration.</param>
    public KongContainer(KongConfiguration configuration)
        : base(configuration)
    {
    }

    /// <summary>Gets the base address of the proxy, which serves the configured routes.</summary>
    public string GetProxyAddress()
    {
        return new UriBuilder(Uri.UriSchemeHttp, Hostname, GetMappedPublicPort(KongBuilder.KongProxyPort)).ToString();
    }

    /// <summary>Gets the base address of the Admin API.</summary>
    public string GetAdminAddress()
    {
        return new UriBuilder(Uri.UriSchemeHttp, Hostname, GetMappedPublicPort(KongBuilder.KongAdminPort)).ToString();
    }
}
