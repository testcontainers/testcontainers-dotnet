namespace Testcontainers.Meilisearch;

/// <inheritdoc cref="ContainerConfiguration" />
[PublicAPI]
public sealed class MeilisearchConfiguration : ContainerConfiguration
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MeilisearchConfiguration" /> class.
    /// </summary>
    public MeilisearchConfiguration()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MeilisearchConfiguration" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    public MeilisearchConfiguration(IResourceConfiguration<CreateContainerParameters> resourceConfiguration)
        : base(resourceConfiguration)
    {
        // Passes the configuration upwards to the base implementations to create an updated immutable copy.
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MeilisearchConfiguration" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    public MeilisearchConfiguration(IContainerConfiguration resourceConfiguration)
        : base(resourceConfiguration)
    {
        // Passes the configuration upwards to the base implementations to create an updated immutable copy.
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MeilisearchConfiguration" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    public MeilisearchConfiguration(MeilisearchConfiguration resourceConfiguration)
        : this(new MeilisearchConfiguration(), resourceConfiguration)
    {
        // Passes the configuration upwards to the base implementations to create an updated immutable copy.
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MeilisearchConfiguration" /> class.
    /// </summary>
    /// <param name="oldValue">The old Docker resource configuration.</param>
    /// <param name="newValue">The new Docker resource configuration.</param>
    public MeilisearchConfiguration(MeilisearchConfiguration oldValue, MeilisearchConfiguration newValue)
        : base(oldValue, newValue)
    {
    }
}
