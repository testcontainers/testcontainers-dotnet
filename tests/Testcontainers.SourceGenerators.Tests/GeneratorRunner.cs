namespace Testcontainers.SourceGenerators.Tests;

/// <summary>
/// Runs the source generator against sample code and compiles the result.
/// </summary>
/// <remarks>
/// The test framework stubs compile into assemblies named like the real ones,
/// because the generator tells xUnit.net v2 and v3 apart by assembly name. The
/// sample code compiles with C# 7.3, the oldest language version that the
/// generated code supports.
/// </remarks>
internal static class GeneratorRunner
{
    public const string XunitV2 = """
        namespace Xunit
        {
            public interface IAsyncLifetime
            {
                System.Threading.Tasks.Task InitializeAsync();

                System.Threading.Tasks.Task DisposeAsync();
            }

            public interface IClassFixture<TFixture> where TFixture : class
            {
            }
        }
        """;

    public const string XunitV3 = """
        namespace Xunit
        {
            public interface IAsyncLifetime : System.IAsyncDisposable
            {
                System.Threading.Tasks.ValueTask InitializeAsync();
            }

            public interface IClassFixture<TFixture> where TFixture : class
            {
            }

            public interface ITestContext
            {
                System.Threading.CancellationToken CancellationToken { get; }
            }

            public static class TestContext
            {
                public static ITestContext Current => null;
            }
        }
        """;

    public const string NUnit = """
        namespace NUnit.Framework
        {
            using System;

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class OneTimeSetUpAttribute : Attribute
            {
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class OneTimeTearDownAttribute : Attribute
            {
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class SetUpAttribute : Attribute
            {
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class TearDownAttribute : Attribute
            {
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class TestAttribute : Attribute
            {
            }

            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            public sealed class TestFixtureAttribute : Attribute
            {
                public TestFixtureAttribute(params object[] arguments)
                {
                }
            }

            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            public sealed class TestFixtureSourceAttribute : Attribute
            {
                public TestFixtureSourceAttribute(string sourceName)
                {
                }
            }

            public enum LifeCycle
            {
                SingleInstance,
                InstancePerTestCase,
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Assembly)]
            public sealed class FixtureLifeCycleAttribute : Attribute
            {
                public FixtureLifeCycleAttribute(LifeCycle lifeCycle)
                {
                }
            }

            public class TestContext
            {
                public static TestContext CurrentContext => null;

                public System.Threading.CancellationToken CancellationToken => default;
            }
        }
        """;

    private static readonly CSharpParseOptions ParseOptions = new CSharpParseOptions(LanguageVersion.CSharp7_3);

    private static readonly ImmutableArray<MetadataReference> References = GetReferences();

    private static readonly Dictionary<string, string> AssemblyNames = new Dictionary<string, string>
    {
        { XunitV2, "xunit.core" },
        { XunitV3, "xunit.v3.core" },
        { NUnit, "nunit.framework" },
    };

    public static GeneratorResult Run(string source, params string[] testFrameworks)
    {
        var driver = CreateDriver()
            .RunGeneratorsAndUpdateCompilation(CreateCompilation(source, testFrameworks), out var outputCompilation, out var generatorDiagnostics);

        var generatedSources = driver.GetRunResult().Results
            .SelectMany(result => result.GeneratedSources)
            .ToList();

        var compilationErrors = outputCompilation.GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToList();

        return new GeneratorResult(
            outputCompilation,
            generatorDiagnostics,
            compilationErrors,
            generatedSources.Select(generatedSource => generatedSource.SourceText.ToString()).ToList(),
            generatedSources.Select(generatedSource => generatedSource.HintName).ToList());
    }

    public static Compilation CreateCompilation(string source, params string[] testFrameworks)
    {
        var frameworkReferences = testFrameworks
            .Select(testFramework => CSharpCompilation.Create(AssemblyNames[testFramework], [CSharpSyntaxTree.ParseText(testFramework)], References, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)))
            .Select(compilation => compilation.ToMetadataReference());

        return CSharpCompilation.Create(
            "Sample",
            [CSharpSyntaxTree.ParseText(source, ParseOptions)],
            References.Concat(frameworkReferences),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    public static GeneratorDriver CreateDriver()
    {
        return CSharpGeneratorDriver.Create([new ContainerGenerator().AsSourceGenerator()], parseOptions: ParseOptions, driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
    }

    private static ImmutableArray<MetadataReference> GetReferences()
    {
        // Only the shared framework assemblies, because the test host's own
        // dependencies include xUnit.net, which the generator would detect.
        var runtimeDirectoryPath = Path.GetDirectoryName(typeof(object).Assembly.Location)!;

        var runtimeAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(filePath => runtimeDirectoryPath.Equals(Path.GetDirectoryName(filePath), StringComparison.OrdinalIgnoreCase));

        var testcontainersAssemblies = new[]
        {
            typeof(ContainerAttribute).Assembly.Location,
            typeof(IContainer).Assembly.Location,
            typeof(Microsoft.Extensions.Logging.ILogger).Assembly.Location,
            typeof(Docker.DotNet.DockerClient).Assembly.Location,
        };

        return runtimeAssemblies
            .Concat(testcontainersAssemblies)
            .Select(filePath => (MetadataReference)MetadataReference.CreateFromFile(filePath))
            .ToImmutableArray();
    }
}

internal sealed record GeneratorResult(
    Compilation Compilation,
    ImmutableArray<Diagnostic> GeneratorDiagnostics,
    IReadOnlyList<Diagnostic> CompilationErrors,
    IReadOnlyList<string> GeneratedSources,
    IReadOnlyList<string> HintNames)
{
    public string GeneratedSource => Assert.Single(GeneratedSources);

    public void AssertSuccess()
    {
        Assert.True(GeneratorDiagnostics.IsEmpty, string.Join(Environment.NewLine, GeneratorDiagnostics));
        Assert.True(CompilationErrors.Count == 0, string.Join(Environment.NewLine, CompilationErrors) + Environment.NewLine + string.Join(Environment.NewLine, GeneratedSources));
    }

    public Diagnostic AssertDiagnostic(string id)
    {
        Assert.True(CompilationErrors.Count == 0, string.Join(Environment.NewLine, CompilationErrors));
        return Assert.Single(GeneratorDiagnostics, diagnostic => id.Equals(diagnostic.Id, StringComparison.Ordinal));
    }

    public INamedTypeSymbol GetType(string metadataName)
    {
        var type = Compilation.GetTypeByMetadataName(metadataName);
        Assert.NotNull(type);
        return type;
    }

    public IReadOnlyList<string> GetInterfaces(string metadataName)
    {
        return GetType(metadataName).AllInterfaces.Select(@interface => @interface.ToDisplayString()).ToList();
    }

    public IReadOnlyList<string> GetMethodAttributes(string metadataName, bool isStatic)
    {
        return GetType(metadataName).GetMembers()
            .OfType<IMethodSymbol>()
            .Where(method => method.IsStatic == isStatic)
            .SelectMany(method => method.GetAttributes())
            .Select(attribute => attribute.AttributeClass!.ToDisplayString())
            .Where(name => name.StartsWith("NUnit.Framework.", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
    }
}
