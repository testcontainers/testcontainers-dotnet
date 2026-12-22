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
}
