namespace DotNet.Testcontainers.Configurations
{
  using System;
  using System.Collections.Generic;
  using System.Runtime.InteropServices;
  using System.Threading;
  using System.Threading.Tasks;
  using DotNet.Testcontainers.Builders;
  using DotNet.Testcontainers.Containers;
  using DotNet.Testcontainers.Images;
  using JetBrains.Annotations;

  /// <summary>
  /// This class represents the Testcontainers settings.
  /// </summary>
  [PublicAPI]
  public static class TestcontainersSettings
  {
    internal static readonly List<DockerEndpointAuthenticationProvider> DockerEndpointAuthProviders
      = new List<DockerEndpointAuthenticationProvider>
      {
        new TestcontainersEndpointAuthenticationProvider(),
        new MTlsEndpointAuthenticationProvider(),
        new TlsEndpointAuthenticationProvider(),
        new EnvironmentEndpointAuthenticationProvider(),
        new NpipeEndpointAuthenticationProvider(),
        new UnixEndpointAuthenticationProvider(),
        new DockerDesktopEndpointAuthenticationProvider(),
        new RootlessUnixEndpointAuthenticationProvider(),
      };

    internal static readonly DockerEndpointDiscovery DockerEndpointDiscovery
      = new DockerEndpointDiscovery(DockerEndpointAuthProviders);

    private static readonly IDockerEndpointAuthenticationConfiguration DockerEndpointAuthConfig
      = new DeferredDockerEndpointAuthenticationConfiguration(DockerEndpointDiscovery);

    private static Lazy<string> _lazyDockerHostOverride
      = new Lazy<string>(() => DockerEndpointDiscovery.GetAuthProvider() is ICustomConfiguration config
        ? config.GetDockerHostOverride() : EnvironmentConfiguration.Instance.GetDockerHostOverride() ?? PropertiesFileConfiguration.Instance.GetDockerHostOverride());

    private static Lazy<string> _lazyDockerSocketOverride
      = new Lazy<string>(() => DockerEndpointDiscovery.GetAuthProvider() is ICustomConfiguration config
        ? config.GetDockerSocketOverride() : EnvironmentConfiguration.Instance.GetDockerSocketOverride() ?? PropertiesFileConfiguration.Instance.GetDockerSocketOverride());

    static TestcontainersSettings()
    {
    }

    /// <summary>
    /// Gets or sets the Docker host override value.
    /// </summary>
    /// <remarks>
    /// The default value depends on the discovered Docker endpoint. Reading it before
    /// a resource has been created blocks until the discovery has been completed.
    /// </remarks>
    [CanBeNull]
    public static string DockerHostOverride
    {
      get => _lazyDockerHostOverride.Value;
      set => _lazyDockerHostOverride = new Lazy<string>(() => value);
    }

