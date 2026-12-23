namespace DotNet.Testcontainers.DockerEndpointDiscovery.Tests
{
  using System;
  using System.IO;
  using System.Threading;
  using DotNet.Testcontainers.Builders;
  using DotNet.Testcontainers.Commons;
  using Xunit;

  public sealed class BuilderStarvationTest
  {
    // https://github.com/testcontainers/testcontainers-dotnet/issues/1777.
    //
    // The Docker endpoint discovery runs once per process. Other tests in this project
    // must not start it; otherwise, this test cannot detect that the builder waits for it.
    [Fact]
    public void BuildingResourceDoesNotWaitForThreadPool()
    {
      // Given
      var composeFilePath = Path.Combine(TestSession.TempDirectoryPath, "compose.yml");
      File.WriteAllText(composeFilePath, "services: {}");

      ThreadPool.GetMinThreads(out var minWorkerThreads, out _);
      ThreadPool.GetMaxThreads(out var maxWorkerThreads, out var maxCompletionPortThreads);
      Assert.True(ThreadPool.SetMaxThreads(minWorkerThreads, maxCompletionPortThreads));

      // Do not dispose the event. Work items still wait for it after the test.
      var releaseWorkers = new ManualResetEventSlim(false);

      try
      {
        // Queue more work items than worker threads. Work items that the builder queues
        // do not run until the event is set.
        for (var i = 0; i < minWorkerThreads * 2; i++)
        {
          ThreadPool.QueueUserWorkItem(_ => releaseWorkers.Wait());
        }

        // When
        // The Docker Compose builder also mounts the Docker socket.
        // Its path depends on the Docker endpoint.
        var thread = new Thread(() => _ = new ComposeBuilder(CommonImages.DockerCli).WithComposeFile(composeFilePath).Build());
        thread.IsBackground = true;
        thread.Start();

        // Then
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "Building the resource waited for the thread pool.");
      }
      finally
      {
        releaseWorkers.Set();
        ThreadPool.SetMaxThreads(maxWorkerThreads, maxCompletionPortThreads);
      }
    }
  }
}
