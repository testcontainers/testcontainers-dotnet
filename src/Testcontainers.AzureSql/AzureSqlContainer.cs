namespace Testcontainers.AzureSql;

/// <inheritdoc cref="DockerContainer" />
[PublicAPI]
public sealed class AzureSqlContainer : DockerContainer, IDatabaseContainer
{
    internal const string MissingSqlCmdPasswordMessage = "SQLCMDPASSWORD is not configured.";

    // Prevent sqlcmd from prompting for a missing password and exiting successfully on EOF.
    private const string SqlCmdWrapperScript = "if [ -z \"${SQLCMDPASSWORD:-}\" ]; then echo \"" + MissingSqlCmdPasswordMessage + "\" >&2; exit 1; fi; exec \"$@\"";

    private static readonly string[] FindSqlCmdFilePath = { "/bin/sh", "-c", "find /opt/mssql-tools*/bin/sqlcmd -type f -print -quit" };

    private readonly SemaphoreSlim _sqlCmdDiscoveryLock = new SemaphoreSlim(1, 1);

    private volatile string _sqlCmdFilePath;

    private readonly AzureSqlConfiguration _configuration;

    internal string Database => _configuration.Database;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureSqlContainer" /> class.
    /// </summary>
    /// <param name="configuration">The container configuration.</param>
    public AzureSqlContainer(AzureSqlConfiguration configuration)
        : base(configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Gets the AzureSql connection string.
    /// </summary>
    /// <returns>The AzureSql connection string.</returns>
    public string GetConnectionString()
    {
        var connectionStringBuilder = new DbConnectionStringBuilder();
        connectionStringBuilder.Add("Server", Hostname + "," + GetMappedPublicPort(AzureSqlBuilder.AzureSqlPort));
        connectionStringBuilder.Add("Database", _configuration.Database);
        connectionStringBuilder.Add("User Id", _configuration.Username);
        connectionStringBuilder.Add("Password", _configuration.Password);
        connectionStringBuilder.Add("TrustServerCertificate", bool.TrueString);
        return connectionStringBuilder.ConnectionString;
    }

    /// <summary>
    /// Gets the <c>sqlcmd</c> utility file path.
    /// </summary>
    /// <remarks>
    /// The file path represents the path from the container, not from the Docker or test host.
    /// </remarks>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the <c>sqlcmd</c> utility file path has been found.</returns>
    public async Task<string> GetSqlCmdFilePathAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var cachedPath = _sqlCmdFilePath;

        if (cachedPath != null)
        {
            return cachedPath;
        }

        await _sqlCmdDiscoveryLock.WaitAsync(ct)
            .ConfigureAwait(false);

        try
        {
            ct.ThrowIfCancellationRequested();

            cachedPath = _sqlCmdFilePath;

            if (cachedPath != null)
            {
                return cachedPath;
            }

            var discoveredPath = await FindSqlCmdFilePathAsync(ct)
                .ConfigureAwait(false);

            ct.ThrowIfCancellationRequested();

            _sqlCmdFilePath = discoveredPath;

            return discoveredPath;
        }
        finally
        {
            _sqlCmdDiscoveryLock.Release();
        }
    }

    /// <summary>
    /// Executes the SQL script in the AzureSql container.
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
    /// Executes the SQL script in the AzureSql container.
    /// </summary>
    /// <param name="scriptContent">The content of the SQL script to execute.</param>
    /// <param name="encoding">The encoding used to write the script content to the container.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the SQL script has been executed.</returns>
    public async Task<ExecResult> ExecScriptAsync(string scriptContent, Encoding encoding, CancellationToken ct = default)
    {
        var scriptFilePath = string.Join("/", string.Empty, "tmp", Guid.NewGuid().ToString("D"), Path.GetRandomFileName());

        var sqlCmdFilePath = await GetSqlCmdFilePathAsync(ct)
            .ConfigureAwait(false);

        await CopyAsync(encoding.GetBytes(scriptContent), scriptFilePath, fileMode: Unix.FileMode644, ct: ct)
            .ConfigureAwait(false);

        return await ExecSqlCmdAsync(sqlCmdFilePath, new[] { "-C", "-b", "-r", "1", "-f", $"i:{encoding.CodePage}", "-U", _configuration.Username, "-d", _configuration.Database, "-i", scriptFilePath }, ct)
            .ConfigureAwait(false);
    }

    internal async Task<ExecResult> ExecSqlCmdAsync(IEnumerable<string> arguments, CancellationToken ct = default)
    {
        var sqlCmdFilePath = await GetSqlCmdFilePathAsync(ct)
            .ConfigureAwait(false);

        return await ExecSqlCmdAsync(sqlCmdFilePath, arguments, ct)
            .ConfigureAwait(false);
    }

    private Task<ExecResult> ExecSqlCmdAsync(string sqlCmdFilePath, IEnumerable<string> arguments, CancellationToken ct)
    {
        var command = new List<string>
        {
            "/bin/sh",
            "-c",
            SqlCmdWrapperScript,
            "sqlcmd-wrapper",
            sqlCmdFilePath,
        };

        command.AddRange(arguments);

        return ExecAsync(command, ct);
    }

    private async Task<string> FindSqlCmdFilePathAsync(CancellationToken ct)
    {
        var findSqlCmdFilePathExecResult = await ExecAsync(FindSqlCmdFilePath, ct)
            .ConfigureAwait(false);

        if (findSqlCmdFilePathExecResult.ExitCode == 0 && !string.IsNullOrWhiteSpace(findSqlCmdFilePathExecResult.Stdout))
        {
            return findSqlCmdFilePathExecResult.Stdout.Trim();
        }

        throw new NotSupportedException("The sqlcmd binary could not be found.");
    }
}