    /// <summary>
    /// Gets or sets the Docker socket override value.
    /// </summary>
    /// <remarks>
    /// The default value depends on the discovered Docker endpoint. Reading it before
    /// a resource has been created blocks until the discovery has been completed.
    /// </remarks>
    [CanBeNull]
    public static string DockerSocketOverride
    {
      get => _lazyDockerSocketOverride.Value;
      set => _lazyDockerSocketOverride = new Lazy<string>(() => value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the <see cref="ResourceReaper" /> is enabled or not.
    /// </summary>
    public static bool ResourceReaperEnabled { get; set; }
      = !EnvironmentConfiguration.Instance.GetRyukDisabled() && !PropertiesFileConfiguration.Instance.GetRyukDisabled();

    /// <summary>
    /// Gets or sets a value indicating whether the <see cref="ResourceReaper" /> privileged mode is enabled or not.
    /// </summary>
    public static bool ResourceReaperPrivilegedModeEnabled { get; set; }
      = EnvironmentConfiguration.Instance.GetRyukContainerPrivileged() ?? PropertiesFileConfiguration.Instance.GetRyukContainerPrivileged() ?? true;

    /// <summary>
    /// Gets or sets the <see cref="ResourceReaper" /> image.
    /// </summary>
    [CanBeNull]
    public static IImage ResourceReaperImage { get; set; }
      = EnvironmentConfiguration.Instance.GetRyukContainerImage() ?? PropertiesFileConfiguration.Instance.GetRyukContainerImage();

    /// <summary>
    /// Gets or sets the <see cref="ResourceReaper" /> public host port.
    /// </summary>
    /// <remarks>
    /// The <see cref="ResourceReaper" /> might not be able to connect to Ryuk on Docker Desktop for Windows.
    /// Assigning a random port might run into the excluded port range. The container starts, but we cannot establish a TCP connection:
    /// - https://github.com/docker/for-win/issues/3171.
    /// - https://github.com/docker/for-win/issues/11584.
    /// </remarks>
    [NotNull]
    [Obsolete("The Resource Reaper will use Docker's assigned random host port. This property is no longer supported. For DinD configurations see: https://dotnet.testcontainers.org/examples/dind/.")]
    public static Func<IDockerEndpointAuthenticationConfiguration, ushort> ResourceReaperPublicHostPort { get; set; }
      = _ => 0;

    /// <summary>
    /// Gets or sets a prefix that applies to every image that is pulled from Docker Hub.
    /// </summary>
    /// <remarks>
    /// Please verify that all required images exist in your registry.
    /// </remarks>
    [CanBeNull]
    public static string HubImageNamePrefix { get; set; }
      = EnvironmentConfiguration.Instance.GetHubImageNamePrefix() ?? PropertiesFileConfiguration.Instance.GetHubImageNamePrefix();

    /// <summary>
    /// Gets or sets the wait strategy retry count.
    /// </summary>
    /// <remarks>
    /// This property represents the default value and applies to all wait strategies.
    /// Wait strategies can be configured individually using the wait strategy option callback:
    /// https://dotnet.testcontainers.org/api/wait_strategies/.
    /// </remarks>
    [CanBeNull]
    public static ushort? WaitStrategyRetries { get; set; }
      = EnvironmentConfiguration.Instance.GetWaitStrategyRetries() ?? PropertiesFileConfiguration.Instance.GetWaitStrategyRetries();

    /// <summary>
    /// Gets or sets the wait strategy interval.
    /// </summary>
    /// <remarks>
    /// This property represents the default value and applies to all wait strategies.
    /// Wait strategies can be configured individually using the wait strategy option callback:
    /// https://dotnet.testcontainers.org/api/wait_strategies/.
    /// </remarks>
    [CanBeNull]
    public static TimeSpan? WaitStrategyInterval { get; set; }
      = EnvironmentConfiguration.Instance.GetWaitStrategyInterval() ?? PropertiesFileConfiguration.Instance.GetWaitStrategyInterval();

    /// <summary>
    /// Gets or sets the wait strategy timeout.
    /// </summary>
    /// <remarks>
    /// This property represents the default value and applies to all wait strategies.
    /// Wait strategies can be configured individually using the wait strategy option callback:
    /// https://dotnet.testcontainers.org/api/wait_strategies/.
    /// </remarks>
    [CanBeNull]
    public static TimeSpan? WaitStrategyTimeout { get; set; }
      = EnvironmentConfiguration.Instance.GetWaitStrategyTimeout() ?? PropertiesFileConfiguration.Instance.GetWaitStrategyTimeout();

    /// <summary>
    /// Gets or sets a function that substitutes the image name before an image is pulled.
    /// </summary>
    /// <remarks>
    /// This allows replacing an image name with an alternative on the fly, for example to pull
    /// from a private registry mirror instead of Docker Hub. The substitution runs first; the
    /// Docker Hub image name prefix (see <see cref="HubImageNamePrefix" />) is then applied to
    /// the substituted image, but only if that image does not already specify a registry.
    /// A substitution that sets a registry therefore takes precedence over the prefix.
    /// Return the original image (or <see langword="null" />) to leave it unchanged.
    /// </remarks>
    [CanBeNull]
    public static Func<IImage, IImage> ImageNameSubstitution { get; set; }

    /// <summary>
    /// Gets or sets the host operating system.
    /// </summary>
    [NotNull]
    public static IOperatingSystem OS { get; set; }
      = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? new Windows(DockerEndpointAuthConfig) : new Unix(DockerEndpointAuthConfig);

    /// <inheritdoc cref="PortForwardingContainer.ExposeHostPortsAsync" />
    public static Task ExposeHostPortsAsync(ushort port, CancellationToken ct = default)
      => ExposeHostPortsAsync(new[] { port }, ct);

    /// <inheritdoc cref="PortForwardingContainer.ExposeHostPortsAsync" />
    public static async Task ExposeHostPortsAsync(IEnumerable<ushort> ports, CancellationToken ct = default)
    {
      await PortForwardingContainer.Instance.StartAsync(ct)
        .ConfigureAwait(false);

      await PortForwardingContainer.Instance.ExposeHostPortsAsync(ports, ct)
        .ConfigureAwait(false);
    }
  }
}
