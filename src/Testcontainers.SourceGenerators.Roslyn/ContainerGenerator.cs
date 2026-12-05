namespace Testcontainers.SourceGenerators;

/// <summary>
/// Generates the setup and teardown methods that start and dispose the
/// <c>[Container]</c> members of a partial test class.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ContainerGenerator : IIncrementalGenerator
{
    private const string TestFrameworkStep = "TestFramework";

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

        // A test class inherits the generated setup and teardown methods of
        // its base types, even if it declares no [Container] members itself.
        var derivedTypeErrors = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax { BaseList: not null } || node is RecordDeclarationSyntax { BaseList: not null },
                static (syntaxContext, ct) => TestClassParser.ParseDerivedType(syntaxContext, ct))
            .Where(static errors => errors.Count > 0);

        var testFramework = context.CompilationProvider
            .WithComparer(TestFramework.ReferencesComparer)
            .Select(static (compilation, _) => TestFramework.Detect(compilation))
            .WithTrackingName(TestFrameworkStep);

        context.RegisterSourceOutput(testClasses.Combine(testFramework), static (sourceProductionContext, source) => Execute(sourceProductionContext, source.Left, source.Right));

        context.RegisterSourceOutput(derivedTypeErrors, static (sourceProductionContext, errors) => Report(sourceProductionContext, errors));
    }

    private static void Execute(SourceProductionContext context, TestClassInfo testClass, TestFramework testFramework)
    {
        if (testClass.Errors.Count > 0)
        {
            Report(context, testClass.Errors);
            return;
        }

        var source = SourceEmitter.Emit(testClass, testFramework, out var diagnostics);

        foreach (var diagnostic in diagnostics)
        {
            context.ReportDiagnostic(diagnostic);
        }

        context.AddSource(testClass.HintName, SourceText.From(source, Encoding.UTF8));
    }

    private static void Report(SourceProductionContext context, IEnumerable<DiagnosticInfo> errors)
    {
        foreach (var error in errors)
        {
            context.ReportDiagnostic(error.ToDiagnostic());
        }
    }
}
