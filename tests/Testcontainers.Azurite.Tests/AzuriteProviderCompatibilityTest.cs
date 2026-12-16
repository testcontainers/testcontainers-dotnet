namespace Testcontainers.Azurite;

public sealed class AzuriteProviderCompatibilityTest
{
    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task NamedConnectionStringRequiresConfiguredProvider()
    {
        await using var container = new AzuriteBuilder(TestSession.GetImageFromDockerfile())
            .Build();

        DotNet.Testcontainers.Configurations.IConnectionStringProvider provider = container;

        Assert.Throws<DotNet.Testcontainers.Containers.ConnectionStringProviderNotConfiguredException>(
            () => provider.GetConnectionString("blob"));
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task CustomProviderOverridesNamedAndDefaultConnectionStrings()
    {
        await using var container = new AzuriteBuilder(TestSession.GetImageFromDockerfile())
            .WithConnectionStringProvider(() => new CustomProvider())
            .Build();

        DotNet.Testcontainers.Configurations.IConnectionStringProvider provider = container;

        Assert.Throws<DotNet.Testcontainers.Containers.ConnectionStringProviderNotConfiguredException>(
            () => provider.GetConnectionString("blob"));

        await container.StartAsync(TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Equal("custom-default", provider.GetConnectionString());
        Assert.Equal("custom-default", provider.GetConnectionString(ConnectionMode.Host));

        Assert.Equal("custom-blob", provider.GetConnectionString("blob"));
        Assert.Equal("custom-blob", provider.GetConnectionString("blob", ConnectionMode.Host));

        Assert.Equal("custom-default", provider.GetConnectionString(string.Empty));
        Assert.Equal("custom-default", provider.GetConnectionString((string)null));

        Assert.Throws<DotNet.Testcontainers.Containers.ConnectionStringNameNotSupportedException>(
            () => provider.GetConnectionString("unknown"));
    }

    private sealed class CustomProvider
        : DotNet.Testcontainers.Configurations.ContainerConnectionStringProvider<AzuriteContainer, AzuriteConfiguration>
    {
        public override string GetConnectionString(string name, ConnectionMode connectionMode = ConnectionMode.Host)
        {
            if (name == "blob" && connectionMode == ConnectionMode.Host)
            {
                return "custom-blob";
            }

            return base.GetConnectionString(name, connectionMode);
        }

        protected override string GetHostConnectionString()
        {
            return "custom-default";
        }
    }
}
