namespace DotNet.Testcontainers.Clients
{
  using System;
  using System.Collections.Generic;
  using System.IO;
  using System.Linq;
  using System.Reflection;
  using System.Text;
  using System.Threading;
  using System.Threading.Tasks;
  using Docker.DotNet;
  using Docker.DotNet.Models;
  using DotNet.Testcontainers.Builders;
  using DotNet.Testcontainers.Configurations;
  using DotNet.Testcontainers.Containers;
  using DotNet.Testcontainers.Images;
  using ICSharpCode.SharpZipLib.Tar;
  using Microsoft.Extensions.Logging;

  /// <inheritdoc cref="ITestcontainersClient" />
  internal sealed class TestcontainersClient : ITestcontainersClient
  {
    public const string TestcontainersLabel = "org.testcontainers";

    public const string TestcontainersLangLabel = TestcontainersLabel + ".lang";

    public const string TestcontainersVersionLabel = TestcontainersLabel + ".version";

    public const string TestcontainersSessionIdLabel = TestcontainersLabel + ".session-id";

    public const string TestcontainersReuseHashLabel = TestcontainersLabel + ".reuse-hash";

    public static readonly string Version = typeof(TestcontainersClient).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;

    private static readonly string OSRootDirectory = Path.GetPathRoot(Directory.GetCurrentDirectory());

    private readonly DockerRegistryAuthenticationProvider _registryAuthenticationProvider;

    private readonly IBuildKitImageOperations _buildKitImageOperations;

    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestcontainersClient" /> class.
    /// </summary>
    /// <param name="sessionId">The session id.</param>
    /// <param name="dockerEndpointAuthConfig">The Docker endpoint authentication configuration.</param>
    /// <param name="logger">The logger.</param>
    public TestcontainersClient(Guid sessionId, IDockerEndpointAuthenticationConfiguration dockerEndpointAuthConfig, ILogger logger)
      : this(
        new DockerContainerOperations(sessionId, dockerEndpointAuthConfig, logger),
        new DockerImageOperations(sessionId, dockerEndpointAuthConfig, logger),
        new DockerNetworkOperations(sessionId, dockerEndpointAuthConfig, logger),
        new DockerVolumeOperations(sessionId, dockerEndpointAuthConfig, logger),
        new DockerSystemOperations(sessionId, dockerEndpointAuthConfig, logger),
        new DockerRegistryAuthenticationProvider(logger),
        logger)
    {
    }

    private TestcontainersClient(
      IDockerContainerOperations containerOperations,
      IDockerImageOperations imageOperations,
      IDockerNetworkOperations networkOperations,
      IDockerVolumeOperations volumeOperations,
      IDockerSystemOperations systemOperations,
      DockerRegistryAuthenticationProvider registryAuthenticationProvider,
      ILogger logger)
    {
      _registryAuthenticationProvider = registryAuthenticationProvider;
      _buildKitImageOperations = new BuildKitImageOperations(imageOperations, logger);
      _logger = logger;
      Container = containerOperations;
      Image = imageOperations;
      Network = networkOperations;
      Volume = volumeOperations;
      System = systemOperations;
    }

    /// <inheritdoc />
    public IDockerContainerOperations Container { get; }

    /// <inheritdoc />
    public IDockerImageOperations Image { get; }

    /// <inheritdoc />
    public IDockerNetworkOperations Network { get; }

    /// <inheritdoc />
    public IDockerVolumeOperations Volume { get; }

    /// <inheritdoc />
    public IDockerSystemOperations System { get; }

    /// <inheritdoc />
    public bool IsRunningInsideDocker => File.Exists(Path.Combine(OSRootDirectory, ".dockerenv"));

    /// <inheritdoc />
    public Task<long> GetContainerExitCodeAsync(string id, CancellationToken ct = default)
    {
      return Container.GetExitCodeAsync(id, ct);
    }

