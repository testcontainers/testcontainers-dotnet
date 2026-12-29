namespace DotNet.Testcontainers.Configurations
{
  using System;
  using System.Collections.Generic;
  using System.Security.Cryptography;
  using System.Text.Json;
  using System.Text.Json.Serialization;
  using DotNet.Testcontainers.Builders;
  using DotNet.Testcontainers.Containers;
  using JetBrains.Annotations;
  using Microsoft.Extensions.Logging;

  /// <inheritdoc cref="IResourceConfiguration{TCreateResourceEntity}" />
  [PublicAPI]
  public class ResourceConfiguration<TCreateResourceEntity> : IResourceConfiguration<TCreateResourceEntity>
  {
    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceConfiguration{TCreateResourceEntity}" /> class.
    /// </summary>
    /// <param name="dockerEndpointAuthenticationConfiguration">The Docker endpoint authentication configuration.</param>
    /// <param name="labels">The test session id.</param>
    /// <param name="parameterModifiers">A list of low level modifications of the Docker.DotNet entity.</param>
    /// <param name="reuse">A value indicating whether to reuse an existing resource configuration or not.</param>
    /// <param name="reuseHashProvider">A function to override the reuse hash calculation, or <c>null</c> to use the default SHA-1-based implementation.</param>
    /// <param name="logger">The logger.</param>
    public ResourceConfiguration(
      IDockerEndpointAuthenticationConfiguration dockerEndpointAuthenticationConfiguration = null,
      IReadOnlyDictionary<string, string> labels = null,
      IReadOnlyList<Action<TCreateResourceEntity>> parameterModifiers = null,
      bool? reuse = null,
      Func<IResourceConfiguration<TCreateResourceEntity>, string> reuseHashProvider = null,
      ILogger logger = null)
    {
      SessionId = labels != null && labels.TryGetValue(ResourceReaper.ResourceReaperSessionLabel, out var resourceReaperSessionId) && Guid.TryParseExact(resourceReaperSessionId, "D", out var sessionId) ? sessionId : Guid.Empty;
      DockerEndpointAuthConfig = dockerEndpointAuthenticationConfiguration;
      Labels = labels;
      ParameterModifiers = parameterModifiers;
      Reuse = reuse;
      ReuseHashProvider = reuseHashProvider;
      Logger = logger;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceConfiguration{TCreateResourceEntity}" /> class.
    /// </summary>
    /// <param name="resourceConfiguration">The Docker resource configuration.</param>
    protected ResourceConfiguration(IResourceConfiguration<TCreateResourceEntity> resourceConfiguration)
      : this(new ResourceConfiguration<TCreateResourceEntity>(), resourceConfiguration)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceConfiguration{TCreateResourceEntity}" /> class.
    /// </summary>
    /// <param name="oldValue">The old Docker resource configuration.</param>
    /// <param name="newValue">The new Docker resource configuration.</param>
    protected ResourceConfiguration(IResourceConfiguration<TCreateResourceEntity> oldValue, IResourceConfiguration<TCreateResourceEntity> newValue)
      : this(
        dockerEndpointAuthenticationConfiguration: BuildConfiguration.Combine(oldValue.DockerEndpointAuthConfig, newValue.DockerEndpointAuthConfig),
        labels: BuildConfiguration.Combine(oldValue.Labels, newValue.Labels),
        parameterModifiers: BuildConfiguration.Combine(oldValue.ParameterModifiers, newValue.ParameterModifiers),
        reuse: (oldValue.Reuse.HasValue && oldValue.Reuse.Value) || (newValue.Reuse.HasValue && newValue.Reuse.Value),
        reuseHashProvider: BuildConfiguration.Combine(oldValue.ReuseHashProvider, newValue.ReuseHashProvider),
        logger: BuildConfiguration.Combine(oldValue.Logger, newValue.Logger))
    {
    }

    /// <inheritdoc />
    [JsonIgnore]
    public Guid SessionId { get; }

    /// <inheritdoc />
    [JsonIgnore]
    public IDockerEndpointAuthenticationConfiguration DockerEndpointAuthConfig { get; }

    /// <inheritdoc />
    [JsonConverter(typeof(JsonIgnoreRuntimeResourceLabels))]
    public IReadOnlyDictionary<string, string> Labels { get; }

    /// <inheritdoc />
    [JsonIgnore]
    public IReadOnlyList<Action<TCreateResourceEntity>> ParameterModifiers { get; }

    /// <inheritdoc />
    [JsonIgnore]
    public bool? Reuse { get; }

    /// <inheritdoc />
    [JsonIgnore]
    public Func<IResourceConfiguration<TCreateResourceEntity>, string> ReuseHashProvider { get; }

    /// <inheritdoc />
    [JsonIgnore]
    public ILogger Logger { get; }

    /// <inheritdoc />
    public virtual string GetReuseHash()
    {
      if (ReuseHashProvider != null)
      {
        return ReuseHashProvider(this);
      }

      // Modules derive their own configuration types, which the source
      // generator cannot cover. This check also lets the trimmer remove the
      // reflection-based serialization below.
      if (!JsonSerializer.IsReflectionEnabledByDefault)
      {
        throw new InvalidOperationException("Cannot calculate the reuse hash because reflection-based JSON serialization is disabled. Use WithReuse(_ => \"custom-hash\") instead.");
      }

      var jsonUtf8Bytes = JsonSerializer.SerializeToUtf8Bytes(this, GetType(), DefaultJsonSerializerOptions.Instance);

#if NET
      return Convert.ToBase64String(SHA1.HashData(jsonUtf8Bytes));
#else
      using (var sha1 = SHA1.Create())
      {
        return Convert.ToBase64String(sha1.ComputeHash(jsonUtf8Bytes));
      }
#endif
    }
  }
}
