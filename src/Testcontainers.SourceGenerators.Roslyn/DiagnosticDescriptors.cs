namespace Testcontainers.SourceGenerators;

internal static class DiagnosticDescriptors
{
    private const string Category = "Testcontainers";

    public static readonly DiagnosticDescriptor TypeNotPartial = new DiagnosticDescriptor(
        "TCSG001",
        "Type must be partial",
        "The type '{0}' must be partial because it declares or contains [Container] members",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor MemberTypeNotContainer = new DiagnosticDescriptor(
        "TCSG002",
        "[Container] member must be a container",
        "The type '{1}' of the member '{0}' does not implement IContainer",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor StaticMemberInAbstractType = new DiagnosticDescriptor(
        "TCSG003",
        "Static [Container] member in an abstract type",
        "The static member '{0}' cannot use [Container] in the abstract type '{1}' because every derived test class would start and dispose the same container. Declare the member in the test class.",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor LifecycleInterfaceImplemented = new DiagnosticDescriptor(
        "TCSG004",
        "Type already implements the xUnit.net lifecycle interfaces",
        "The type '{0}' already implements {1}, so its [Container] members do not start automatically. Call StartContainersAsync() and DisposeContainersAsync() from that implementation, or move the [Container] members into one class.",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor SetUpMethodDeclared = new DiagnosticDescriptor(
        "TCSG005",
        "Type declares its own NUnit setup or teardown method",
        "The type '{0}' declares its own [{1}] or [{2}] method, and NUnit runs such methods of one class in any order. Call {3}() and {4}() from them to control when the [Container] members start and stop.",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoTestFramework = new DiagnosticDescriptor(
        "TCSG006",
        "No single supported test framework is referenced",
        "The [Container] members of '{0}' do not start automatically because {1}. Call {2} yourself.",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
