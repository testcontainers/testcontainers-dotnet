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
    public static TestFramework Detect(Compilation compilation)
    {
        var kinds = new HashSet<TestFrameworkKind>();

        // xUnit.net v2 declares IAsyncLifetime in xunit.core, xUnit.net v3 in
        // xunit.v3.core. Both use the same namespace.
        foreach (var asyncLifetime in GetPublicTypes(compilation, "Xunit.IAsyncLifetime"))
        {
            kinds.Add("xunit.v3.core".Equals(asyncLifetime.ContainingAssembly.Name, StringComparison.OrdinalIgnoreCase) ? TestFrameworkKind.XunitV3 : TestFrameworkKind.XunitV2);
        }

        if (GetPublicTypes(compilation, "NUnit.Framework.OneTimeSetUpAttribute").Any())
        {
            kinds.Add(TestFrameworkKind.NUnit);
        }

        var kind = kinds.Count switch
        {
            0 => TestFrameworkKind.None,
            1 => kinds.Single(),
            _ => TestFrameworkKind.Ambiguous,
        };

        var hasNUnitCancellationToken = kind == TestFrameworkKind.NUnit && compilation.GetTypeByMetadataName("NUnit.Framework.TestContext")?.GetMembers("CancellationToken").OfType<IPropertySymbol>().Any() == true;

        return new TestFramework(kind, hasNUnitCancellationToken);
    }

    private static IEnumerable<INamedTypeSymbol> GetPublicTypes(Compilation compilation, string metadataName)
    {
        return compilation.GetTypesByMetadataName(metadataName).Where(type => type.DeclaredAccessibility == Accessibility.Public);
    }
}
