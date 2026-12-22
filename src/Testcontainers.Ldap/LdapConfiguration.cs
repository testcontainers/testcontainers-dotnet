namespace Testcontainers.Ldap;

/// <inheritdoc cref="ContainerConfiguration" />
[PublicAPI]
public sealed class LdapConfiguration : ContainerConfiguration
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LdapConfiguration" /> class.
    /// </summary>
    /// <param name="baseDn">The LDAP base DN.</param>
    /// <param name="password">The LDAP admin password.</param>
    public LdapConfiguration(string baseDn = null, string password = null)
    {
        BaseDn = baseDn;
        Password = password;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LdapConfiguration" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    public LdapConfiguration(IResourceConfiguration<CreateContainerParameters> resourceConfiguration)
        : base(resourceConfiguration)
    {
        // Passes the configuration upwards to the base implementations to create an updated immutable copy.
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LdapConfiguration" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    public LdapConfiguration(IContainerConfiguration resourceConfiguration)
        : base(resourceConfiguration)
    {
        // Passes the configuration upwards to the base implementations to create an updated immutable copy.
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LdapConfiguration" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    public LdapConfiguration(LdapConfiguration resourceConfiguration)
        : this(new LdapConfiguration(), resourceConfiguration)
    {
        // Passes the configuration upwards to the base implementations to create an updated immutable copy.
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LdapConfiguration" /> class.
    /// </summary>
    /// <param name="oldValue">The old Docker resource configuration.</param>
    /// <param name="newValue">The new Docker resource configuration.</param>
    public LdapConfiguration(LdapConfiguration oldValue, LdapConfiguration newValue)
        : base(oldValue, newValue)
    {
        BaseDn = BuildConfiguration.Combine(oldValue.BaseDn, newValue.BaseDn);
        Password = BuildConfiguration.Combine(oldValue.Password, newValue.Password);
    }

    /// <summary>
    /// Gets the LDAP base DN.
    /// </summary>
    public string BaseDn { get; }

    /// <summary>
    /// Gets the LDAP admin password.
    /// </summary>
    public string Password { get; }
}
