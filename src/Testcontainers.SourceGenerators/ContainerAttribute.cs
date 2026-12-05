namespace Testcontainers.SourceGenerators;

/// <summary>
/// Starts and disposes the container stored in the annotated field or
/// property together with the test class.
/// </summary>
/// <remarks>
/// The declaring class must be <c>partial</c>. A source generator adds the
/// setup and teardown methods of the referenced test framework (xUnit.net v2,
/// xUnit.net v3 or NUnit) to the class. A static member starts once for all
/// tests in the class. An instance member starts for every instance of the
/// test class that the test framework creates.
/// </remarks>
/// <example>
///   <code>
///   public sealed partial class RedisTest
///   {
///     [Container]
///     private readonly RedisContainer _redisContainer = new RedisBuilder("redis:7.0").Build();
///   }
///   </code>
/// </example>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
public sealed class ContainerAttribute : Attribute;
