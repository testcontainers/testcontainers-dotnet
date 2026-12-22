namespace Testcontainers.Ldap;

public sealed class LdapBuilderTest
{
    [Fact]
    public void WithBaseDnThrowsWhenNull()
    {
        Assert.Throws<ArgumentException>(() => new LdapBuilder(TestSession.GetImageFromDockerfile()).WithBaseDn(null));
    }

    [Fact]
    public void WithPasswordThrowsWhenNull()
    {
        Assert.Throws<ArgumentException>(() => new LdapBuilder(TestSession.GetImageFromDockerfile()).WithPassword(null));
    }

    [Fact]
    public void ValidOverridesBuild()
    {
        var exception = Record.Exception(() => new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithBaseDn("dc=testcontainers,dc=org")
            .WithPassword("adminPas$word")
            .Build());

        Assert.Null(exception);
    }

    [Fact]
    public void EnvironmentOverrideAfterWithBaseDnUpdatesAccessors()
    {
        const string overriddenBaseDn = "dc=b,dc=com";

        var ldapContainer = new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithBaseDn("dc=a,dc=com")
            .WithEnvironment("LLDAP_LDAP_BASE_DN", overriddenBaseDn)
            .Build();

        Assert.Equal(overriddenBaseDn, ldapContainer.GetBaseDn());
        Assert.Equal("cn=admin,ou=people," + overriddenBaseDn, ldapContainer.GetBindDn());
    }

    [Fact]
    public void EnvironmentOverrideAfterWithPasswordUpdatesAccessors()
    {
        const string overriddenPassword = "overridden-password";

        var ldapContainer = new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithPassword("password")
            .WithEnvironment("LLDAP_LDAP_USER_PASS", overriddenPassword)
            .Build();

        Assert.Equal(overriddenPassword, ldapContainer.GetPassword());
    }

    [Fact]
    public void EnvironmentOverrideUserDnUpdatesAccessors()
    {
        const string overriddenUsername = "root";

        var ldapContainer = new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithEnvironment("LLDAP_LDAP_USER_DN", overriddenUsername)
            .Build();

        Assert.Equal(overriddenUsername, ldapContainer.GetUsername());
        Assert.Equal("cn=root,ou=people," + LdapBuilder.DefaultBaseDn, ldapContainer.GetBindDn());
    }

    [Fact]
    public void DefaultUsernameIsUsedWhenUserDnIsNotSet()
    {
        var ldapContainer = new LdapBuilder(TestSession.GetImageFromDockerfile())
            .Build();

        Assert.Equal(LdapBuilder.DefaultUsername, ldapContainer.GetUsername());
        Assert.Equal("cn=admin,ou=people," + LdapBuilder.DefaultBaseDn, ldapContainer.GetBindDn());
    }
}
