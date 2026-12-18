namespace DotNet.Testcontainers.Builders
{
  using System;
  using System.Diagnostics;
  using System.IO;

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
    /// Without the shell, Windows only finds an executable by its name if it
    /// ends with .exe, but credential helpers can be scripts, such as the
    /// Google Cloud SDK's docker-credential-gcloud.cmd. Like the Docker CLI,
    /// the helper is looked up with each PATHEXT extension in each PATH
    /// directory and started by its full path, which a script needs to find
    /// files next to it. Only Windows sets PATHEXT.
    /// </remarks>
    /// <param name="fileName">The credential helper's file name.</param>
    /// <returns>The full path of the credential helper if it is found; otherwise, <paramref name="fileName" />.</returns>
    private static string GetFileName(string fileName)
    {
      var envVarPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;

      var envVarPathExt = Environment.GetEnvironmentVariable("PATHEXT") ?? string.Empty;

      var paths = envVarPath.Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries);

      var pathExtensions = envVarPathExt.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

      foreach (var path in paths)
      {
        foreach (var pathExtension in pathExtensions)
        {
          string filePath;

          try
          {
            filePath = Path.Combine(path.Trim('"'), fileName + pathExtension);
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
  }
}
