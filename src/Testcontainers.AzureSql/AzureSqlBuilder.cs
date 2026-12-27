namespace Testcontainers.AzureSql;

/// <inheritdoc cref="ContainerBuilder{TBuilderEntity, TContainerEntity, TConfigurationEntity}" />
[PublicAPI]
public sealed class AzureSqlBuilder : ContainerBuilder<AzureSqlBuilder, AzureSqlContainer, AzureSqlConfiguration>
{
    /// <summary>
    /// The default Azure SQL port.
    /// </summary>
    public const ushort AzureSqlPort = 1433;

    /// <summary>
    /// The default Azure SQL database.
    /// </summary>
    public const string DefaultDatabase = "master";

    /// <summary>
    /// The default Azure SQL username.
    /// </summary>
    public const string DefaultUsername = "sa";

    /// <summary>
    /// The default Azure SQL password.
    /// </summary>
    public const string DefaultPassword = "yourStrong(!)Password";

    private const string ReadinessSentinel = "TC_AZURE_SQL_READY";

    private const string DefaultReadinessSql =
        "SET NOCOUNT ON; SELECT N'" + ReadinessSentinel + "';";

    // The Azure SQL container can accept connections before its logical master
    // becomes active. The physical master has database ID 1 in the tested image.
    private const string MasterReadinessSql =
        "SET NOCOUNT ON; " +
        "IF CONVERT(int, SERVERPROPERTY('EngineEdition')) = 5 " +
        "AND DB_NAME() = N'master' AND DB_ID() > 1 " +
        "BEGIN SELECT N'" + ReadinessSentinel + "'; END " +
        "ELSE BEGIN THROW 50001, 'Logical master is not ready.', 1; END;";

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureSqlBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// The full Docker image name, including the image repository and tag or digest
    /// (e.g., <c>mcr.microsoft.com/mssql/azure-sql-db-server:latest</c>).
    /// Use a digest to pin the image to a specific version.
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://mcr.microsoft.com/en-us/artifact/mar/mssql/azure-sql-db-server/tags" />.
    /// <include file="AzureSqlBuilder.Generated.xml" path="doc/member[@name='ctor']/*" />
    /// </remarks>
    public AzureSqlBuilder(string image)
        : this(new DockerImage(image))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureSqlBuilder" /> class.
    /// </summary>
    /// <param name="image">
    /// An <see cref="IImage" /> instance that specifies the Docker image to be used
    /// for the container builder configuration.
    /// </param>
    /// <remarks>
    /// Docker image tags available at <see href="https://mcr.microsoft.com/en-us/artifact/mar/mssql/azure-sql-db-server/tags" />.
    /// <include file="AzureSqlBuilder.Generated.xml" path="doc/member[@name='ctor']/*" />
    /// </remarks>
    public AzureSqlBuilder(IImage image)
        : this(new AzureSqlConfiguration())
    {
        DockerResourceConfiguration = Init().WithImage(image).DockerResourceConfiguration;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureSqlBuilder" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    private AzureSqlBuilder(AzureSqlConfiguration resourceConfiguration)
        : base(resourceConfiguration)
    {
        DockerResourceConfiguration = resourceConfiguration;
    }

    /// <inheritdoc />
    protected override AzureSqlConfiguration DockerResourceConfiguration { get; }

    /// <summary>
    /// Sets the AzureSql database.
    /// </summary>
    /// <remarks>
    /// The configured database is created if it does not exist, after the logical master database becomes ready.
    /// The startup callback runs before the configured wait strategy.
    /// <include file="AzureSqlBuilder.Generated.xml" path="doc/member[@name='WithDatabase(System.String)']/*" />
    /// </remarks>
    /// <param name="database">The AzureSql database.</param>
    /// <returns>A configured instance of <see cref="AzureSqlBuilder" />.</returns>
    public AzureSqlBuilder WithDatabase(string database)
    {
        return Merge(DockerResourceConfiguration, new AzureSqlConfiguration(database: database))
            .WithEnvironment("SQLCMDDBNAME", database);
    }

    /// <summary>
    /// Sets the AzureSql password.
    /// </summary>
    /// <remarks>
    /// <include file="AzureSqlBuilder.Generated.xml" path="doc/member[@name='WithPassword(System.String)']/*" />
    /// </remarks>
    /// <param name="password">The AzureSql password.</param>
    /// <returns>A configured instance of <see cref="AzureSqlBuilder" />.</returns>
    public AzureSqlBuilder WithPassword(string password)
    {
        return Merge(DockerResourceConfiguration, new AzureSqlConfiguration(password: password))
            .WithEnvironment("MSSQL_SA_PASSWORD", password)
            .WithEnvironment("SQLCMDPASSWORD", password);
    }

    /// <inheritdoc />
    public override AzureSqlContainer Build()
    {
        Validate();
        return new AzureSqlContainer(DockerResourceConfiguration);
    }

    /// <inheritdoc />
    protected override AzureSqlBuilder Init()
    {
        return base.Init()
            .WithPortBinding(AzureSqlPort, true)
            .WithEnvironment("ACCEPT_EULA", "Y")
            .WithDatabase(DefaultDatabase)
            .WithUsername(DefaultUsername)
            .WithPassword(DefaultPassword)
            .WithConnectionStringProvider(() => new AzureSqlConnectionStringProvider())
            .WithWaitStrategy(Wait.ForUnixContainer().AddCustomWaitStrategy(new WaitUntil()))
            .WithStartupCallback(CreateDatabaseAsync);
    }

    /// <inheritdoc />
    protected override void Validate()
    {
        base.Validate();

        _ = Guard.Argument(DockerResourceConfiguration.Database, nameof(DockerResourceConfiguration.Database))
            .NotNull()
            .NotEmpty();

        _ = Guard.Argument(DockerResourceConfiguration.Password, nameof(DockerResourceConfiguration.Password))
            .NotNull()
            .NotEmpty();

        if (DockerResourceConfiguration.Environments == null
            || !DockerResourceConfiguration.Environments.TryGetValue("SQLCMDPASSWORD", out var password)
            || string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("The 'SQLCMDPASSWORD' environment variable must be configured.", nameof(DockerResourceConfiguration.Environments));
        }
    }

    /// <inheritdoc />
    protected override AzureSqlBuilder Clone(IResourceConfiguration<CreateContainerParameters> resourceConfiguration)
    {
        return Merge(DockerResourceConfiguration, new AzureSqlConfiguration(resourceConfiguration));
    }

    /// <inheritdoc />
    protected override AzureSqlBuilder Clone(IContainerConfiguration resourceConfiguration)
    {
        return Merge(DockerResourceConfiguration, new AzureSqlConfiguration(resourceConfiguration));
    }

    /// <inheritdoc />
    protected override AzureSqlBuilder Merge(AzureSqlConfiguration oldValue, AzureSqlConfiguration newValue)
    {
        return new AzureSqlBuilder(new AzureSqlConfiguration(oldValue, newValue));
    }

    /// <summary>
    /// Sets the AzureSql username.
    /// </summary>
    /// <remarks>
    /// The Docker image does not allow to configure the username.
    /// </remarks>
    /// <param name="username">The AzureSql username.</param>
    /// <returns>A configured instance of <see cref="AzureSqlBuilder" />.</returns>
    private AzureSqlBuilder WithUsername(string username)
    {
        return Merge(DockerResourceConfiguration, new AzureSqlConfiguration(username: username))
            .WithEnvironment("SQLCMDUSER", username);
    }

    /// <summary>
    /// Waits for the logical master database to become ready and creates the configured database if it does not exist.
    /// </summary>
    /// <remarks>
    /// Waits for the logical master before creating the configured database.
    /// Creating the default database is skipped.
    /// </remarks>
    /// <param name="container">The container instance.</param>
    /// <param name="configuration">The container configuration.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the database has been created.</returns>
    private static async Task CreateDatabaseAsync(AzureSqlContainer container, AzureSqlConfiguration configuration, CancellationToken ct)
    {
        var readiness = new WaitStrategy(new WaitUntil(DefaultDatabase, ct, MasterReadinessSql));

        // The startup callback runs before any wait strategy. Wait for the logical master
        // before creating a database or running the configured wait strategy.
        await WaitStrategy.WaitUntilAsync(() => readiness.UntilAsync(container, ct), readiness.Interval, readiness.Timeout, readiness.Retries, ct)
            .ConfigureAwait(false);

        if (DefaultDatabase.Equals(configuration.Database))
        {
            return;
        }

        // The database name cannot be passed as the SQLCMDDBNAME scripting variable that
        // WithDatabase(string) sets. The -d option below overrides it with the default
        // database, which would resolve the statement against the wrong database.
        var database = configuration.Database;

        var databaseLiteral = database.Replace("'", "''");
        var databaseIdentifier = database.Replace("]", "]]");
        var sqlStatement = $"IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = N'{databaseLiteral}') BEGIN CREATE DATABASE [{databaseIdentifier}] END";

        _ = await container.ExecSqlCmdAsync(new[] { "-C", "-b", "-r", "1", "-x", "-d", DefaultDatabase, "-Q", sqlStatement }, ct)
            .ThrowOnFailure()
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Waits until the <c>sqlcmd</c> utility runs the readiness query successfully.
    /// </summary>
    /// <remarks>
    /// Uses the <c>sqlcmd</c> utility scripting variables to detect readiness of the AzureSql container:
    /// https://learn.microsoft.com/en-us/sql/tools/sqlcmd/sqlcmd-utility?view=sql-server-linux-ver15#sqlcmd-scripting-variables.
    /// </remarks>
    private sealed class WaitUntil : IWaitUntil
    {
        private readonly string _database;

        private readonly CancellationToken _ct;

        private readonly string _query;

        public WaitUntil(string database = null, CancellationToken ct = default, string query = DefaultReadinessSql)
        {
            _database = database;
            _ct = ct;
            _query = query;
        }

        /// <inheritdoc />
        public async Task<bool> UntilAsync(IContainer container)
        {
            var azureSqlContainer = (AzureSqlContainer)container;
            var database = _database ?? azureSqlContainer.Database;

            var execResult = await azureSqlContainer.ExecSqlCmdAsync(new[] { "-C", "-b", "-r", "1", "-x", "-h", "-1", "-W", "-d", database, "-Q", _query }, _ct)
                .ConfigureAwait(false);

            if (execResult.ExitCode == 1L
                && (execResult.Stderr ?? string.Empty)
                    .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Any(line => string.Equals(line.Trim(), AzureSqlContainer.MissingSqlCmdPasswordMessage, StringComparison.Ordinal)))
            {
                throw new InvalidOperationException(AzureSqlContainer.MissingSqlCmdPasswordMessage);
            }

            return 0L.Equals(execResult.ExitCode)
                && execResult.Stdout
                    .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Any(line => string.Equals(line.Trim(), ReadinessSentinel, StringComparison.Ordinal));
        }
    }
}
