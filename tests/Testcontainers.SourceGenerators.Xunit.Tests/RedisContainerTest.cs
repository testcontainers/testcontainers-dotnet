namespace Testcontainers.SourceGenerators.Xunit.Tests;

// # --8<-- [start:ContainerAttribute]
public sealed partial class RedisContainerTest
{
    // 👇 Starts before the first test of the class and stops after the last one.
    [Container]
    private static readonly RedisContainer SharedRedisContainer = new RedisBuilder("redis:7.0").Build();

    // 👇 Starts before each test and stops after it, because xUnit.net creates
    // a new instance of the test class for every test.
    [Container]
    private readonly RedisContainer _redisContainer = new RedisBuilder("redis:7.0").Build();

    [Fact]
    public async Task ContainersAreRunning()
    {
        using var connection = await ConnectionMultiplexer.ConnectAsync(_redisContainer.GetConnectionString());
        Assert.True(connection.IsConnected);
        Assert.Equal(TestcontainersStates.Running, SharedRedisContainer.State);
    }
}
// # --8<-- [end:ContainerAttribute]

public sealed partial class RedisContainerTest
{
    [Fact]
    public void SharedContainerIsRunning()
    {
        Assert.Equal(TestcontainersStates.Running, SharedRedisContainer.State);
    }
}
