namespace Testcontainers.Meilisearch;

/// <summary>
/// Provides the Meilisearch connection string.
/// </summary>
internal sealed class MeilisearchConnectionStringProvider : ContainerConnectionStringProvider<MeilisearchContainer, MeilisearchConfiguration>
{
    /// <inheritdoc />
    protected override string GetHostConnectionString()
    {
        return Container.GetBaseAddress();
    }
}
