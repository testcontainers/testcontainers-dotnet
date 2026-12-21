namespace Testcontainers.Meilisearch;

public sealed class MeilisearchContainerTest : IAsyncLifetime
{
    // # --8<-- [start:CreateMeilisearchContainer]
    private readonly MeilisearchContainer _meilisearchContainer = new MeilisearchBuilder(TestSession.GetImageFromDockerfile())
        .WithMasterKey(MeilisearchBuilder.DefaultMasterKey)
        .Build();
    // # --8<-- [end:CreateMeilisearchContainer]

    // # --8<-- [start:UseMeilisearchContainer]
    public async ValueTask InitializeAsync()
    {
        await _meilisearchContainer.StartAsync()
            .ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return _meilisearchContainer.DisposeAsync();
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task SearchReturnsDocumentMatchingTypo()
    {
        // Given
        var client = new MeilisearchClient(_meilisearchContainer.GetBaseAddress(), MeilisearchBuilder.DefaultMasterKey);

        var index = client.Index("movies");

        var documents = new Movie[]
        {
            new Movie { Id = "1", Title = "Philadelphia" },
        };

        var task = await index.AddDocumentsAsync(documents, cancellationToken: TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        var completed = await client.WaitForTaskAsync(task.TaskUid, timeoutMs: 60000, cancellationToken: TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // When
        var results = await index.SearchAsync<Movie>("philadalphia", cancellationToken: TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // Then
        Assert.Equal(TaskInfoStatus.Succeeded, completed.Status);
        Assert.Equal("Philadelphia", Assert.Single(results.Hits).Title);
        Assert.Equal(_meilisearchContainer.GetBaseAddress(), _meilisearchContainer.GetConnectionString());
    }
    // # --8<-- [end:UseMeilisearchContainer]

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task SearchWithoutMasterKeyIsRejected()
    {
        // Given
        var client = new MeilisearchClient(_meilisearchContainer.GetBaseAddress());

        // When
        var exception = await Assert.ThrowsAsync<MeilisearchApiError>(() =>
                client.Index("movies").SearchAsync<Movie>("philadelphia", cancellationToken: TestContext.Current.CancellationToken))
            .ConfigureAwait(true);

        // Then
        Assert.False(string.IsNullOrEmpty(exception.Code));
    }

    private sealed class Movie
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("title")]
        public string Title { get; set; }
    }
}
