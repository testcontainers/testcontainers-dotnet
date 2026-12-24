namespace DotNet.Testcontainers.Builders
{
  using System;
  using System.Collections.Generic;
  using System.Globalization;
  using System.IO;
  using System.Linq;
  using System.Text;
  using System.Threading;
  using System.Threading.Tasks;
  using Docker.DotNet.Models;
  using DotNet.Testcontainers.Configurations;
  using DotNet.Testcontainers.Containers;
  using DotNet.Testcontainers.Images;
  using DotNet.Testcontainers.Networks;
  using DotNet.Testcontainers.Volumes;
  using JetBrains.Annotations;

  /// <summary>
  /// An abstract fluent Docker container builder.
  /// </summary>
  /// <typeparam name="TBuilderEntity">The builder entity.</typeparam>
  /// <typeparam name="TContainerEntity">The resource entity.</typeparam>
  /// <typeparam name="TConfigurationEntity">The configuration entity.</typeparam>
  [PublicAPI]
  public abstract class ContainerBuilder<TBuilderEntity, TContainerEntity, TConfigurationEntity> : AbstractBuilder<TBuilderEntity, TContainerEntity, CreateContainerParameters, TConfigurationEntity>, IContainerBuilder<TBuilderEntity, TContainerEntity, TConfigurationEntity>
    where TBuilderEntity : ContainerBuilder<TBuilderEntity, TContainerEntity, TConfigurationEntity>
    where TContainerEntity : IContainer
    where TConfigurationEntity : IContainerConfiguration
  {
    /// <summary>
    /// Initializes a new instance of the <see cref="ContainerBuilder{TBuilderEntity, TContainerEntity, TConfigurationEntity}" /> class.
    /// </summary>
    /// <param name="dockerResourceConfiguration">The Docker resource configuration.</param>
    protected ContainerBuilder(TConfigurationEntity dockerResourceConfiguration)
      : base(dockerResourceConfiguration)
    {
    }

    /// <summary>
    /// Gets the name of the environment variable that must be set to accept the image license agreement.
    /// </summary>
    protected virtual string AcceptLicenseAgreementEnvVar { get; }

    /// <summary>
    /// Gets the expected value of <see cref="AcceptLicenseAgreementEnvVar" /> that indicates acceptance of the license agreement.
    /// </summary>
    protected virtual string AcceptLicenseAgreement { get; }

    /// <summary>
    /// Gets the expected value of <see cref="AcceptLicenseAgreementEnvVar" /> that indicates rejection of the license agreement.
    /// </summary>
    protected virtual string DeclineLicenseAgreement { get; }

    /// <inheritdoc />
    public virtual TBuilderEntity WithAcceptLicenseAgreement(bool acceptLicenseAgreement)
    {
      const string licenseAgreementNotRequired = "The module does not require you to accept a license agreement.";
      throw new InvalidOperationException(licenseAgreementNotRequired);
    }

    /// <inheritdoc />
    public virtual TBuilderEntity WithSsl(string certificateFilePath, string certificateKeyFilePath)
    {
      return WithSsl(FilePath.Of(certificateFilePath), FilePath.Of(certificateKeyFilePath));
    }

    /// <inheritdoc />
    public virtual TBuilderEntity WithSsl(FilePath certificateFilePath, FilePath certificateKeyFilePath)
    {
      const string sslNotSupported = "The module does not support SSL.";
      throw new InvalidOperationException(sslNotSupported);
    }

    /// <inheritdoc />
    public TBuilderEntity DependsOn(IContainer container)
    {
      var containers = new[] { container };
      return Clone(new ContainerConfiguration(containers: containers));
    }

    /// <inheritdoc />
    public TBuilderEntity DependsOn(INetwork network)
    {
      return WithNetwork(network);
    }

    /// <inheritdoc />
    public TBuilderEntity DependsOn(IVolume volume, string destination)
    {
      return WithVolumeMount(volume, destination);
    }

    /// <inheritdoc />
    public TBuilderEntity DependsOn(IVolume volume, string destination, AccessMode accessMode)
    {
      return WithVolumeMount(volume, destination, accessMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithImage(string image)
    {
      return WithImage(new DockerImage(image));
    }

    /// <inheritdoc />
    public TBuilderEntity WithImage(IImage image)
    {
      return Clone(new ContainerConfiguration(image: image.ApplyImageNameSubstitution()));
    }

    /// <inheritdoc />
    public TBuilderEntity WithImagePullPolicy(Func<ImageInspectResponse, bool> imagePullPolicy)
    {
      return Clone(new ContainerConfiguration(imagePullPolicy: imagePullPolicy));
    }

    /// <inheritdoc />
    public TBuilderEntity WithName(string name)
    {
      return Clone(new ContainerConfiguration(name: name));
    }

    /// <inheritdoc />
    public TBuilderEntity WithHostname(string hostname)
    {
      return Clone(new ContainerConfiguration(hostname: hostname));
    }

    /// <inheritdoc />
    public TBuilderEntity WithMacAddress(string macAddress)
    {
      return Clone(new ContainerConfiguration(macAddress: macAddress));
    }

    /// <inheritdoc />
    public TBuilderEntity WithWorkingDirectory(string workingDirectory)
    {
      return Clone(new ContainerConfiguration(workingDirectory: workingDirectory));
    }

    /// <inheritdoc />
    public TBuilderEntity WithEntrypoint(params string[] entrypoint)
    {
      return Clone(new ContainerConfiguration(entrypoint: entrypoint));
    }

    /// <inheritdoc />
    public TBuilderEntity WithCommand(params string[] command)
    {
      var composable = new AppendEnumerable<string>(command);
      return WithCommand(composable);
    }

    /// <inheritdoc />
    public TBuilderEntity WithCommand(ComposableEnumerable<string> command)
    {
      return Clone(new ContainerConfiguration(command: command));
    }

    /// <inheritdoc />
    public TBuilderEntity WithEnvironment(string name, string value)
    {
      var environments = new Dictionary<string, string> { { name, value } };
      return WithEnvironment(environments);
    }

    /// <inheritdoc />
    public TBuilderEntity WithEnvironment(IReadOnlyDictionary<string, string> environments)
    {
      var composable = new AppendDictionary<string, string>(environments);
      return WithEnvironment(composable);
    }

    /// <inheritdoc />
    public TBuilderEntity WithEnvironment(ComposableDictionary<string, string> environments)
    {
      return Clone(new ContainerConfiguration(environments: environments));
    }

    /// <inheritdoc />
    public TBuilderEntity WithExposedPort(int port)
    {
      return WithExposedPort(port.ToString(CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public TBuilderEntity WithExposedPort(string port)
    {
      var exposedPorts = new Dictionary<string, string> { { port, port } };
      return Clone(new ContainerConfiguration(exposedPorts: exposedPorts));
    }

    /// <inheritdoc />
    public TBuilderEntity WithPortBinding(int port, bool assignRandomHostPort = false)
    {
      return WithPortBinding(port.ToString(CultureInfo.InvariantCulture), assignRandomHostPort);
    }

    /// <inheritdoc />
    public TBuilderEntity WithPortBinding(int hostPort, int containerPort)
    {
      return WithPortBinding(hostPort.ToString(CultureInfo.InvariantCulture), containerPort.ToString(CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public TBuilderEntity WithPortBinding(string port, bool assignRandomHostPort = false)
    {
      // Use an empty string instead of "0": https://github.com/docker/for-mac/issues/5588#issuecomment-934600089.
      var hostPort = assignRandomHostPort ? string.Empty : port;
      return WithPortBinding(hostPort, port);
    }

    /// <inheritdoc />
    public TBuilderEntity WithPortBinding(string hostPort, string containerPort)
    {
      // Remove this together with TestcontainersSettings.ResourceReaperPublicHostPort.
      hostPort = "0".Equals(hostPort, StringComparison.OrdinalIgnoreCase) ? string.Empty : hostPort;

      var portBindings = new Dictionary<string, string> { { containerPort, hostPort } };
      return Clone(new ContainerConfiguration(portBindings: portBindings)).WithExposedPort(containerPort);
    }

    /// <summary>
    /// Streams content to a file in the created container before it starts.
    /// </summary>
    /// <remarks>
    /// The factory is invoked when the resource is copied, not when the builder
    /// is configured. Each invocation must return a new readable stream.
    /// Testcontainers owns and disposes the returned stream.
    /// The stream must contain exactly the specified number of remaining bytes.
    /// Unlike snapshot resource mappings, the content is read at copy time.
    /// </remarks>
    /// <param name="streamFactory">The factory that creates the source stream.</param>
    /// <param name="contentLength">The exact number of bytes to copy.</param>
    /// <param name="target">The target file path in the container.</param>
    /// <param name="uid">The user ID of the copied file.</param>
    /// <param name="gid">The group ID of the copied file.</param>
    /// <param name="fileMode">The POSIX file mode permission.</param>
    /// <returns>A configured instance of <typeparamref name="TBuilderEntity" />.</returns>
    [PublicAPI]
    public TBuilderEntity WithStreamingResourceMapping(
      Func<CancellationToken, Task<Stream>> streamFactory,
      long contentLength,
      FilePath target,
      uint uid = 0,
      uint gid = 0,
      UnixFileModes fileMode = Unix.FileMode644)
    {
      return Clone(new ContainerConfiguration(new StreamingResourceMapping(streamFactory, contentLength, target.Value, uid, gid, fileMode)));
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(IResourceMapping resourceMapping)
    {
      var resourceMappings = new[] { resourceMapping };
      return Clone(new ContainerConfiguration(resourceMappings: resourceMappings));
    }

    /// <inheritdoc />
    [Obsolete("Use WithResourceMapping(byte[], FilePath, UnixFileModes) instead.")]
    public TBuilderEntity WithResourceMapping(byte[] resourceContent, string filePath, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(new BinaryResourceMapping(resourceContent, filePath, uid, gid, fileMode));
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(byte[] resourceContent, FileInfo target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(resourceContent, FilePath.Of(target.ToString()), uid, gid, fileMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(byte[] resourceContent, FilePath target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(new BinaryResourceMapping(resourceContent, target.Value, uid, gid, fileMode));
    }

    /// <inheritdoc />
    [Obsolete("Use one of the more specific WithResourceMapping(...) methods instead.")]
    public TBuilderEntity WithResourceMapping(string source, string target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      if (Uri.IsWellFormedUriString(source, UriKind.Absolute) && Uri.TryCreate(source, UriKind.Absolute, out var uri) && new[] { Uri.UriSchemeHttp, Uri.UriSchemeHttps, Uri.UriSchemeFile }.Contains(uri.Scheme))
      {
        return WithResourceMapping(uri, target, uid, gid, fileMode);
      }

      var fileAttributes = File.GetAttributes(source);

      if ((fileAttributes & FileAttributes.Directory) == FileAttributes.Directory)
      {
        return WithResourceMapping(DirectoryPath.Of(source), DirectoryPath.Of(target), uid, gid, fileMode);
      }
      else
      {
        return WithResourceMapping(FilePath.Of(source), DirectoryPath.Of(target), uid, gid, fileMode);
      }
    }

    /// <inheritdoc />
    [Obsolete("Use WithResourceMapping(DirectoryPath, DirectoryPath, UnixFileModes) instead.")]
    public TBuilderEntity WithResourceMapping(DirectoryInfo source, string target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(DirectoryPath.Of(source.FullName), DirectoryPath.Of(target), uid, gid, fileMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(DirectoryInfo source, DirectoryInfo target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(DirectoryPath.Of(source.FullName), DirectoryPath.Of(target.ToString()), uid, gid, fileMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(DirectoryPath source, DirectoryPath target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(new FileResourceMapping(source.Value, target.Value, uid, gid, fileMode));
    }

    /// <inheritdoc />
    [Obsolete("Use WithResourceMapping(FilePath, DirectoryPath, UnixFileModes) instead.")]
    public TBuilderEntity WithResourceMapping(FileInfo source, string target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(FilePath.Of(source.FullName), DirectoryPath.Of(target), uid, gid, fileMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(FileInfo source, DirectoryInfo target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(FilePath.Of(source.FullName), DirectoryPath.Of(target.ToString()), uid, gid, fileMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(FilePath source, DirectoryPath target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      var fileName = Path.GetFileName(source.Value);
      var filePath = FilePath.Of(Path.Combine(target.Value, fileName));
      return WithResourceMapping(source, filePath, uid, gid, fileMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(FileInfo source, FileInfo target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(FilePath.Of(source.FullName), FilePath.Of(target.ToString()), uid, gid, fileMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(FilePath source, FilePath target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      using (var fileStream = new FileInfo(source.Value).Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
      {
        using (var streamReader = new BinaryReader(fileStream))
        {
          var resourceContent = streamReader.ReadBytes((int)streamReader.BaseStream.Length);
          return WithResourceMapping(resourceContent, target, uid, gid, fileMode);
        }
      }
    }

    /// <inheritdoc />
    [Obsolete("Use WithResourceMapping(Uri, FilePath, UnixFileModes) or WithResourceMapping(Uri, DirectoryPath, UnixFileModes) instead.")]
    public TBuilderEntity WithResourceMapping(Uri source, string target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      if (source.IsFile)
      {
        return WithResourceMapping(source, DirectoryPath.Of(target), uid, gid, fileMode);
      }
      else
      {
        return WithResourceMapping(source, FilePath.Of(target), uid, gid, fileMode);
      }
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(Uri source, DirectoryInfo target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(source, DirectoryPath.Of(target.ToString()), uid, gid, fileMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(Uri source, DirectoryPath target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      const string message = "The URI '{0}' does not contain a file name segment.";

      var fileName = Path.GetFileName(source.LocalPath);

      _ = Guard.Argument(source, nameof(source))
        .ThrowIf(_ => string.IsNullOrEmpty(fileName), argument => new ArgumentException(string.Format(message, argument.Value), argument.Name));

      var filePath = FilePath.Of(Path.Combine(target.Value, fileName));
      return WithResourceMapping(source, filePath, uid, gid, fileMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(Uri source, FileInfo target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      return WithResourceMapping(source, FilePath.Of(target.ToString()), uid, gid, fileMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithResourceMapping(Uri source, FilePath target, uint uid = 0, uint gid = 0, UnixFileModes fileMode = Unix.FileMode644)
    {
      if (source.IsFile)
      {
        return WithResourceMapping(FilePath.Of(source.LocalPath), target, uid, gid, fileMode);
      }
      else
      {
        return WithResourceMapping(new UriResourceMapping(source, target.Value, uid, gid, fileMode));
      }
    }

    /// <inheritdoc />
    public TBuilderEntity WithMount(IMount mount)
    {
      var mounts = new[] { mount };
      return Clone(new ContainerConfiguration(mounts: mounts));
    }

    /// <inheritdoc />
    public TBuilderEntity WithBindMount(string source, string destination)
    {
      return WithBindMount(source, destination, AccessMode.ReadWrite);
    }

    /// <inheritdoc />
    public TBuilderEntity WithBindMount(string source, string destination, AccessMode accessMode)
    {
      return WithMount(new BindMount(source, destination, accessMode));
    }

    /// <inheritdoc />
    public TBuilderEntity WithVolumeMount(string source, string destination)
    {
      return WithVolumeMount(source, destination, AccessMode.ReadWrite);
    }

    /// <inheritdoc />
    public TBuilderEntity WithVolumeMount(string source, string destination, AccessMode accessMode)
    {
      var volume = new FromExistingVolume().WithName(source).Build();
      return WithVolumeMount(volume, destination, accessMode);
    }

    /// <inheritdoc />
    public TBuilderEntity WithVolumeMount(IVolume volume, string destination)
    {
      return WithVolumeMount(volume, destination, AccessMode.ReadWrite);
    }

    /// <inheritdoc />
    public TBuilderEntity WithVolumeMount(IVolume volume, string destination, AccessMode accessMode)
    {
      return WithMount(new VolumeMount(volume, destination, accessMode));
    }

    /// <inheritdoc />
    public TBuilderEntity WithTmpfsMount(string destination)
    {
      return WithTmpfsMount(destination, AccessMode.ReadWrite);
    }

    /// <inheritdoc />
    public TBuilderEntity WithTmpfsMount(string destination, AccessMode accessMode)
    {
      return WithMount(new TmpfsMount(destination, accessMode));
    }

    /// <inheritdoc />
    public TBuilderEntity WithNetwork(string name)
    {
      var network = new FromExistingNetwork().WithName(name).Build();
      return WithNetwork(network);
    }

    /// <inheritdoc />
    public TBuilderEntity WithNetwork(INetwork network)
    {
      var networks = new[] { network };
      return Clone(new ContainerConfiguration(networks: networks));
    }

    /// <inheritdoc />
    public TBuilderEntity WithNetworkAliases(params string[] networkAliases)
    {
      return WithNetworkAliases(networkAliases.AsEnumerable());
    }

    /// <inheritdoc />
    public TBuilderEntity WithNetworkAliases(IEnumerable<string> networkAliases)
    {
      return Clone(new ContainerConfiguration(networkAliases: networkAliases));
    }

    /// <inheritdoc />
    public TBuilderEntity WithExtraHost(string hostname, string ipAddress)
    {
      var extraHosts = new[] { string.Join(":", hostname, ipAddress) };
      return Clone(new ContainerConfiguration(extraHosts: extraHosts));
    }

    /// <inheritdoc />
    public TBuilderEntity WithAutoRemove(bool autoRemove)
    {
      return Clone(new ContainerConfiguration(autoRemove: autoRemove));
    }

    /// <inheritdoc />
    public TBuilderEntity WithPrivileged(bool privileged)
    {
      return Clone(new ContainerConfiguration(privileged: privileged));
    }

    /// <inheritdoc />
    public TBuilderEntity WithOutputConsumer(IOutputConsumer outputConsumer)
    {
      return Clone(new ContainerConfiguration(outputConsumer: outputConsumer));
    }

    /// <inheritdoc />
    public TBuilderEntity WithWaitStrategy(IWaitForContainerOS waitStrategy)
    {
      return Clone(new ContainerConfiguration(waitStrategies: waitStrategy.Build()));
    }

    /// <inheritdoc />
    public TBuilderEntity WithStartupCallback(Func<TContainerEntity, CancellationToken, Task> startupCallback)
    {
      return Clone(new ContainerConfiguration(startupCallback: (container, _, ct) => startupCallback((TContainerEntity)container, ct)));
    }

    /// <inheritdoc />
    public TBuilderEntity WithStartupCallback(Func<TContainerEntity, TConfigurationEntity, CancellationToken, Task> startupCallback)
    {
      return Clone(new ContainerConfiguration(startupCallback: (container, configuration, ct) => startupCallback((TContainerEntity)container, (TConfigurationEntity)configuration, ct)));
    }

    /// <inheritdoc />
    [Obsolete("Use WithConnectionStringProvider(IConnectionStringProviderFactory<TContainerEntity, TConfigurationEntity>) or WithConnectionStringProvider(Func<IConnectionStringProvider<TContainerEntity, TConfigurationEntity>>) instead.")]
    public TBuilderEntity WithConnectionStringProvider(IConnectionStringProvider<TContainerEntity, TConfigurationEntity> connectionStringProvider)
    {
      return WithConnectionStringProvider(() => connectionStringProvider);
    }

    /// <inheritdoc />
    public TBuilderEntity WithConnectionStringProvider(IConnectionStringProviderFactory<TContainerEntity, TConfigurationEntity> connectionStringProviderFactory)
    {
      return Clone(new ContainerConfiguration(connectionStringProviderFactory: connectionStringProviderFactory.Create));
    }

    /// <inheritdoc />
    public TBuilderEntity WithConnectionStringProvider(Func<IConnectionStringProvider<TContainerEntity, TConfigurationEntity>> connectionStringProviderFactory)
    {
      return WithConnectionStringProvider(new ConnectionStringProviderFactory<TContainerEntity, TConfigurationEntity>(connectionStringProviderFactory));
    }

    /// <inheritdoc />
    protected override TBuilderEntity Init()
    {
      return base.Init().WithImagePullPolicy(PullPolicy.Missing).WithPortForwarding().WithOutputConsumer(Consume.DoNotConsumeStdoutAndStderr()).WithWaitStrategy(Wait.ForUnixContainer()).WithStartupCallback((_, _, _) => Task.CompletedTask);
    }

    /// <inheritdoc />
    protected override void Validate()
    {
      base.Validate();

      const string reuseNotSupported = "Reuse cannot be used in conjunction with WithAutoRemove(true).";
      _ = Guard.Argument(DockerResourceConfiguration, nameof(DockerResourceConfiguration.Reuse))
        .ThrowIf(argument => argument.Value.Reuse.HasValue && argument.Value.Reuse.Value && argument.Value.AutoRemove.HasValue && argument.Value.AutoRemove.Value, argument => new ArgumentException(reuseNotSupported, argument.Name));

      _ = Guard.Argument(DockerResourceConfiguration.Image, nameof(DockerResourceConfiguration.Image))
        .NotNull();
    }

    /// <summary>
    /// Validates the license agreement.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when the license agreement is not accepted.</exception>
    protected virtual void ValidateLicenseAgreement()
    {
      const string message = "The image '{0}' requires you to accept a license agreement.";

      Predicate<TConfigurationEntity> licenseAgreementNotAccepted = value =>
        !value.Environments.TryGetValue(AcceptLicenseAgreementEnvVar, out var licenseAgreementValue) || !AcceptLicenseAgreement.Equals(licenseAgreementValue, StringComparison.Ordinal);

      _ = Guard.Argument(DockerResourceConfiguration, nameof(DockerResourceConfiguration.Image))
        .ThrowIf(argument => licenseAgreementNotAccepted(argument.Value), argument => new ArgumentException(string.Format(message, argument.Value.Image.FullName), argument.Name));
    }

    /// <summary>
    /// Sets the startup script that the container runs as its main process.
    /// </summary>
    /// <remarks>
    /// The startup script is copied each time the container starts.
    /// The container runs it once the script has been copied completely.
    ///
    /// This method sets the startup callback, as does
    /// <see cref="WithStartupCallback(Func{TContainerEntity, CancellationToken, Task})" />.
    /// Whichever is called last replaces the other's callback.
    /// </remarks>
    /// <param name="startupScript">The function that creates the startup script.</param>
    /// <returns>A configured instance of <typeparamref name="TBuilderEntity" />.</returns>
    protected TBuilderEntity WithStartupScript(Func<TContainerEntity, string> startupScript)
    {
      return WithStartupScript((container, _) => startupScript(container));
    }

    /// <summary>
    /// Sets the startup script that the container runs as its main process.
    /// </summary>
    /// <remarks>
    /// The startup script is copied each time the container starts.
    /// The container runs it once the script has been copied completely.
    ///
    /// This method sets the startup callback, as does
    /// <see cref="WithStartupCallback(Func{TContainerEntity, CancellationToken, Task})" />.
    /// Whichever is called last replaces the other's callback.
    /// </remarks>
    /// <param name="startupScript">The function that creates the startup script.</param>
    /// <returns>A configured instance of <typeparamref name="TBuilderEntity" />.</returns>
    protected TBuilderEntity WithStartupScript(Func<TContainerEntity, TConfigurationEntity, string> startupScript)
    {
      const string startupScriptFilePath = "/testcontainers.sh";

      // The container empties the ready file before it runs the startup script.
      // After a restart, it waits until the ready file is copied again.
      const string startupReadyFilePath = "/testcontainers.ready";

      // exec lets the startup script receive the container's stop signal.
      const string startupCommand = "while [ ! -s " + startupReadyFilePath + " ]; do sleep 0.1; done; true > " + startupReadyFilePath + "; exec " + startupScriptFilePath;

      return WithEntrypoint("/bin/sh", "-c")
        .WithCommand(new OverwriteEnumerable<string>(new[] { startupCommand }))
        .WithStartupCallback(async (container, configuration, ct) =>
        {
          await container.CopyAsync(Encoding.Default.GetBytes(startupScript(container, configuration)), startupScriptFilePath, fileMode: Unix.FileMode755, ct: ct)
            .ConfigureAwait(false);

          await container.CopyAsync(new byte[] { 1 }, startupReadyFilePath, fileMode: Unix.FileMode666, ct: ct)
            .ConfigureAwait(false);
        });
    }

    /// <summary>
    /// Clones the Docker resource builder configuration.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    /// <returns>A configured instance of <typeparamref name="TBuilderEntity" />.</returns>
    protected abstract TBuilderEntity Clone(IContainerConfiguration resourceConfiguration);

    private TBuilderEntity WithPortForwarding()
    {
      const string hostname = "host.testcontainers.internal";
      return PortForwardingContainer.Instance != null && TestcontainersStates.Running.Equals(PortForwardingContainer.Instance.State) ? WithExtraHost(hostname, PortForwardingContainer.Instance.IpAddress) : Clone(new ContainerConfiguration());
    }

    /// <inheritdoc cref="NetworkBuilder" />
    private sealed class FromExistingNetwork : NetworkBuilder
    {
      /// <summary>
      /// Initializes a new instance of the <see cref="FromExistingNetwork" /> class.
      /// </summary>
      public FromExistingNetwork()
      {
      }

      /// <summary>
      /// Initializes a new instance of the <see cref="FromExistingNetwork" /> class.
      /// </summary>
      /// <param name="dockerResourceConfiguration">The Docker resource configuration.</param>
      public FromExistingNetwork(INetworkConfiguration dockerResourceConfiguration)
        : base(dockerResourceConfiguration)
      {
      }

      /// <inheritdoc />
      public override INetwork Build()
      {
        return new DockerNetwork(DockerResourceConfiguration.Name);
      }

      /// <inheritdoc />
      protected override NetworkBuilder Merge(INetworkConfiguration oldValue, INetworkConfiguration newValue)
      {
        return new FromExistingNetwork(new NetworkConfiguration(oldValue, newValue));
      }

      /// <inheritdoc cref="INetwork" />
      private sealed class DockerNetwork : INetwork
      {
        /// <summary>
        /// Initializes a new instance of the <see cref="DockerNetwork" /> class.
        /// </summary>
        /// <param name="name">The name.</param>
        public DockerNetwork(string name)
        {
          Name = name;
        }

        /// <inheritdoc />
        public string Name { get; }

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

        /// <inheritdoc />
        public ValueTask DisposeAsync()
        {
          return default;
        }
      }
    }

    /// <inheritdoc cref="VolumeBuilder" />
    private sealed class FromExistingVolume : VolumeBuilder
    {
      /// <summary>
      /// Initializes a new instance of the <see cref="FromExistingVolume" /> class.
      /// </summary>
      public FromExistingVolume()
      {
      }

      /// <summary>
      /// Initializes a new instance of the <see cref="FromExistingVolume" /> class.
      /// </summary>
      /// <param name="dockerResourceConfiguration">The Docker resource configuration.</param>
      public FromExistingVolume(IVolumeConfiguration dockerResourceConfiguration)
        : base(dockerResourceConfiguration)
      {
      }

      /// <inheritdoc />
      public override IVolume Build()
      {
        return new DockerVolume(DockerResourceConfiguration.Name);
      }

      /// <inheritdoc />
      protected override VolumeBuilder Merge(IVolumeConfiguration oldValue, IVolumeConfiguration newValue)
      {
        return new FromExistingVolume(new VolumeConfiguration(oldValue, newValue));
      }

      /// <inheritdoc cref="IVolume" />
      private sealed class DockerVolume : IVolume
      {
        /// <summary>
        /// Initializes a new instance of the <see cref="DockerVolume" /> class.
        /// </summary>
        /// <param name="name">The name.</param>
        public DockerVolume(string name)
        {
          Name = name;
        }

        /// <inheritdoc />
        public string Name { get; }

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

        public ValueTask DisposeAsync()
        {
          return default;
        }
      }
    }
  }
}
