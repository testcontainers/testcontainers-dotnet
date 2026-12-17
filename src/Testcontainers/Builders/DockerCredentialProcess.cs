namespace DotNet.Testcontainers.Builders
{
  using System;
  using System.Diagnostics;
  using System.IO;
  using System.Linq;
  using System.Runtime.InteropServices;

  internal static class DockerCredentialProcess
  {
    public static string Get(string credentialProviderName, string hostname)
    {
      var dockerCredentialStartInfo = new ProcessStartInfo();
      dockerCredentialStartInfo.FileName = GetFileName("docker-credential-" + credentialProviderName);
      dockerCredentialStartInfo.Arguments = "get";
      dockerCredentialStartInfo.RedirectStandardInput = true;
      dockerCredentialStartInfo.RedirectStandardOutput = true;
      dockerCredentialStartInfo.UseShellExecute = false;

      var dockerCredentialProcess = new Process();
      dockerCredentialProcess.StartInfo = dockerCredentialStartInfo;

      try
      {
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
    /// Gets the file name to start the credential helper with.
    /// </summary>
    /// <remarks>
    /// Without the shell, Windows only finds an executable by its name when it ends with
    /// .exe, but credential helpers are often scripts, such as the Google Cloud SDK's
    /// docker-credential-gcloud.cmd. Like the Docker CLI, the helper is looked up in the
    /// PATH directories with each PATHEXT extension and started by its full path. A script
    /// started by its full path can also find files next to it through its own location.
    /// Only the extensions that Windows starts without the shell are looked up; a file that
    /// needs another interpreter, such as a .vbs script, would fail to start.
    /// </remarks>
    /// <param name="fileName">The credential helper's file name.</param>
    /// <returns>The full path of the credential helper on Windows if it is found; otherwise, <paramref name="fileName" />.</returns>
    private static string GetFileName(string fileName)
    {
      if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
      {
        return fileName;
      }

      var startableExtensions = new[] { ".COM", ".EXE", ".BAT", ".CMD" };

      var pathExt = Environment.GetEnvironmentVariable("PATHEXT");

      var pathExtensions = pathExt == null ? startableExtensions : pathExt
        .Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries)
        .Where(pathExtension => startableExtensions.Contains(pathExtension, StringComparer.OrdinalIgnoreCase))
        .ToArray();

      var hasPathExtension = pathExtensions.Any(pathExtension => fileName.EndsWith(pathExtension, StringComparison.OrdinalIgnoreCase));

      var fileNames = hasPathExtension ? new[] { fileName } : pathExtensions.Select(pathExtension => fileName + pathExtension).ToArray();

      var paths = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
        .Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries);

      foreach (var path in paths)
      {
        foreach (var candidateFileName in fileNames)
        {
          string candidateFilePath;

          try
          {
            candidateFilePath = Path.Combine(path.Trim('"'), candidateFileName);
          }
          catch (ArgumentException)
          {
            continue;
          }

          if (File.Exists(candidateFilePath))
          {
            return candidateFilePath;
          }
        }
      }

      return fileName;
    }
  }
}
