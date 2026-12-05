namespace Testcontainers.SourceGenerators.Tests;

public sealed class IncrementalTest
{
    [Fact]
    public void EditDoesNotDetectTestFrameworkAgain()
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

        var compilation = GeneratorRunner.CreateCompilation(source, GeneratorRunner.XunitV3);
        var syntaxTree = compilation.SyntaxTrees.Single();
        var editedSyntaxTree = syntaxTree.WithChangedText(syntaxTree.GetText().Replace(0, 0, "// Edit" + Environment.NewLine));

        var driver = GeneratorRunner.CreateDriver()
            .RunGenerators(compilation)
            .RunGenerators(compilation.ReplaceSyntaxTree(syntaxTree, editedSyntaxTree));

        var step = Assert.Single(driver.GetRunResult().Results.Single().TrackedSteps["TestFramework"]);
        Assert.Equal(IncrementalStepRunReason.Cached, Assert.Single(step.Outputs).Reason);
    }
}
