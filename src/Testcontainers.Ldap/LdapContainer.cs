namespace Testcontainers.Ldap;

/// <inheritdoc cref="DockerContainer" />
[PublicAPI]
public sealed class LdapContainer : DockerContainer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LdapContainer" /> class.
    /// </summary>
    /// <param name="configuration">The container configuration.</param>
    public LdapContainer(LdapConfiguration configuration)
        : base(configuration)
    {
    }
}
