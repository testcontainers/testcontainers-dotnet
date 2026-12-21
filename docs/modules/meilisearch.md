# Meilisearch

[Meilisearch](https://www.meilisearch.com/) is an open-source search engine. It exposes an HTTP API, applies typo tolerance by default, and secures the instance with a master key.

Add the following dependency to your project file:

```shell title="NuGet"
dotnet add package Testcontainers.Meilisearch
```

You can start a Meilisearch container instance from any .NET application. This example uses xUnit.net's `IAsyncLifetime` interface to manage the lifecycle of the container. The container is started in the `InitializeAsync` method before the test method runs, ensuring that the environment is ready for testing. After the test completes, the container is removed in the `DisposeAsync` method.

=== "Create Container Instance"
    ```csharp
    --8<-- "tests/Testcontainers.Meilisearch.Tests/MeilisearchContainerTest.cs:CreateMeilisearchContainer"
    ```

=== "Usage Example"
    ```csharp
    --8<-- "tests/Testcontainers.Meilisearch.Tests/MeilisearchContainerTest.cs:UseMeilisearchContainer"
    ```

The test example adds a document and searches for it with a typo. Use `GetBaseAddress()` to configure the Meilisearch client. `GetConnectionString()` returns the same address. The builder sets `MEILI_MASTER_KEY` to `MeilisearchBuilder.DefaultMasterKey` and disables analytics with `MEILI_NO_ANALYTICS=true`. `WithMasterKey(string)` replaces the master key. Meilisearch rejects a master key shorter than 16 characters.

The test example uses the following NuGet dependencies:

=== "Package References"
    ```xml
    --8<-- "tests/Testcontainers.Meilisearch.Tests/Testcontainers.Meilisearch.Tests.csproj:PackageReferences"
    ```

To execute the tests, use the command `dotnet test` from a terminal.

--8<-- "docs/modules/_call_out_test_projects.txt"

## Default configuration

--8<-- "src/Testcontainers.Meilisearch/MeilisearchBuilder.Generated.md"
