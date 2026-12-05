# Starting containers with the Container attribute

The [Testcontainers.SourceGenerators](https://www.nuget.org/packages/Testcontainers.SourceGenerators) package starts and disposes containers together with your test class. Annotate a container field or property with `[Container]`, and a source generator adds the setup and teardown methods of your test framework to the class. It supports [xUnit.net](https://xunit.net) v2 and v3 and [NUnit](https://nunit.org), and works similar to the `@Container` annotation of Testcontainers for Java.

To get started, add the following dependency to your test project:

```shell title="NuGet"
dotnet add package Testcontainers.SourceGenerators
```

## Annotating containers

Mark the test class as `partial` and annotate each container with `[Container]`. The generator detects the test framework from the project's references. When a container fails to start, the package disposes the containers that it started along with it before the setup fails.

=== "xUnit.net"
    ```csharp
    --8<-- "tests/Testcontainers.SourceGenerators.Xunit.Tests/RedisContainerTest.cs:ContainerAttribute"
    ```

=== "NUnit"
    ```csharp
    --8<-- "tests/Testcontainers.SourceGenerators.NUnit.Tests/RedisContainerTest.cs:ContainerAttribute"
    ```

A container lives as long as the member that holds it:

| Member          | xUnit.net                                    | NUnit                                                              |
|-----------------|----------------------------------------------|--------------------------------------------------------------------|
| Static          | Starts once per test class (class fixture)   | Starts once per test class (`[OneTimeSetUp]`)                      |
| Instance        | Starts once per test (`IAsyncLifetime`)      | Starts once per test class (`[OneTimeSetUp]`), because NUnit shares the test class instance |
| Instance, with `LifeCycle.InstancePerTestCase` | -             | Starts once per test (`[SetUp]`)                                   |

The containers of a class start in parallel. If a container depends on another one, configure the dependency with `DependsOn(IContainer)` and do not annotate the dependency with `[Container]`. Testcontainers starts the dependency before the container that depends on it, and the [Resource Reaper](../api/resource_reaper.md) removes it after the test run.

=== "NUnit instance per test"
    ```csharp
    --8<-- "tests/Testcontainers.SourceGenerators.NUnit.Tests/RedisContainerTest.cs:InstancePerTestCase"
    ```

!!! note

    xUnit.net starts the containers after it creates the test class instance. Use the containers in your tests, not in the test class constructor.

## Using your own setup methods

The generated methods `StartContainersAsync()` and `DisposeContainersAsync()` start and dispose the instance containers. `StartStaticContainersAsync()` and `DisposeStaticContainersAsync()` do the same for static containers. If your class already implements xUnit.net's `IAsyncLifetime`, call them from your implementation. The generator then does not add its own setup and teardown methods:

```csharp
public sealed partial class RedisContainerTest : IAsyncLifetime
{
    [Container]
    private readonly RedisContainer _redisContainer = new RedisBuilder("redis:7.0").Build();

    public async ValueTask InitializeAsync()
    {
        await StartContainersAsync(TestContext.Current.CancellationToken);
        // 👇 Seed the container here.
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeContainersAsync();
    }
}
```

NUnit runs setup methods with the same attribute in one class in any order. If your class declares its own `[OneTimeSetUp]` or `[SetUp]` method that uses a container, call the generated methods from it as well.

## Diagnostics

| ID      | Severity | Description                                                                                                         |
|---------|----------|---------------------------------------------------------------------------------------------------------------------|
| TCSG001 | Error    | The class, or a class that contains it, is not `partial`.                                                           |
| TCSG002 | Error    | The type of a `[Container]` member does not implement `IContainer`.                                                 |
| TCSG003 | Error    | A static `[Container]` member is declared in an abstract class, or in a class that another test class derives from. Each test class would start and dispose the shared container. |
| TCSG004 | Error    | The class already implements `IAsyncLifetime` (or `IAsyncDisposable` in xUnit.net v3), or a base class declares instance `[Container]` members. |
| TCSG005 | Warning  | The class declares its own NUnit setup or teardown method for the same lifecycle.                                   |
| TCSG006 | Warning  | The project references none or more than one of the supported test frameworks.                                     |
| TCSG007 | Error    | A static `[Container]` member is declared in an NUnit class with more than one fixture (several `[TestFixture]` attributes or `[TestFixtureSource]`). Each fixture would start and dispose the shared container. Use an instance member instead. |
| TCSG008 | Error    | An NUnit class uses a different `FixtureLifeCycle` than the base class that declares its `[Container]` members. |
