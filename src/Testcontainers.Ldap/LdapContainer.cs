using System.Text;

namespace Testcontainers.Ldap;

/// <inheritdoc cref="DockerContainer" />
[PublicAPI]
public sealed class LdapContainer : DockerContainer
{
    private readonly LdapConfiguration _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="LdapContainer" /> class.
    /// </summary>
    /// <param name="configuration">The container configuration.</param>
    public LdapContainer(LdapConfiguration configuration)
        : base(configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Gets the mapped LDAP port.
    /// </summary>
    /// <returns>The mapped LDAP port.</returns>
    public ushort GetLdapPort()
    {
        return GetMappedPublicPort(LdapBuilder.LdapPort);
    }

    /// <summary>
    /// Gets the LDAP connection string.
    /// </summary>
    /// <returns>The LDAP connection string.</returns>
    public string GetConnectionString()
    {
        return new UriBuilder("ldap", Hostname, GetLdapPort()).ToString();
    }

    /// <summary>
    /// Gets the LDAP base DN.
    /// </summary>
    /// <returns>The LDAP base DN.</returns>
    public string GetBaseDn()
    {
        return _configuration.Environments["LLDAP_LDAP_BASE_DN"];
    }

    /// <summary>
    /// Gets the LDAP admin username.
    /// </summary>
    /// <returns>The LDAP admin username.</returns>
    public string GetUsername()
    {
        return _configuration.Environments.TryGetValue("LLDAP_LDAP_USER_DN", out var username) ? username : LdapBuilder.DefaultUsername;
    }

    /// <summary>
    /// Gets the LDAP admin bind DN.
    /// </summary>
    /// <returns>The LDAP admin bind DN.</returns>
    public string GetBindDn()
    {
        return "cn=" + EscapeRdnValue(GetUsername()) + ",ou=people," + GetBaseDn();
    }

    /// <summary>
    /// Gets the LDAP admin password.
    /// </summary>
    /// <returns>The LDAP admin password.</returns>
    public string GetPassword()
    {
        return _configuration.Environments["LLDAP_LDAP_USER_PASS"];
    }

    private static string EscapeRdnValue(string value)
    {
        var escaped = new StringBuilder(value.Length);

        for (var i = 0; i < value.Length; i++)
        {
            var character = value[i];

            if (character is '"' or '\\' or '+' or ',' or ';' or '<' or '>' or '=')
            {
                escaped.Append('\\');
                escaped.Append(character);
            }
            else if (character is ' ' && (i == 0 || i == value.Length - 1))
            {
                escaped.Append("\\ ");
            }
            else if (character is '#' && i == 0)
            {
                escaped.Append("\\#");
            }
            else
            {
                escaped.Append(character);
            }
        }

        return escaped.ToString();
    }
}
