namespace Testcontainers.SourceGenerators.NUnit.Tests;

// # --8<-- [start:ContainerAttribute]
public sealed partial class RedisContainerTest
{
    // 👇 Starts before the first test of the class and stops after the last one.
    [Container]
    private static readonly RedisContainer SharedRedisContainer = new RedisBuilder("redis:7.0").Build();

    // 👇 Starts once per class as well, because NUnit shares one instance of
    // the test class between its tests by default.
    [Container]
    private readonly RedisContainer _redisContainer = new RedisBuilder("redis:7.0").Build();

    [Test]
    public async Task ContainersAreRunning()
    {
        using var connection = await ConnectionMultiplexer.ConnectAsync(_redisContainer.GetConnectionString());
        Assert.That(connection.IsConnected, Is.True);
        Assert.That(SharedRedisContainer.State, Is.EqualTo(TestcontainersStates.Running));
    }
}
// # --8<-- [end:ContainerAttribute]

public sealed partial class RedisContainerTest
{
    [Test]
    public void SharedContainerIsRunning()
    {
        Assert.That(SharedRedisContainer.State, Is.EqualTo(TestcontainersStates.Running));
    }
}

// # --8<-- [start:InstancePerTestCase]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed partial class InstancePerTestCaseTest
{
    // 👇 Starts before each test and stops after it.
    [Container]
    private readonly RedisContainer _redisContainer = new RedisBuilder("redis:7.0").Build();

    [Test]
    public async Task ContainerIsRunning()
    {
        using var connection = await ConnectionMultiplexer.ConnectAsync(_redisContainer.GetConnectionString());
        Assert.That(connection.IsConnected, Is.True);
    }
}
// # --8<-- [end:InstancePerTestCase]

public sealed partial class InstancePerTestCaseTest
{
    [Test]
    public void ContainerIsRunningInSecondTest()
    {
        Assert.That(_redisContainer.State, Is.EqualTo(TestcontainersStates.Running));
    }
}
