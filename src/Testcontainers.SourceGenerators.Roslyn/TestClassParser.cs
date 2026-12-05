namespace Testcontainers.SourceGenerators;

/// <summary>
/// Reads a type that declares [Container] members into a model that does not
/// hold on to symbols or syntax nodes.
/// </summary>
internal static class TestClassParser
{
    public const string ContainerAttributeName = "Testcontainers.SourceGenerators.ContainerAttribute";

    public const string StartContainers = "StartContainersAsync";

    public const string DisposeContainers = "DisposeContainersAsync";

    public const string StartStaticContainers = "StartStaticContainersAsync";

    public const string DisposeStaticContainers = "DisposeStaticContainersAsync";

    private const string ContainerInterfaceName = "DotNet.Testcontainers.Containers.IContainer";

    private const string FixtureLifeCycleAttributeName = "NUnit.Framework.FixtureLifeCycleAttribute";

    private static readonly string[] HelperNames = { StartContainers, DisposeContainers, StartStaticContainers, DisposeStaticContainers };

    private static readonly string[] NUnitHooks = { "OneTimeSetUp", "OneTimeTearDown", "SetUp", "TearDown" };

    public static TestClassInfo? Parse(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        var type = context.TargetSymbol.ContainingType;

        if (type == null)
        {
            return null;
        }

        var members = GetContainerMembers(type).ToList();

        // Only the first [Container] member of a type creates the model, so
        // the generator emits one source file per type.
        if (members.Count == 0 || !SymbolEqualityComparer.Default.Equals(members[0], context.TargetSymbol))
        {
            return null;
        }

        var compilation = context.SemanticModel.Compilation;

        var errors = new List<DiagnosticInfo>();

        for (var current = type; current != null; current = current.ContainingType)
        {
            if (!IsPartial(current, ct))
            {
                errors.Add(DiagnosticInfo.Create(DiagnosticDescriptors.TypeNotPartial, LocationInfo.From(current.Locations.FirstOrDefault()), current.ToDisplayString()));
            }
        }

        var containerInterface = compilation.GetTypeByMetadataName(ContainerInterfaceName);

        foreach (var member in members)
        {
            var memberType = GetMemberType(member);

            var location = LocationInfo.From(member.Locations.FirstOrDefault());

            if (containerInterface != null && !Implements(memberType, containerInterface))
            {
                errors.Add(DiagnosticInfo.Create(DiagnosticDescriptors.MemberTypeNotContainer, location, member.Name, memberType.ToDisplayString()));
            }

            if (member.IsStatic && type.IsAbstract)
            {
                errors.Add(DiagnosticInfo.Create(DiagnosticDescriptors.StaticMemberInAbstractType, location, member.Name, type.ToDisplayString()));
            }
        }

        var declarations = GetContainingTypes(type)
            .Select(current => new TypeDeclarationInfo(GetKeyword(current), Escape(current.Name), GetTypeParameters(current)))
            .ToList();

        var traits = new TestClassTraits(
            type.AllInterfaces.Any(@interface => "Xunit.IAsyncLifetime".Equals(@interface.ToDisplayString(), StringComparison.Ordinal)),
            type.AllInterfaces.Any(@interface => "System.IAsyncDisposable".Equals(@interface.ToDisplayString(), StringComparison.Ordinal)),
            GetBaseTypeWithContainers(type),
            IsInstancePerTestCase(type, compilation),
            new EquatableArray<string>(GetDeclaredNUnitHooks(type)),
            new EquatableArray<string>(GetCalledHelpers(type, ct)));

        return new TestClassInfo(
            GetHintName(type),
            type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString(),
            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            type.ToDisplayString(),
            LocationInfo.From(type.Locations.FirstOrDefault()),
            new EquatableArray<TypeDeclarationInfo>(declarations),
            new EquatableArray<ContainerMemberInfo>(members.Select(member => new ContainerMemberInfo(Escape(member.Name), member.IsStatic))),
            traits,
            new EquatableArray<DiagnosticInfo>(errors));
    }

    private static IEnumerable<ISymbol> GetContainerMembers(INamedTypeSymbol type)
    {
        return type.GetMembers()
            .Where(member => !member.IsImplicitlyDeclared)
            .Where(member => member is IFieldSymbol || member is IPropertySymbol { IsIndexer: false })
            .Where(member => member.GetAttributes().Any(attribute => ContainerAttributeName.Equals(attribute.AttributeClass?.ToDisplayString(), StringComparison.Ordinal)));
    }

    private static ITypeSymbol GetMemberType(ISymbol member)
    {
        return member is IFieldSymbol field ? field.Type : ((IPropertySymbol)member).Type;
    }

    private static bool Implements(ITypeSymbol type, INamedTypeSymbol @interface)
    {
        return SymbolEqualityComparer.Default.Equals(type, @interface) || type.AllInterfaces.Contains(@interface, SymbolEqualityComparer.Default);
    }

    private static bool IsPartial(INamedTypeSymbol type, CancellationToken ct)
    {
        var declarations = type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(ct))
            .OfType<TypeDeclarationSyntax>()
            .ToList();

        return declarations.Count > 0 && declarations.All(declaration => declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
    }

    private static IEnumerable<INamedTypeSymbol> GetContainingTypes(INamedTypeSymbol type)
    {
        var types = new Stack<INamedTypeSymbol>();

        for (var current = type; current != null; current = current.ContainingType)
        {
            types.Push(current);
        }

        return types;
    }

