namespace Testcontainers.PostgreSql;

/// <inheritdoc cref="DockerContainer" />
[PublicAPI]
public sealed class PostgreSqlContainer : DockerContainer, IDatabaseContainer
{
    private readonly PostgreSqlConfiguration _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlContainer" /> class.
    /// </summary>
    /// <param name="configuration">The container configuration.</param>
    public PostgreSqlContainer(PostgreSqlConfiguration configuration)
        : base(configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Gets the PostgreSql connection string.
    /// </summary>
    /// <returns>The PostgreSql connection string.</returns>
    public string GetConnectionString()
    {
        var connectionStringBuilder = new DbConnectionStringBuilder();
        connectionStringBuilder.Add("Host", Hostname);
        connectionStringBuilder.Add("Port", GetMappedPublicPort(PostgreSqlBuilder.PostgreSqlPort).ToString());
        connectionStringBuilder.Add("Database", _configuration.Database);
        connectionStringBuilder.Add("Username", _configuration.Username);
        connectionStringBuilder.Add("Password", _configuration.Password);
        return connectionStringBuilder.ConnectionString;
    }

    /// <summary>
    /// Executes the SQL script in the PostgreSql container.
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
    /// Executes the SQL script in the PostgreSql container.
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

        return await ExecAsync(new[] { "psql", "--username", _configuration.Username, "--dbname", _configuration.Database, "--file", scriptFilePath }, ct)
            .ConfigureAwait(false);
    }
}