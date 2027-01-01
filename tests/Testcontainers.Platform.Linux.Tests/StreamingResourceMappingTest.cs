using System.Security.Cryptography;

namespace Testcontainers.Tests;

public sealed class StreamingResourceMappingTest
{
    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task StreamFactoryIsDeferredAndStreamIsDisposed()
    {
        // Given
        var content = new byte[] { 1, 2, 3, 4, 5 };
        var invocations = 0;
        MemoryStream source = null;

        const string target = "/streamed.bin";

        await using var container = new ContainerBuilder(CommonImages.Alpine)
            .WithEntrypoint(CommonCommands.SleepInfinity)
            .WithStreamingResourceMapping(
                _ =>
                {
                    invocations++;
                    source = new MemoryStream(content);
                    return Task.FromResult<Stream>(source);
                },
                content.LongLength,
                target.AsFile())
            .Build();

        Assert.Equal(0, invocations);

        // When
        await container.StartAsync(TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        // Then
        Assert.Equal(1, invocations);
        Assert.NotNull(source);
        Assert.False(source.CanRead);

        var result = await container.ExecAsync(
                new[] { "sha256sum", target },
                TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        var expected = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(expected, result.Stdout.Split(' ')[0]);
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task StreamingMappingPreservesExistingSnapshotBehavior()
    {
        // Given
        var source = Path.GetTempFileName();

        try
        {
            await File.WriteAllTextAsync(source, "original", TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            var streamedContent = new byte[] { 115, 116, 114, 101, 97, 109 };

            await using var container = new ContainerBuilder(CommonImages.Alpine)
                .WithEntrypoint(CommonCommands.SleepInfinity)
                .WithResourceMapping(source.AsFile(), "/snapshot.txt".AsFile())
                .WithStreamingResourceMapping(
                    _ => Task.FromResult<Stream>(new MemoryStream(streamedContent)),
                    streamedContent.LongLength,
                    "/streamed.txt".AsFile())
                .Build();

            await File.WriteAllTextAsync(source, "modified", TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            File.Delete(source);

            // When
            await container.StartAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            var snapshot = await container.ExecAsync(
                    new[] { "cat", "/snapshot.txt" },
                    TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            var streamed = await container.ExecAsync(
                    new[] { "cat", "/streamed.txt" },
                    TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            // Then
            Assert.Equal(0, snapshot.ExitCode);
            Assert.Equal("original", snapshot.Stdout);
            Assert.Equal(0, streamed.ExitCode);
            Assert.Equal("stream", streamed.Stdout);
        }
        finally
        {
            File.Delete(source);
        }
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task ResourceLargerThanTwoGiBIsCopiedToContainer()
    {
        // Given
        const long contentLength = (long)int.MaxValue + 2;
        const string target = "/large-resource.bin";
        const uint uid = 1234;
        const uint gid = 5678;

        var source = Path.GetTempFileName();

        try
        {
            using (var file = File.OpenWrite(source))
            {
                file.SetLength(contentLength);
                file.Position = contentLength - 1;
                file.WriteByte(37);
            }

            string expectedHash;

            using (var file = File.OpenRead(source))
            {
                var hash = await SHA256.HashDataAsync(file, TestContext.Current.CancellationToken)
                    .ConfigureAwait(true);

                expectedHash = Convert.ToHexString(hash).ToLowerInvariant();
            }

            await using var container = new ContainerBuilder(CommonImages.Alpine)
                .WithEntrypoint(CommonCommands.SleepInfinity)
                .WithStreamingResourceMapping(
                    _ => Task.FromResult<Stream>(File.OpenRead(source)),
                    contentLength,
                    target.AsFile(),
                    uid,
                    gid,
                    Unix.FileMode644)
                .Build();

            // When
            await container.StartAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            var metadata = await container.ExecAsync(
                    new[] { "stat", "-c", "%s:%u:%g:%a", target },
                    TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            var hashResult = await container.ExecAsync(
                    new[] { "sha256sum", target },
                    TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            // Then
            Assert.Equal(0, metadata.ExitCode);
            Assert.Equal($"{contentLength}:{uid}:{gid}:644", metadata.Stdout.Trim());

            Assert.Equal(0, hashResult.ExitCode);
            Assert.Equal(expectedHash, hashResult.Stdout.Split(' ')[0]);
        }
        finally
        {
            File.Delete(source);
        }
    }
}
