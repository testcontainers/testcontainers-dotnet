namespace Testcontainers.Tests;

using DotNet.Testcontainers.Builders;

public sealed class DockerEndpointDiscoveryTest
{
    private static readonly Uri DockerEndpoint = new Uri("tcp://docker.invalid:2375");

    [Fact]
    public async Task DiscoverySkipsAuthProviderThatIsNotApplicable()
    {
        // Given
        var notApplicableAuthProvider = new AuthProvider(false, Task.FromResult(true));
        var applicableAuthProvider = new AuthProvider(true, Task.FromResult(true));
        var discovery = new DockerEndpointDiscovery(() => new[] { notApplicableAuthProvider, applicableAuthProvider });
        var authConfig = new DeferredDockerEndpointAuthenticationConfiguration(discovery);

        // When
        await discovery.DiscoverAsync(authConfig, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // Then
        Assert.Same(applicableAuthProvider, discovery.GetAuthProvider());
        Assert.Equal(0, notApplicableAuthProvider.AvailabilityChecks);
    }

    [Fact]
    public async Task ResolvingDeferredConfigurationDiscoversEndpointOnce()
    {
        // Given
        var authProvider = new AuthProvider(true, Task.FromResult(true));
        var discovery = new DockerEndpointDiscovery(() => new[] { authProvider });
        var authConfig = new DeferredDockerEndpointAuthenticationConfiguration(discovery);

        // When
        await Task.WhenAll(discovery.DiscoverAsync(authConfig, TestContext.Current.CancellationToken), discovery.DiscoverAsync(authConfig, TestContext.Current.CancellationToken))
            .ConfigureAwait(true);

        _ = authConfig.Endpoint;
        _ = authConfig.AuthProvider;

        // Then
        Assert.Equal(1, authProvider.AvailabilityChecks);
        Assert.Equal(1, authProvider.AuthConfigCalls);
    }

    [Fact]
    public async Task ResolvingWithoutAvailableEndpointThrowsDockerUnavailableException()
    {
        // Given
        var authProvider = new AuthProvider(true, Task.FromResult(false));
        var discovery = new DockerEndpointDiscovery(() => new[] { authProvider });
        var authConfig = new DeferredDockerEndpointAuthenticationConfiguration(discovery);

        // When
        await discovery.DiscoverAsync(authConfig, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // Then
        Assert.Throws<DockerUnavailableException>(() => authConfig.Endpoint);
    }

    [Fact]
    public async Task CancellingStopsTheWaitButNotTheSharedDiscovery()
    {
        // Given
        var availableTaskSource = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var authProvider = new AuthProvider(true, availableTaskSource.Task);
        var discovery = new DockerEndpointDiscovery(() => new[] { authProvider });
        var authConfig = new DeferredDockerEndpointAuthenticationConfiguration(discovery);

        using var cts = new CancellationTokenSource();

        // When
        var discoverTask = discovery.DiscoverAsync(authConfig, cts.Token);

        await cts.CancelAsync()
            .ConfigureAwait(true);

        // Then
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => discoverTask)
            .ConfigureAwait(true);

        availableTaskSource.SetResult(true);

        await discovery.DiscoverAsync(authConfig, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Same(authProvider, discovery.GetAuthProvider());
        Assert.Equal(1, authProvider.AvailabilityChecks);
    }

    private sealed class AuthProvider : DockerEndpointAuthenticationProvider
    {
        private readonly bool _isApplicable;

        private readonly Task<bool> _isAvailable;

        private int _availabilityChecks;

        private int _authConfigCalls;

        public AuthProvider(bool isApplicable, Task<bool> isAvailable)
        {
            _isApplicable = isApplicable;
            _isAvailable = isAvailable;
        }

        public int AvailabilityChecks => _availabilityChecks;

        public int AuthConfigCalls => _authConfigCalls;

        public override bool IsApplicable()
        {
            return _isApplicable;
        }

        public override Task<bool> IsAvailableAsync()
        {
            Interlocked.Increment(ref _availabilityChecks);
            return _isAvailable;
        }

        public override IDockerEndpointAuthenticationConfiguration GetAuthConfig()
        {
            Interlocked.Increment(ref _authConfigCalls);
            return new DockerEndpointAuthenticationConfiguration(DockerEndpoint);
        }
    }
}