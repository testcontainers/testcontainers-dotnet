namespace Testcontainers.Kong;

/// <inheritdoc cref="ContainerBuilder{TBuilderEntity, TContainerEntity, TConfigurationEntity}" />
[PublicAPI]
public sealed class KongBuilder : ContainerBuilder<KongBuilder, KongContainer, KongConfiguration>
{
    public const ushort KongProxyPort = 8000;

    public const ushort KongAdminPort = 8001;

    private const string DeclarativeConfigFilePath = "/etc/kong/kong.yml";

    /// <summary>
    /// Initializes a new instance of the <see cref="KongBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// The full Docker image name, including the image repository and tag
    /// (e.g., <c>kong:3.9.5</c>).
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://hub.docker.com/_/kong/tags" />.
    /// <include file="KongBuilder.Generated.xml" path="doc/member[@name='ctor']/*" />
    /// </remarks>
    public KongBuilder(string image)
        : this(new DockerImage(image))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="KongBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// An <see cref="IImage" /> instance that specifies the Docker image to be used
    /// for the container builder configuration.
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://hub.docker.com/_/kong/tags" />.
    /// <include file="KongBuilder.Generated.xml" path="doc/member[@name='ctor']/*" />
    /// </remarks>
    public KongBuilder(IImage image)
        : this(new KongConfiguration())
    {
        DockerResourceConfiguration = Init().WithImage(image).DockerResourceConfiguration;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="KongBuilder" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    private KongBuilder(KongConfiguration resourceConfiguration)
        : base(resourceConfiguration)
    {
        DockerResourceConfiguration = resourceConfiguration;
    }

    /// <inheritdoc />
    protected override KongConfiguration DockerResourceConfiguration { get; }

    /// <summary>Sets the declarative configuration, such as services, routes, consumers and plugins, that Kong loads when it starts.</summary><param name="configFilePath">The path to the YAML or JSON file containing the declarative configuration.</param>
    public KongBuilder WithDeclarativeConfig(string configFilePath)
    {
        return WithResourceMapping(new FileInfo(configFilePath), new FileInfo(DeclarativeConfigFilePath))
            .WithEnvironment("KONG_DECLARATIVE_CONFIG", DeclarativeConfigFilePath);
    }

    /// <inheritdoc />
    public override KongContainer Build()
    {
        Validate();
        return new KongContainer(DockerResourceConfiguration);
    }

    /// <inheritdoc />
    protected override KongBuilder Init()
    {
        // Kong loads the declarative configuration before the Admin API responds.
        return base.Init()
            .WithPortBinding(KongProxyPort, true)
            .WithPortBinding(KongAdminPort, true)
            .WithEnvironment("KONG_DATABASE", "off")
            .WithEnvironment("KONG_ADMIN_LISTEN", "0.0.0.0:" + KongAdminPort)
            .WithEnvironment("KONG_ANONYMOUS_REPORTS", "off")
            .WithConnectionStringProvider(() => new KongConnectionStringProvider())
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request =>
                request.ForPath("/status").ForPort(KongAdminPort)));
    }

    /// <inheritdoc />
    protected override KongBuilder Clone(IResourceConfiguration<CreateContainerParameters> resourceConfiguration)
    {
        return Merge(DockerResourceConfiguration, new KongConfiguration(resourceConfiguration));
    }

    /// <inheritdoc />
    protected override KongBuilder Clone(IContainerConfiguration resourceConfiguration)
    {
        return Merge(DockerResourceConfiguration, new KongConfiguration(resourceConfiguration));
    }

    /// <inheritdoc />
    protected override KongBuilder Merge(KongConfiguration oldValue, KongConfiguration newValue)
    {
        return new KongBuilder(new KongConfiguration(oldValue, newValue));
    }
}
