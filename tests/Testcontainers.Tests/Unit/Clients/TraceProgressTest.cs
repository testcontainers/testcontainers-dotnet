namespace DotNet.Testcontainers.Tests.Unit
{
  using System;
  using System.Collections.Generic;
  using System.Text.Json;
  using Docker.DotNet.Models;
  using DotNet.Testcontainers.Clients;
  using Microsoft.Extensions.Logging;
  using Xunit;

  public sealed class TraceProgressTest
  {
    [Fact]
    public void LogsAuxiliaryData()
    {
      // Given
      var logger = new DebugLogger();

      var message = JsonSerializer.Deserialize<JSONMessage>("{\"aux\":{\"ID\":\"sha256:0\",\"Size\":1}}");

      // When
      new TraceProgress(logger).Report(message);

      // Then
      Assert.Equal("Auxiliary data: {\"ID\":\"sha256:0\",\"Size\":1}", Assert.Single(logger.LogMessages));
    }

    private sealed class DebugLogger : ILogger
    {
      public IList<string> LogMessages { get; }
        = new List<string>();

      public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
      {
        if (IsEnabled(logLevel))
        {
          LogMessages.Add(formatter.Invoke(state, exception));
        }
      }

      public bool IsEnabled(LogLevel logLevel)
      {
        return true;
      }

      public IDisposable BeginScope<TState>(TState state) where TState : notnull
      {
        return null;
      }
    }
  }
}
