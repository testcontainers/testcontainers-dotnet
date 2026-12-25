namespace Testcontainers.Ldap;

/// <summary>
/// Provides the LDAP connection string.
/// </summary>
internal sealed class LdapConnectionStringProvider : ContainerConnectionStringProvider<LdapContainer, LdapConfiguration>
{
    /// <inheritdoc />
    protected override string GetHostConnectionString()
    {
        return Container.GetConnectionString();
    }
}
