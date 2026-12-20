namespace DotNet.Testcontainers.Builders
{
  using System;
  using System.Diagnostics;
  using System.IO;
  using System.Linq;
  using System.Runtime.InteropServices;

  internal static class DockerCredentialProcess
  {
    private static readonly string[] DefaultPathExts = { ".com", ".exe", ".bat", ".cmd" };

    public static string Get(string credentialProviderName, string hostname)
    {
      var dockerCredentialStartInfo = new ProcessStartInfo();
      dockerCredentialStartInfo.Arguments = "get";
      dockerCredentialStartInfo.RedirectStandardInput = true;
      dockerCredentialStartInfo.RedirectStandardOutput = true;
      dockerCredentialStartInfo.UseShellExecute = false;

      var dockerCredentialProcess = new Process();
      dockerCredentialProcess.StartInfo = dockerCredentialStartInfo;

      try
      {
        dockerCredentialStartInfo.FileName = GetFileName("docker-credential-" + credentialProviderName);

        if (dockerCredentialProcess.Start())
        {
          dockerCredentialProcess.StandardInput.WriteLine(hostname);
          dockerCredentialProcess.StandardInput.Close();
          return dockerCredentialProcess.StandardOutput.ReadToEnd().Trim();
        }
        else
        {
          throw new InvalidOperationException("Docker not found.");
        }
      }
      catch (Exception)
      {
        return null;
      }
      finally
      {
        dockerCredentialProcess.Dispose();
      }
    }

    /// <summary>
    /// Gets the full path of the first file in the PATH directories whose name
    /// is the file name followed by a PATHEXT extension, or the file name as
    /// written if it has an extension.
    /// </summary>
    /// <remarks>
    /// Like the Docker CLI, a file name with an extension is looked up as
    /// written first, and an empty PATHEXT falls back to .com;.exe;.bat;.cmd.
    /// </remarks>
    /// <param name="fileName">The file name to look up.</param>
    /// <param name="envVarPath">The value of the PATH environment variable.</param>
    /// <param name="envVarPathExt">The value of the PATHEXT environment variable.</param>
    /// <returns>The full path of the file if it is found; otherwise, <paramref name="fileName" />.</returns>
    public static string GetFilePath(string fileName, string envVarPath, string envVarPathExt)
    {
      var paths = envVarPath.Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries);

      var pathExts = string.IsNullOrEmpty(envVarPathExt) ? DefaultPathExts : envVarPathExt.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

      if (Path.HasExtension(fileName))
      {
        pathExts = new[] { string.Empty }.Concat(pathExts).ToArray();
      }

      foreach (var path in paths)
      {
        foreach (var pathExt in pathExts)
        {
          string filePath;

          try
          {
            filePath = Path.Combine(path.Trim('"'), fileName + pathExt);
          }
          catch (ArgumentException)
          {
            // .NET Framework throws if the path contains invalid characters.
            continue;
          }

          if (File.Exists(filePath))
          {
            return filePath;
          }
        }
      }

      return fileName;
    }

    /// <summary>
    /// Gets the file name to start the credential helper with.
    /// </summary>
    /// <remarks>
    /// Without the shell, Windows only finds an executable by its name if it
    /// ends with .exe, but credential helpers can be scripts, such as the
    /// Google Cloud SDK's docker-credential-gcloud.cmd. Like the Docker CLI,
    /// the helper is looked up with each PATHEXT extension in each PATH
    /// directory and started by its full path, which a script needs to find
    /// files next to it. Other platforms keep the file name.
    /// </remarks>
    /// <param name="fileName">The credential helper's file name.</param>
    /// <returns>The full path of the credential helper on Windows if it is found; otherwise, <paramref name="fileName" />.</returns>
    private static string GetFileName(string fileName)
    {
      if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
      {
        return fileName;
      }

      var envVarPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;

      var envVarPathExt = Environment.GetEnvironmentVariable("PATHEXT") ?? string.Empty;

      return GetFilePath(fileName, envVarPath, envVarPathExt);
    }
  }
}
