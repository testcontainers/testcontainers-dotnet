using System.Text;

namespace Testcontainers.Ldap;

/// <inheritdoc cref="ContainerBuilder{TBuilderEntity, TContainerEntity, TConfigurationEntity}" />
[PublicAPI]
public sealed class LdapBuilder : ContainerBuilder<LdapBuilder, LdapContainer, LdapConfiguration>
{
    public const ushort LdapPort = 3890;

    public const ushort WebPort = 17170;

    public const string DefaultBaseDn = "dc=example,dc=com";

    public const string DefaultUsername = "admin";

    public const string DefaultPassword = "password";

    public const string DefaultJwtSecret = "testcontainers-lldap-jwt-secret-key";

    /// <summary>
    /// Initializes a new instance of the <see cref="LdapBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// The full Docker image name, including the image repository and tag
    /// (e.g., <c>lldap/lldap:v0.6.4-alpine</c>).
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://hub.docker.com/r/lldap/lldap/tags" />.
    /// <include file="LdapBuilder.Generated.xml" path="doc/member[@name='ctor']/*" />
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
    /// <include file="LdapBuilder.Generated.xml" path="doc/member[@name='ctor']/*" />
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

    /// <summary>
    /// Sets the LDAP base DN.
    /// </summary>
    /// <remarks>
    /// <include file="LdapBuilder.Generated.xml" path="doc/member[@name='WithBaseDn(System.String)']/*" />
    /// </remarks>
    /// <param name="baseDn">The LDAP base DN.</param>
    /// <returns>A configured instance of <see cref="LdapBuilder" />.</returns>
    public LdapBuilder WithBaseDn(string baseDn)
    {
        _ = Guard.Argument(baseDn, nameof(baseDn))
            .NotNull();

        return WithEnvironment("LLDAP_LDAP_BASE_DN", baseDn);
    }

    /// <summary>
    /// Sets the LDAP admin password.
    /// </summary>
    /// <remarks>
    /// The password must be at least 8 UTF-8 bytes long, as enforced by LLDAP on first startup.
    /// <include file="LdapBuilder.Generated.xml" path="doc/member[@name='WithPassword(System.String)']/*" />
    /// </remarks>
    /// <param name="password">The LDAP admin password.</param>
    /// <returns>A configured instance of <see cref="LdapBuilder" />.</returns>
    public LdapBuilder WithPassword(string password)
    {
        _ = Guard.Argument(password, nameof(password))
            .NotNull();

        return WithEnvironment("LLDAP_LDAP_USER_PASS", password);
    }

    /// <inheritdoc />
    public override LdapContainer Build()
    {
        Validate();
        return new LdapContainer(DockerResourceConfiguration);
    }

    /// <inheritdoc />
    protected override LdapBuilder Init()
    {
        return base.Init()
            .WithPortBinding(LdapPort, true)
            .WithPortBinding(WebPort, true)
            .WithBaseDn(DefaultBaseDn)
            .WithPassword(DefaultPassword)
            .WithEnvironment("LLDAP_JWT_SECRET", DefaultJwtSecret)
            .WithConnectionStringProvider(() => new LdapConnectionStringProvider())
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request =>
                request.ForPath("/health").ForPort(WebPort)));
    }

    /// <inheritdoc />
    protected override void Validate()
    {
        base.Validate();

        _ = Guard.Argument(DockerResourceConfiguration.Environments["LLDAP_LDAP_BASE_DN"], "BaseDn")
            .NotNull()
            .NotEmpty();

        var password = DockerResourceConfiguration.Environments["LLDAP_LDAP_USER_PASS"];

        _ = Guard.Argument(password, "Password")
            .NotNull()
            .NotEmpty();

        if (Encoding.UTF8.GetByteCount(password) < 8)
        {
            throw new ArgumentException("The LDAP admin password must be at least 8 UTF-8 bytes long, as enforced by LLDAP.", nameof(password));
        }

        var username = DockerResourceConfiguration.Environments.TryGetValue("LLDAP_LDAP_USER_DN", out var userDn)
            ? userDn
            : DefaultUsername;

        if (ContainsLdapDnMetacharacter(username))
        {
            throw new ArgumentException("The LDAP admin username must not contain LDAP DN metacharacters.", nameof(username));
        }
    }

    private static bool ContainsLdapDnMetacharacter(string username)
    {
        if (string.IsNullOrEmpty(username))
        {
            return false;
        }

        if (username[0] is '#' or ' ' || username[username.Length - 1] is ' ')
        {
            return true;
        }

        foreach (var character in username)
        {
            if (character is '"' or '\\' or '+' or ',' or ';' or '<' or '>' or '=')
            {
                return true;
            }
        }

        return false;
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
