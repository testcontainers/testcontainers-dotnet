namespace Testcontainers.Db2;

/// <inheritdoc cref="DockerContainer" />
[PublicAPI]
public sealed class Db2Container : DockerContainer, IDatabaseContainer
{
    private readonly Db2Configuration _configuration;

    public Db2Container(Db2Configuration configuration) : base(configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Gets the Db2 connection string.
    /// </summary>
    /// <returns>The Db2 connection string.</returns>
    public string GetConnectionString()
    {
        var connectionStringBuilder = new DbConnectionStringBuilder();
        connectionStringBuilder.Add("Server", Hostname + ":" + GetMappedPublicPort(Db2Builder.Db2Port));
        connectionStringBuilder.Add("Database", _configuration.Database);
        connectionStringBuilder.Add("UID", _configuration.Username);
        connectionStringBuilder.Add("PWD", _configuration.Password);
        return connectionStringBuilder.ConnectionString;
    }

    /// <summary>
    /// Executes the SQL script in the Db2 container.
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
    /// Executes the SQL script in the Db2 container.
    /// </summary>
    /// <param name="scriptContent">The content of the SQL script to execute.</param>
    /// <param name="encoding">The encoding used to write the script content to the container.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task that completes when the SQL script has been executed.</returns>
    public async Task<ExecResult> ExecScriptAsync(string scriptContent, Encoding encoding, CancellationToken ct = default)
    {
        const string db2ShellCommandFormat = "su - {1} -c \"db2 connect to {0} && db2 -tvf '{2}'\"";

        var scriptFilePath = string.Join("/", string.Empty, "tmp", Guid.NewGuid().ToString("D"), Path.GetRandomFileName());

        var db2ShellCommand = string.Format(db2ShellCommandFormat, _configuration.Database, _configuration.Username, scriptFilePath);

        await CopyAsync(encoding.GetBytes(scriptContent), scriptFilePath, fileMode: Unix.FileMode644, ct: ct)
            .ConfigureAwait(false);

        return await ExecAsync(new[] { "/bin/sh", "-c", db2ShellCommand}, ct)
            .ConfigureAwait(false);
    }
}