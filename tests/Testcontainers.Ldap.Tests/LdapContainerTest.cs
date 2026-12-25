namespace Testcontainers.Ldap;

public abstract class LdapContainerTest : IAsyncLifetime
{
    // # --8<-- [start:UseLdapContainer]
    private readonly LdapContainer _ldapContainer;

    private protected LdapContainerTest(LdapContainer ldapContainer)
    {
        _ldapContainer = ldapContainer;
    }

    public async ValueTask InitializeAsync()
    {
        await _ldapContainer.StartAsync()
            .ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore()
            .ConfigureAwait(false);

        GC.SuppressFinalize(this);
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task AdminBindSucceeds()
    {
        // Given
        using var connection = new LdapConnection();
        var ldapUri = new Uri(_ldapContainer.GetConnectionString());

        // When
        await connection.ConnectAsync(ldapUri.DnsSafeHost, ldapUri.Port, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        await connection.BindAsync(_ldapContainer.GetBindDn(), _ldapContainer.GetPassword(), TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // Then
        Assert.True(connection.Bound);
        Assert.Equal(_ldapContainer.GetConnectionString(), _ldapContainer.GetConnectionString(ConnectionMode.Host));
    }

    protected virtual ValueTask DisposeAsyncCore()
    {
        return _ldapContainer.DisposeAsync();
    }
    // # --8<-- [end:UseLdapContainer]

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task WrongPasswordBindFails()
    {
        // Given
        using var connection = new LdapConnection();

        await connection.ConnectAsync(_ldapContainer.Hostname, _ldapContainer.GetLdapPort(), TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // When
        var exception = await Assert.ThrowsAsync<LdapException>(() => connection.BindAsync(_ldapContainer.GetBindDn(), "wrong-password", TestContext.Current.CancellationToken))
            .ConfigureAwait(true);

        // Then
        Assert.False(connection.Bound);
        Assert.Equal(LdapException.InvalidCredentials, exception.ResultCode);
    }

    [UsedImplicitly]
    public sealed class LdapDefaultConfiguration : LdapContainerTest
    {
        public LdapDefaultConfiguration()
            : base(new LdapBuilder(TestSession.GetImageFromDockerfile()).Build())
        {
        }
    }

    [UsedImplicitly]
    public sealed class LdapCustomBaseDnConfiguration : LdapContainerTest
    {
        private const string CustomBaseDn = "dc=testcontainers,dc=org";

        public LdapCustomBaseDnConfiguration()
            : base(new LdapBuilder(TestSession.GetImageFromDockerfile())
                .WithBaseDn(CustomBaseDn)
                .Build())
        {
        }

        [Fact]
        [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
        public void BaseDnReturnsCustomValue()
        {
            Assert.Equal(CustomBaseDn, _ldapContainer.GetBaseDn());
            Assert.Equal("cn=admin,ou=people," + CustomBaseDn, _ldapContainer.GetBindDn());
        }
    }

    [UsedImplicitly]
    public sealed class LdapCustomPasswordConfiguration : LdapContainerTest
    {
        private const string CustomPassword = "adminPas$word";

        public LdapCustomPasswordConfiguration()
            : base(new LdapBuilder(TestSession.GetImageFromDockerfile())
                .WithPassword(CustomPassword)
                .Build())
        {
        }

        [Fact]
        [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
        public void PasswordReturnsCustomValue()
        {
            Assert.Equal(CustomPassword, _ldapContainer.GetPassword());
        }
    }

    [UsedImplicitly]
    public sealed class LdapEnvironmentOverrideConfiguration : LdapContainerTest
    {
        private const string OverriddenBaseDn = "dc=testcontainers,dc=org";

        private const string OverriddenPassword = "adminPas$word";

        public LdapEnvironmentOverrideConfiguration()
            : base(new LdapBuilder(TestSession.GetImageFromDockerfile())
                .WithBaseDn("dc=a,dc=com")
                .WithPassword("password")
                .WithEnvironment("LLDAP_LDAP_BASE_DN", OverriddenBaseDn)
                .WithEnvironment("LLDAP_LDAP_USER_PASS", OverriddenPassword)
                .Build())
        {
        }

        [Fact]
        [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
        public void AccessorsReturnEnvironmentOverride()
        {
            Assert.Equal(OverriddenBaseDn, _ldapContainer.GetBaseDn());
            Assert.Equal("cn=admin,ou=people," + OverriddenBaseDn, _ldapContainer.GetBindDn());
            Assert.Equal(OverriddenPassword, _ldapContainer.GetPassword());
        }
    }

    [UsedImplicitly]
    public sealed class LdapCustomUsernameConfiguration : LdapContainerTest
    {
        private const string CustomUsername = "root";

        public LdapCustomUsernameConfiguration()
            : base(new LdapBuilder(TestSession.GetImageFromDockerfile())
                .WithEnvironment("LLDAP_LDAP_USER_DN", CustomUsername)
                .Build())
        {
        }

        [Fact]
        [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
        public void UsernameReturnsEnvironmentOverride()
        {
            Assert.Equal(CustomUsername, _ldapContainer.GetUsername());
            Assert.Equal("cn=root,ou=people," + _ldapContainer.GetBaseDn(), _ldapContainer.GetBindDn());
        }
    }

    [UsedImplicitly]
    public sealed class LdapEffectiveDockerConfiguration : LdapContainerTest
    {
        private const string BaseDn = "dc=effective,dc=test";

        private const string Password = "effective-secret";

        private const string Username = "root";

        public LdapEffectiveDockerConfiguration()
            : base(new LdapBuilder(TestSession.GetImageFromDockerfile())
                .WithEnvironment(new Dictionary<string, string>
                {
                    ["LLDAP_LDAP_BASE_DN"] = BaseDn,
                    ["LLDAP_LDAP_USER_PASS"] = Password,
                    ["LLDAP_LDAP_USER_DN"] = Username,
                })
                .Build())
        {
        }

        [Fact]
        [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
        public async Task AccessorsMatchDockerEnvironment()
        {
            var baseDn = await ReadEnvironmentAsync("LLDAP_LDAP_BASE_DN")
                .ConfigureAwait(true);
            var password = await ReadEnvironmentAsync("LLDAP_LDAP_USER_PASS")
                .ConfigureAwait(true);
            var username = await ReadEnvironmentAsync("LLDAP_LDAP_USER_DN")
                .ConfigureAwait(true);

            Assert.Equal(baseDn, _ldapContainer.GetBaseDn());
            Assert.Equal(password, _ldapContainer.GetPassword());
            Assert.Equal(username, _ldapContainer.GetUsername());
            Assert.Equal("cn=" + username + ",ou=people," + baseDn, _ldapContainer.GetBindDn());

            var connectionString = new Uri(_ldapContainer.GetConnectionString());
            Assert.Equal("ldap", connectionString.Scheme);
            Assert.Equal(_ldapContainer.Hostname, connectionString.DnsSafeHost);
            Assert.Equal(_ldapContainer.GetLdapPort(), connectionString.Port);
            Assert.Equal(_ldapContainer.GetMappedPublicPort(LdapBuilder.LdapPort), _ldapContainer.GetLdapPort());
        }

        private async Task<string> ReadEnvironmentAsync(string name)
        {
            var execResult = await _ldapContainer.ExecAsync(new[] { "/bin/sh", "-c", "printenv " + name }, TestContext.Current.CancellationToken)
                .ConfigureAwait(false);

            Assert.Equal(0, execResult.ExitCode);
            return execResult.Stdout.Trim();
        }
    }
}
