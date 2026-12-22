# LDAP

[LLDAP](https://github.com/lldap/lldap) is a lightweight LDAP server for authentication. This module starts an LLDAP container and exposes the bind DN, password, and LDAP URL that a client needs to connect.

Add the following dependency to your project file:

```shell title="NuGet"
dotnet add package Testcontainers.Ldap
```

You can start an LDAP container instance from any .NET application. Here, we create different container instances and pass them to the base test class. This allows us to test different configurations.

=== "Create Container Instance"
    ```csharp
    --8<-- "tests/Testcontainers.Ldap.Tests/LdapContainerTest.cs:CreateLdapContainer"
    ```

This example uses xUnit.net's `IAsyncLifetime` interface to manage the lifecycle of the container. The container is started in the `InitializeAsync` method before the test method runs, ensuring that the environment is ready for testing. After the test completes, the container is removed in the `DisposeAsync` method.

=== "Usage Example"
    ```csharp
    --8<-- "tests/Testcontainers.Ldap.Tests/LdapContainerTest.cs:UseLdapContainer"
    ```

The test example binds as the admin user with `GetBindDn()` and `GetPassword()`. Use `GetConnectionString()` to configure an LDAP client. Use `WithBaseDn` and `WithPassword` to change the directory base DN and admin password.

The test example uses the following NuGet dependencies:

=== "Package References"
    ```xml
    --8<-- "tests/Testcontainers.Ldap.Tests/Testcontainers.Ldap.Tests.csproj:PackageReferences"
    ```

To execute the tests, use the command `dotnet test` from a terminal.

--8<-- "docs/modules/_call_out_test_projects.txt"

## Default configuration

--8<-- "src/Testcontainers.Ldap/LdapBuilder.Generated.md"
