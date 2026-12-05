namespace Testcontainers.SourceGenerators.Tests;

public sealed class XunitGeneratorTest
{
    private const string InstanceMember = """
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

    private const string StaticMember = """
        using DotNet.Testcontainers.Containers;
        using Testcontainers.SourceGenerators;

        namespace Sample
        {
            public sealed partial class Test
            {
                [Container]
                private static readonly IContainer Container = null;
            }
        }
        """;

    [Theory]
    [InlineData(GeneratorRunner.XunitV2)]
    [InlineData(GeneratorRunner.XunitV3)]
    public void InstanceMemberImplementsAsyncLifetime(string testFramework)
    {
        var result = GeneratorRunner.Run(InstanceMember, testFramework);

        result.AssertSuccess();
        Assert.Contains("Xunit.IAsyncLifetime", result.GetInterfaces("Sample.Test"));
    }

    [Fact]
    public void XunitV3UsesTestCancellationToken()
    {
        var result = GeneratorRunner.Run(InstanceMember, GeneratorRunner.XunitV3);

        result.AssertSuccess();
        Assert.Contains("global::Xunit.TestContext.Current.CancellationToken", result.GeneratedSource);
    }

    [Theory]
    [InlineData(GeneratorRunner.XunitV2)]
    [InlineData(GeneratorRunner.XunitV3)]
    public void StaticMemberUsesClassFixture(string testFramework)
    {
        var result = GeneratorRunner.Run(StaticMember, testFramework);

        result.AssertSuccess();
        Assert.Equal(["Xunit.IClassFixture<Sample.Test.StaticContainerFixture>"], result.GetInterfaces("Sample.Test"));
        Assert.Contains("Xunit.IAsyncLifetime", result.GetInterfaces("Sample.Test+StaticContainerFixture"));
    }

    [Fact]
    public void NestedGenericTypeWithoutNamespaceCompiles()
    {
        const string source = """
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            public static partial class Outer
            {
                public sealed partial class Test<T>
                {
                    [Container]
                    private readonly IContainer _container = null;

                    [Container]
                    private static IContainer Container { get; } = null;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.XunitV3);

        result.AssertSuccess();
        Assert.Contains("Xunit.IAsyncLifetime", result.GetInterfaces("Outer+Test`1"));
    }

    [Fact]
    public void TypesWithSimilarNamesGetDistinctHintNames()
    {
        const string source = """
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            namespace @class
            {
                public sealed partial class Test<T>
                {
                    [Container]
                    private readonly IContainer _container = null;
                }

                public sealed partial class Test_1
                {
                    [Container]
                    private readonly IContainer _container = null;
                }

                public sealed partial class Outer
                {
                    public sealed partial class Test
                    {
                        [Container]
                        private readonly IContainer _container = null;
                    }
                }

                public sealed partial class Outer_Test
                {
                    [Container]
                    private readonly IContainer _container = null;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.XunitV3);

        result.AssertSuccess();
        Assert.Equal(["class.Outer+Test.Containers.g.cs", "class.Outer_Test.Containers.g.cs", "class.Test_1.Containers.g.cs", "class.Test`1.Containers.g.cs"], result.HintNames.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ExistingAsyncLifetimeReportsDiagnostic()
    {
        const string source = """
            using System.Threading.Tasks;
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;
            using Xunit;

            namespace Sample
            {
                public sealed partial class Test : IAsyncLifetime
                {
                    [Container]
                    private readonly IContainer _container = null;

                    public Task InitializeAsync() => Task.CompletedTask;

                    public Task DisposeAsync() => Task.CompletedTask;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.XunitV2);

        var diagnostic = result.AssertDiagnostic("TCSG004");
        Assert.Contains("'Xunit.IAsyncLifetime'", diagnostic.GetMessage());
    }

    [Fact]
    public void ExistingAsyncLifetimeThatCallsHelpersCompiles()
    {
        const string source = """
            using System.Threading.Tasks;
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;
            using Xunit;

            namespace Sample
            {
                public sealed partial class Test : IAsyncLifetime
                {
                    [Container]
                    private readonly IContainer _container = null;

                    public async Task InitializeAsync()
                    {
                        await StartContainersAsync();
                    }

                    public async Task DisposeAsync()
                    {
                        await DisposeContainersAsync();
                    }
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.XunitV2);

        result.AssertSuccess();
    }

    [Fact]
    public void XunitV3ExistingAsyncLifetimeThatCallsHelpersCompiles()
    {
        const string source = """
            using System.Threading.Tasks;
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;
            using Xunit;

            namespace Sample
            {
                public sealed partial class Test : IAsyncLifetime
                {
                    [Container]
                    private readonly IContainer _container = null;

                    public async ValueTask InitializeAsync()
                    {
                        await StartContainersAsync(TestContext.Current.CancellationToken);
                    }

                    public async ValueTask DisposeAsync()
                    {
                        await DisposeContainersAsync();
                    }
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.XunitV3);

        result.AssertSuccess();
        Assert.DoesNotContain("global::Xunit.IAsyncLifetime.InitializeAsync", result.GeneratedSource);
    }

    [Fact]
    public void XunitV3ExistingAsyncDisposableReportsDiagnostic()
    {
        const string source = """
            using System;
            using System.Threading.Tasks;
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public sealed partial class Test : IAsyncDisposable
                {
                    [Container]
                    private readonly IContainer _container = null;

                    public ValueTask DisposeAsync() => default(ValueTask);
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.XunitV3);

        var diagnostic = result.AssertDiagnostic("TCSG004");
        Assert.Contains("'System.IAsyncDisposable'", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData(GeneratorRunner.XunitV2, false)]
    [InlineData(GeneratorRunner.XunitV3, true)]
    public void ExistingDisposableIsDisposedAfterContainers(string testFramework, bool callsDispose)
    {
        const string source = """
            using System;
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public sealed partial class Test : IDisposable
                {
                    [Container]
                    private readonly IContainer _container = null;

                    public void Dispose()
                    {
                    }
                }
            }
            """;

        var result = GeneratorRunner.Run(source, testFramework);

        result.AssertSuccess();
        Assert.Contains("Xunit.IAsyncLifetime", result.GetInterfaces("Sample.Test"));
        Assert.Equal(callsDispose, result.GeneratedSource.Contains("((global::System.IDisposable)this).Dispose();", StringComparison.Ordinal));
    }

    [Fact]
    public void BaseTypeWithContainersReportsDiagnostic()
    {
        const string source = """
            using DotNet.Testcontainers.Containers;
            using Testcontainers.SourceGenerators;

            namespace Sample
            {
                public abstract partial class TestBase
                {
                    [Container]
                    private readonly IContainer _baseContainer = null;
                }

                public sealed partial class Test : TestBase
                {
                    [Container]
                    private readonly IContainer _container = null;
                }
            }
            """;

        var result = GeneratorRunner.Run(source, GeneratorRunner.XunitV3);

        var diagnostic = result.AssertDiagnostic("TCSG004");
        Assert.Contains("'Sample.TestBase'", diagnostic.GetMessage());
    }
}
