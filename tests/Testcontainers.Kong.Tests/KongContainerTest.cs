namespace Testcontainers.Kong;

public abstract class KongContainerTest : IAsyncLifetime
{
    private readonly KongContainer _kongContainer;

    private KongContainerTest(KongContainer kongContainer)
    {
        _kongContainer = kongContainer;
    }

    public async ValueTask InitializeAsync()
    {
        await _kongContainer.StartAsync()
            .ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore()
            .ConfigureAwait(false);

        GC.SuppressFinalize(this);
    }

    protected virtual ValueTask DisposeAsyncCore()
    {
        return _kongContainer.DisposeAsync();
    }

    [UsedImplicitly]
    public sealed class KongDefaultConfiguration : KongContainerTest
    {
        public KongDefaultConfiguration()
            : base(new KongBuilder(TestSession.GetImageFromDockerfile()).Build())
        {
        }

        [Fact]
        [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
        public async Task ProxyWithoutRoutesReturnsHttpStatusCodeNotFound()
        {
            // Given
            using var httpClient = new HttpClient();
            httpClient.BaseAddress = new Uri(_kongContainer.GetProxyAddress());

            // When
            using var httpResponse = await httpClient.GetAsync("/", TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            // Then
            Assert.Equal(HttpStatusCode.NotFound, httpResponse.StatusCode);
            Assert.Equal(_kongContainer.GetProxyAddress(), _kongContainer.GetConnectionString());
        }

        [Fact]
        [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
        public async Task AdminApiReturnsHttpStatusCodeOk()
        {
            // Given
            using var httpClient = new HttpClient();
            httpClient.BaseAddress = new Uri(_kongContainer.GetAdminAddress());

            // When
            using var httpResponse = await httpClient.GetAsync("/services", TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            // Then
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
        }
    }

    [UsedImplicitly]
    public sealed class KongDeclarativeConfiguration : KongContainerTest
    {
        public KongDeclarativeConfiguration()
            // # --8<-- [start:CreateKongContainer]
            : base(new KongBuilder(TestSession.GetImageFromDockerfile())
                .WithDeclarativeConfig("kong.yml")
                .Build())
            // # --8<-- [end:CreateKongContainer]
        {
        }

        // # --8<-- [start:UseKongContainer]
        [Theory]
        [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
        [InlineData("secret", HttpStatusCode.OK)]
        [InlineData("invalid", HttpStatusCode.Unauthorized)]
        public async Task RouteAppliesKeyAuthPlugin(string apiKey, HttpStatusCode expectedStatusCode)
        {
            // Given
            using var httpClient = new HttpClient();
            httpClient.BaseAddress = new Uri(_kongContainer.GetProxyAddress());
            httpClient.DefaultRequestHeaders.Add("apikey", apiKey);

            // When
            using var httpResponse = await httpClient.GetAsync("/admin-api/status", TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            // Then
            Assert.Equal(expectedStatusCode, httpResponse.StatusCode);
        }
        // # --8<-- [end:UseKongContainer]
    }
}
