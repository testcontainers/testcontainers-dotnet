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

    [Theory]
    [InlineData("[TestFixture(\"a\")] [TestFixture(\"b\")]")]
    [InlineData("[TestFixtureSource(\"Arguments\")]")]
    public void StaticMemberInParameterizedFixtureReportsDiagnostic(string fixtureAttributes)
    {
        var source = $$"""
            using DotNet.Testcontainers.Containers;
            using NUnit.Framework;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                {{fixtureAttributes}}
                public sealed partial class Test
                {
                    public static readonly object[] Arguments = { "a", "b" };

                    [Container]
                    private static readonly IContainer Container = null;

                    public Test(string argument)
                    {
                    }
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        result.AssertDiagnostic("TCSG007");
        Assert.Empty(result.GeneratedSources);
    }

    [Theory]
    [InlineData("[TestFixture(\"a\")]", "Test")]
    [InlineData("[TestFixture(typeof(int))] [TestFixture(typeof(string))]", "Test<T>")]
    public void StaticMemberInSingleOrGenericFixtureCompiles(string fixtureAttributes, string typeName)
    {
        var source = $$"""
            using DotNet.Testcontainers.Containers;
            using NUnit.Framework;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                {{fixtureAttributes}}
                public sealed partial class {{typeName}}
                {
                    [Container]
                    private static readonly IContainer Container = null;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        result.AssertSuccess();
    }

    [Theory]
    [InlineData("", "[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]", "InstancePerTestCase")]
    [InlineData("[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]", "[FixtureLifeCycle(LifeCycle.SingleInstance)]", "SingleInstance")]
    public void DerivedFixtureWithOtherLifeCycleReportsDiagnostic(string baseAttribute, string derivedAttribute, string lifeCycle)
    {
        var source = $$"""
            using DotNet.Testcontainers.Containers;
            using NUnit.Framework;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                {{baseAttribute}}
                public abstract partial class TestBase
                {
                    [Container]
                    private readonly IContainer _container = null;
                }

                {{derivedAttribute}}
                public sealed class Test : TestBase
                {
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        var diagnostic = result.AssertDiagnostic("TCSG008");
        Assert.Contains($"'Sample.Test' uses LifeCycle.{lifeCycle}, but its base type 'Sample.TestBase'", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("[assembly: NUnit.Framework.FixtureLifeCycle(NUnit.Framework.LifeCycle.InstancePerTestCase)]", "")]
    [InlineData("", "[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]")]
    public void DerivedFixtureWithSameLifeCycleCompiles(string assemblyAttribute, string baseAttribute)
    {
        var source = $$"""
            using DotNet.Testcontainers.Containers;
            using NUnit.Framework;
            using Testcontainers.SourceGenerators;

            {{assemblyAttribute}}

            namespace Sample
            {
                {{baseAttribute}}
                public abstract partial class TestBase
                {
                    [Container]
                    private readonly IContainer _container = null;
                }

                public sealed class Test : TestBase
                {
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        result.AssertSuccess();
        Assert.Equal(["NUnit.Framework.SetUpAttribute", "NUnit.Framework.TearDownAttribute"], result.GetMethodAttributes("Sample.TestBase", false));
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

    [Fact]
    public void StaticHelpersCalledOnTypeCompile()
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
                    private static readonly IContainer Container = null;

                    [OneTimeSetUp]
                    public static Task SeedDatabase() => Test.StartStaticContainersAsync();

                    [OneTimeTearDown]
                    public static Task CleanUp() => global::Sample.Test.DisposeStaticContainersAsync().AsTask();
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        result.AssertSuccess();
        Assert.DoesNotContain("TestcontainersStaticOneTimeSetUpAsync", result.GeneratedSource);
    }

    [Fact]
    public void HelpersCalledByNestedTypeOrOtherInstanceDoNotCount()
    {
        const string source = """
            using System.Threading.Tasks;
            using DotNet.Testcontainers.Containers;
            using NUnit.Framework;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public sealed partial class Outer
                {
                    [Container]
                    private readonly IContainer _container = null;

                    private readonly Outer _other = null;

                    public Task StartOther() => _other.StartContainersAsync();

                    public Task DisposeOther() => _other.DisposeContainersAsync().AsTask();

                    public sealed partial class Inner
                    {
                        [Container]
                        private readonly IContainer _container = null;

                        [OneTimeSetUp]
                        public Task SetUp() => StartContainersAsync();

                        [OneTimeTearDown]
                        public Task TearDown() => DisposeContainersAsync().AsTask();
                    }
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        result.AssertSuccess();
        Assert.Equal(["NUnit.Framework.OneTimeSetUpAttribute", "NUnit.Framework.OneTimeTearDownAttribute"], result.GetMethodAttributes("Sample.Outer", false));
    }
}
