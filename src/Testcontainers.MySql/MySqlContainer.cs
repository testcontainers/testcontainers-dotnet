namespace Testcontainers.MySql;

/// <inheritdoc cref="DockerContainer" />
[PublicAPI]
public sealed class MySqlContainer : DockerContainer, IDatabaseContainer
{
    private readonly MySqlConfiguration _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="MySqlContainer" /> class.
    /// </summary>
    /// <param name="configuration">The container configuration.</param>
    public MySqlContainer(MySqlConfiguration configuration)
        : base(configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Gets the MySql connection string.
    /// </summary>
    /// <returns>The MySql connection string.</returns>
    public string GetConnectionString()
    {
        var connectionStringBuilder = new DbConnectionStringBuilder();
        connectionStringBuilder.Add("Server", Hostname);
        connectionStringBuilder.Add("Port", GetMappedPublicPort(MySqlBuilder.MySqlPort).ToString());
        connectionStringBuilder.Add("Database", _configuration.Database);
        connectionStringBuilder.Add("Uid", _configuration.Username);
        connectionStringBuilder.Add("Pwd", _configuration.Password);
        return connectionStringBuilder.ConnectionString;
    }

    /// <summary>
    /// Executes the SQL script in the MySql container.
    /// </summary>
    /// <remarks>
    /// The script content is encoded using <see cref="Encoding.Default" />.
    /// </remarks>
    /// <param name="scriptContent">The content of the SQL script to execute.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the SQL script has been executed.</returns>
    public Task<ExecResult> ExecScriptAsync(string scriptContent, CancellationToken ct = default)
    {
        return ExecScriptAsync(scriptContent, Encoding.Default, ct);
    }

    /// <summary>
    /// Executes the SQL script in the MySql container.
    /// </summary>
    /// <param name="scriptContent">The content of the SQL script to execute.</param>
    /// <param name="encoding">The encoding used to write the script content to the container.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the SQL script has been executed.</returns>
    public async Task<ExecResult> ExecScriptAsync(string scriptContent, Encoding encoding, CancellationToken ct = default)
    {
        var scriptFilePath = string.Join("/", string.Empty, "tmp", Guid.NewGuid().ToString("D"), Path.GetRandomFileName());

        await CopyAsync(encoding.GetBytes(scriptContent), scriptFilePath, fileMode: Unix.FileMode644, ct: ct)
            .ConfigureAwait(false);

        return await ExecAsync(new[] { "mysql", _configuration.Database, $"--execute=source {scriptFilePath};" }, ct)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates an empty <c>/var/lib/mysql-files</c> directory.
    /// </summary>
    /// <remarks>
    /// The directory does not exist in the MySql 8.0.28 and earlier Docker images, and
    /// it is required for the module to start properly.
    /// </remarks>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the directory has been created.</returns>
    internal Task CreateMySqlFilesDirectoryAsync(CancellationToken ct = default)
    {
        return ExecAsync(new[] { "mkdir", "/var/lib/mysql-files" }, ct);
    }

    /// <summary>
    /// Writes an unobfuscated MySql configuration file that configures the client
    /// login path. This prevents warnings about using a password on the command
    /// line in the <see cref="ExecScriptAsync(string, CancellationToken)" /> result.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the configuration file has been executed.</returns>
    internal Task WriteConfigurationFileAsync(CancellationToken ct = default)
    {
        var config = new StringWriter();
        config.NewLine = "\n";
        config.WriteLine("[client]");
        config.WriteLine("protocol=TCP");
        config.WriteLine($"user={_configuration.Username}");
        config.WriteLine($"password={_configuration.Password}");
        return CopyAsync(Encoding.Default.GetBytes(config.ToString()), "/etc/mysql/my.cnf", fileMode: UnixFileModes.UserRead | UnixFileModes.UserWrite, ct: ct);
    }
}