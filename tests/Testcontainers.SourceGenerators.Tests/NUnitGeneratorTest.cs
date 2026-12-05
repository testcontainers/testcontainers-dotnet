namespace Testcontainers.SourceGenerators.Tests;

public sealed class NUnitGeneratorTest
{
    [Fact]
    public void InstanceMemberStartsOncePerFixtureByDefault()
    {
        const string source = """
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public sealed partial class Test
                {
                    [Container]
                    private readonly IContainer _container = null;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        result.AssertSuccess();
        Assert.Equal(["NUnit.Framework.OneTimeSetUpAttribute", "NUnit.Framework.OneTimeTearDownAttribute"], result.GetMethodAttributes("Sample.Test", false));
        Assert.Contains("global::NUnit.Framework.TestContext.CurrentContext.CancellationToken", result.GeneratedSource);
    }

    [Theory]
    [InlineData("[assembly: NUnit.Framework.FixtureLifeCycle(NUnit.Framework.LifeCycle.InstancePerTestCase)]", "")]
    [InlineData("", "[NUnit.Framework.FixtureLifeCycle(NUnit.Framework.LifeCycle.InstancePerTestCase)]")]
    public void InstanceMemberStartsPerTestWithInstancePerTestCase(string assemblyAttribute, string classAttribute)
    {
        var source = $$"""
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            {{assemblyAttribute}}

            namespace Sample
            {
                {{classAttribute}}
                public sealed partial class Test
                {
                    [Container]
                    private readonly IContainer _container = null;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        result.AssertSuccess();
        Assert.Equal(["NUnit.Framework.SetUpAttribute", "NUnit.Framework.TearDownAttribute"], result.GetMethodAttributes("Sample.Test", false));
    }

    [Fact]
    public void StaticMemberStartsOncePerFixture()
    {
        const string source = """
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                [NUnit.Framework.FixtureLifeCycle(NUnit.Framework.LifeCycle.InstancePerTestCase)]
                public sealed partial class Test
                {
                    [Container]
                    private static readonly IContainer Container = null;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        result.AssertSuccess();
        Assert.Equal(["NUnit.Framework.OneTimeSetUpAttribute", "NUnit.Framework.OneTimeTearDownAttribute"], result.GetMethodAttributes("Sample.Test", true));
        Assert.Empty(result.GetMethodAttributes("Sample.Test", false));
    }

    [Fact]
    public void OwnSetUpMethodReportsDiagnostic()
    {
        const string source = """
            using DotNet.Testcontainers.Containers;
            using NUnit.Framework;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public sealed partial class Test
                {
                    [Container]
                    private readonly IContainer _container = null;

                    [OneTimeSetUp]
                    public void SeedDatabase()
                    {
                    }
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        var diagnostic = result.AssertDiagnostic("TCSG005");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("[OneTimeSetUp]", diagnostic.GetMessage());
    }

    [Fact]
    public void OwnSetUpMethodThatCallsHelpersCompiles()
    {
        const string source = """
            using System.Threading.Tasks;
            using DotNet.Testcontainers.Containers;
            using NUnit.Framework;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public sealed partial class Test
                {
                    [Container]
                    private readonly IContainer _container = null;

                    [OneTimeSetUp]
                    public async Task SeedDatabase()
                    {
                        await StartContainersAsync();
                    }

                    [OneTimeTearDown]
                    public async Task CleanUp()
                    {
                        await DisposeContainersAsync();
                    }
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        result.AssertSuccess();
        Assert.DoesNotContain("TestcontainersOneTimeSetUpAsync", result.GeneratedSource);
    }
}
