namespace DotNet.Testcontainers.Builders
{
  using System.Threading.Tasks;
  using DotNet.Testcontainers.Configurations;
  using JetBrains.Annotations;

  /// <summary>
  /// A Docker endpoint authentication provider.
  /// </summary>
  [PublicAPI]
  internal interface IDockerEndpointAuthenticationProvider
  {
    /// <summary>
    /// Is true when the authentication provider contains Docker endpoint credentials, otherwise false.
    /// </summary>
    /// <returns>True when the authentication provider contains Docker endpoint credentials, otherwise false.</returns>
    [PublicAPI]
    bool IsApplicable();

    /// <summary>
    /// Checks whether a connection to the Docker endpoint can be established.
    /// </summary>
    /// <returns>Task that completes when the connection has been checked, returning true when a connection to the Docker endpoint can be established; otherwise, false.</returns>
    [PublicAPI]
    Task<bool> IsAvailableAsync();

    /// <summary>
    /// Gets the Docker endpoint authentication configuration.
    /// </summary>
    /// <returns>The Docker endpoint authentication configuration or null if no configuration matches the hostname.</returns>
    [PublicAPI]
    [CanBeNull]
    IDockerEndpointAuthenticationConfiguration GetAuthConfig();
  }
}