    /// <inheritdoc />
    public Task<(string Stdout, string Stderr)> GetContainerLogsAsync(string id, DateTime since = default, DateTime until = default, bool timestampsEnabled = true, CancellationToken ct = default)
    {
#if NETSTANDARD2_0
      var unixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
#else
      var unixEpoch = DateTime.UnixEpoch;
#endif

      if (default(DateTime).Equals(since))
      {
        since = unixEpoch;
      }

      if (default(DateTime).Equals(until))
      {
        until = unixEpoch;
      }

      return Container.GetLogsAsync(id, since.ToUniversalTime().Subtract(unixEpoch), until.ToUniversalTime().Subtract(unixEpoch), timestampsEnabled, ct);
    }

    /// <inheritdoc />
    public async Task StartAsync(string id, CancellationToken ct = default)
    {
      if (await Container.ExistsWithIdAsync(id, ct)
            .ConfigureAwait(false))
      {
        await Container.StartAsync(id, ct)
          .ConfigureAwait(false);
      }
    }

    /// <inheritdoc />
    public async Task StopAsync(string id, CancellationToken ct = default)
    {
      ContainerInspectResponse container;

      try
      {
        container = await Container.ByIdAsync(id, ct)
          .ConfigureAwait(false);
      }
      catch (DockerContainerNotFoundException)
      {
        return;
      }

      await Container.StopAsync(id, ct)
        .ConfigureAwait(false);

      // Docker may still be removing an auto-remove container when the stop
      // request returns, and never removes a container that has not been
      // started. Until Docker removes it, a new container cannot reuse its name.
      if (container.HostConfig.AutoRemove && !"created".Equals(container.State.Status, StringComparison.OrdinalIgnoreCase))
      {
        await Container.WaitUntilRemovedAsync(id, ct)
          .ConfigureAwait(false);
      }
    }

    /// <inheritdoc />
    public async Task PauseAsync(string id, CancellationToken ct = default)
    {
      if (await Container.ExistsWithIdAsync(id, ct)
            .ConfigureAwait(false))
      {
        await Container.PauseAsync(id, ct)
          .ConfigureAwait(false);
      }
    }

    /// <inheritdoc />
    public async Task UnpauseAsync(string id, CancellationToken ct = default)
    {
      if (await Container.ExistsWithIdAsync(id, ct)
            .ConfigureAwait(false))
      {
        await Container.UnpauseAsync(id, ct)
          .ConfigureAwait(false);
      }
    }

    /// <inheritdoc />
    public async Task RemoveAsync(string id, CancellationToken ct = default)
    {
      if (await Container.ExistsWithIdAsync(id, ct)
            .ConfigureAwait(false))
      {
        try
        {
          await Container.RemoveAsync(id, ct)
            .ConfigureAwait(false);
        }
        catch (DockerApiException e)
        {
          // The Docker daemon may already start the progress to removes the container (AutoRemove):
          // https://docs.docker.com/engine/api/v1.43/#operation/ContainerCreate.
          if (!e.Message.Contains($"removal of container {id} is already in progress"))
          {
            throw;
          }
        }
      }
    }

    /// <inheritdoc />
    public Task<IDisposable> AttachAsync(string id, IOutputConsumer outputConsumer, CancellationToken ct = default)
    {
      return Container.AttachAsync(id, outputConsumer, ct);
    }

    /// <inheritdoc />
    public Task<ExecResult> ExecAsync(string id, IList<string> command, CancellationToken ct = default)
    {
      return Container.ExecAsync(id, command, ct);
    }

