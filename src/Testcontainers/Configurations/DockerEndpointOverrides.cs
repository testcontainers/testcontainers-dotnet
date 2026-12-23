namespace DotNet.Testcontainers.Configurations
{
  using System;
  using DotNet.Testcontainers.Builders;

  /// <summary>
  /// Resolves the override values of a Docker endpoint.
  /// </summary>
  /// <remarks>
  /// An explicit Docker endpoint uses the overrides of the user only. It does not
  /// depend on the discovered Docker endpoint.
  /// </remarks>
  internal static class DockerEndpointOverrides
  {
    /// <summary>
    /// Gets or sets the function that resolves the Docker host override value.
    /// </summary>
    public static Func<IDockerEndpointAuthenticationConfiguration, string> DockerHost { get; set; }
      = dockerEndpointAuthConfig => dockerEndpointAuthConfig is DeferredDockerEndpointAuthenticationConfiguration && DockerEndpointDiscovery.Instance.GetAuthProvider() is ICustomConfiguration config
        ? config.GetDockerHostOverride() : EnvironmentConfiguration.Instance.GetDockerHostOverride() ?? PropertiesFileConfiguration.Instance.GetDockerHostOverride();

    /// <summary>
    /// Gets or sets the function that resolves the Docker socket override value.
    /// </summary>
    public static Func<IDockerEndpointAuthenticationConfiguration, string> DockerSocket { get; set; }
      = dockerEndpointAuthConfig => dockerEndpointAuthConfig is DeferredDockerEndpointAuthenticationConfiguration && DockerEndpointDiscovery.Instance.GetAuthProvider() is ICustomConfiguration config
        ? config.GetDockerSocketOverride() : EnvironmentConfiguration.Instance.GetDockerSocketOverride() ?? PropertiesFileConfiguration.Instance.GetDockerSocketOverride();
  }
}
