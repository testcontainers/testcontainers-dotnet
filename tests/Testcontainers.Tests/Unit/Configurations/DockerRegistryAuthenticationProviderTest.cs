namespace DotNet.Testcontainers.Tests.Unit
{
  using System;
  using System.Collections.Generic;
  using System.IO;
  using System.Linq;
  using System.Runtime.InteropServices;
  using System.Text.Json;
  using DotNet.Testcontainers.Builders;
  using DotNet.Testcontainers.Commons;
  using DotNet.Testcontainers.Configurations;
  using DotNet.Testcontainers.Images;
  using Microsoft.Extensions.Logging;
  using Microsoft.Extensions.Logging.Abstractions;
  using Xunit;

  public sealed class DockerRegistryAuthenticationProviderTest
  {
    private const string DockerRegistry = "https://index.docker.io/v1/";

    [Theory]
    [InlineData("baz/foo/bar:1.0.0", null)]
    [InlineData("baz/foo/bar", null)]
    [InlineData("baz/foo/bar:latest", null)]
    [InlineData("foo/bar:1.0.0", null)]
    [InlineData("foo/bar", null)]
    [InlineData("foo/bar:latest", null)]
    [InlineData("bar:1.0.0", null)]
    [InlineData("bar:latest", null)]
    [InlineData("myregistry.azurecr.io/baz/foo/bar:1.0.0", "myregistry.azurecr.io")]
    [InlineData("myregistry.azurecr.io/baz/foo/bar", "myregistry.azurecr.io")]
    [InlineData("myregistry.azurecr.io/baz/foo/bar:latest", "myregistry.azurecr.io")]
    [InlineData("myregistry.azurecr.io/bar:1.0.0", "myregistry.azurecr.io")]
    [InlineData("fedora/httpd:version1.0.test", null)]
    [InlineData("fedora/httpd:version1.0", null)]
    [InlineData("myregistryhost:5000/fedora/httpd:version1.0", "myregistryhost:5000")]
    [InlineData("myregistryhost:5000/httpd:version1.0", "myregistryhost:5000")]
    [InlineData("myregistry.azurecr.io/baz.foo/bar:1.0.0", "myregistry.azurecr.io")]
    public void GetHostnameFromDockerImage(string dockerImageName, string hostname)
    {
      IImage image = new DockerImage(dockerImageName);
      Assert.Equal(hostname, image.GetHostname());
    }

    [Theory]
    [InlineData("baz/foo/bar", null)]
    [InlineData("baz/foo/bar", "")]
    [InlineData("baz/foo/bar", "1.0.0")]
    public void GetHostnameFromHubImageNamePrefix(string repository, string tag)
    {
      const string hubImageNamePrefix = "myregistry.azurecr.io";
      IImage image = new DockerImage(repository, null, tag, null, null, hubImageNamePrefix);
      Assert.Equal(hubImageNamePrefix, image.GetHostname());
    }

    [Fact]
    public void ShouldGetDefaultDockerRegistryAuthenticationConfiguration()
    {
      // Make sure the auth provider does not accidentally read the user's `config.json` file.
      ICustomConfiguration customConfiguration = new PropertiesFileConfiguration(new[] { "docker.config=" + Path.Combine("C:", "CON") });
      var authenticationProvider = new DockerRegistryAuthenticationProvider(new DockerConfig(customConfiguration), NullLogger.Instance);
      Assert.Equal(default(DockerRegistryAuthenticationConfiguration), authenticationProvider.GetAuthConfig("index.docker.io"));
    }

    public sealed class Base64ProviderTest
    {
      private readonly WarnLogger _warnLogger = new WarnLogger();

      [Theory]
      [InlineData("{\"auths\":{\"ghcr.io\":{}}}", "ghcr.io", true)]
      [InlineData("{\"auths\":{\"ghcr.io\":{}}}", "ghcr", false)]
      [InlineData("{\"auths\":{\"http://ghcr.io\":{}}}", "ghcr.io", true)]
      [InlineData("{\"auths\":{\"https://ghcr.io\":{}}}", "ghcr.io", true)]
      [InlineData("{\"auths\":{\"registry.example.com:5000\":{}}}", "registry.example.com:5000", true)]
      [InlineData("{\"auths\":{\"localhost:5000\":{}}}", "localhost:5000", true)]
      [InlineData("{\"auths\":{\"registry.example.com:5000\":{}}}", "registry.example.com", false)]
      [InlineData("{\"auths\":{\"localhost:5000\":{}}}", "localhost", false)]
      [InlineData("{\"auths\":{\"https://registry.example.com:5000\":{}}}", "registry.example.com:5000", true)]
      [InlineData("{\"auths\":{\"http://localhost:8080\":{}}}", "localhost:8080", true)]
      [InlineData("{\"auths\":{\"docker.io\":{}}}", "docker.io", true)]
      [InlineData("{\"auths\":{\"docker.io\":{}}}", "index.docker.io", false)]
      [InlineData("{\"auths\":{\"index.docker.io\":{}}}", "docker.io", false)]
      [InlineData("{\"auths\":{\"https://index.docker.io/v1/\":{}}}", "index.docker.io", true)]
      [InlineData("{\"auths\":{\"registry.k8s.io\":{}}}", "registry.k8s.io", true)]
      [InlineData("{\"auths\":{\"gcr.io\":{}}}", "gcr.io", true)]
      [InlineData("{\"auths\":{\"us-docker.pkg.dev\":{}}}", "us-docker.pkg.dev", true)]
      [InlineData("{\"auths\":{\"quay.io\":{}}}", "quay.io", true)]
      [InlineData("{\"auths\":{\"localhost\":{}}}", "localhost", true)]
      [InlineData("{\"auths\":{\"127.0.0.1:5000\":{}}}", "127.0.0.1:5000", true)]
      [InlineData("{\"auths\":{\"[::1]:5000\":{}}}", "[::1]:5000", true)]
      [InlineData("{\"auths\":{\"https://registry.example.com/v2\":{}}}", "registry.example.com", true)]
      public void ResolvePartialDockerRegistry(string jsonDocument, string hostname, bool expectedResult)
      {
        // Given
        var jsonElement = JsonDocument.Parse(jsonDocument).RootElement;

        // When
        var authenticationProvider = new Base64Provider(jsonElement, NullLogger.Instance);

        // Then
        Assert.Equal(expectedResult, authenticationProvider.IsApplicable(hostname));
      }

      [Theory]
      [InlineData("{}", false, null)]
      [InlineData("{\"auths\":null}", false, null)]
      [InlineData("{\"auths\":{}}", false, null)]
      [InlineData("{\"auths\":{\"ghcr.io\":{}}}", false, null)]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{}}}", true, null)]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{\"auth\":null}}}", true, "The \"auth\" property value for https://index.docker.io/v1/ not found")]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{\"auth\":\"\"}}}", true, "The \"auth\" property value for https://index.docker.io/v1/ not found")]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{\"auth\":{}}}}", true, "The \"auth\" property value kind for https://index.docker.io/v1/ is invalid: Object")]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{\"auth\":\"Not_Base64_encoded\"}}}", true, "The \"auth\" property value for https://index.docker.io/v1/ is not a valid Base64 string")]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{\"auth\":\"dXNlcm5hbWU=\"}}}", true, "The \"auth\" property value for https://index.docker.io/v1/ should contain one colon separating the username and the password (basic authentication)")]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{\"identitytoken\":null}}}", true, null)]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{\"identitytoken\":\"\"}}}", true, null)]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{\"identitytoken\":{}}}}", true, null)]
      public void ShouldGetNull(string jsonDocument, bool isApplicable, string logMessage)
      {
        // Given
        var jsonElement = JsonDocument.Parse(jsonDocument).RootElement;

        // When
        var authenticationProvider = new Base64Provider(jsonElement, _warnLogger);
        var authConfig = authenticationProvider.GetAuthConfig(DockerRegistry);

        // Then
        Assert.Equal(isApplicable, authenticationProvider.IsApplicable(DockerRegistry));
        Assert.Null(authConfig);

        if (string.IsNullOrEmpty(logMessage))
        {
          Assert.Empty(_warnLogger.LogMessages);
        }
        else
        {
          Assert.Single(_warnLogger.LogMessages, item => logMessage.Equals(item.Item2));
        }
      }

      [Theory]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{\"auth\":\"dXNlcm5hbWU6cGFzc3dvcmQ=\"}}}", "username", "password", null)]
      [InlineData("{\"auths\":{\"" + DockerRegistry + "\":{\"identitytoken\":\"identitytoken\"}}}", null, null, "identitytoken")]
      public void ShouldGetAuthConfig(string jsonDocument, string expectedUsername, string expectedPassword, string expectedIdentityToken)
      {
        // Given
        var jsonElement = JsonDocument.Parse(jsonDocument).RootElement;

        // When
        var authenticationProvider = new Base64Provider(jsonElement, NullLogger.Instance);
        var authConfig = authenticationProvider.GetAuthConfig(DockerRegistry);

        // Then
        Assert.True(authenticationProvider.IsApplicable(DockerRegistry));
        Assert.NotNull(authConfig);
        Assert.Equal(DockerRegistry, authConfig.RegistryEndpoint);
        Assert.Equal(expectedUsername, authConfig.Username);
        Assert.Equal(expectedPassword, authConfig.Password);
        Assert.Equal(expectedIdentityToken, authConfig.IdentityToken);
      }
    }

    public sealed class CredsStoreProviderTest : SetEnvVarPath
    {
      [Theory]
      [InlineData("{}", false)]
      [InlineData("{\"credsStore\":null}", false)]
      [InlineData("{\"credsStore\":\"\"}", false)]
      [InlineData("{\"credsStore\":\"script.sh\"}", true)]
      public void ShouldGetNull(string jsonDocument, bool isApplicable)
      {
        // Given
        var jsonElement = JsonDocument.Parse(jsonDocument).RootElement;

        // When
        var authenticationProvider = new CredsStoreProvider(jsonElement, NullLogger.Instance);
        var authConfig = authenticationProvider.GetAuthConfig(DockerRegistry);

        // Then
        Assert.Equal(isApplicable, authenticationProvider.IsApplicable(DockerRegistry));
        Assert.Null(authConfig);
      }

      [Fact]
      public void ShouldGetAuthConfig()
      {
        // Given
        var credsStoreScriptName = Path.ChangeExtension("store", RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "bat" : "sh");
        var jsonDocument = "{\"credsStore\":\"" + credsStoreScriptName + "\"}";
        var jsonElement = JsonDocument.Parse(jsonDocument).RootElement;

        // When
        var authenticationProvider = new CredsStoreProvider(jsonElement, NullLogger.Instance);
        var authConfig = authenticationProvider.GetAuthConfig(DockerRegistry);

        // Then
        Assert.True(authenticationProvider.IsApplicable(DockerRegistry));
        Assert.NotNull(authConfig);
        Assert.Equal(DockerRegistry, authConfig.RegistryEndpoint);
        Assert.Equal("username", authConfig.Username);
        Assert.Equal("password", authConfig.Password);
      }
    }

    public sealed class CredsHelperProviderTest : SetEnvVarPath
    {
      [Theory]
      [InlineData("{}", false)]
      [InlineData("{\"credHelpers\":null}", false)]
      [InlineData("{\"credHelpers\":{}}", false)]
      [InlineData("{\"credHelpers\":{\"ghcr.io\":{}}}", false)]
      [InlineData("{\"credHelpers\":{\"" + DockerRegistry + "\":{}}}", true)]
      [InlineData("{\"credHelpers\":{\"" + DockerRegistry + "\":null}}", true)]
      [InlineData("{\"credHelpers\":{\"" + DockerRegistry + "\":\"\"}}", true)]
      [InlineData("{\"credHelpers\":{\"" + DockerRegistry + "\":\"script.sh\"}}", true)]
      public void ShouldGetNull(string jsonDocument, bool isApplicable)
      {
        // Given
        var jsonElement = JsonDocument.Parse(jsonDocument).RootElement;

        // When
        var authenticationProvider = new CredsHelperProvider(jsonElement, NullLogger.Instance);
        var authConfig = authenticationProvider.GetAuthConfig(DockerRegistry);

        // Then
        Assert.Equal(isApplicable, authenticationProvider.IsApplicable(DockerRegistry));
        Assert.Null(authConfig);
      }

      [Theory]
      [InlineData("password", "username", "password", null)]
      [InlineData("token", null, null, "identitytoken")]
      public void ShouldGetAuthConfig(string credHelperName, string expectedUsername, string expectedPassword, string expectedIdentityToken)
      {
        // Given
        var credHelpersScriptName = Path.ChangeExtension(credHelperName, RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "bat" : "sh");
        var jsonDocument = "{\"credHelpers\":{\"" + DockerRegistry + "\":\"" + credHelpersScriptName + "\"}}";
        var jsonElement = JsonDocument.Parse(jsonDocument).RootElement;

        // When
        var authenticationProvider = new CredsHelperProvider(jsonElement, NullLogger.Instance);
        var authConfig = authenticationProvider.GetAuthConfig(DockerRegistry);

        // Then
        Assert.True(authenticationProvider.IsApplicable(DockerRegistry));
        Assert.NotNull(authConfig);
        Assert.Equal(DockerRegistry, authConfig.RegistryEndpoint);
        Assert.Equal(expectedUsername, authConfig.Username);
        Assert.Equal(expectedPassword, authConfig.Password);
        Assert.Equal(expectedIdentityToken, authConfig.IdentityToken);
      }

      [Theory(SkipUnless = nameof(IsWindows), Skip = "Only Windows looks credential helpers up by their PATHEXT extension.")]
      [InlineData("password")]
      [InlineData("relative")]
      public void ShouldGetAuthConfigFromScriptConfiguredWithoutExtension(string credHelperName)
      {
        // Given
        var jsonDocument = "{\"credHelpers\":{\"" + DockerRegistry + "\":\"" + credHelperName + "\"}}";
        var jsonElement = JsonDocument.Parse(jsonDocument).RootElement;

        // When
        var authenticationProvider = new CredsHelperProvider(jsonElement, NullLogger.Instance);
        var authConfig = authenticationProvider.GetAuthConfig(DockerRegistry);

        // Then
        Assert.NotNull(authConfig);
        Assert.Equal("username", authConfig.Username);
        Assert.Equal("password", authConfig.Password);
      }

      public static bool IsWindows
      {
        get
        {
          return OperatingSystem.IsWindows();
        }
      }
    }

    public sealed class DockerCredentialProcessTest
    {
      [Theory]
      [InlineData("docker-credential-password", "", "docker-credential-password.bat")]
      [InlineData("docker-credential-relative", ".cmd", "docker-credential-relative.cmd")]
      [InlineData("docker-credential-password", ".cmd", null)]
      public void ShouldGetFilePath(string fileName, string envVarPathExt, string expectedFileName)
      {
        // Given
        var envVarPath = Path.Combine(Environment.CurrentDirectory, "Assets", "credHelpers");
        var expectedFilePath = expectedFileName == null ? fileName : Path.Combine(envVarPath, expectedFileName);

        // When
        var filePath = DockerCredentialProcess.GetFilePath(fileName, envVarPath, envVarPathExt);

        // Then
        Assert.Equal(expectedFilePath, filePath);
      }
    }

    public sealed class CredentialLookupOrderTest : SetEnvVarPath, IDisposable
    {
      private readonly string _dockerConfigDirectoryPath = Path.Combine(TestSession.TempDirectoryPath, Guid.NewGuid().ToString("D"));

      private readonly WarnLogger _warnLogger = new WarnLogger();

      public CredentialLookupOrderTest()
      {
        _ = Directory.CreateDirectory(_dockerConfigDirectoryPath);
      }

      public void Dispose()
      {
        Directory.Delete(_dockerConfigDirectoryPath, true);
      }

      [Fact]
      public void ShouldNotSearchRemainingProvidersAfterCredentialIsFound()
      {
        // Given
        var hostname = Guid.NewGuid().ToString("D");
        var credHelpersScriptName = Path.ChangeExtension("password", RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "bat" : "sh");

        // The invalid `auth` value logs a warning if the auths node is searched.
        var jsonDocument = "{\"credHelpers\":{\"" + hostname + "\":\"" + credHelpersScriptName + "\"},\"auths\":{\"" + hostname + "\":{\"auth\":\"Not_Base64_encoded\"}}}";
        File.WriteAllText(Path.Combine(_dockerConfigDirectoryPath, "config.json"), jsonDocument);

        ICustomConfiguration customConfiguration = new PropertiesFileConfiguration(new[] { "docker.config=" + _dockerConfigDirectoryPath });

        // When
        var authenticationProvider = new DockerRegistryAuthenticationProvider(new DockerConfig(customConfiguration), _warnLogger);
        var authConfig = authenticationProvider.GetAuthConfig(hostname);

        // Then
        Assert.NotNull(authConfig);
        Assert.Equal(hostname, authConfig.RegistryEndpoint);
        Assert.Equal("username", authConfig.Username);
        Assert.Equal("password", authConfig.Password);
        Assert.Empty(_warnLogger.LogMessages);
      }
    }

    public abstract class SetEnvVarPath
    {
      static SetEnvVarPath()
      {
        Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
          .Split(Path.PathSeparator)
          .Prepend(Path.Combine(Environment.CurrentDirectory, "Assets", "credHelpers"))
          .Prepend(Path.Combine(Environment.CurrentDirectory, "Assets", "credsStore"))
          .Distinct()));
      }
    }

    private sealed class Disposable : IDisposable
    {
      static Disposable()
      {
      }

      private Disposable()
      {
      }

      public static IDisposable Empty { get; }
        = new Disposable();

      public void Dispose()
      {
      }
    }

    private sealed class WarnLogger : ILogger
    {
      private readonly IList<Tuple<LogLevel, string>> _logMessages = new List<Tuple<LogLevel, string>>();

      public IEnumerable<Tuple<LogLevel, string>> LogMessages => _logMessages;

      public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
      {
        if (IsEnabled(logLevel))
        {
          _logMessages.Add(Tuple.Create(logLevel, formatter.Invoke(state, exception)));
        }
      }

      public bool IsEnabled(LogLevel logLevel)
      {
        return LogLevel.Warning.Equals(logLevel);
      }

      public IDisposable BeginScope<TState>(TState state)
      {
        return Disposable.Empty;
      }
    }
  }
}
