namespace DotNet.Testcontainers.Configurations
{
  using System;
  using System.IO;
  using System.Threading;
  using System.Threading.Tasks;

  internal sealed class StreamingResourceMapping
  {
    private readonly Func<CancellationToken, Task<Stream>> _streamFactory;

    public StreamingResourceMapping(
      Func<CancellationToken, Task<Stream>> streamFactory,
      long contentLength,
      string target,
      uint uid,
      uint gid,
      UnixFileModes fileMode)
    {
      if (streamFactory == null)
      {
        throw new ArgumentNullException(nameof(streamFactory));
      }

      if (contentLength < 0)
      {
        throw new ArgumentOutOfRangeException(nameof(contentLength));
      }

      if (string.IsNullOrWhiteSpace(target))
      {
        throw new ArgumentException("The target path cannot be empty.", nameof(target));
      }

      _streamFactory = streamFactory;
      ContentLength = contentLength;
      Target = target;
      UserId = uid;
      GroupId = gid;
      FileMode = fileMode;
    }

    public long ContentLength { get; }

    public string Target { get; }

    public uint UserId { get; }

    public uint GroupId { get; }

    public UnixFileModes FileMode { get; }

    public async Task<Stream> OpenReadAsync(CancellationToken ct)
    {
      ct.ThrowIfCancellationRequested();

      var stream = await _streamFactory(ct).ConfigureAwait(false);

      if (stream == null)
      {
        throw new InvalidOperationException("The stream factory returned null.");
      }

      try
      {
        ct.ThrowIfCancellationRequested();

        if (!stream.CanRead)
        {
          throw new InvalidOperationException("The stream must be readable.");
        }

        return stream;
      }
      catch
      {
        stream.Dispose();
        throw;
      }
    }
  }
}
