namespace DotNet.Testcontainers.Containers
{
  using System;
  using System.Collections.Generic;
  using System.Globalization;
  using System.IO;
  using System.Linq;
  using System.Threading;
  using System.Threading.Tasks;
  using Docker.DotNet;
  using Docker.DotNet.Models;
  using DotNet.Testcontainers.Clients;
  using DotNet.Testcontainers.Configurations;
  using DotNet.Testcontainers.Images;
  using DotNet.Testcontainers.Networks;
  using JetBrains.Annotations;
  using Microsoft.Extensions.Logging;

  /// <inheritdoc cref="IContainer" />
  [PublicAPI]
  public class DockerContainer : Resource, IContainer
  {
    private const TestcontainersStates ContainerHasBeenCreatedStates = TestcontainersStates.Created | TestcontainersStates.Running | TestcontainersStates.Paused | TestcontainersStates.Exited;

    private const TestcontainersHealthStatus ContainerHasHealthCheck = TestcontainersHealthStatus.Starting | TestcontainersHealthStatus.Healthy | TestcontainersHealthStatus.Unhealthy;

    private readonly ITestcontainersClient _client;

    private readonly IContainerConfiguration _configuration;

    private ContainerInspectResponse _container = new ContainerInspectResponse();

    private IConnectionStringProvider _connectionStringProvider;

    private IDisposable _attachedStream;

    /// <summary>
    /// Initializes a new instance of the <see cref="DockerContainer" /> class.
    /// </summary>
    /// <param name="configuration">The container configuration.</param>
    public DockerContainer(IContainerConfiguration configuration)
    {
      _client = new TestcontainersClient(configuration.SessionId, configuration.DockerEndpointAuthConfig, configuration.Logger);
      _configuration = configuration;
    }

    /// <inheritdoc />
    public event EventHandler Creating;

    /// <inheritdoc />
    public event EventHandler Starting;

    /// <inheritdoc />
    public event EventHandler Stopping;

    /// <inheritdoc />
    public event EventHandler Pausing;

    /// <inheritdoc />
    public event EventHandler Unpausing;

    /// <inheritdoc />
    public event EventHandler Created;

    /// <inheritdoc />
    public event EventHandler Started;

    /// <inheritdoc />
    public event EventHandler Stopped;

    /// <inheritdoc />
    public event EventHandler Paused;

    /// <inheritdoc />
    public event EventHandler Unpaused;

    /// <inheritdoc />
    public DateTime CreatedTime { get; private set; }

    /// <inheritdoc />
    public DateTime StartedTime { get; private set; }

    /// <inheritdoc />
    public DateTime StoppedTime { get; private set; }

    /// <inheritdoc />
    public DateTime PausedTime { get; private set; }

    /// <inheritdoc />
    public DateTime UnpausedTime { get; private set; }

    /// <inheritdoc />
    public ILogger Logger
    {
      get
      {
        return _configuration.Logger;
      }
    }

    /// <inheritdoc />
    public string Id
    {
      get
      {
        ThrowIfResourceNotFound();
        return _container.ID;
      }
    }

    /// <inheritdoc />
    public string Name
    {
      get
      {
        ThrowIfResourceNotFound();
        return _container.Name;
      }
    }

    /// <inheritdoc />
    public string IpAddress
    {
      get
      {
        ThrowIfResourceNotFound();
        return _container.NetworkSettings.Networks.First().Value.IPAddress;
      }
    }

    /// <inheritdoc />
    public string MacAddress
    {
      get
      {
        ThrowIfResourceNotFound();
        return _container.NetworkSettings.Networks.First().Value.MacAddress;
      }
    }