    private static string GetKeyword(INamedTypeSymbol type)
    {
        if (type.IsRecord)
        {
            return type.TypeKind == TypeKind.Struct ? "record struct" : "record";
        }

        return type.TypeKind switch
        {
            TypeKind.Struct => "struct",
            TypeKind.Interface => "interface",
            _ => "class",
        };
    }

    private static string GetTypeParameters(INamedTypeSymbol type)
    {
        return type.TypeParameters.Length == 0 ? string.Empty : "<" + string.Join(", ", type.TypeParameters.Select(typeParameter => Escape(typeParameter.Name))) + ">";
    }

    private static string GetHintName(INamedTypeSymbol type)
    {
        var name = string.Join(".", GetContainingTypes(type).Select(current => current.MetadataName));

        if (!type.ContainingNamespace.IsGlobalNamespace)
        {
            name = type.ContainingNamespace.ToDisplayString() + "." + name;
        }

        var hintName = new StringBuilder(name.Length);

        foreach (var character in name)
        {
            hintName.Append(char.IsLetterOrDigit(character) || character == '.' ? character : '_');
        }

        return hintName.Append(".Containers.g.cs").ToString();
    }

    private static string? GetBaseTypeWithContainers(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current != null; current = current.BaseType)
        {
            if (GetContainerMembers(current).Any(member => !member.IsStatic))
            {
                return current.ToDisplayString();
            }
        }

        return null;
    }

    private static bool IsInstancePerTestCase(INamedTypeSymbol type, Compilation compilation)
    {
        var attributeType = compilation.GetTypeByMetadataName(FixtureLifeCycleAttributeName);

        if (attributeType == null)
        {
            return false;
        }

        var isInherited = IsInherited(attributeType);

        // The attribute on the class wins over the one on a base class, which
        // wins over the one on the assembly.
        for (var current = type; current != null; current = isInherited ? current.BaseType : null)
        {
            var attribute = FindAttribute(current.GetAttributes(), attributeType);

            if (attribute != null)
            {
                return IsInstancePerTestCase(attribute);
            }
        }

        var assemblyAttribute = FindAttribute(compilation.Assembly.GetAttributes(), attributeType);
        return assemblyAttribute != null && IsInstancePerTestCase(assemblyAttribute);
    }

    private static AttributeData? FindAttribute(ImmutableArray<AttributeData> attributes, INamedTypeSymbol attributeType)
    {
        return attributes.FirstOrDefault(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType));
    }

    private static bool IsInherited(INamedTypeSymbol attributeType)
    {
        var attributeUsage = attributeType.GetAttributes()
            .FirstOrDefault(attribute => "System.AttributeUsageAttribute".Equals(attribute.AttributeClass?.ToDisplayString(), StringComparison.Ordinal));

        var inherited = attributeUsage?.NamedArguments
            .Where(argument => "Inherited".Equals(argument.Key, StringComparison.Ordinal))
            .Select(argument => argument.Value.Value)
            .FirstOrDefault();

        // AttributeUsageAttribute.Inherited defaults to true.
        return !(inherited is false);
    }

    private static bool IsInstancePerTestCase(AttributeData attribute)
    {
        if (attribute.ConstructorArguments.Length != 1)
        {
            return false;
        }

        var argument = attribute.ConstructorArguments[0];

        return argument.Type is INamedTypeSymbol enumType && enumType.GetMembers()
            .OfType<IFieldSymbol>()
            .Any(field => field.HasConstantValue && Equals(field.ConstantValue, argument.Value) && "InstancePerTestCase".Equals(field.Name, StringComparison.Ordinal));
    }

    private static IEnumerable<string> GetDeclaredNUnitHooks(INamedTypeSymbol type)
    {
        return type.GetMembers()
            .OfType<IMethodSymbol>()
            .SelectMany(method => method.GetAttributes())
            .Select(attribute => attribute.AttributeClass)
            .Where(attributeClass => attributeClass != null && "NUnit.Framework".Equals(attributeClass.ContainingNamespace.ToDisplayString(), StringComparison.Ordinal))
            .Select(attributeClass => attributeClass!.Name.Substring(0, attributeClass.Name.Length - "Attribute".Length))
            .Where(name => NUnitHooks.Contains(name, StringComparer.Ordinal))
            .Distinct()
            .OrderBy(name => name, StringComparer.Ordinal);
    }

    private static IEnumerable<string> GetCalledHelpers(INamedTypeSymbol type, CancellationToken ct)
    {
        return type.DeclaringSyntaxReferences
            .SelectMany(reference => reference.GetSyntax(ct).DescendantNodes())
            .OfType<InvocationExpressionSyntax>()
            .Select(invocation => invocation.Expression switch
            {
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                MemberAccessExpressionSyntax memberAccess => memberAccess.Name.Identifier.ValueText,
                _ => null,
            })
            .Where(name => name != null && HelperNames.Contains(name, StringComparer.Ordinal))
            .Select(name => name!)
            .Distinct()
            .OrderBy(name => name, StringComparer.Ordinal);
    }

    private static string Escape(string identifier)
    {
        return SyntaxFacts.GetKeywordKind(identifier) == SyntaxKind.None ? identifier : "@" + identifier;
    }
}
