namespace DotNet.Testcontainers.Builders
{
  using System;
  using System.Collections.Generic;
  using System.Linq;
  using System.Text;
  using System.Threading;
  using System.Threading.Tasks;
  using DotNet.Testcontainers.Configurations;
  using JetBrains.Annotations;

  /// <summary>
  /// Discovers the Docker endpoint once and shares the result.
  /// </summary>
  internal sealed class DockerEndpointDiscovery
  {
    private readonly Lazy<IReadOnlyCollection<DockerEndpointAuthenticationProvider>> _lazyAuthProviders;

    private readonly Lazy<Task<DockerEndpointAuthenticationProvider>> _lazyAuthProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="DockerEndpointDiscovery" /> class.
    /// </summary>
    /// <param name="authProvidersFactory">A function that creates the Docker endpoint authentication providers.</param>
    public DockerEndpointDiscovery(Func<IReadOnlyCollection<DockerEndpointAuthenticationProvider>> authProvidersFactory)
    {
      // Do not create the providers before the discovery starts. They read the Docker
      // configuration and look for socket files.
      _lazyAuthProviders = new Lazy<IReadOnlyCollection<DockerEndpointAuthenticationProvider>>(authProvidersFactory);

      // Run the discovery on the thread pool. It must not depend on the
      // synchronization context of the first caller.
      _lazyAuthProvider = new Lazy<Task<DockerEndpointAuthenticationProvider>>(() => Task.Run(FindAuthProviderAsync));
    }

    /// <summary>
    /// Gets the <see cref="DockerEndpointDiscovery" /> instance.
    /// </summary>
    public static DockerEndpointDiscovery Instance { get; }
      = new DockerEndpointDiscovery(() => new DockerEndpointAuthenticationProvider[]
      {
        new TestcontainersEndpointAuthenticationProvider(),
        new MTlsEndpointAuthenticationProvider(),
        new TlsEndpointAuthenticationProvider(),
        new EnvironmentEndpointAuthenticationProvider(),
        new NpipeEndpointAuthenticationProvider(),
        new UnixEndpointAuthenticationProvider(),
        new DockerDesktopEndpointAuthenticationProvider(),
        new RootlessUnixEndpointAuthenticationProvider(),
      });

    /// <summary>
    /// Discovers the Docker endpoint if the configuration depends on it.
    /// </summary>
    /// <remarks>
    /// All callers share the discovery. Cancellation stops waiting for the result;
    /// it does not stop the discovery. An explicit Docker endpoint does not start it.
    /// </remarks>
    /// <param name="dockerEndpointAuthConfig">The Docker endpoint authentication configuration.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the discovery has been completed.</returns>
    public async Task DiscoverAsync(IDockerEndpointAuthenticationConfiguration dockerEndpointAuthConfig, CancellationToken ct = default)
    {
      if (dockerEndpointAuthConfig is not DeferredDockerEndpointAuthenticationConfiguration)
      {
        return;
      }

      using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
      {
        _ = await Task.WhenAny(_lazyAuthProvider.Value, Task.Delay(Timeout.Infinite, linkedCts.Token))
          .ConfigureAwait(false);
      }

      ct.ThrowIfCancellationRequested();

      // Rethrows exceptions.
      await _lazyAuthProvider.Value
        .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the first applicable and available Docker endpoint authentication provider.
    /// </summary>
    /// <remarks>
    /// Blocks the calling thread until the discovery has been completed.
    /// It does not block if <see cref="DiscoverAsync" /> has completed the discovery.
    /// </remarks>
    /// <returns>The Docker endpoint authentication provider or null if no Docker endpoint is available.</returns>
    [CanBeNull]
    public DockerEndpointAuthenticationProvider GetAuthProvider()
    {
      return _lazyAuthProvider.Value
        .GetAwaiter()
        .GetResult();
    }

    /// <summary>
    /// Creates the exception that describes why no Docker endpoint is available.
    /// </summary>
    /// <returns>The exception that contains the last exception of each Docker endpoint authentication provider.</returns>
    public DockerUnavailableException CreateDockerUnavailableException()
    {
      var unavailableExceptions = _lazyAuthProviders.Value
        .Select(authProvider => authProvider.LastException)
        .Where(exception => exception != null);

      var exception = new AggregateException(unavailableExceptions);

      var exceptionInfo = new StringBuilder(512);
      exceptionInfo.AppendLine("Docker is either not running or misconfigured. Please ensure that Docker is running and that the endpoint is properly configured.");
      exceptionInfo.AppendLine("You can customize your configuration using either the environment variables or the ~/.testcontainers.properties file.");
      exceptionInfo.AppendLine("For more information, visit: https://dotnet.testcontainers.org/custom_configuration/.");
      exceptionInfo.AppendLine("  Details: ");
      exceptionInfo.Append(string.Join(Environment.NewLine, exception.InnerExceptions.Select(e => "    " + e.Message)));

      return new DockerUnavailableException(exceptionInfo.ToString(), exception);
    }

    private async Task<DockerEndpointAuthenticationProvider> FindAuthProviderAsync()
    {
      var applicableAuthProviders = _lazyAuthProviders.Value
        .Where(authProvider => authProvider.IsApplicable());

      foreach (var authProvider in applicableAuthProviders)
      {
        var isAvailable = await authProvider.IsAvailableAsync()
          .ConfigureAwait(false);

        if (isAvailable)
        {
          return authProvider;
        }
      }

      return null;
    }
  }
}