    private async Task CopyStreamingAsync(string id, StreamingResourceMapping streamingResourceMapping, CancellationToken ct)
    {
      using (var stream = await streamingResourceMapping.OpenReadAsync(ct).ConfigureAwait(false))
      {
        var contentLength = await TarOutputMemoryStream.TransferAsync(
            "/",
            _logger,
            (archive, token) => archive.AddAsync(
              stream,
              streamingResourceMapping.ContentLength,
              streamingResourceMapping.Target,
              streamingResourceMapping.UserId,
              streamingResourceMapping.GroupId,
              streamingResourceMapping.FileMode,
              token),
            (archive, token) => Container.ExtractArchiveToContainerAsync(id, "/", archive, token),
            ct)
          .ConfigureAwait(false);

        _logger.CopyArchiveToDockerContainer(id, contentLength);
      }
    }

    /// <inheritdoc />
    public async Task CopyAsync(string id, IResourceMapping resourceMapping, CancellationToken ct = default)
    {
      if (Directory.Exists(resourceMapping.Source))
      {
        await CopyAsync(id, new DirectoryInfo(resourceMapping.Source), resourceMapping.Target, resourceMapping.UserId, resourceMapping.GroupId, resourceMapping.FileMode, ct)
          .ConfigureAwait(false);

        return;
      }

      if (File.Exists(resourceMapping.Source))
      {
        await CopyAsync(id, new FileInfo(resourceMapping.Source), resourceMapping.Target, resourceMapping.UserId, resourceMapping.GroupId, resourceMapping.FileMode, ct)
          .ConfigureAwait(false);

        return;
      }

      using (var tarOutputMemStream = new TarOutputMemoryStream(_logger))
      {
        await tarOutputMemStream.AddAsync(resourceMapping, ct)
          .ConfigureAwait(false);

        tarOutputMemStream.Close();
        tarOutputMemStream.Seek(0, SeekOrigin.Begin);

        await Container.ExtractArchiveToContainerAsync(id, "/", tarOutputMemStream, ct)
          .ConfigureAwait(false);
      }
    }

    /// <inheritdoc />
    public async Task CopyAsync(string id, DirectoryInfo source, string target, uint uid, uint gid, UnixFileModes fileMode, CancellationToken ct = default)
    {
      using (var tarOutputMemStream = new TarOutputMemoryStream(target, _logger))
      {
        await tarOutputMemStream.AddAsync(source, true, uid, gid, fileMode, ct)
          .ConfigureAwait(false);

        tarOutputMemStream.Close();
        tarOutputMemStream.Seek(0, SeekOrigin.Begin);

        await Container.ExtractArchiveToContainerAsync(id, "/", tarOutputMemStream, ct)
          .ConfigureAwait(false);
      }
    }

    /// <inheritdoc />
    public async Task CopyAsync(string id, FileInfo source, string target, uint uid, uint gid, UnixFileModes fileMode, CancellationToken ct = default)
    {
      using (var tarOutputMemStream = new TarOutputMemoryStream(target, _logger))
      {
        await tarOutputMemStream.AddAsync(source, uid, gid, fileMode, ct)
          .ConfigureAwait(false);

        tarOutputMemStream.Close();
        tarOutputMemStream.Seek(0, SeekOrigin.Begin);

        await Container.ExtractArchiveToContainerAsync(id, "/", tarOutputMemStream, ct)
          .ConfigureAwait(false);
      }
    }

    /// <inheritdoc />
    public async Task<byte[]> ReadFileAsync(string id, string filePath, CancellationToken ct = default)
    {
      Stream tarStream;

      var containerPath = Unix.Instance.NormalizePath(filePath);

      try
      {
        tarStream = await Container.GetArchiveFromContainerAsync(id, containerPath, ct)
          .ConfigureAwait(false);
      }
      catch (DockerContainerNotFoundException e)
      {
        throw new FileNotFoundException(null, Path.GetFileName(containerPath), e);
      }

      using (var tarInputStream = new TarInputStream(tarStream, Encoding.Default))
      {
        tarInputStream.IsStreamOwner = true;

        var entry = await tarInputStream.GetNextEntryAsync(ct)
          .ConfigureAwait(false);

        if (entry.IsDirectory)
        {
          throw new InvalidOperationException("Cannot read from a directory. Use a file instead.");
        }

        var readBytes = new byte[entry.Size];

        _ = await tarInputStream.ReadAsync(readBytes, ct)
          .ConfigureAwait(false);

        return readBytes;
      }
    }

