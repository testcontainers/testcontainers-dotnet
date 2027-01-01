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
    public void WithBaseDnThrowsWhenEmpty()
    {
        Assert.Throws<ArgumentException>(() => new LdapBuilder(TestSession.GetImageFromDockerfile()).WithBaseDn(string.Empty).Build());
    }

    [Fact]
    public void WithPasswordThrowsWhenEmpty()
    {
        Assert.Throws<ArgumentException>(() => new LdapBuilder(TestSession.GetImageFromDockerfile()).WithPassword(string.Empty).Build());
    }

    [Fact]
    public void BuildThrowsWhenPasswordShorterThanEightCharacters()
    {
        Assert.Throws<ArgumentException>(() => new LdapBuilder(TestSession.GetImageFromDockerfile()).WithPassword("1234567").Build());
    }

    [Fact]
    public void BuildThrowsWhenEnvironmentPasswordShorterThanEightCharacters()
    {
        Assert.Throws<ArgumentException>(() => new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithPassword("12345678")
            .WithEnvironment("LLDAP_LDAP_USER_PASS", "1234567")
            .Build());
    }

    [Fact]
    public void BuildSucceedsWhenPasswordHasEightUtf8Bytes()
    {
        var exception = Record.Exception(() => new LdapBuilder(TestSession.GetImageFromDockerfile()).WithPassword("12345678").Build());
        Assert.Null(exception);
    }

    [Fact]
    public void BuildSucceedsWhenPasswordHasAtLeastEightUtf8Bytes()
    {
        const string password = "pässwör";

        Assert.Equal(7, password.Length);
        Assert.True(Encoding.UTF8.GetByteCount(password) >= 8);

        var exception = Record.Exception(() => new LdapBuilder(TestSession.GetImageFromDockerfile()).WithPassword(password).Build());
        Assert.Null(exception);
    }

    [Fact]
    public void BuildThrowsWhenUsernameContainsComma()
    {
        Assert.Throws<ArgumentException>(() => new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithEnvironment("LLDAP_LDAP_USER_DN", "admin,test")
            .Build());
    }

    [Fact]
    public void BuildThrowsWhenUsernameContainsPlus()
    {
        Assert.Throws<ArgumentException>(() => new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithEnvironment("LLDAP_LDAP_USER_DN", "admin+test")
            .Build());
    }

    [Fact]
    public void SimpleUsernameProducesUnescapedBindDn()
    {
        var ldapContainer = new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithEnvironment("LLDAP_LDAP_USER_DN", "root")
            .Build();

        Assert.Equal("root", ldapContainer.GetUsername());
        Assert.Equal("cn=root,ou=people," + LdapBuilder.DefaultBaseDn, ldapContainer.GetBindDn());
    }

    [Fact]
    public void LdapUriUsesDnsSafeHostForIpv6Loopback()
    {
        var connectionString = new Uri(new UriBuilder("ldap", "::1", LdapBuilder.LdapPort).ToString());

        Assert.Equal("[::1]", connectionString.Host);
        Assert.Equal("::1", connectionString.DnsSafeHost);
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

    [Fact]
    public void GenericEnvironmentDictionaryOverrideUpdatesAccessors()
    {
        var environments = new Dictionary<string, string>
        {
            ["LLDAP_LDAP_BASE_DN"] = "dc=dict,dc=test",
            ["LLDAP_LDAP_USER_PASS"] = "dict-secret",
            ["LLDAP_LDAP_USER_DN"] = "root",
        };

        var ldapContainer = new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithEnvironment(environments)
            .Build();

        Assert.Equal("dc=dict,dc=test", ldapContainer.GetBaseDn());
        Assert.Equal("dict-secret", ldapContainer.GetPassword());
        Assert.Equal("root", ldapContainer.GetUsername());
        Assert.Equal("cn=root,ou=people,dc=dict,dc=test", ldapContainer.GetBindDn());
    }

    [Fact]
    public void UnrelatedEnvironmentDoesNotChangeAccessors()
    {
        var ldapContainer = new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithBaseDn("dc=keep,dc=me")
            .WithPassword("keep-secret")
            .WithEnvironment("LLDAP_JWT_SECRET", "another-jwt-secret-value")
            .Build();

        Assert.Equal("dc=keep,dc=me", ldapContainer.GetBaseDn());
        Assert.Equal("keep-secret", ldapContainer.GetPassword());
        Assert.Equal(LdapBuilder.DefaultUsername, ldapContainer.GetUsername());
        Assert.Equal("cn=admin,ou=people,dc=keep,dc=me", ldapContainer.GetBindDn());
    }

    [Fact]
    public void CloneKeepsEffectiveAccessorValues()
    {
        var originalBuilder = new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithBaseDn("dc=clone,dc=test")
            .WithPassword("clone-secret")
            .WithEnvironment("LLDAP_LDAP_USER_DN", "root");

        var clonedContainer = originalBuilder
            .WithEnvironment("LLDAP_JWT_SECRET", "cloned-jwt-secret-value")
            .Build();

        var originalContainer = originalBuilder.Build();

        Assert.Equal("dc=clone,dc=test", originalContainer.GetBaseDn());
        Assert.Equal("clone-secret", originalContainer.GetPassword());
        Assert.Equal("root", originalContainer.GetUsername());
        Assert.Equal("cn=root,ou=people,dc=clone,dc=test", originalContainer.GetBindDn());

        Assert.Equal(originalContainer.GetBaseDn(), clonedContainer.GetBaseDn());
        Assert.Equal(originalContainer.GetPassword(), clonedContainer.GetPassword());
        Assert.Equal(originalContainer.GetUsername(), clonedContainer.GetUsername());
        Assert.Equal(originalContainer.GetBindDn(), clonedContainer.GetBindDn());
    }

    [Fact]
    public void MergeKeepsPreviousEnvironmentOverrides()
    {
        var ldapContainer = new LdapBuilder(TestSession.GetImageFromDockerfile())
            .WithEnvironment("LLDAP_LDAP_BASE_DN", "dc=merged,dc=org")
            .WithEnvironment("LLDAP_LDAP_USER_DN", "root")
            .WithPassword("merged-secret")
            .Build();

        Assert.Equal("dc=merged,dc=org", ldapContainer.GetBaseDn());
        Assert.Equal("root", ldapContainer.GetUsername());
        Assert.Equal("merged-secret", ldapContainer.GetPassword());
        Assert.Equal("cn=root,ou=people,dc=merged,dc=org", ldapContainer.GetBindDn());
    }
}
