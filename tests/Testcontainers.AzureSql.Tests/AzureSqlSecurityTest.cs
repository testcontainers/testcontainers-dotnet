using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace Testcontainers.AzureSql;

public sealed class AzureSqlSecurityTest
{
    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task StartupAndExecScriptDoNotLogPassword()
    {
        // Given
        var ct = TestContext.Current.CancellationToken;
        var password = "SecurityTest!9_" + Guid.NewGuid().ToString("N");
        var logger = new CaptureLogger();

        await using var container = new AzureSqlBuilder(TestSession.GetImageFromDockerfile())
            .WithPassword(password)
            .WithDatabase("SecurityTestDb")
            .WithLogger(logger)
            .Build();

        await container.StartAsync(ct)
            .ConfigureAwait(true);

        var startupMessages = logger.Messages.ToArray();

        Assert.True(startupMessages.Any(message =>
            message.Contains("sqlcmd-wrapper", StringComparison.Ordinal)
            && message.Contains("TC_AZURE_SQL_READY", StringComparison.Ordinal)),
            "The SQL readiness command log was not captured.");

        Assert.True(startupMessages.Any(message =>
            message.Contains("sqlcmd-wrapper", StringComparison.Ordinal)
            && message.Contains("CREATE DATABASE [SecurityTestDb]", StringComparison.Ordinal)),
            "The database creation command log was not captured.");

        Assert.False(startupMessages.Any(message =>
            message.Contains(password, StringComparison.Ordinal)),
            "The configured password was exposed in the startup log.");

        // When
        var result = await container.ExecScriptAsync(
                "SET NOCOUNT ON; SELECT N'TC_SECURITY_TEST';", ct)
            .ConfigureAwait(true);

        // Then
        var messages = logger.Messages.ToArray();

        Assert.True(messages.Any(message =>
            message.Contains("sqlcmd", StringComparison.Ordinal)
            && message.Contains(" -i ", StringComparison.Ordinal)),
            "The SQL script execution log was not captured.");

        Assert.False(messages.Any(message =>
            message.Contains(password, StringComparison.Ordinal)),
            "The configured password was exposed in the execution log.");

        Assert.Equal(0L, result.ExitCode);
        Assert.Empty(result.Stderr);

        Assert.True(result.Stdout.Split('\n').Any(line =>
            string.Equals(line.Trim(), "TC_SECURITY_TEST", StringComparison.Ordinal)),
            "The SQL script did not return the expected result.");
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public void MissingSqlCmdPasswordIsRejected()
    {
        // Given
        var builder = new AzureSqlBuilder(TestSession.GetImageFromDockerfile())
            .WithEnvironment(new OverwriteDictionary<string, string>(
                new Dictionary<string, string>
                {
                    ["ACCEPT_EULA"] = "Y",
                    ["MSSQL_SA_PASSWORD"] = AzureSqlBuilder.DefaultPassword,
                    ["SQLCMDUSER"] = AzureSqlBuilder.DefaultUsername,
                    ["SQLCMDDBNAME"] = AzureSqlBuilder.DefaultDatabase,
                }));

        // When
        var exception = Assert.Throws<ArgumentException>(() => builder.Build());

        // Then
        Assert.Contains("SQLCMDPASSWORD", exception.Message);
    }

    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public void EmptySqlCmdPasswordIsRejected()
    {
        // Given
        var builder = new AzureSqlBuilder(TestSession.GetImageFromDockerfile())
            .WithEnvironment("SQLCMDPASSWORD", string.Empty);

        // When
        var exception = Assert.Throws<ArgumentException>(() => builder.Build());

        // Then
        Assert.Contains("SQLCMDPASSWORD", exception.Message);
    }

    internal sealed class CaptureLogger : ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = new ConcurrentQueue<string>();

        public IDisposable BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel >= LogLevel.Trace && logLevel != LogLevel.None;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception exception,
            Func<TState, Exception, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                Messages.Enqueue(formatter(state, exception));
            }
        }
    }
}

[CollectionDefinition(nameof(AzureSqlSecuritySettingsCollection), DisableParallelization = true)]
public sealed class AzureSqlSecuritySettingsCollection
{
}

[Collection(nameof(AzureSqlSecuritySettingsCollection))]
public sealed class AzureSqlSecuritySettingsTest
{
    [Fact]
    [Trait(nameof(DockerCli.DockerPlatform), nameof(DockerCli.DockerPlatform.Linux))]
    public async Task MissingRuntimePasswordPreventsStartup()
    {
        var originalTimeout = TestcontainersSettings.WaitStrategyTimeout;

        try
        {
            TestcontainersSettings.WaitStrategyTimeout = TimeSpan.FromMinutes(1);

            // Given
            var logger = new AzureSqlSecurityTest.CaptureLogger();

            var ct = TestContext.Current.CancellationToken;

            await using var container = new AzureSqlBuilder(TestSession.GetImageFromDockerfile())
                .WithLogger(logger)
                .WithCreateParameterModifier(parameters =>
                {
                    parameters.Env = parameters.Env
                        .Where(value => !value.StartsWith("SQLCMDPASSWORD=", StringComparison.Ordinal))
                        .ToList();
                })
                .Build();

            // When
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => container.StartAsync(ct))
                .ConfigureAwait(true);

            // Then
            Assert.Equal("SQLCMDPASSWORD is not configured.", exception.Message);
            Assert.False(ct.IsCancellationRequested);

            Assert.True(logger.Messages.Any(message =>
                message.Contains("sqlcmd-wrapper", StringComparison.Ordinal)
                && message.Contains("TC_AZURE_SQL_READY", StringComparison.Ordinal)),
                "The SQL readiness command was not executed.");
        }
        finally
        {
            TestcontainersSettings.WaitStrategyTimeout = originalTimeout;
        }
    }
}
