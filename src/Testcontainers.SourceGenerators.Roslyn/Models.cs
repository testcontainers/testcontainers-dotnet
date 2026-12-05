namespace Testcontainers.SourceGenerators;

/// <summary>
/// A source location that the incremental pipeline can compare by value.
/// </summary>
internal sealed record LocationInfo(string FilePath, TextSpan TextSpan, LinePositionSpan LineSpan)
{
    public static LocationInfo? From(Location? location)
    {
        return location?.SourceTree == null ? null : new LocationInfo(location.SourceTree.FilePath, location.SourceSpan, location.GetLineSpan().Span);
    }

    public Location ToLocation()
    {
        return Location.Create(FilePath, TextSpan, LineSpan);
    }
}

/// <summary>
/// A diagnostic that the incremental pipeline can compare by value.
/// </summary>
internal sealed record DiagnosticInfo(DiagnosticDescriptor Descriptor, LocationInfo? Location, EquatableArray<string> Arguments)
{
    public static DiagnosticInfo Create(DiagnosticDescriptor descriptor, LocationInfo? location, params string[] arguments)
    {
        return new DiagnosticInfo(descriptor, location, new EquatableArray<string>(arguments));
    }

    public Diagnostic ToDiagnostic()
    {
        return Diagnostic.Create(Descriptor, Location?.ToLocation(), Arguments.Cast<object>().ToArray());
    }
}

/// <summary>
/// One declaration of the partial type chain, from the outermost type to the
/// type that declares the [Container] members.
/// </summary>
internal sealed record TypeDeclarationInfo(string Keyword, string Name, string TypeParameters);

/// <summary>
/// A field or property annotated with [Container].
/// </summary>
internal sealed record ContainerMemberInfo(string Name, bool IsStatic);

/// <summary>
/// Facts about the type that decide how the generator connects the
/// [Container] members to the test framework.
/// </summary>
/// <param name="ImplementsAsyncLifetime">Whether the type implements xUnit.net's IAsyncLifetime.</param>
/// <param name="ImplementsAsyncDisposable">Whether the type implements IAsyncDisposable.</param>
/// <param name="ImplementsDisposable">Whether the type implements IDisposable.</param>
/// <param name="BaseTypeWithContainers">A base type that declares instance [Container] members, if any.</param>
/// <param name="IsInstancePerTestCase">Whether NUnit creates one instance of the type per test.</param>
/// <param name="DeclaredNUnitHooks">The NUnit setup and teardown attributes that the type's own methods use.</param>
/// <param name="CalledHelpers">The generated helper methods that the type's code calls.</param>
internal sealed record TestClassTraits(
    bool ImplementsAsyncLifetime,
    bool ImplementsAsyncDisposable,
    bool ImplementsDisposable,
    string? BaseTypeWithContainers,
    bool IsInstancePerTestCase,
    EquatableArray<string> DeclaredNUnitHooks,
    EquatableArray<string> CalledHelpers);

/// <summary>
/// A type that declares [Container] members.
/// </summary>
internal sealed record TestClassInfo(
    string HintName,
    string Namespace,
    string FullyQualifiedName,
    string DisplayName,
    LocationInfo? Location,
    EquatableArray<TypeDeclarationInfo> Declarations,
    EquatableArray<ContainerMemberInfo> Members,
    TestClassTraits Traits,
    EquatableArray<DiagnosticInfo> Errors);
