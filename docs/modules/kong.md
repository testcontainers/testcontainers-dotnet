# Kong

[Kong Gateway](https://developer.konghq.com/gateway/) is an open-source API gateway that routes requests to upstream services and applies plugins, such as authentication, rate limiting and transformations. The module runs Kong in [DB-less mode](https://developer.konghq.com/gateway/db-less-mode/), so it does not need a database.

Add the following dependency to your project file:

```shell title="NuGet"
dotnet add package Testcontainers.Kong
```

You can start a Kong container instance from any .NET application. This example loads the services, routes, consumers and plugins from a declarative configuration file:

=== "Create Container Instance"
    ```csharp
    --8<-- "tests/Testcontainers.Kong.Tests/KongContainerTest.cs:CreateKongContainer"
    ```

=== "kong.yml"
    ```yaml
    --8<-- "tests/Testcontainers.Kong.Tests/kong.yml"
    ```

The configuration routes `/admin-api` to Kong's own Admin API, so that the example does not need another container. To route to another container, add both to the same network and use the network alias of the container in the `url` of the service.

The test example sends one request with the API key of the consumer and one with an unknown key:

=== "Usage Example"
    ```csharp
    --8<-- "tests/Testcontainers.Kong.Tests/KongContainerTest.cs:UseKongContainer"
    ```

`GetProxyAddress()` returns the base address of the proxy, which serves the configured routes. `GetAdminAddress()` returns the base address of the [Admin API](https://developer.konghq.com/admin-api/). In DB-less mode, the Admin API is read-only, except for the `/config` endpoint, which replaces the entire configuration.

The test example uses the following NuGet dependencies:

=== "Package References"
    ```xml
    --8<-- "tests/Testcontainers.Kong.Tests/Testcontainers.Kong.Tests.csproj:PackageReferences"
    ```

To execute the tests, use the command `dotnet test` from a terminal.

--8<-- "docs/modules/_call_out_test_projects.txt"

## Default configuration

--8<-- "src/Testcontainers.Kong/KongBuilder.Generated.md"
