namespace Testcontainers.Meilisearch;

/// <inheritdoc cref="DockerContainer" />
[PublicAPI]
public sealed class MeilisearchContainer : DockerContainer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MeilisearchContainer" /> class.
    /// </summary>
    /// <param name="configuration">The container configuration.</param>
    public MeilisearchContainer(MeilisearchConfiguration configuration)
        : base(configuration)
    {
    }

    /// <summary>
    /// Gets the Meilisearch base address.
    /// </summary>
    /// <returns>The Meilisearch base address.</returns>
    public string GetBaseAddress()
    {
        return new UriBuilder(Uri.UriSchemeHttp, Hostname, GetMappedPublicPort(MeilisearchBuilder.MeilisearchPort)).ToString();
    }
}
