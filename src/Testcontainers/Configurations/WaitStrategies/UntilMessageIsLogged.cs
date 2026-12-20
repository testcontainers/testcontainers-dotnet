namespace DotNet.Testcontainers.Configurations
{
  using System.Text.RegularExpressions;
  using System.Threading.Tasks;
  using DotNet.Testcontainers.Containers;

  internal class UntilMessageIsLogged : IWaitUntil
  {
    private readonly Regex _pattern;

    public UntilMessageIsLogged(string pattern)
      : this(new Regex(pattern))
    {
    }

    public UntilMessageIsLogged(Regex pattern)
    {
      _pattern = pattern;
    }

    public async Task<bool> UntilAsync(IContainer container)
    {
      // Match only the logs written since the container last stopped. For a
      // container that has never stopped, this includes all of its logs. For
      // a restarted container, it excludes the messages of its previous run.
      // Docker compares the stop time with the log timestamps, and both come
      // from the Docker clock. If that clock steps back between the stop and
      // the message, the message appears older than the stop time, and the
      // wait strategy misses it. If this becomes an issue, record the log
      // length before the container starts and match only the logs written
      // after it, which does not depend on the clock:
      // https://github.com/testcontainers/testcontainers-dotnet/pull/1847.
      var (stdout, stderr) = await container.GetLogsAsync(since: container.StoppedTime, timestampsEnabled: false)
        .ConfigureAwait(false);

      return _pattern.IsMatch(stdout) || _pattern.IsMatch(stderr);
    }
  }
}
