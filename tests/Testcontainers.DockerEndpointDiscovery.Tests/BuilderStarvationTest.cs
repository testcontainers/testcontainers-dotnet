namespace Testcontainers.Tests;

using DotNet.Testcontainers.Builders;

// https://github.com/testcontainers/testcontainers-dotnet/issues/1777.
//
// The Docker endpoint discovery runs once per process. Other tests in this
// project must not start it; otherwise, these tests cannot detect that something
// waits for it.
public sealed class BuilderStarvationTest
{
    [Fact]
    public void BuildingResourceDoesNotWaitForThreadPool()
    {
        // Given
        var composeFilePath = Path.Combine(TestSession.TempDirectoryPath, "compose.yml");
        File.WriteAllText(composeFilePath, "services: {}");

        // When
        // The Docker Compose builder mounts the Docker socket.
        // Its path depends on the Docker endpoint.
        var isCompleted = RunWithoutThreadPool(() =>
        {
            _ = new ComposeBuilder(CommonImages.DockerCli)
                .WithComposeFile(composeFilePath)
                .Build();
        });

        // Then
        Assert.True(isCompleted, "Expected the resource build not to wait for the thread pool.");
    }

    [Fact]
    public void ExplicitDockerEndpointDoesNotWaitForDiscovery()
    {
        // Given
        var authConfig = new DockerEndpointAuthenticationConfiguration(new Uri("tcp://docker.invalid:2375"));

        var container = new ContainerBuilder(CommonImages.Alpine)
            .WithDockerEndpoint(authConfig)
            .Build();

        // When
        var isCompleted = RunWithoutThreadPool(() =>
        {
            DockerEndpointDiscovery.Instance.DiscoverAsync(authConfig)
                .GetAwaiter()
                .GetResult();

            _ = container.Hostname;
            _ = new UnixSocketMount(authConfig).Source;
        });

        // Then
        Assert.True(isCompleted, "Expected the explicit Docker endpoint not to wait for the discovery.");
    }

    private static bool RunWithoutThreadPool(ThreadStart action)
    {
        ThreadPool.GetMinThreads(out var minWorkerThreads, out _);
        ThreadPool.GetMaxThreads(out var maxWorkerThreads, out var maxCompletionPortThreads);
        Assert.True(ThreadPool.SetMaxThreads(minWorkerThreads, maxCompletionPortThreads));

        // Do not dispose the event. Some work items start after it is set. Waiting
        // for a disposed event throws on the thread pool and terminates the test
        // process.
        var releaseWorkers = new ManualResetEventSlim(false);

        try
        {
            // Queue more work items than worker threads. Work items that the action
            // queues do not run until the event is set.
            for (var i = 0; i < minWorkerThreads * 2; i++)
            {
                ThreadPool.QueueUserWorkItem(_ => releaseWorkers.Wait());
            }

            var thread = new Thread(action);
            thread.IsBackground = true;
            thread.Start();
            return thread.Join(TimeSpan.FromSeconds(10));
        }
        finally
        {
            releaseWorkers.Set();
            ThreadPool.SetMaxThreads(maxWorkerThreads, maxCompletionPortThreads);
        }
    }
}