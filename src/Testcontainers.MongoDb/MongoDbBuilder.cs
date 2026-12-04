namespace Testcontainers.MongoDb;

/// <inheritdoc cref="ContainerBuilder{TBuilderEntity, TContainerEntity, TConfigurationEntity}" />
[PublicAPI]
public sealed class MongoDbBuilder : ContainerBuilder<MongoDbBuilder, MongoDbContainer, MongoDbConfiguration>
{
    [Obsolete("This constant is obsolete and will be removed in the future. Use the constructor with the image parameter instead: https://github.com/testcontainers/testcontainers-dotnet/discussions/1470#discussioncomment-15185721.")]
    public const string MongoDbImage = "mongo:6.0";

    public const ushort MongoDbPort = 27017;

    public const string DefaultUsername = "mongo";

    public const string DefaultPassword = "mongo";

    private const string InitKeyFileScriptFilePath = "/docker-entrypoint-initdb.d/01-init-keyfile.sh";

    private const string KeyFileFilePath = "/tmp/mongodb-keyfile";

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoDbBuilder" /> class.
    /// </summary>
    [Obsolete("This parameterless constructor is obsolete and will be removed. Use the constructor with the image parameter instead: https://github.com/testcontainers/testcontainers-dotnet/discussions/1470#discussioncomment-15185721.")]
    [ExcludeFromCodeCoverage]
    public MongoDbBuilder()
        : this(MongoDbImage)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoDbBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// The full Docker image name, including the image repository and tag
    /// (e.g., <c>mongo:6.0</c>).
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://hub.docker.com/_/mongo/tags" />.
    /// <include file="MongoDbBuilder.Generated.xml" path="doc/member[@name='ctor']/*" />
    /// </remarks>
    public MongoDbBuilder(string image)
        : this(new DockerImage(image))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoDbBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// An <see cref="IImage" /> instance that specifies the Docker image to be used
    /// for the container builder configuration.
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://hub.docker.com/_/mongo/tags" />.
    /// <include file="MongoDbBuilder.Generated.xml" path="doc/member[@name='ctor']/*" />
    /// </remarks>
    public MongoDbBuilder(IImage image)
        : this(new MongoDbConfiguration())
    {
        DockerResourceConfiguration = Init().WithImage(image).DockerResourceConfiguration;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoDbBuilder" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    private MongoDbBuilder(MongoDbConfiguration resourceConfiguration)
        : base(resourceConfiguration)
    {
        DockerResourceConfiguration = resourceConfiguration;
    }

    /// <inheritdoc />
    protected override MongoDbConfiguration DockerResourceConfiguration { get; }

    /// <summary>
    /// Sets the MongoDb username.
    /// </summary>
    /// <remarks>
    /// <include file="MongoDbBuilder.Generated.xml" path="doc/member[@name='WithUsername(System.String)']/*" />
    /// </remarks>
    /// <param name="username">The MongoDb username.</param>
    /// <returns>A configured instance of <see cref="MongoDbBuilder" />.</returns>
    public MongoDbBuilder WithUsername(string username)
    {
        var initDbRootUsername = username ?? string.Empty;

        return Merge(DockerResourceConfiguration, new MongoDbConfiguration(username: initDbRootUsername))
            .WithEnvironment("MONGO_INITDB_ROOT_USERNAME", initDbRootUsername);
    }

    /// <summary>
    /// Sets the MongoDb password.
    /// </summary>
    /// <remarks>
    /// <include file="MongoDbBuilder.Generated.xml" path="doc/member[@name='WithPassword(System.String)']/*" />
    /// </remarks>
    /// <param name="password">The MongoDb password.</param>
    /// <returns>A configured instance of <see cref="MongoDbBuilder" />.</returns>
    public MongoDbBuilder WithPassword(string password)
    {
        var initDbRootPassword = password ?? string.Empty;

        return Merge(DockerResourceConfiguration, new MongoDbConfiguration(password: initDbRootPassword))
            .WithEnvironment("MONGO_INITDB_ROOT_PASSWORD", initDbRootPassword);
    }

    /// <summary>
    /// Initializes MongoDB as a single-node replica set.
    /// </summary>
    /// <param name="replicaSetName">The replica set name.</param>
    /// <returns>A configured instance of <see cref="MongoDbBuilder" />.</returns>
    public MongoDbBuilder WithReplicaSet(string replicaSetName = "rs0")
    {
        var initKeyFileScript = new StringWriter();
        initKeyFileScript.NewLine = "\n";
        initKeyFileScript.WriteLine("#!/bin/bash");
        initKeyFileScript.WriteLine("openssl rand -base64 32 > \"" + KeyFileFilePath + "\"");
        initKeyFileScript.WriteLine("chmod 600 \"" + KeyFileFilePath + "\"");

        return Merge(DockerResourceConfiguration, new MongoDbConfiguration(replicaSetName: replicaSetName))
            .WithCommand("--replSet", replicaSetName, "--keyFile", KeyFileFilePath, "--bind_ip_all")
            .WithResourceMapping(Encoding.Default.GetBytes(initKeyFileScript.ToString()), InitKeyFileScriptFilePath, fileMode: Unix.FileMode755);
    }

    /// <inheritdoc />
    public override MongoDbContainer Build()
    {
        Validate();

        IWaitUntil waitUntil;

        if (string.IsNullOrEmpty(DockerResourceConfiguration.ReplicaSetName))
        {
            // The wait strategy relies on the configuration of MongoDb. If credentials are
            // provided, the log message "Waiting for connections" appears twice.
            waitUntil = new WaitIndicateReadiness(DockerResourceConfiguration);
        }
        else
        {
            waitUntil = new WaitReplicaSetPrimary();
        }

        // If the user does not provide a custom waiting strategy, append the default MongoDb waiting strategy.
        var mongoDbBuilder = DockerResourceConfiguration.WaitStrategies.Count() > 1 ? this : WithWaitStrategy(Wait.ForUnixContainer().AddCustomWaitStrategy(waitUntil));
        return new MongoDbContainer(mongoDbBuilder.DockerResourceConfiguration);
    }

    /// <inheritdoc />
    protected override MongoDbBuilder Init()
    {
        return base.Init()
            .WithPortBinding(MongoDbPort, true)
            .WithUsername(DefaultUsername)
            .WithPassword(DefaultPassword)
            .WithConnectionStringProvider(() => new MongoDbConnectionStringProvider())
            .WithStartupCallback(InitiateReplicaSetAsync);
    }

    /// <inheritdoc />
    protected override void Validate()
    {
        const string message = "Missing username or password. Both must be specified for a user to be created.";

        base.Validate();

        _ = Guard.Argument(DockerResourceConfiguration.Username, nameof(DockerResourceConfiguration.Username))
            .NotNull();

        _ = Guard.Argument(DockerResourceConfiguration.Password, nameof(DockerResourceConfiguration.Password))
            .NotNull();

        _ = Guard.Argument(DockerResourceConfiguration, "Credentials")
            .ThrowIf(argument => 1.Equals(new[] { argument.Value.Username, argument.Value.Password }.Count(string.IsNullOrWhiteSpace)), argument => new ArgumentException(message, argument.Name));
    }

    /// <inheritdoc />
    protected override MongoDbBuilder Clone(IResourceConfiguration<CreateContainerParameters> resourceConfiguration)
    {
        return Merge(DockerResourceConfiguration, new MongoDbConfiguration(resourceConfiguration));
    }

    /// <inheritdoc />
    protected override MongoDbBuilder Clone(IContainerConfiguration resourceConfiguration)
    {
        return Merge(DockerResourceConfiguration, new MongoDbConfiguration(resourceConfiguration));
    }

    /// <inheritdoc />
    protected override MongoDbBuilder Merge(MongoDbConfiguration oldValue, MongoDbConfiguration newValue)
    {
        return new MongoDbBuilder(new MongoDbConfiguration(oldValue, newValue));
    }

    /// <summary>
    /// Initiates the MongoDB replica set.
    /// </summary>
    /// <param name="container">The container instance.</param>
    /// <param name="configuration">The container configuration.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the replica set initiation has been executed.</returns>
    private static async Task InitiateReplicaSetAsync(MongoDbContainer container, MongoDbConfiguration configuration, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(configuration.ReplicaSetName))
        {
            return;
        }

        var readiness = new WaitStrategy(new WaitReplicaSetEnabled());

        // The startup callback runs on every start. A container that is restarted
        // or reused already holds an initiated replica set. Initiating it again
        // fails with AlreadyInitialized, which would otherwise be retried until the
        // wait strategy times out:
        // https://github.com/testcontainers/testcontainers-dotnet/issues/1722.
        // mongosh throws the error and the legacy mongo shell returns it, so the
        // script checks both.
        var scriptContent = $"var r;try{{r=rs.initiate({{_id:\"{configuration.ReplicaSetName}\",members:[{{_id:0,host:\"127.0.0.1:27017\"}}]}});}}catch(e){{r=e;}}quit(r.ok===1||r.codeName===\"AlreadyInitialized\"?0:1);";

        var initiate = async () =>
        {
            var execResult = await container.ExecScriptAsync(scriptContent, ct)
                .ConfigureAwait(false);

            return 0L.Equals(execResult.ExitCode);
        };

        // The official MongoDB image starts mongod twice during the first-time
        // initialization (bootstrap + final process). Waiting here prevents the
        // replica set from being initiated while this handover is in progress,
        // which could otherwise cause the container start to fail:
        // https://github.com/testcontainers/testcontainers-dotnet/issues/1636.
        await WaitStrategy.WaitUntilAsync(() => readiness.UntilAsync(container, ct), readiness.Interval, readiness.Timeout, readiness.Retries, ct)
            .ConfigureAwait(false);

        await WaitStrategy.WaitUntilAsync(initiate, readiness.Interval, readiness.Timeout, readiness.Retries, ct)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Waits until MongoDB logs <c>Waiting for connections</c> once, or twice if
    /// a username or password is configured.
    /// </summary>
    private sealed class WaitIndicateReadiness : IWaitUntil
    {
        private static readonly string[] LineEndings = { "\r\n", "\n" };

        private readonly int _count;

        /// <summary>
        /// Initializes a new instance of the <see cref="WaitIndicateReadiness" /> class.
        /// </summary>
        /// <param name="configuration">The container configuration.</param>
        public WaitIndicateReadiness(MongoDbConfiguration configuration)
        {
            _count = string.IsNullOrEmpty(configuration.Username) && string.IsNullOrEmpty(configuration.Password) ? 1 : 2;
        }

        /// <inheritdoc />
        public async Task<bool> UntilAsync(IContainer container)
        {
            var (stdout, stderr) = await container.GetLogsAsync(since: container.StoppedTime, timestampsEnabled: false)
                .ConfigureAwait(false);

            return _count.Equals(Array.Empty<string>()
                .Concat(stdout.Split(LineEndings, StringSplitOptions.RemoveEmptyEntries))
                .Concat(stderr.Split(LineEndings, StringSplitOptions.RemoveEmptyEntries))
                .Count(line => line.Contains("Waiting for connections")));
        }
    }

    /// <summary>
    /// Waits until the MongoDB shell runs the JavaScript script
    /// <see cref="ScriptContent" /> successfully.
    /// </summary>
    private abstract class WaitUntilScriptBase : IWaitUntil
    {
        protected abstract string ScriptContent { get; }

        /// <inheritdoc />
        public Task<bool> UntilAsync(IContainer container)
        {
            return UntilAsync(container as MongoDbContainer);
        }

        /// <inheritdoc cref="IWaitUntil.UntilAsync" />
        private async Task<bool> UntilAsync(MongoDbContainer container)
        {
            var execResult = await container.ExecScriptAsync(ScriptContent)
                .ConfigureAwait(false);

            return 0L.Equals(execResult.ExitCode);
        }
    }

    /// <summary>
    /// Waits until <c>rs.status()</c> reports that the MongoDB node runs with
    /// replication enabled, whether the replica set is initiated or not.
    /// </summary>
    private sealed class WaitReplicaSetEnabled : WaitUntilScriptBase
    {
        // rs.status() only answers once the final mongod is serving. The official
        // image forks a temporary mongod during first-time initialization to create
        // the root user. That process is not started with --replSet, so it never
        // reports NotYetInitialized. mongosh throws the error and the legacy mongo
        // shell returns it, so the script checks both.
        protected override string ScriptContent => "var r;try{r=rs.status();}catch(e){r=e;}quit(r.ok===1||r.codeName===\"NotYetInitialized\"?0:1);";
    }

    /// <summary>
    /// Waits until the <c>hello</c> command reports that the MongoDB node
    /// is the writable primary of the replica set.
    /// </summary>
    private sealed class WaitReplicaSetPrimary : WaitUntilScriptBase
    {
        protected override string ScriptContent => "var r=db.runCommand({hello:1}).isWritablePrimary;quit(r===true?0:1);";
    }
}