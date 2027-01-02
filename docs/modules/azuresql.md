# Azure SQL Database

[Azure SQL Database](https://azure.microsoft.com/en-us/products/azure-sql/database) is a relational database service developed by Microsoft. The container image enables local development and integration testing against the Azure SQL Database engine.

Add the following dependency to your project file:

```shell title="NuGet"
dotnet add package Testcontainers.AzureSql
```

=== "Start an Azure SQL Database Container"
    ```csharp
    using Testcontainers.AzureSql;

    await using var azureSqlContainer = new AzureSqlBuilder("mcr.microsoft.com/mssql/azure-sql-db-server@sha256:a3591ad6a6b0e47e768de141cd211c0bef2bf0b739cec0ff21b777894d6b411a")
        .Build();

    await azureSqlContainer.StartAsync();
    ```

## Image configuration

The Azure SQL Database container image is published using the `latest` tag. Pin the image by its digest for reproducible test environments. The example uses the digest used by the module's integration tests.

## Database configuration

By default, the module connects to the `master` database. Use `WithDatabase` to configure a different database.

=== "Configure a Database"
    ```csharp
    using Testcontainers.AzureSql;

    await using var azureSqlContainer = new AzureSqlBuilder("mcr.microsoft.com/mssql/azure-sql-db-server@sha256:a3591ad6a6b0e47e768de141cd211c0bef2bf0b739cec0ff21b777894d6b411a")
        .WithDatabase("MyDatabase")
        .Build();

    await azureSqlContainer.StartAsync();

    var connectionString = azureSqlContainer.GetConnectionString();
    ```

The startup callback waits for the logical `master` database to become ready and creates the configured database if it does not already exist. This initialization runs before the configured wait strategy, including a custom wait strategy supplied through `WithWaitStrategy`.

The logical master readiness check is based on observed behavior of the Azure SQL Database container image rather than a documented Microsoft readiness contract. The implementation has been validated against the digest-pinned image on Linux (AMD64). Other image versions and ARM64 runtime behavior have not been validated.

## A note to developers

Use the connection string with data-access libraries such as [Entity Framework Core](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore), [Dapper](https://www.nuget.org/packages/Dapper), or [NHibernate](https://www.nuget.org/packages/NHibernate). The `ExecScriptAsync` method executes SQL scripts against the configured database.

## Default configuration

--8<-- "src/Testcontainers.AzureSql/AzureSqlBuilder.Generated.md"
