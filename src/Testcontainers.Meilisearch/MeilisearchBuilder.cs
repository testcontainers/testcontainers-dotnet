namespace Testcontainers.Meilisearch;

/// <inheritdoc cref="ContainerBuilder{TBuilderEntity, TContainerEntity, TConfigurationEntity}" />
[PublicAPI]
public sealed class MeilisearchBuilder : ContainerBuilder<MeilisearchBuilder, MeilisearchContainer, MeilisearchConfiguration>
{
    public const ushort MeilisearchPort = 7700;

    public const string DefaultMasterKey = "testcontainers-master-key";

    /// <summary>
    /// Initializes a new instance of the <see cref="MeilisearchBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// The full Docker image name, including the image repository and tag
    /// (e.g., <c>getmeili/meilisearch:v1.60.2</c>).
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://hub.docker.com/r/getmeili/meilisearch/tags" />.
    /// <include file="MeilisearchBuilder.Generated.xml" path="doc/member[@name='ctor']/*" />
    /// </remarks>
    public MeilisearchBuilder(string image)
        : this(new DockerImage(image))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MeilisearchBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// An <see cref="IImage" /> instance that specifies the Docker image to be used
    /// for the container builder configuration.
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://hub.docker.com/r/getmeili/meilisearch/tags" />.
    /// <include file="MeilisearchBuilder.Generated.xml" path="doc/member[@name='ctor']/*" />
    /// </remarks>
    public MeilisearchBuilder(IImage image)
        : this(new MeilisearchConfiguration())
    {
        DockerResourceConfiguration = Init().WithImage(image).DockerResourceConfiguration;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MeilisearchBuilder" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    private MeilisearchBuilder(MeilisearchConfiguration resourceConfiguration)
        : base(resourceConfiguration)
    {
        DockerResourceConfiguration = resourceConfiguration;
    }

    /// <inheritdoc />
    protected override MeilisearchConfiguration DockerResourceConfiguration { get; }

    /// <summary>
    /// Sets the master key.
    /// </summary>
    /// <remarks>
    /// Meilisearch rejects a master key that is shorter than 16 characters.
    /// <include file="MeilisearchBuilder.Generated.xml" path="doc/member[@name='WithMasterKey(System.String)']/*" />
    /// </remarks>
    /// <param name="masterKey">The master key.</param>
    /// <returns>A configured instance of <see cref="MeilisearchBuilder" />.</returns>
    public MeilisearchBuilder WithMasterKey(string masterKey)
    {
        return WithEnvironment("MEILI_MASTER_KEY", masterKey);
    }

    /// <inheritdoc />
    public override MeilisearchContainer Build()
    {
        Validate();
        return new MeilisearchContainer(DockerResourceConfiguration);
    }

    /// <inheritdoc />
    protected override MeilisearchBuilder Init()
    {
        return base.Init()
            .WithPortBinding(MeilisearchPort, true)
            .WithEnvironment("MEILI_NO_ANALYTICS", "true")
            .WithMasterKey(DefaultMasterKey)
            .WithConnectionStringProvider(() => new MeilisearchConnectionStringProvider())
            .WithWaitStrategy(Wait.ForUnixContainer().AddCustomWaitStrategy(new WaitUntil()));
    }

    /// <inheritdoc />
    protected override void Validate()
    {
        base.Validate();

        _ = Guard.Argument(DockerResourceConfiguration.Environments["MEILI_MASTER_KEY"], "MasterKey")
            .NotNull()
            .NotEmpty();
    }

    /// <inheritdoc />
    protected override MeilisearchBuilder Clone(IResourceConfiguration<CreateContainerParameters> resourceConfiguration)
    {
        return Merge(DockerResourceConfiguration, new MeilisearchConfiguration(resourceConfiguration));
    }

    /// <inheritdoc />
    protected override MeilisearchBuilder Clone(IContainerConfiguration resourceConfiguration)
    {
        return Merge(DockerResourceConfiguration, new MeilisearchConfiguration(resourceConfiguration));
    }

    /// <inheritdoc />
    protected override MeilisearchBuilder Merge(MeilisearchConfiguration oldValue, MeilisearchConfiguration newValue)
    {
        return new MeilisearchBuilder(new MeilisearchConfiguration(oldValue, newValue));
    }

    /// <summary>
    /// Waits until GET /health returns {"status":"available"}.
    /// </summary>
    private sealed class WaitUntil : IWaitUntil
    {
        private static readonly IWaitUntil Health = new HttpWaitStrategy()
            .ForPath("/health")
            .ForPort(MeilisearchPort)
            .ForResponseMessageMatching(IsAvailableAsync);

        /// <inheritdoc />
        public Task<bool> UntilAsync(IContainer container)
        {
            return Health.UntilAsync(container);
        }

        private static async Task<bool> IsAvailableAsync(HttpResponseMessage response)
        {
            var content = await response.Content.ReadAsStringAsync()
                .ConfigureAwait(false);

            return content.IndexOf("\"status\":\"available\"", StringComparison.OrdinalIgnoreCase) >= 0
                || content.IndexOf("\"status\": \"available\"", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
