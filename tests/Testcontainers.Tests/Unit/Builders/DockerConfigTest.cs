namespace DotNet.Testcontainers.Tests.Unit
{
  using System;
  using System.IO;
  using System.Runtime.CompilerServices;
  using System.Security.Cryptography;
  using System.Text;
  using DotNet.Testcontainers.Builders;
  using DotNet.Testcontainers.Commons;
  using DotNet.Testcontainers.Configurations;
  using JetBrains.Annotations;
  using Xunit;

  public static class DockerConfigTests
  {
    public sealed class DockerContextConfigurationTests
    {
      [SkipIfDockerCliEnvironmentIsSet]
      public void ReturnsActiveEndpointWhenDockerContextIsEmpty()
      {
        // Given
        ICustomConfiguration customConfiguration = new PropertiesFileConfiguration(new[] { "docker.context=" });
        var dockerConfig = new DockerConfig(customConfiguration);

        // When
        var currentEndpoint = dockerConfig.GetCurrentEndpoint();

        // Then
        Assert.Equal(DockerCli.GetCurrentEndpoint(), currentEndpoint);
      }

      [SkipIfDockerCliEnvironmentIsSet]
      public void ReturnsDefaultEndpointWhenDockerContextIsDefault()
      {
        // Given
        ICustomConfiguration customConfiguration = new PropertiesFileConfiguration(new[] { "docker.context=default" });
        var dockerConfig = new DockerConfig(customConfiguration);

        // When
        var currentEndpoint = dockerConfig.GetCurrentEndpoint();

        // Then
        Assert.Equal(DockerCli.GetCurrentEndpoint("default"), currentEndpoint);
      }

      [Fact]
      public void ReturnsConfiguredEndpointWhenDockerContextIsCustomFromPropertiesFile()
      {
        // Given
        using var context = new ConfigMetaFile("custom", new Uri("tcp://127.0.0.1:2375/"));

        ICustomConfiguration customConfiguration = new PropertiesFileConfiguration(new[] { "docker.context=custom", $"docker.config={context.DockerConfigDirectoryPath}" });
        var dockerConfig = new DockerConfig(customConfiguration);

        // When
        var currentEndpoint = dockerConfig.GetCurrentEndpoint();

        // Then
        Assert.Equal(new Uri("tcp://127.0.0.1:2375/"), currentEndpoint);
      }

      [Fact]
      public void ReturnsConfiguredEndpointWhenDockerContextIsCustomFromConfigFile()
      {
        // Given
        using var context = new ConfigMetaFile("custom", new Uri("tcp://127.0.0.1:2375/"));

        // This test reads the current context JSON node from the Docker config file.
        ICustomConfiguration customConfiguration = new PropertiesFileConfiguration(new[] { $"docker.config={context.DockerConfigDirectoryPath}" });
        var dockerConfig = new DockerConfig(customConfiguration);

        // When
        var currentEndpoint = dockerConfig.GetCurrentEndpoint();

        // Then
        Assert.Equal(new Uri("tcp://127.0.0.1:2375/"), currentEndpoint);
      }

      [SkipIfHostOrContextIsSet]
      public void ReturnsActiveEndpointWhenDockerContextIsUnset()
      {
        var currentEndpoint = new DockerConfig().GetCurrentEndpoint();
        Assert.Equal(DockerCli.GetCurrentEndpoint(), currentEndpoint);
      }

      [Fact]
      public void ThrowsWhenDockerContextNotFound()
      {
        // Given
        ICustomConfiguration customConfiguration = new PropertiesFileConfiguration(new[] { "docker.context=missing" });
        var dockerConfig = new DockerConfig(customConfiguration);

        // When
        var exception = Assert.Throws<DockerConfigurationException>(() => dockerConfig.GetCurrentEndpoint());

        // Then
        Assert.Equal("The Docker context 'missing' does not exist.", exception.Message);
        Assert.IsType<DirectoryNotFoundException>(exception.InnerException);
      }

      [Fact]
      public void ThrowsWhenDockerHostNotFound()
      {
        // Given
        using var context = new ConfigMetaFile("custom", null);

        ICustomConfiguration customConfiguration = new PropertiesFileConfiguration(new[] { "docker.context=custom", $"docker.config={context.DockerConfigDirectoryPath}" });
        var dockerConfig = new DockerConfig(customConfiguration);

        // When
        var exception = Assert.Throws<DockerConfigurationException>(() => dockerConfig.GetCurrentEndpoint());

        // Then
        Assert.StartsWith("The Docker host is null or empty in ", exception.Message);
        Assert.Contains(context.DockerConfigDirectoryPath, exception.Message);
        Assert.EndsWith(" (JSONPath: Endpoints.docker.Host).", exception.Message);
        Assert.Null(exception.InnerException);
      }
    }

    public sealed class DockerHostConfigurationTests
    {
      [SkipIfDockerCliEnvironmentIsSet]
      public void ReturnsActiveEndpointWhenDockerHostIsEmpty()
      {
        // Given
        ICustomConfiguration customConfiguration = new PropertiesFileConfiguration(new[] { "docker.host=" });
        var dockerConfig = new DockerConfig(customConfiguration);

        // When
        var currentEndpoint = dockerConfig.GetCurrentEndpoint();

        // Then
        Assert.Equal(DockerCli.GetCurrentEndpoint(), currentEndpoint);
      }

      [Fact]
      public void ReturnsConfiguredEndpointWhenDockerHostIsSet()
      {
        // Given
        using var context = new ConfigMetaFile("custom", null);

        ICustomConfiguration customConfiguration = new PropertiesFileConfiguration(new[] { "docker.host=tcp://127.0.0.1:2375/", $"docker.config={context.DockerConfigDirectoryPath}" });
        var dockerConfig = new DockerConfig(customConfiguration);

        // When
        var currentEndpoint = dockerConfig.GetCurrentEndpoint();

        // Then
        Assert.Equal(new Uri("tcp://127.0.0.1:2375/"), currentEndpoint);
      }
    }

    private sealed class SkipIfHostOrContextIsSet : FactAttribute
    {
      public SkipIfHostOrContextIsSet(
        [CallerFilePath] [CanBeNull] string sourceFilePath = null,
        [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
      {
        const string reason = "The Docker CLI doesn't know about ~/.testcontainers.properties file.";
        var dockerHost = PropertiesFileConfiguration.Instance.GetDockerHost();
        var dockerContext = PropertiesFileConfiguration.Instance.GetDockerContext();

        if (dockerHost != null || dockerContext != null)
        {
          Skip = reason;
        }
      }
    }

    private sealed class SkipIfDockerCliEnvironmentIsSet : FactAttribute
    {
      public SkipIfDockerCliEnvironmentIsSet(
        [CallerFilePath] [CanBeNull] string sourceFilePath = null,
        [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
      {
        const string reason = "The Docker CLI uses the DOCKER_HOST and DOCKER_CONTEXT environment variables, which the configuration under test ignores.";
        var dockerHost = EnvironmentConfiguration.Instance.GetDockerHost();
        var dockerContext = EnvironmentConfiguration.Instance.GetDockerContext();

        if (dockerHost != null || dockerContext != null)
        {
          Skip = reason;
        }
      }
    }

    private sealed class ConfigMetaFile : IDisposable
    {
      private const string ConfigFileJson = "{{\"currentContext\":\"{0}\"}}";

      private const string MetaFileJson = "{{\"Name\":\"{0}\",\"Metadata\":{{}},\"Endpoints\":{{\"docker\":{{\"Host\":\"{1}\",\"SkipTLSVerify\":false}}}}}}";

      public ConfigMetaFile(string context, Uri endpoint, [CallerMemberName] string caller = "")
      {
        DockerConfigDirectoryPath = Path.Combine(TestSession.TempDirectoryPath, caller);
        var dockerContextHash = Convert.ToHexString(SHA256.HashData(Encoding.Default.GetBytes(context))).ToLowerInvariant();
        var dockerContextMetaDirectoryPath = Path.Combine(DockerConfigDirectoryPath, "contexts", "meta", dockerContextHash);
        _ = Directory.CreateDirectory(dockerContextMetaDirectoryPath);
        File.WriteAllText(Path.Combine(DockerConfigDirectoryPath, "config.json"), string.Format(ConfigFileJson, context));
        File.WriteAllText(Path.Combine(dockerContextMetaDirectoryPath, "meta.json"), endpoint == null ?  "{}" : string.Format(MetaFileJson, context, endpoint.AbsoluteUri));
      }

      public string DockerConfigDirectoryPath { get; }

      public void Dispose()
      {
        Directory.Delete(DockerConfigDirectoryPath, true);
      }
    }
  }
}
