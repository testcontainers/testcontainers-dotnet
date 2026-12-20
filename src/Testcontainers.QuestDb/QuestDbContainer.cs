namespace Testcontainers.QuestDb;

/// <inheritdoc cref="DockerContainer" />
[PublicAPI]
public sealed class QuestDbContainer : DockerContainer, IDatabaseContainer
{
    private readonly QuestDbConfiguration _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="QuestDbContainer" /> class.
    /// </summary>
    /// <param name="configuration">The container configuration.</param>
    public QuestDbContainer(QuestDbConfiguration configuration)
        : base(configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Gets the QuestDb connection string.
    /// </summary>
    /// <remarks>
    /// QuestDb exposes its SQL interface over the PostgreSQL wire protocol.
    /// </remarks>
    /// <returns>The QuestDb connection string.</returns>
    public string GetConnectionString()
    {
        var connectionStringBuilder = new DbConnectionStringBuilder();
        connectionStringBuilder.Add("Host", Hostname);
        connectionStringBuilder.Add("Port", GetMappedPublicPort(QuestDbBuilder.QuestDbPgPort).ToString());
        connectionStringBuilder.Add("Database", QuestDbBuilder.DefaultDatabase);
        connectionStringBuilder.Add("Username", _configuration.Username);
        connectionStringBuilder.Add("Password", _configuration.Password);
        connectionStringBuilder.Add("Server Compatibility Mode", "NoTypeLoading");
        return connectionStringBuilder.ConnectionString;
    }

    /// <summary>
    /// Gets the QuestDb base address.
    /// </summary>
    /// <remarks>
    /// QuestDb serves the REST API and the Web Console on this address.
    /// </remarks>
    /// <returns>The QuestDb base address.</returns>
    public string GetBaseAddress()
    {
        return new UriBuilder(Uri.UriSchemeHttp, Hostname, GetMappedPublicPort(QuestDbBuilder.QuestDbHttpPort)).ToString();
    }

    /// <summary>
    /// Gets the QuestDb ILP address.
    /// </summary>
    /// <remarks>
    /// QuestDb ingests the InfluxDB Line Protocol (ILP) over TCP on this address.
    /// </remarks>
    /// <returns>The QuestDb ILP address.</returns>
    public string GetIlpAddress()
    {
        return new UriBuilder("tcp", Hostname, GetMappedPublicPort(QuestDbBuilder.QuestDbInfluxLinePort)).ToString();
    }
}