    /// <inheritdoc />
    public string Hostname
    {
      get
      {
        if (!string.IsNullOrEmpty(TestcontainersSettings.DockerHostOverride))
        {
          return TestcontainersSettings.DockerHostOverride;
        }

        var dockerEndpoint = _configuration.DockerEndpointAuthConfig.Endpoint;

        switch (dockerEndpoint.Scheme)
        {
          case "http":
          case "https":
          case "tcp":
          {
            return dockerEndpoint.Host;
          }

          case "npipe":
          case "unix":
          {
            const string localhost = "127.0.0.1";

            if (!Exists())
            {
              return localhost;
            }

            if (!_client.IsRunningInsideDocker)
            {
              return localhost;
            }

            var endpointSettings = _container.NetworkSettings.Networks.First().Value;
            return endpointSettings.Gateway;
          }

          default:
            throw new InvalidOperationException($"Docker endpoint {dockerEndpoint} is not supported.");
        }
      }
    }

    /// <inheritdoc />
    public IImage Image
    {
      get
      {
        return _configuration.Image;
      }
    }

    /// <inheritdoc />
    public TestcontainersStates State
    {
      get
      {
        if (_container.State == null)
        {
          return TestcontainersStates.Undefined;
        }

        try
        {
#if NETSTANDARD2_0
          return (TestcontainersStates)Enum.Parse(typeof(TestcontainersStates), _container.State.Status, true);
#else
          return Enum.Parse<TestcontainersStates>(_container.State.Status, true);
#endif
        }
        catch (Exception)
        {
          return TestcontainersStates.Undefined;
        }
      }
    }

    /// <inheritdoc />
    public TestcontainersHealthStatus Health
    {
      get
      {
        if (_container.State == null)
        {
          return TestcontainersHealthStatus.Undefined;
        }

        if (_container.State.Health == null)
        {
          return TestcontainersHealthStatus.None;
        }

        try
        {
#if NETSTANDARD2_0
          return (TestcontainersHealthStatus)Enum.Parse(typeof(TestcontainersHealthStatus), _container.State.Health.Status, true);
#else
          return Enum.Parse<TestcontainersHealthStatus>(_container.State.Health.Status, true);
#endif
        }
        catch (Exception)
        {
          return TestcontainersHealthStatus.Undefined;
        }
      }
    }

    /// <inheritdoc />
    public long HealthCheckFailingStreak
    {
      get
      {
        return ContainerHasHealthCheck.HasFlag(Health) ? _container.State.Health.FailingStreak : 0;
      }
    }

    /// <inheritdoc />
    public virtual ushort GetMappedPublicPort()
    {
      using var enumerator = GetMappedPublicPorts().Values.GetEnumerator();
      return enumerator.MoveNext() ? enumerator.Current : throw new InvalidOperationException("No mapped port found.");
    }

