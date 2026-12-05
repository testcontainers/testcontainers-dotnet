namespace Testcontainers.SourceGenerators.Tests;

public sealed class DiagnosticTest
{
    [Fact]
    public void TypeNotPartialReportsDiagnostic()
    {
        const string source = """
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public sealed class Test
                {
                    [Container]
                    private readonly IContainer _container = null;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.XunitV3);

        result.AssertDiagnostic("TCSG001");
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void ContainingTypeNotPartialReportsDiagnostic()
    {
        const string source = """
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public static class Outer
                {
                    public sealed partial class Test
                    {
                        [Container]
                        private readonly IContainer _container = null;
                    }
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.XunitV3);

        var diagnostic = result.AssertDiagnostic("TCSG001");
        Assert.Contains("'Sample.Outer'", diagnostic.GetMessage());
    }

    [Fact]
    public void MemberTypeNotContainerReportsDiagnostic()
    {
        const string source = """
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public sealed partial class Test
                {
                    [Container]
                    private readonly string _container = null;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.XunitV3);

        result.AssertDiagnostic("TCSG002");
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void StaticMemberInAbstractTypeReportsDiagnostic()
    {
        const string source = """
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public abstract partial class TestBase
                {
                    [Container]
                    private static readonly IContainer Container = null;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.NUnit);

        result.AssertDiagnostic("TCSG003");
        Assert.Empty(result.GeneratedSources);
    }

    [Theory]
    [InlineData(GeneratorRunner.XunitV3)]
    [InlineData(GeneratorRunner.NUnit)]
    public void StaticMemberInDerivedTypeReportsDiagnostic(string testFramework)
    {
        const string source = """
            using System;
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public partial class TestBase
                {
                    [Container]
                    private static readonly IContainer Container = null;
                }

                public abstract class Middle : TestBase
                {
                }

                public sealed partial class Test : Middle
                {
                }

                public sealed partial class Test : IDisposable
                {
                    public void Dispose()
                    {
                    }
                }
            }
            """;

        var result = GeneratorRunner.Run(source, testFramework);

        var diagnostic = result.AssertDiagnostic("TCSG003");
        Assert.Contains("'Sample.TestBase' because the derived test class 'Sample.Test'", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("no supported test framework", new string[0])]
    [InlineData("more than one supported test framework", new[] { GeneratorRunner.XunitV3, GeneratorRunner.NUnit })]
    public void NoSingleTestFrameworkReportsDiagnostic(string reason, string[] testFrameworks)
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

        var result = GeneratorRunner.Run(source, testFrameworks);

        var diagnostic = result.AssertDiagnostic("TCSG006");
        Assert.Contains(reason, diagnostic.GetMessage());
        Assert.Contains("StartContainersAsync", result.GeneratedSource);
    }
}
