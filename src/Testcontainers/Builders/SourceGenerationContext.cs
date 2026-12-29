namespace DotNet.Testcontainers.Builders
{
  using System.Collections.Generic;
  using System.Text.Json;
  using System.Text.Json.Serialization;

  [JsonSerializable(typeof(IEnumerable<string>))]
  [JsonSerializable(typeof(IDictionary<string, object>))]
  [JsonSerializable(typeof(IReadOnlyDictionary<string, string>))]
  [JsonSerializable(typeof(JsonElement))]
  [JsonSerializable(typeof(DockerConfig.DockerContextMeta))]
  internal partial class SourceGenerationContext : JsonSerializerContext;
}
