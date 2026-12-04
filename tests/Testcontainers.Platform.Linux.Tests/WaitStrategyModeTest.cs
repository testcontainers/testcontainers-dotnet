namespace Testcontainers.Tests;

public abstract class WaitStrategyModeTest : IAsyncLifetime
{
    private readonly IContainer _container;

    private WaitStrategyModeTest(WaitStrategyMode waitStrategyMode, ContainerBuilder containerBuilder)
    {
        _container = containerBuilder
            .WithWaitStrategy(Wait.ForUnixContainer().AddCustomWaitStrategy(new WaitUntil(), o => o.WithMode(waitStrategyMode)))
            .Build();
    }

    public ValueTask InitializeAsync()
    {
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore()
            .ConfigureAwait(false);

        GC.SuppressFinalize(this);
    }

    protected virtual ValueTask DisposeAsyncCore()
    {
        return _container.DisposeAsync();
    }

    public class WaitStrategyModeRunningTest : WaitStrategyModeTest
    {
        public WaitStrategyModeRunningTest()
            : this(new ContainerBuilder(CommonImages.Alpine))
        {
        }

        protected WaitStrategyModeRunningTest(ContainerBuilder containerBuilder)
            : base(WaitStrategyMode.Running, containerBuilder)
        {
        }

        [Fact]
        public Task StartAsyncShouldNotSucceedWhenContainerIsNotRunning()
        {
            return Assert.ThrowsAsync<ContainerNotRunningException>(() => _container.StartAsync(TestContext.Current.CancellationToken));
        }
    }

    public class WaitStrategyModeOneShotTest : WaitStrategyModeTest
    {
        public WaitStrategyModeOneShotTest()
            : this(new ContainerBuilder(CommonImages.Alpine))
        {
        }

        protected WaitStrategyModeOneShotTest(ContainerBuilder containerBuilder)
            : base(WaitStrategyMode.OneShot, containerBuilder)
        {
        }

        [Fact]
        public async Task StartAsyncShouldSucceedWhenContainerIsNotRunning()
        {
            var exception = await Record.ExceptionAsync(() => _container.StartAsync(TestContext.Current.CancellationToken))
                .ConfigureAwait(true);

            Assert.Null(exception);
        }
    }

    public sealed class WaitStrategyModeRunningGitHubIssue1819Test : WaitStrategyModeRunningTest
    {
        // https://github.com/testcontainers/testcontainers-dotnet/issues/1819.
        public WaitStrategyModeRunningGitHubIssue1819Test()
            : base(new ContainerBuilder(CommonImages.Alpine).WithPortBinding(80, true))
        {
        }
    }

    public sealed class WaitStrategyModeOneShotGitHubIssue1819Test : WaitStrategyModeOneShotTest
    {
        // https://github.com/testcontainers/testcontainers-dotnet/issues/1819.
        public WaitStrategyModeOneShotGitHubIssue1819Test()
            : base(new ContainerBuilder(CommonImages.Alpine).WithPortBinding(80, true))
        {
        }
    }

    private sealed class WaitUntil : IWaitUntil
    {
        public Task<bool> UntilAsync(IContainer container)
        {
            return Task.FromResult(TestcontainersStates.Exited.Equals(container.State));
        }
    }
}