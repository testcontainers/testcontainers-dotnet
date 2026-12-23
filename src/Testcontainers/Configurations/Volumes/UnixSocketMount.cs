namespace DotNet.Testcontainers.Configurations
{
  using System;
  using System.Threading;
  using System.Threading.Tasks;
  using JetBrains.Annotations;

  /// <inheritdoc cref="IMount" />
  internal readonly struct UnixSocketMount : IMount
  {
    private const string DockerSocketFilePath = "/var/run/docker.sock";

    // Do not read the Docker endpoint in the constructor. Reading it blocks the
    // calling thread until the Docker endpoint discovery has been completed.
    private readonly IDockerEndpointAuthenticationConfiguration _dockerEndpointAuthConfig;

    /// <summary>
    /// Initializes a new instance of the <see cref="UnixSocketMount" /> struct.
    /// </summary>
    /// <param name="dockerEndpointAuthConfig">The Docker endpoint authentication configuration.</param>
    public UnixSocketMount([NotNull] IDockerEndpointAuthenticationConfiguration dockerEndpointAuthConfig)
    {
      _dockerEndpointAuthConfig = dockerEndpointAuthConfig;
      Type = MountType.Bind;
      Target = DockerSocketFilePath;
      AccessMode = AccessMode.ReadOnly;
    }

    /// <inheritdoc />
    public MountType Type { get; }

    /// <inheritdoc />
    public AccessMode AccessMode { get; }

    /// <inheritdoc />
    public string Source
    {
      get
      {
        var dockerSocketOverride = DockerEndpointOverrides.DockerSocket.Invoke(_dockerEndpointAuthConfig);

        // If the user has overridden the Docker socket path,
        // use the user-specified path.
        if (!string.IsNullOrEmpty(dockerSocketOverride))
        {
          return dockerSocketOverride;
        }

        var dockerEndpoint = _dockerEndpointAuthConfig.Endpoint;

        // If the Docker endpoint is a Unix socket, extract the socket path from the
        // URI; otherwise, fall back to the default Unix socket path.
        return "unix".Equals(dockerEndpoint.Scheme, StringComparison.OrdinalIgnoreCase) ? dockerEndpoint.AbsolutePath : DockerSocketFilePath;
      }
    }

    /// <inheritdoc />
    public string Target { get; }

    /// <inheritdoc />
    public Task CreateAsync(CancellationToken ct = default)
    {
      return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteAsync(CancellationToken ct = default)
    {
      return Task.CompletedTask;
    }
  }
}
