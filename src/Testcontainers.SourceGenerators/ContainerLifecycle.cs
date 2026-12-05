namespace Testcontainers.SourceGenerators;

/// <summary>
/// Starts and disposes the containers of <see cref="ContainerAttribute" />
/// members. The generated code calls this class.
/// </summary>
[PublicAPI]
[EditorBrowsable(EditorBrowsableState.Never)]
public static class ContainerLifecycle
{
    /// <summary>
    /// Starts the containers in parallel.
    /// </summary>
    /// <remarks>
    /// If a container fails to start, this method disposes all containers
    /// before it throws, because test frameworks do not always run the
    /// teardown after a failed setup.
    /// </remarks>
    /// <param name="containers">The containers to start.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when all containers have started.</returns>
    public static async Task StartAsync(IReadOnlyList<IContainer> containers, CancellationToken ct = default)
    {
        try
        {
            await Task.WhenAll(containers.Select(container => container.StartAsync(ct)))
                .ConfigureAwait(false);
        }
        catch (Exception startException)
        {
            try
            {
                await DisposeAsync(containers)
                    .ConfigureAwait(false);
            }
            catch (Exception disposeException)
            {
                throw new AggregateException(startException, disposeException);
            }

            throw;
        }
    }

    /// <summary>
    /// Disposes the containers in parallel.
    /// </summary>
    /// <param name="containers">The containers to dispose.</param>
    /// <returns>A value task that completes when all containers have been disposed.</returns>
    public static async ValueTask DisposeAsync(IReadOnlyList<IContainer> containers)
    {
        await Task.WhenAll(containers.Select(container => container.DisposeAsync().AsTask()))
            .ConfigureAwait(false);
    }
}
