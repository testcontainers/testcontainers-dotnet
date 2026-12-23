namespace DotNet.Testcontainers.Builders
{
  using System;
  using System.Threading;
  using System.Threading.Tasks;
  using DotNet.Testcontainers.Configurations;
  using DotNet.Testcontainers.Containers;
  using JetBrains.Annotations;

  /// <inheritdoc cref="IDockerEndpointAuthenticationProvider" />
  internal class DockerEndpointAuthenticationProvider : IDockerEndpointAuthenticationProvider
  {
    [CanBeNull]
    private Exception _cachedException;

    /// <summary>
    /// Exposes the exception that occurred during the last Docker availability check.
    /// </summary>
    [CanBeNull]
    public Exception LastException => _cachedException;

    /// <inheritdoc />
    public virtual bool IsApplicable()
    {
      return false;
    }

    /// <inheritdoc />
    public virtual async Task<bool> IsAvailableAsync()
    {
      var authConfig = GetAuthConfig();

      if (authConfig == null)
      {
        return false;
      }

      using (var dockerClient = authConfig.GetDockerClientBuilder(ResourceReaper.DefaultSessionId).Build())
      {
        try
        {
          await dockerClient.System.PingAsync(CancellationToken.None)
            .ConfigureAwait(false);

          _cachedException = null;

          return true;
        }
        catch (Exception e)
        {
          var message = $"Failed to connect to Docker endpoint at '{dockerClient.Options.Endpoint}'.";
          _cachedException = new DockerUnavailableException(message, e);

          return false;
        }
      }
    }

    /// <inheritdoc />
    public virtual IDockerEndpointAuthenticationConfiguration GetAuthConfig()
    {
      return null;
    }
  }
}