    /// <inheritdoc />
    public async Task<string> RunAsync(IContainerConfiguration configuration, CancellationToken ct = default)
    {
      ImageInspectResponse cachedImage;

      if (TestcontainersSettings.ResourceReaperEnabled
          && ResourceReaper.IsUnavailable
          && ResourceReaper.DefaultSessionId.Equals(configuration.SessionId))
      {
        var isWindowsEngineEnabled = await System.GetIsWindowsEngineEnabled(ct)
          .ConfigureAwait(false);

        _ = await ResourceReaper.GetAndStartDefaultAsync(configuration.DockerEndpointAuthConfig, configuration.Logger, isWindowsEngineEnabled, ct)
          .ConfigureAwait(false);
      }

      try
      {
        cachedImage = await Image.ByIdAsync(configuration.Image.FullName, ct)
          .ConfigureAwait(false);
      }
      catch (DockerImageNotFoundException)
      {
        cachedImage = null;
      }

      if (configuration.ImagePullPolicy(cachedImage))
      {
        await PullImageAsync(configuration.Image, ct)
          .ConfigureAwait(false);
      }

      var id = await Container.RunAsync(configuration, ct)
        .ConfigureAwait(false);

      if (configuration.Networks.Any() && PortForwardingContainer.Instance != null && TestcontainersStates.Running.Equals(PortForwardingContainer.Instance.State))
      {
        await Network.ConnectAsync("bridge", id, ct)
          .ConfigureAwait(false);
      }

      if (configuration is ContainerConfiguration containerConfiguration)
      {
        await Task.WhenAll(containerConfiguration.StreamingResourceMappings.Select(resourceMapping => CopyStreamingAsync(id, resourceMapping, ct)))
          .ConfigureAwait(false);
      }

      if (configuration.ResourceMappings.Any())
      {
        await Task.WhenAll(configuration.ResourceMappings.Select(resourceMapping => CopyAsync(id, resourceMapping, ct)))
          .ConfigureAwait(false);
      }

      return id;
    }

    /// <inheritdoc />
    public Task<string> BuildAsync(IImageFromDockerfileConfiguration configuration, CancellationToken ct = default)
    {
      if (configuration is IBuildKitImageFromDockerfileConfiguration buildKitConfiguration)
      {
        return BuildAsync(_buildKitImageOperations, buildKitConfiguration, ct);
      }
      else
      {
        return BuildAsync(Image, configuration, ct);
      }
    }

    /// <inheritdoc />
    public async Task PullImageAsync(IImage image, CancellationToken ct = default)
    {
      var dockerRegistryServerAddress = image.GetHostname();

      if (dockerRegistryServerAddress == null)
      {
        // https://hub.docker.com/_/scratch.
        if ("scratch".Equals(image.Repository, StringComparison.OrdinalIgnoreCase))
        {
          return;
        }

        var info = await System.GetInfoAsync(ct)
          .ConfigureAwait(false);

        dockerRegistryServerAddress = info.IndexServerAddress;
      }

      var authConfig = _registryAuthenticationProvider.GetAuthConfig(dockerRegistryServerAddress);

      await Image.CreateAsync(image, authConfig, ct)
        .ConfigureAwait(false);
    }

