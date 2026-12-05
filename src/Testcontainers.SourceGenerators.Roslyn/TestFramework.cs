namespace Testcontainers.SourceGenerators;

internal enum TestFrameworkKind
{
    None,
    Ambiguous,
    XunitV2,
    XunitV3,
    NUnit,
}

/// <summary>
/// The test framework that the compilation references.
/// </summary>
/// <param name="Kind">The detected test framework.</param>
/// <param name="HasNUnitCancellationToken">Whether NUnit's TestContext provides a cancellation token (NUnit 4 and later).</param>
internal sealed record TestFramework(TestFrameworkKind Kind, bool HasNUnitCancellationToken)
{
    /// <summary>
    /// A comparer that compares compilations by their references,
    /// because the detected test framework depends on nothing else.
    /// The generator then detects the test framework again only if
    /// the references change, not on every edit.
    /// </summary>
    public static readonly IEqualityComparer<Compilation> ReferencesComparer = new CompilationReferencesComparer();

    public static TestFramework Detect(Compilation compilation)
    {
        var kinds = new HashSet<TestFrameworkKind>();

        // xUnit.net v2 declares IAsyncLifetime in xunit.core, xUnit.net v3 in
        // xunit.v3.core. Both use the same namespace.
        foreach (var asyncLifetime in GetReferencedPublicTypes(compilation, "Xunit.IAsyncLifetime"))
        {
            kinds.Add("xunit.v3.core".Equals(asyncLifetime.ContainingAssembly.Name, StringComparison.OrdinalIgnoreCase) ? TestFrameworkKind.XunitV3 : TestFrameworkKind.XunitV2);
        }

        if (GetReferencedPublicTypes(compilation, "NUnit.Framework.OneTimeSetUpAttribute").Any())
        {
            kinds.Add(TestFrameworkKind.NUnit);
        }

        var kind = kinds.Count switch
        {
            0 => TestFrameworkKind.None,
            1 => kinds.Single(),
            _ => TestFrameworkKind.Ambiguous,
        };

        var hasNUnitCancellationToken = kind == TestFrameworkKind.NUnit && GetReferencedPublicTypes(compilation, "NUnit.Framework.TestContext").Any(testContext => testContext.GetMembers("CancellationToken").OfType<IPropertySymbol>().Any());

        return new TestFramework(kind, hasNUnitCancellationToken);
    }

    private static IEnumerable<INamedTypeSymbol> GetReferencedPublicTypes(Compilation compilation, string metadataName)
    {
        // Ignore the types that the compilation declares itself, so that the
        // result depends only on the references.
        return compilation.GetTypesByMetadataName(metadataName)
            .Where(type => type.DeclaredAccessibility == Accessibility.Public)
            .Where(type => !SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly));
    }

    private sealed class CompilationReferencesComparer : IEqualityComparer<Compilation>
    {
        public bool Equals(Compilation? x, Compilation? y)
        {
            return ReferenceEquals(x, y) || (x != null && y != null && x.References.SequenceEqual(y.References));
        }

        public int GetHashCode(Compilation obj)
        {
            return obj.References.Count();
        }
    }
}
