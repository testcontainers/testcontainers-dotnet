namespace DotNet.Testcontainers.Containers
{
  using System;
  using System.IO;
  using System.IO.Pipelines;
  using System.Text;
  using System.Threading;
  using System.Threading.Tasks;
  using DotNet.Testcontainers;
  using DotNet.Testcontainers.Configurations;
  using ICSharpCode.SharpZipLib.Tar;
  using Microsoft.Extensions.Logging;

  /// <summary>
  /// Represent a tar archive file.
  /// </summary>
  public sealed class TarOutputMemoryStream : TarOutputStream
  {
    private readonly string _targetDirectoryPath;

    private readonly ILogger _logger;

    private long _contentLength;

    /// <summary>
    /// Initializes a new instance of the <see cref="TarOutputMemoryStream" /> class.
    /// </summary>
    /// <param name="targetDirectoryPath">The target directory path to extract the files to.</param>
    /// <param name="logger">The logger.</param>
    public TarOutputMemoryStream(string targetDirectoryPath, ILogger logger)
      : this(logger)
    {
      _targetDirectoryPath = targetDirectoryPath;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TarOutputMemoryStream" /> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    public TarOutputMemoryStream(ILogger logger)
      : this(new MemoryStream(), logger)
    {
    }

    internal TarOutputMemoryStream(Stream backingStream, ILogger logger)
      : base(backingStream, TarArchiveDefaults.TarBlockFactor, Encoding.Default)
    {
      _logger = logger;
      IsStreamOwner = false;
    }

    internal TarOutputMemoryStream(string targetDirectoryPath, Stream backingStream, ILogger logger)
      : this(backingStream, logger)
    {
      _targetDirectoryPath = targetDirectoryPath;
    }

    /// <summary>
    /// Gets the content length.
    /// </summary>
    /// <remarks>
    /// The initial tar output stream length is 10240 bytes (SharpZipLib). The stream
    /// length does not correspond to the actual content's length.
    /// </remarks>
    public long ContentLength => _contentLength;

    internal async Task AddAsync(
      Stream source,
      long contentLength,
      string target,
      uint uid,
      uint gid,
      UnixFileModes fileMode,
      CancellationToken ct)
    {
      if (source == null)
      {
        throw new ArgumentNullException(nameof(source));
      }

      if (!source.CanRead)
      {
        throw new ArgumentException("The stream must be readable.", nameof(source));
      }

      if (contentLength < 0)
      {
        throw new ArgumentOutOfRangeException(nameof(contentLength));
      }

      ct.ThrowIfCancellationRequested();

      var targetFilePath = Unix.Instance.NormalizePath(target);

      var tarEntry = new TarEntry(new TarHeader());
      tarEntry.TarHeader.Name = targetFilePath;
      tarEntry.TarHeader.UserId = (int)uid;
      tarEntry.TarHeader.GroupId = (int)gid;
      tarEntry.TarHeader.Mode = (int)fileMode;
      tarEntry.TarHeader.ModTime = DateTime.UtcNow;
      tarEntry.Size = contentLength;

      var fileModeOctal = Convert.ToString(tarEntry.TarHeader.Mode, 8).PadLeft(4, '0');

      _logger.AddFileToTarArchive(tarEntry.Size, targetFilePath, tarEntry.TarHeader.UserId, tarEntry.TarHeader.GroupId, fileModeOctal);

      await PutNextEntryAsync(tarEntry, ct)
        .ConfigureAwait(false);

      var buffer = new byte[65536];
      var remaining = contentLength;

      while (remaining > 0)
      {
        ct.ThrowIfCancellationRequested();

        var requested = (int)Math.Min(buffer.Length, remaining);

        var read = await source.ReadAsync(buffer, 0, requested, ct)
          .ConfigureAwait(false);

        if (read == 0)
        {
          throw new EndOfStreamException("The stream ended before the declared content length.");
        }

        await WriteAsync(buffer, 0, read, ct)
          .ConfigureAwait(false);

        remaining -= read;
      }

      if (await source.ReadAsync(buffer, 0, 1, ct).ConfigureAwait(false) != 0)
      {
        throw new IOException("The stream exceeds the declared content length.");
      }

      await CloseEntryAsync(ct)
        .ConfigureAwait(false);

      _ = Interlocked.Add(ref _contentLength, tarEntry.Size);
    }

    internal static async Task<long> TransferAsync(
      string targetDirectoryPath,
      ILogger logger,
      Func<TarOutputMemoryStream, CancellationToken, Task> writeArchive,
      Func<Stream, CancellationToken, Task> readArchive,
      CancellationToken ct)
    {
      ct.ThrowIfCancellationRequested();

      using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct))
      {
        var token = cancellation.Token;

        var pipe = new Pipe(new PipeOptions(
          pauseWriterThreshold: 65536,
          resumeWriterThreshold: 32768,
          useSynchronizationContext: false));

        var producer = Task.Run(async () =>
        {
          Exception failure = null;
          TarOutputMemoryStream archive = null;

          using (var backingStream = pipe.Writer.AsStream(leaveOpen: true))
          {
            try
            {
              archive = new TarOutputMemoryStream(
                targetDirectoryPath, backingStream, logger);

              await writeArchive(archive, token).ConfigureAwait(false);

              archive.Close();

              return archive.ContentLength;
            }
            catch (Exception exception)
            {
              failure = exception;
              throw;
            }
            finally
            {
              await pipe.Writer.CompleteAsync(failure).ConfigureAwait(false);

              if (failure != null)
              {
                try
                {
                  archive?.Dispose();
                }
                catch
                {
                  // An incomplete tar entry can fail during disposal.
                  // Preserve the original serialization exception.
                }
              }
            }
          }
        });

        var consumer = ConsumeAsync();

        await Task.WhenAll(consumer, producer).ConfigureAwait(false);

        return await producer.ConfigureAwait(false);

        async Task ConsumeAsync()
        {
          var completed = false;

          using (var input = pipe.Reader.AsStream(leaveOpen: true))
          {
            try
            {
              await readArchive(input, token).ConfigureAwait(false);

              var result = await pipe.Reader.ReadAsync(token).ConfigureAwait(false);

              try
              {
                if (result.IsCanceled)
                {
                  throw new OperationCanceledException(token);
                }

                if (!result.IsCompleted || !result.Buffer.IsEmpty)
                {
                  throw new IOException("The archive consumer returned before the end of the stream.");
                }

                completed = true;
              }
              finally
              {
                pipe.Reader.AdvanceTo(result.Buffer.Start, result.Buffer.End);
              }
            }
            finally
            {
              await pipe.Reader.CompleteAsync().ConfigureAwait(false);

              if (!completed)
              {
                cancellation.Cancel();
              }
            }
          }
        }
      }
    }

    /// <summary>
    /// Adds the content of an implementation of <see cref="IResourceMapping" /> to the archive.
    /// </summary>
    /// <param name="resourceMapping">The resource mapping to add to the archive.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task AddAsync(IResourceMapping resourceMapping, CancellationToken ct = default)
    {
      var fileContent = await resourceMapping.GetAllBytesAsync(ct)
        .ConfigureAwait(false);

      var targetFilePath = Unix.Instance.NormalizePath(resourceMapping.Target);

      var tarEntry = new TarEntry(new TarHeader());
      tarEntry.TarHeader.Name = targetFilePath;
      tarEntry.TarHeader.UserId = (int)resourceMapping.UserId;
      tarEntry.TarHeader.GroupId = (int)resourceMapping.GroupId;
      tarEntry.TarHeader.Mode = (int)resourceMapping.FileMode;
      tarEntry.TarHeader.ModTime = DateTime.UtcNow;
      tarEntry.Size = fileContent.Length;

      var fileModeOctal = Convert.ToString(tarEntry.TarHeader.Mode, 8).PadLeft(4, '0');

      _logger.AddFileToTarArchive(tarEntry.Size, targetFilePath, tarEntry.TarHeader.UserId, tarEntry.TarHeader.GroupId, fileModeOctal);

      await PutNextEntryAsync(tarEntry, ct)
        .ConfigureAwait(false);

      // Keep the explicit `this`. C# binds extension methods only to an explicit
      // receiver, and .NET Standard 2.0 resolves `WriteAsync` to the polyfill.
      await this.WriteAsync(fileContent, ct)
        .ConfigureAwait(false);

      await CloseEntryAsync(ct)
        .ConfigureAwait(false);

      _ = Interlocked.Add(ref _contentLength, tarEntry.Size);
    }

    /// <summary>
    /// Adds a file to the archive.
    /// </summary>
    /// <param name="file">The file to add to the archive.</param>
    /// <param name="uid">The user ID to set for the copied file or directory.</param>
    /// <param name="gid">The group ID to set for the copied file or directory.</param>
    /// <param name="fileMode">The POSIX file mode permission.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the file has been added to the archive.</returns>
    public Task AddAsync(FileInfo file, uint uid, uint gid, UnixFileModes fileMode, CancellationToken ct = default)
    {
      return AddAsync(file.Directory, file, uid, gid, fileMode, ct);
    }

    /// <summary>
    /// Adds a directory to the archive.
    /// </summary>
    /// <param name="directory">The directory to add to the archive.</param>
    /// <param name="recurse">A value indicating whether the current directory and all its subdirectories are included or not.</param>
    /// <param name="uid">The user ID to set for the copied file or directory.</param>
    /// <param name="gid">The group ID to set for the copied file or directory.</param>
    /// <param name="fileMode">The POSIX file mode permission.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task AddAsync(DirectoryInfo directory, bool recurse, uint uid, uint gid, UnixFileModes fileMode, CancellationToken ct = default)
    {
      var searchOption = recurse ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

      foreach (var file in directory.GetFiles("*", searchOption))
      {
        await AddAsync(directory, file, uid, gid, fileMode, ct)
          .ConfigureAwait(false);
      }
    }

    /// <summary>
    /// Adds a file to the archive.
    /// </summary>
    /// <param name="directory">The root directory of the file to add to the archive.</param>
    /// <param name="file">The file to add to the archive.</param>
    /// <param name="uid">The user ID to set for the copied file or directory.</param>
    /// <param name="gid">The group ID to set for the copied file or directory.</param>
    /// <param name="fileMode">The POSIX file mode permission.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task AddAsync(DirectoryInfo directory, FileInfo file, uint uid, uint gid, UnixFileModes fileMode, CancellationToken ct = default)
    {
      using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read))
      {
        var targetFilePath = Unix.Instance.NormalizePath(Path.Combine(_targetDirectoryPath, file.FullName.Substring(directory.FullName.TrimEnd(Path.DirectorySeparatorChar).Length + 1)));

        var tarEntry = new TarEntry(new TarHeader());
        tarEntry.TarHeader.Name = targetFilePath;
        tarEntry.TarHeader.UserId = (int)uid;
        tarEntry.TarHeader.GroupId = (int)gid;
        tarEntry.TarHeader.Mode = (int)fileMode;
        tarEntry.TarHeader.ModTime = file.LastWriteTimeUtc;
        tarEntry.Size = stream.Length;

        var fileModeOctal = Convert.ToString(tarEntry.TarHeader.Mode, 8).PadLeft(4, '0');

        _logger.AddFileToTarArchive(file.FullName, targetFilePath, tarEntry.TarHeader.UserId, tarEntry.TarHeader.GroupId, fileModeOctal);

        await PutNextEntryAsync(tarEntry, ct)
          .ConfigureAwait(false);

        await stream.CopyToAsync(this, 81920, ct)
          .ConfigureAwait(false);

        await CloseEntryAsync(ct)
          .ConfigureAwait(false);

        _ = Interlocked.Add(ref _contentLength, tarEntry.Size);
      }
    }
  }
}