    /// <summary>
    /// Builds a Docker image from a Dockerfile.
    /// </summary>
    /// <typeparam name="TConfiguration">The Dockerfile configuration type.</typeparam>
    /// <param name="imageBuildOperations">The image builder that builds the Docker image.</param>
    /// <param name="configuration">The Dockerfile configuration.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the Docker image has been built, returning the full Docker image name.</returns>
    private async Task<string> BuildAsync<TConfiguration>(IImageBuildOperations<TConfiguration> imageBuildOperations, TConfiguration configuration, CancellationToken ct = default)
      where TConfiguration : IImageFromDockerfileConfiguration
    {
      var buildParameters = imageBuildOperations.GetBuildParameters(configuration);

      var dockerfileArchive = await PrepareBuildAsync(configuration, buildParameters, ct)
        .ConfigureAwait(false);

      if (dockerfileArchive != null)
      {
        _ = await imageBuildOperations.BuildAsync(configuration, buildParameters, dockerfileArchive, ct)
          .ConfigureAwait(false);
      }

      return configuration.Image.FullName;
    }

    /// <summary>
    /// Creates the build context of the Docker image build.
    /// </summary>
    /// <remarks>
    /// The base images are pulled from the test host. The image builder resolves them
    /// itself, but it does not have access to the Docker configuration of the test
    /// host, so its Docker credentials and credential helpers would not apply.
    ///
    /// A base image that does not declare a platform (<c>FROM --platform</c>) is
    /// pulled for the platform the image build targets. Otherwise, the Docker
    /// daemon resolves it for the platform of the test host, which does not
    /// necessarily match the platform of the image build. This does not apply to
    /// an image build that targets multiple platforms, because the Docker daemon
    /// pulls an image for a single platform only.
    ///
    /// See <see cref="DockerfileArchive.GetBaseImages" /> for a base image that
    /// declares a platform with a variable.
    /// </remarks>
    /// <param name="configuration">The Dockerfile configuration.</param>
    /// <param name="buildParameters">The image build parameters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the build context has been created, returning the tar archive, or <c>null</c> if the image build policy does not build the image.</returns>
    private async Task<DockerfileArchive> PrepareBuildAsync(IImageFromDockerfileConfiguration configuration, ImageBuildParameters buildParameters, CancellationToken ct = default)
    {
      ImageInspectResponse cachedImage;

      try
      {
        cachedImage = await Image.ByIdAsync(configuration.Image.FullName, ct)
          .ConfigureAwait(false);
      }
      catch (DockerImageNotFoundException)
      {
        cachedImage = null;
      }

      if (!configuration.ImageBuildPolicy(cachedImage))
      {
        return null;
      }

      var dockerfileArchive = new DockerfileArchive(
        configuration.ContextDirectory,
        configuration.DockerfileDirectory,
        configuration.Dockerfile,
        configuration.Image,
        configuration.BuildArguments,
        _logger);

      // The image build targets a single platform or a comma-separated
      // list of platforms.
      var platforms = buildParameters.Platform;

      // The base images pull for the single platform the image build targets.
      // A multi-platform build pulls them for the platform of the Docker host.
      var targetPlatform = string.IsNullOrEmpty(platforms) || platforms.Contains(',') ? null : platforms;

      var baseImages = dockerfileArchive.GetBaseImages(targetPlatform);

      await PullImagesAsync(baseImages, ct)
        .ConfigureAwait(false);

      return dockerfileArchive;
    }

    /// <summary>
    /// Pulls the images that are not present on the Docker host.
    /// </summary>
    /// <param name="images">The images to pull.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the images have been pulled.</returns>
    private async Task PullImagesAsync(IEnumerable<IImage> images, CancellationToken ct = default)
    {
      var requestedImages = images.ToArray();

      var filters = requestedImages.Aggregate(new FilterByProperty(), (dictionary, image) => dictionary.Add("reference", image.FullName));

      var cachedImages = await Image.GetAllAsync(filters, ct)
        .ConfigureAwait(false);

      var repositoryTags = new HashSet<string>(cachedImages.SelectMany(image => image.RepoTags ?? Array.Empty<string>()));

      var uncachedImages = requestedImages.Where(image => !repositoryTags.Contains(image.FullName));

      await Task.WhenAll(uncachedImages.Select(image => PullImageAsync(image, ct)))
        .ConfigureAwait(false);
    }
  }
}
