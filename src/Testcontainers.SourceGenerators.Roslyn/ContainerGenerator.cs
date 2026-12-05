namespace Testcontainers.SourceGenerators;

/// <summary>
/// Generates the setup and teardown methods that start and dispose the
/// <c>[Container]</c> members of a partial test class.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ContainerGenerator : IIncrementalGenerator
{
    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var testClasses = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                TestClassParser.ContainerAttributeName,
                static (node, _) => node is VariableDeclaratorSyntax || node is PropertyDeclarationSyntax,
                static (attributeContext, ct) => TestClassParser.Parse(attributeContext, ct))
            .Where(static testClass => testClass != null)
            .Select(static (testClass, _) => testClass!);

        var testFramework = context.CompilationProvider
            .Select(static (compilation, _) => TestFramework.Detect(compilation));

        context.RegisterSourceOutput(testClasses.Combine(testFramework), static (sourceProductionContext, source) => Execute(sourceProductionContext, source.Left, source.Right));
    }

    private static void Execute(SourceProductionContext context, TestClassInfo testClass, TestFramework testFramework)
    {
        if (testClass.Errors.Count > 0)
        {
            foreach (var error in testClass.Errors)
            {
                context.ReportDiagnostic(error.ToDiagnostic());
            }

            return;
        }

        var source = SourceEmitter.Emit(testClass, testFramework, out var diagnostics);

        foreach (var diagnostic in diagnostics)
        {
            context.ReportDiagnostic(diagnostic);
        }

        context.AddSource(testClass.HintName, SourceText.From(source, Encoding.UTF8));
    }
}
