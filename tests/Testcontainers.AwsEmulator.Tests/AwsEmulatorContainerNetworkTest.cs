namespace Testcontainers.AwsEmulator;

public sealed class AwsEmulatorContainerNetworkTest : IAsyncLifetime
{
    private const string NetworkAlias = "aws";

    private const string CertificateFilePath = "/ca/tls-ca.pem";

    // The TLS front end of the community image writes the CA that signs
    // the certificate for the names in EMULATOR_TLS_NAMES to this file.
    private static readonly string TlsCertificateFilePath = string.Join("/", AwsEmulatorBuilder.HomeDirectoryPath, ".aws", "emulator", AwsEmulatorBuilder.AwsEmulatorPort, "tls-ca.pem");

    private readonly INetwork _network;

    private readonly AwsEmulatorContainer _awsEmulatorContainer;

    private IContainer _awsCliContainer;

    public AwsEmulatorContainerNetworkTest()
    {
        _network = new NetworkBuilder()
            .Build();

        // # --8<-- [start:CreateAwsEmulatorNetworkContainer]
        _awsEmulatorContainer = new AwsEmulatorBuilder(TestSession.GetImageFromDockerfile())
            .WithNetwork(_network)
            .WithNetworkAliases(NetworkAlias)
            .WithEnvironment("EMULATOR_TLS_NAMES", NetworkAlias)
            .Build();
        // # --8<-- [end:CreateAwsEmulatorNetworkContainer]
    }

    public async ValueTask InitializeAsync()
    {
        await _awsEmulatorContainer.StartAsync()
            .ConfigureAwait(false);

        var certificateBytes = await _awsEmulatorContainer.ReadFileAsync(TlsCertificateFilePath)
            .ConfigureAwait(false);

        var credentials = await _awsEmulatorContainer.GetCredentialsAsync()
            .ConfigureAwait(false);

        // # --8<-- [start:CreateAwsCliContainer]
        _awsCliContainer = new ContainerBuilder(TestSession.GetImageFromDockerfile(stage: "aws-cli"))
            .WithNetwork(_network)
            .WithEntrypoint(CommonCommands.SleepInfinity)
            .WithResourceMapping(certificateBytes, CertificateFilePath)
            .WithEnvironment("AWS_ENDPOINT_URL", $"https://{NetworkAlias}:{AwsEmulatorBuilder.AwsEmulatorPort}")
            .WithEnvironment("AWS_CA_BUNDLE", CertificateFilePath)
            .WithEnvironment("AWS_ACCESS_KEY_ID", credentials.AccessKey)
            .WithEnvironment("AWS_SECRET_ACCESS_KEY", credentials.SecretKey)
            .WithEnvironment("AWS_REGION", AwsEmulatorBuilder.Region)
            .Build();
        // # --8<-- [end:CreateAwsCliContainer]

        await _awsCliContainer.StartAsync()
            .ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_awsCliContainer != null)
        {
            await _awsCliContainer.DisposeAsync()
                .ConfigureAwait(false);
        }

        await _awsEmulatorContainer.DisposeAsync()
            .ConfigureAwait(false);

        await _network.DisposeAsync()
            .ConfigureAwait(false);
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task GetCallerIdentityFromAnotherContainer()
    {
        // Given
        var command = new[] { "aws", "sts", "get-caller-identity", "--query", "Account", "--output", "text" };

        // When
        var execResult = await _awsCliContainer.ExecAsync(command, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // Then
        Assert.True(0L.Equals(execResult.ExitCode), execResult.Stderr);
        Assert.Equal("000000000000", execResult.Stdout.Trim());
    }
}
