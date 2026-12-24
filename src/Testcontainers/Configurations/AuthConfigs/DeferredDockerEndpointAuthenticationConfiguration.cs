namespace DotNet.Testcontainers.Configurations
{
  using System;
  using Docker.DotNet;
  using Docker.DotNet.Handler.Abstractions;
  using DotNet.Testcontainers.Builders;

  /// <summary>
  /// A Docker endpoint authentication configuration that uses the discovered Docker
  /// endpoint. It does not start the discovery until a member is accessed.
  /// </summary>
  internal sealed class DeferredDockerEndpointAuthenticationConfiguration : IDockerEndpointAuthenticationConfiguration
  {
    private readonly Lazy<IDockerEndpointAuthenticationConfiguration> _lazyAuthConfig;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeferredDockerEndpointAuthenticationConfiguration" /> class.
    /// </summary>
    /// <param name="dockerEndpointDiscovery">The Docker endpoint discovery.</param>
    public DeferredDockerEndpointAuthenticationConfiguration(DockerEndpointDiscovery dockerEndpointDiscovery)
    {
      _lazyAuthConfig = new Lazy<IDockerEndpointAuthenticationConfiguration>(() => GetAuthConfig(dockerEndpointDiscovery));
    }

    /// <inheritdoc />
    public Version Version => _lazyAuthConfig.Value.Version;

    /// <inheritdoc />
    public Uri Endpoint => _lazyAuthConfig.Value.Endpoint;

    /// <inheritdoc />
    public IAuthProvider AuthProvider => _lazyAuthConfig.Value.AuthProvider;

    /// <inheritdoc />
    public DockerClientBuilder GetDockerClientBuilder(Guid sessionId = default)
    {
      return _lazyAuthConfig.Value.GetDockerClientBuilder(sessionId);
    }

    private static IDockerEndpointAuthenticationConfiguration GetAuthConfig(DockerEndpointDiscovery dockerEndpointDiscovery)
    {
      var authProvider = dockerEndpointDiscovery.GetAuthProvider();

      if (authProvider == null)
      {
        throw dockerEndpointDiscovery.CreateDockerUnavailableException();
      }

      return authProvider.GetAuthConfig();
    }
  }
}