    /// <inheritdoc />
    public virtual ushort GetMappedPublicPort(int containerPort)
    {
      return GetMappedPublicPort(Convert.ToString(containerPort, CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public virtual ushort GetMappedPublicPort(string containerPort)
    {
      ThrowIfResourceNotFound();

      var qualifiedContainerPort = ContainerConfigurationConverter.GetQualifiedPort(containerPort);

      if (_container.NetworkSettings.Ports.TryGetValue(qualifiedContainerPort, out var portBindings) && portBindings != null && portBindings.Count > 0 && ushort.TryParse(portBindings[0].HostPort, out var hostPort))
      {
        return hostPort;
      }
      else
      {
        throw new InvalidOperationException($"Exposed port {qualifiedContainerPort} is not mapped.");
      }
    }

    /// <inheritdoc />
    public virtual IReadOnlyDictionary<ushort, ushort> GetMappedPublicPorts()
    {
      ThrowIfResourceNotFound();

      return _container.NetworkSettings.Ports
        .Where(
          kvp =>
          {
            return kvp.Key.Contains('/') && kvp.Value != null && kvp.Value.Count > 0;
          })
        .OrderBy(
          kvp =>
          {
            // A port can be mapped for more than one protocol (e.g. 53/tcp and
            // 53/udp). Like GetMappedPublicPort(int), prefer the TCP port binding.
            return kvp.Key.EndsWith("/tcp", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
          })
        .GroupBy(
          kvp =>
          {
            var containerPort = kvp.Key.Substring(0, kvp.Key.IndexOf('/'));
            return ushort.Parse(containerPort);
          },
          kvp =>
          {
            var hostPort = kvp.Value[0].HostPort;
            return ushort.Parse(hostPort);
          })
        .ToDictionary(
          hostPorts =>
          {
            return hostPorts.Key;
          },
          hostPorts =>
          {
            return hostPorts.First();
          });
    }

    /// <inheritdoc />
    public Task<long> GetExitCodeAsync(CancellationToken ct = default)
    {
      return _client.GetContainerExitCodeAsync(Id, ct);
    }

    /// <inheritdoc />
    public Task<(string Stdout, string Stderr)> GetLogsAsync(DateTime since = default, DateTime until = default, bool timestampsEnabled = true, CancellationToken ct = default)
    {
      return _client.GetContainerLogsAsync(Id, since, until, timestampsEnabled, ct);
    }

    /// <inheritdoc />
    public virtual async Task StartAsync(CancellationToken ct = default)
    {
      using var disposable = await AcquireLockAsync(ct)
        .ConfigureAwait(false);

      var futureResources = Array.Empty<IFutureResource>()
        .Concat(_configuration.Mounts)
        .Concat(_configuration.Networks);

      await Task.WhenAll(futureResources.Select(resource => resource.CreateAsync(ct)))
        .ConfigureAwait(false);

      await Task.WhenAll(_configuration.Containers.Select(resource => resource.StartAsync(ct)))
        .ConfigureAwait(false);

      await UnsafeCreateAsync(ct)
        .ConfigureAwait(false);

      await UnsafeStartAsync(ct)
        .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public virtual async Task StopAsync(CancellationToken ct = default)
    {
      using var disposable = await AcquireLockAsync(ct)
        .ConfigureAwait(false);

      await UnsafeStopAsync(ct)
        .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task PauseAsync(CancellationToken ct = default)
    {
      using var disposable = await AcquireLockAsync(ct)
        .ConfigureAwait(false);

      await UnsafePauseAsync(ct)
        .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task UnpauseAsync(CancellationToken ct = default)
    {
      using var disposable = await AcquireLockAsync(ct)
        .ConfigureAwait(false);

      await UnsafeUnpauseAsync(ct)
        .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ConnectAsync(string network, CancellationToken ct = default)
    {
      using var disposable = await AcquireLockAsync(ct)
        .ConfigureAwait(false);

      await UnsafeConnectAsync(network, ct)
        .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ConnectAsync(INetwork network, CancellationToken ct = default)
    {
      using var disposable = await AcquireLockAsync(ct)
        .ConfigureAwait(false);

      await UnsafeConnectAsync(network.Name, ct)
        .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task CopyAsync(byte[] fileContent, string filePath, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644, CancellationToken ct = default)
    {
      return _client.CopyAsync(Id, new BinaryResourceMapping(fileContent, filePath, uid, gid, fileMode), ct);
    }

    /// <inheritdoc />
    public Task CopyAsync(string source, string target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644, CancellationToken ct = default)
    {
      var fileAttributes = File.GetAttributes(source);

      if ((fileAttributes & FileAttributes.Directory) == FileAttributes.Directory)
      {
        return CopyAsync(new DirectoryInfo(source), target, uid, gid, fileMode, ct);
      }
      else
      {
        return CopyAsync(new FileInfo(source), target, uid, gid, fileMode, ct);
      }
    }

    /// <inheritdoc />
    public Task CopyAsync(FileInfo source, string target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644, CancellationToken ct = default)
    {
      return _client.CopyAsync(Id, source, target, uid, gid, fileMode, ct);
    }

    /// <inheritdoc />
    public Task CopyAsync(DirectoryInfo source, string target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644, CancellationToken ct = default)
    {
      return _client.CopyAsync(Id, source, target, uid, gid, fileMode, ct);
    }

    /// <inheritdoc />
    public Task<byte[]> ReadFileAsync(string filePath, CancellationToken ct = default)
    {
      return _client.ReadFileAsync(Id, filePath, ct);
    }

    /// <inheritdoc />
    public Task<ExecResult> ExecAsync(IList<string> command, CancellationToken ct = default)
    {
      return _client.ExecAsync(Id, command, ct);
    }

    /// <inheritdoc />
    public string GetConnectionString(ConnectionMode connectionMode = ConnectionMode.Host)
    {
      if (_connectionStringProvider == null)
      {
        throw new ConnectionStringProviderNotConfiguredException();
      }

      return _connectionStringProvider.GetConnectionString(connectionMode);
    }

    /// <inheritdoc />
    public string GetConnectionString(string name, ConnectionMode connectionMode = ConnectionMode.Host)
    {
      if (_connectionStringProvider == null)
      {
        throw new ConnectionStringProviderNotConfiguredException();
      }

      return _connectionStringProvider.GetConnectionString(name, connectionMode);
    }

    /// <inheritdoc cref="IAsyncDisposable.DisposeAsync" />
    protected override async ValueTask DisposeAsyncCore()
    {
      if (Disposed)
      {
        return;
      }

      using (_ = await AcquireLockAsync()
               .ConfigureAwait(false))
      {
        if (Guid.Empty.Equals(_configuration.SessionId))
        {
          await UnsafeStopAsync()
            .ConfigureAwait(false);
        }
        else
        {
          await UnsafeDeleteAsync()
            .ConfigureAwait(false);
        }

        // Derived types such as ComposeServiceContainer neither stop nor delete
        // the container because another component owns its lifecycle. Detach
        // from its stdout and stderr either way. This instance opened the
        // connection and closes it.
        DisposeAttachedStream();
      }

      await base.DisposeAsyncCore()
        .ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Only the public members <see cref="StartAsync" /> and <see cref="StopAsync" /> are thread-safe for now.
    /// </remarks>
    protected override async Task UnsafeCreateAsync(CancellationToken ct = default)
    {
      ThrowIfLockNotAcquired();

      if (Exists())
      {
        return;
      }

      await _client.System.LogContainerRuntimeInfoAsync(ct)
        .ConfigureAwait(false);

      Creating?.Invoke(this, EventArgs.Empty);

      string id;

      if (_configuration.Reuse.HasValue && _configuration.Reuse.Value)
      {
        Logger.ReusableExperimentalFeature();

        var filters = new FilterByReuseHash(_configuration);

        var reusableContainers = await _client.Container.GetAllAsync(filters, ct)
          .ConfigureAwait(false);

        var reusableContainer = reusableContainers.SingleOrDefault();

        if (reusableContainer != null)
        {
          Logger.ReusableResourceFound();

          id = reusableContainer.ID;
        }
        else
        {
          Logger.ReusableResourceNotFound();

          id = await UnsafeCreateContainerAsync(ct)
            .ConfigureAwait(false);
        }
      }
      else
      {
        id = await UnsafeCreateContainerAsync(ct)
          .ConfigureAwait(false);
      }

      _container = await _client.Container.ByIdAsync(id, ct)
        .ConfigureAwait(false);

      CreatedTime = _container.Created;
      Created?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Creates the container and returns its id.
    /// </summary>
    /// <remarks>
    /// Derived classes override this member to attach to an existing container
    /// instead of creating a new one.
    /// </remarks>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the container has been created, returning the container id.</returns>
    protected virtual Task<string> UnsafeCreateContainerAsync(CancellationToken ct = default)
    {
      return _client.RunAsync(_configuration, ct);
    }

    /// <summary>
    /// Starts the container.
    /// </summary>
    /// <remarks>
    /// Derived classes override this member when another process manages the
    /// lifecycle of the container, and only the readiness checks of
    /// <see cref="UnsafeStartAsync" /> apply.
    /// </remarks>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the container has been started.</returns>
    protected virtual Task UnsafeStartContainerAsync(CancellationToken ct = default)
    {
      return _client.StartAsync(_container.ID, ct);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Only the public members <see cref="StartAsync" /> and <see cref="StopAsync" /> are thread-safe for now.
    /// </remarks>
    protected override async Task UnsafeDeleteAsync(CancellationToken ct = default)
    {
      ThrowIfLockNotAcquired();

      if (!Exists())
      {
        return;
      }

      DisposeAttachedStream();

      await _client.RemoveAsync(_container.ID, ct)
        .ConfigureAwait(false);

      _container = new ContainerInspectResponse();

      CreatedTime = default;
      StartedTime = default;
      StoppedTime = default;
    }

    /// <summary>
    /// Starts the container.
    /// </summary>
    /// <remarks>
    /// Only the public members <see cref="StartAsync" /> and <see cref="StopAsync" /> are thread-safe for now.
    /// </remarks>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the container has been started.</returns>
    protected virtual async Task UnsafeStartAsync(CancellationToken ct = default)
    {
      ThrowIfLockNotAcquired();

      DisposeAttachedStream();

      WaitStrategy portBindingsMapped = new WaitUntilPortBindingsMapped(this);

      _attachedStream = await _client.AttachAsync(_container.ID, _configuration.OutputConsumer, ct)
        .ConfigureAwait(false);

      await UnsafeStartContainerAsync(ct)
        .ConfigureAwait(false);

      _ = await CheckReadinessAsync(new[] { portBindingsMapped }, ct)
        .ConfigureAwait(false);

      Starting?.Invoke(this, EventArgs.Empty);

      await _configuration.StartupCallback(this, _configuration, ct)
        .ConfigureAwait(false);

      Logger.StartReadinessCheck(_container.ID);

      _ = await CheckReadinessAsync(_configuration.WaitStrategies, ct)
        .ConfigureAwait(false);

      Logger.CompleteReadinessCheck(_container.ID);

      StartedTime = DateTime.TryParse(_container.State.StartedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var startedTime) ? startedTime : DateTime.UtcNow;

      if (_configuration.ConnectionStringProviderFactory != null)
      {
        _connectionStringProvider = _configuration.ConnectionStringProviderFactory(this, _configuration);
      }

      Started?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Stops the container.
    /// </summary>
    /// <remarks>
    /// Only the public members <see cref="StartAsync" /> and <see cref="StopAsync" /> are thread-safe for now.
    /// </remarks>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the container has been stopped.</returns>
    protected virtual async Task UnsafeStopAsync(CancellationToken ct = default)
    {
      ThrowIfLockNotAcquired();

      if (!Exists())
      {
        return;
      }

      WaitStrategy containerRemoved = new WaitUntilContainerRemoved(this);

      Stopping?.Invoke(this, EventArgs.Empty);

      await _client.StopAsync(_container.ID, ct)
        .ConfigureAwait(false);

      DisposeAttachedStream();

      await WaitStrategy.WaitUntilAsync(() => containerRemoved.UntilAsync(this, ct), containerRemoved.Interval, containerRemoved.Timeout, containerRemoved.Retries, ct)
        .ConfigureAwait(false);

      try
      {
        _container = await _client.Container.ByIdAsync(_container.ID, ct)
          .ConfigureAwait(false);
      }
      catch (DockerContainerNotFoundException)
      {
        _container = new ContainerInspectResponse();
      }

      StoppedTime = DateTime.TryParse(_container.State?.FinishedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var stoppedTime) ? stoppedTime : DateTime.UtcNow;
      Stopped?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Pauses the container.
    /// </summary>
    /// <remarks>
    /// Only the public members <see cref="PauseAsync" /> and <see cref="UnpauseAsync" /> are thread-safe for now.
    /// </remarks>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the container has been paused.</returns>
    protected virtual async Task UnsafePauseAsync(CancellationToken ct = default)
    {
      ThrowIfLockNotAcquired();

      if (!Exists())
      {
        return;
      }

      Pausing?.Invoke(this, EventArgs.Empty);

      await _client.PauseAsync(_container.ID, ct)
        .ConfigureAwait(false);

      _container = await _client.Container.ByIdAsync(_container.ID, ct)
        .ConfigureAwait(false);

      PausedTime = DateTime.UtcNow;
      Paused?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Unpauses the container.
    /// </summary>
    /// <remarks>
    /// Only the public members <see cref="PauseAsync" /> and <see cref="UnpauseAsync" /> are thread-safe for now.
    /// </remarks>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the container has been unpaused.</returns>
    protected virtual async Task UnsafeUnpauseAsync(CancellationToken ct = default)
    {
      ThrowIfLockNotAcquired();

      if (!Exists())
      {
        return;
      }

      Unpausing?.Invoke(this, EventArgs.Empty);

      await _client.UnpauseAsync(_container.ID, ct)
        .ConfigureAwait(false);

      _container = await _client.Container.ByIdAsync(_container.ID, ct)
        .ConfigureAwait(false);

      UnpausedTime = DateTime.UtcNow;
      Unpaused?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Connects the container to an existing network.
    /// </summary>
    /// <remarks>
    /// Only the public members <see cref="ConnectAsync(string, CancellationToken)" /> and <see cref="ConnectAsync(INetwork, CancellationToken)" /> are thread-safe for now.
    /// </remarks>
    /// <param name="network">The network name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the container has been connected to the network.</returns>
    protected virtual async Task UnsafeConnectAsync(string network, CancellationToken ct = default)
    {
      ThrowIfLockNotAcquired();

      ThrowIfResourceNotFound();

      await _client.Network.ConnectAsync(network, _container.ID, ct)
        .ConfigureAwait(false);

      _container = await _client.Container.ByIdAsync(_container.ID, ct)
        .ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override bool Exists()
    {
      return ContainerHasBeenCreatedStates.HasFlag(State);
    }

    /// <summary>
    /// Detaches from the container's stdout and stderr, closing the connection.
    /// </summary>
    /// <remarks>
    /// A client that stops reading blocks the container and every other
    /// attached client, including Docker Engine API operations such as stopping
    /// or removing the container (see <see cref="AttachedStream" />).
    /// </remarks>
    private void DisposeAttachedStream()
    {
      if (_attachedStream == null)
      {
        return;
      }

      _attachedStream.Dispose();
      _attachedStream = null;
    }

    /// <summary>
    /// Updates the internal container field and checks whether the wait strategy indicates readiness or not.
    /// </summary>
    /// <param name="waitStrategy">The wait strategy to execute.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning true if the wait strategy indicates readiness; otherwise, false.</returns>
    private async Task<bool> CheckReadinessAsync(WaitStrategy waitStrategy, CancellationToken ct = default)
    {
      Exception exception = null;

      _container = await _client.Container.ByIdAsync(_container.ID, ct)
        .ConfigureAwait(false);

      try
      {
        return await waitStrategy.UntilAsync(this, ct)
          .ConfigureAwait(false);
      }
      catch (DockerApiException e)
      {
        exception = e;
      }
      finally
      {
        await ThrowIfContainerNotRunningAsync(waitStrategy.Mode, exception)
          .ConfigureAwait(false);
      }

      return false;
    }

    /// <summary>
    /// Updates the internal container field and checks whether the wait strategy indicates readiness or not.
    /// </summary>
    /// <remarks>
    /// To cancel the readiness check, each wait strategy can be configured using the
    /// <see cref="IWaitForContainerOS" /> members, utilizing the <see cref="IWaitStrategy" /> wait strategy modifier.
    /// </remarks>
    /// <param name="waitStrategies">The wait strategies to execute.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous operation, returning true if the wait strategies indicate readiness; otherwise, false.</returns>
    private async Task<bool> CheckReadinessAsync(IEnumerable<WaitStrategy> waitStrategies, CancellationToken ct = default)
    {
      foreach (var waitStrategy in waitStrategies)
      {
        await WaitStrategy.WaitUntilAsync(() => CheckReadinessAsync(waitStrategy, ct), waitStrategy.Interval, waitStrategy.Timeout, waitStrategy.Retries, ct)
          .ConfigureAwait(false);
      }

      return true;
    }

    /// <summary>
    /// Throws <see cref="ContainerNotRunningException" /> when the container exited unexpectedly.
    /// </summary>
    /// <param name="waitStrategyMode">The wait strategy mode.</param>
    /// <param name="innerException">The inner exception.</param>
    /// <exception cref="ContainerNotRunningException">The container exited unexpectedly.</exception>
    private async Task ThrowIfContainerNotRunningAsync(WaitStrategyMode waitStrategyMode, [CanBeNull] Exception innerException = null)
    {
      if (innerException == null && (TestcontainersStates.Exited != State || WaitStrategyMode.Running != waitStrategyMode))
      {
        return;
      }

      var (stdout, stderr) = await GetLogsAsync()
        .ConfigureAwait(false);

      var exitCode = await GetExitCodeAsync()
        .ConfigureAwait(false);

      throw new ContainerNotRunningException(Id, stdout, stderr, exitCode, innerException);
    }

    private sealed class WaitUntilPortBindingsMapped : WaitStrategy
    {
      private readonly DockerContainer _parent;

      public WaitUntilPortBindingsMapped(DockerContainer parent)
      {
        _parent = parent;
        _ = WithMode(WaitStrategyMode.OneShot);
        _ = WithInterval(TimeSpan.FromSeconds(1));
        _ = WithTimeout(TimeSpan.FromSeconds(15));
      }

      public override Task<bool> UntilAsync(IContainer container, CancellationToken ct = default)
      {
        var boundPorts = _parent._container.NetworkSettings.Ports.Values.Where(portBindings => portBindings != null).SelectMany(portBinding => portBinding).Count(portBinding => !string.IsNullOrEmpty(portBinding.HostPort));
        return Task.FromResult(_parent._configuration.PortBindings == null || /* not configured */ _parent._configuration.PortBindings.Count == 0 || /* IPv4 or IPv6 */ _parent._configuration.PortBindings.Count == boundPorts || /* IPv4 and IPv6 */ 2 * _parent._configuration.PortBindings.Count == boundPorts);
      }
    }

    /// <summary>
    /// Represents a wait strategy that completes once Docker has removed a stopped
    /// container configured with <see cref="IContainerConfiguration.AutoRemove" />.
    /// </summary>
    /// <remarks>
    /// Docker may still be removing the container when the stop request
    /// returns, and never removes a container that has not been started.
    /// Until Docker removes the container, a new container cannot reuse its
    /// name. The Docker Engine API can wait for the removal with
    /// <c>POST /containers/{id}/wait?condition=removed</c>, but Docker.DotNet
    /// does not support the condition yet. Until it does, this wait strategy
    /// polls whether the container still exists.
    /// </remarks>
    private sealed class WaitUntilContainerRemoved : WaitStrategy
    {
      private readonly DockerContainer _parent;

      public WaitUntilContainerRemoved(DockerContainer parent)
      {
        _parent = parent;
        _ = WithRetries(0);
        _ = WithInterval(TimeSpan.FromSeconds(1));
        _ = WithTimeout(TimeSpan.FromSeconds(15));
      }

      public override async Task<bool> UntilAsync(IContainer container, CancellationToken ct = default)
      {
        var isAutoRemoveEnabled = _parent._configuration.AutoRemove.HasValue && _parent._configuration.AutoRemove.Value;

        var containerHasBeenStarted = !TestcontainersStates.Created.Equals(_parent.State);

        if (!isAutoRemoveEnabled || !containerHasBeenStarted)
        {
          return true;
        }

        var exists = await _parent._client.Container.ExistsWithIdAsync(_parent._container.ID, ct)
          .ConfigureAwait(false);

        return !exists;
      }
    }
  }
}
