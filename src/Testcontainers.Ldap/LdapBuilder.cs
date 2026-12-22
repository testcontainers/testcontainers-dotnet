namespace Testcontainers.Ldap;

/// <inheritdoc cref="ContainerBuilder{TBuilderEntity, TContainerEntity, TConfigurationEntity}" />
[PublicAPI]
public sealed class LdapBuilder : ContainerBuilder<LdapBuilder, LdapContainer, LdapConfiguration>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LdapBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// The full Docker image name, including the image repository and tag
    /// (e.g., <c>lldap/lldap:v0.6.4-alpine</c>).
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://hub.docker.com/r/lldap/lldap/tags" />.
    /// </remarks>
    public LdapBuilder(string image)
        : this(new DockerImage(image))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LdapBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// An <see cref="IImage" /> instance that specifies the Docker image to be used
    /// for the container builder configuration.
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://hub.docker.com/r/lldap/lldap/tags" />.
    /// </remarks>
    public LdapBuilder(IImage image)
        : this(new LdapConfiguration())
    {
        DockerResourceConfiguration = Init().WithImage(image).DockerResourceConfiguration;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LdapBuilder" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    private LdapBuilder(LdapConfiguration resourceConfiguration)
        : base(resourceConfiguration)
    {
        DockerResourceConfiguration = resourceConfiguration;
    }

    /// <inheritdoc />
    protected override LdapConfiguration DockerResourceConfiguration { get; }

    /// <inheritdoc />
    public override LdapContainer Build()
    {
        Validate();
        return new LdapContainer(DockerResourceConfiguration);
    }

    /// <inheritdoc />
    protected override LdapBuilder Clone(IResourceConfiguration<CreateContainerParameters> resourceConfiguration)
    {
        return Merge(DockerResourceConfiguration, new LdapConfiguration(resourceConfiguration));
    }

    /// <inheritdoc />
    protected override LdapBuilder Clone(IContainerConfiguration resourceConfiguration)
    {
        return Merge(DockerResourceConfiguration, new LdapConfiguration(resourceConfiguration));
    }

    /// <inheritdoc />
    protected override LdapBuilder Merge(LdapConfiguration oldValue, LdapConfiguration newValue)
    {
        return new LdapBuilder(new LdapConfiguration(oldValue, newValue));
    }
}
