namespace Testcontainers.SourceGenerators;

/// <summary>
/// Writes the partial type that starts and disposes the [Container] members
/// through the setup and teardown methods of the referenced test framework.
/// </summary>
/// <remarks>
/// The generated code uses fully qualified names and C# 7.3 syntax, because
/// it compiles with the language version of the test project.
/// </remarks>
internal sealed class SourceEmitter
{
    private const string ContainerLifecycle = "global::Testcontainers.SourceGenerators.ContainerLifecycle";

    private const string ContainerInterface = "global::DotNet.Testcontainers.Containers.IContainer";

    private const string Task = "global::System.Threading.Tasks.Task";

    private const string ValueTask = "global::System.Threading.Tasks.ValueTask";

    private const string CancellationToken = "global::System.Threading.CancellationToken";

    private const string EditorBrowsableNever = "[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]";

    private const string XunitAsyncLifetime = "global::Xunit.IAsyncLifetime";

    private const string XunitV3CancellationToken = "global::Xunit.TestContext.Current.CancellationToken";

    private const string NUnitCancellationToken = "global::NUnit.Framework.TestContext.CurrentContext.CancellationToken";

    private const string StaticContainerFixture = "StaticContainerFixture";

    private readonly TestClassInfo _testClass;

    private readonly TestFramework _framework;

    private readonly List<ContainerMemberInfo> _instanceMembers;

    private readonly List<ContainerMemberInfo> _staticMembers;

    private readonly HashSet<string> _calledHelpers;

    private readonly List<string> _baseTypes = new List<string>();

    private readonly SourceBuilder _body = new SourceBuilder();

    private readonly List<Diagnostic> _diagnostics = new List<Diagnostic>();

    private SourceEmitter(TestClassInfo testClass, TestFramework framework)
    {
        _testClass = testClass;
        _framework = framework;
        _instanceMembers = testClass.Members.Where(member => !member.IsStatic).ToList();
        _staticMembers = testClass.Members.Where(member => member.IsStatic).ToList();
        _calledHelpers = new HashSet<string>(testClass.Traits.CalledHelpers, StringComparer.Ordinal);
    }

    public static string Emit(TestClassInfo testClass, TestFramework framework, out IReadOnlyList<Diagnostic> diagnostics)
    {
        var emitter = new SourceEmitter(testClass, framework);
        var source = emitter.Emit();
        diagnostics = emitter._diagnostics;
        return source;
    }

    private string Emit()
    {
        if (_instanceMembers.Count > 0)
        {
            WriteHelpers(_instanceMembers, false, TestClassParser.StartContainers, TestClassParser.DisposeContainers);
        }

        if (_staticMembers.Count > 0)
        {
            WriteHelpers(_staticMembers, true, TestClassParser.StartStaticContainers, TestClassParser.DisposeStaticContainers);
        }

        switch (_framework.Kind)
        {
            case TestFrameworkKind.XunitV2:
            case TestFrameworkKind.XunitV3:
                WriteXunitHooks(_framework.Kind == TestFrameworkKind.XunitV3);
                break;
            case TestFrameworkKind.NUnit:
                WriteNUnitHooks();
                break;
            case TestFrameworkKind.Ambiguous:
                ReportNoTestFramework("more than one supported test framework is referenced");
                break;
            default:
                ReportNoTestFramework("no supported test framework (xUnit.net v2, xUnit.net v3 or NUnit) is referenced");
                break;
        }

        return WriteSource();
    }

    private void WriteHelpers(IReadOnlyCollection<ContainerMemberInfo> members, bool isStatic, string start, string dispose)
    {
        var modifiers = isStatic ? "private static" : "private";
        var containers = "new " + ContainerInterface + "[] { " + string.Join(", ", members.Select(member => isStatic ? member.Name : "this." + member.Name)) + " }";

        _body.OpenBlock($"{modifiers} {Task} {start}({CancellationToken} ct = default({CancellationToken}))")
            .Line($"return {ContainerLifecycle}.StartAsync({containers}, ct);")
            .CloseBlock()
            .Line()
            .OpenBlock($"{modifiers} {ValueTask} {dispose}()")
            .Line($"return {ContainerLifecycle}.DisposeAsync({containers});")
            .CloseBlock()
            .Line();
    }

    private void WriteXunitHooks(bool isV3)
    {
        if (_instanceMembers.Count > 0)
        {
            var implemented = GetImplementedXunitInterface(isV3);

            if (implemented == null)
            {
                _baseTypes.Add(XunitAsyncLifetime);

                if (isV3)
                {
                    _body.OpenBlock($"{ValueTask} {XunitAsyncLifetime}.InitializeAsync()")
                        .Line($"return new {ValueTask}({TestClassParser.StartContainers}({XunitV3CancellationToken}));")
                        .CloseBlock()
                        .Line();

                    WriteXunitV3DisposeAsync();
                }
                else
                {
                    _body.OpenBlock($"{Task} {XunitAsyncLifetime}.InitializeAsync()")
                        .Line($"return {TestClassParser.StartContainers}();")
                        .CloseBlock()
                        .Line()
                        .OpenBlock($"{Task} {XunitAsyncLifetime}.DisposeAsync()")
                        .Line($"return {TestClassParser.DisposeContainers}().AsTask();")
                        .CloseBlock()
                        .Line();
                }
            }
            else if (!IsCalled(TestClassParser.StartContainers, TestClassParser.DisposeContainers))
            {
                Report(DiagnosticDescriptors.LifecycleInterfaceImplemented, _testClass.DisplayName, implemented);
            }
        }

        if (_staticMembers.Count > 0)
        {
            // xUnit.net creates class fixtures before the first test of the
            // class and disposes them after the last one.
            _baseTypes.Add($"global::Xunit.IClassFixture<{_testClass.FullyQualifiedName}.{StaticContainerFixture}>");

            _body.Line(EditorBrowsableNever)
                .OpenBlock($"public sealed class {StaticContainerFixture} : {XunitAsyncLifetime}");

            if (isV3)
            {
                _body.OpenBlock($"public {ValueTask} InitializeAsync()")
                    .Line($"return new {ValueTask}({TestClassParser.StartStaticContainers}({XunitV3CancellationToken}));")
                    .CloseBlock()
                    .Line()
                    .OpenBlock($"public {ValueTask} DisposeAsync()")
                    .Line($"return {TestClassParser.DisposeStaticContainers}();")
                    .CloseBlock();
            }
            else
            {
                _body.OpenBlock($"public {Task} InitializeAsync()")
                    .Line($"return {TestClassParser.StartStaticContainers}();")
                    .CloseBlock()
                    .Line()
                    .OpenBlock($"public {Task} DisposeAsync()")
                    .Line($"return {TestClassParser.DisposeStaticContainers}().AsTask();")
                    .CloseBlock();
            }

            _body.CloseBlock()
                .Line();
        }
    }

    private void WriteXunitV3DisposeAsync()
    {
        const string disposeAsync = "global::System.IAsyncDisposable.DisposeAsync()";

        if (!_testClass.Traits.ImplementsDisposable)
        {
            _body.OpenBlock($"{ValueTask} {disposeAsync}")
                .Line($"return {TestClassParser.DisposeContainers}();")
                .CloseBlock()
                .Line();

            return;
        }

        // xUnit.net v3 does not call Dispose() on a type that implements
        // IAsyncDisposable. Call it after the containers, in the same
        // order as xUnit.net v2 disposes a type that implements
        // IAsyncLifetime and IDisposable.
        _body.OpenBlock($"async {ValueTask} {disposeAsync}")
            .OpenBlock("try")
            .Line($"await {TestClassParser.DisposeContainers}();")
            .CloseBlock()
            .OpenBlock("finally")
            .Line("((global::System.IDisposable)this).Dispose();")
            .CloseBlock()
            .CloseBlock()
            .Line();
    }

    private string? GetImplementedXunitInterface(bool isV3)
    {
        var traits = _testClass.Traits;

        if (traits.BaseTypeWithContainers != null)
        {
            return $"'Xunit.IAsyncLifetime' through the [Container] members of its base type '{traits.BaseTypeWithContainers}'";
        }

        if (traits.ImplementsAsyncLifetime)
        {
            return "'Xunit.IAsyncLifetime'";
        }

        // xUnit.net v3's IAsyncLifetime extends IAsyncDisposable. Implementing
        // it explicitly would hide the type's own DisposeAsync() from xUnit.net.
        if (isV3 && traits.ImplementsAsyncDisposable)
        {
            return "'System.IAsyncDisposable'";
        }

        return null;
    }

    private void WriteNUnitHooks()
    {
        if (_instanceMembers.Count > 0)
        {
            // NUnit shares one instance of the test class between all tests,
            // unless the class uses LifeCycle.InstancePerTestCase.
            if (_testClass.Traits.IsInstancePerTestCase)
            {
                WriteNUnitHooks(false, "SetUp", "TearDown", TestClassParser.StartContainers, TestClassParser.DisposeContainers);
            }
            else
            {
                WriteNUnitHooks(false, "OneTimeSetUp", "OneTimeTearDown", TestClassParser.StartContainers, TestClassParser.DisposeContainers);
            }
        }

        if (_staticMembers.Count > 0)
        {
            WriteNUnitHooks(true, "OneTimeSetUp", "OneTimeTearDown", TestClassParser.StartStaticContainers, TestClassParser.DisposeStaticContainers);
        }
    }

    private void WriteNUnitHooks(bool isStatic, string setUp, string tearDown, string start, string dispose)
    {
        if (IsCalled(start, dispose))
        {
            return;
        }

        var declaredHooks = _testClass.Traits.DeclaredNUnitHooks;

        if (declaredHooks.Contains(setUp) || declaredHooks.Contains(tearDown))
        {
            Report(DiagnosticDescriptors.SetUpMethodDeclared, _testClass.DisplayName, setUp, tearDown, start, dispose);
        }

        var modifiers = isStatic ? "public static" : "public";
        var prefix = isStatic ? "TestcontainersStatic" : "Testcontainers";
        var cancellationToken = _framework.HasNUnitCancellationToken ? NUnitCancellationToken : string.Empty;

        _body.Line($"[global::NUnit.Framework.{setUp}]")
            .Line(EditorBrowsableNever)
            .OpenBlock($"{modifiers} {Task} {prefix}{setUp}Async()")
            .Line($"return {start}({cancellationToken});")
            .CloseBlock()
            .Line()
            .Line($"[global::NUnit.Framework.{tearDown}]")
            .Line(EditorBrowsableNever)
            .OpenBlock($"{modifiers} {Task} {prefix}{tearDown}Async()")
            .Line($"return {dispose}().AsTask();")
            .CloseBlock()
            .Line();
    }

    private void ReportNoTestFramework(string reason)
    {
        var helpers = new List<string>();

        if (_instanceMembers.Count > 0)
        {
            helpers.Add(TestClassParser.StartContainers);
            helpers.Add(TestClassParser.DisposeContainers);
        }

        if (_staticMembers.Count > 0)
        {
            helpers.Add(TestClassParser.StartStaticContainers);
            helpers.Add(TestClassParser.DisposeStaticContainers);
        }

        if (!IsCalled(helpers.ToArray()))
        {
            Report(DiagnosticDescriptors.NoTestFramework, _testClass.DisplayName, reason, string.Join(", ", helpers.Select(helper => helper + "()")));
        }
    }

    private bool IsCalled(params string[] helpers)
    {
        return helpers.All(_calledHelpers.Contains);
    }

    private void Report(DiagnosticDescriptor descriptor, params string[] arguments)
    {
        _diagnostics.Add(DiagnosticInfo.Create(descriptor, _testClass.Location, arguments).ToDiagnostic());
    }

    private string WriteSource()
    {
        var source = new SourceBuilder()
            .Line("// <auto-generated/>")
            .Line("#pragma warning disable")
            .Line();

        var hasNamespace = _testClass.Namespace.Length > 0;

        if (hasNamespace)
        {
            source.OpenBlock("namespace " + _testClass.Namespace);
        }

        var declarations = _testClass.Declarations.ToList();

        for (var i = 0; i < declarations.Count; i++)
        {
            var declaration = declarations[i];
            var isTestClass = i == declarations.Count - 1;
            var baseTypes = isTestClass && _baseTypes.Count > 0 ? " : " + string.Join(", ", _baseTypes) : string.Empty;
            source.OpenBlock($"partial {declaration.Keyword} {declaration.Name}{declaration.TypeParameters}{baseTypes}");
        }

        // Drop the blank line after the last member.
        source.AppendLines(_body.Lines.Take(Math.Max(0, _body.Lines.Count - 1)));

        for (var i = 0; i < declarations.Count; i++)
        {
            source.CloseBlock();
        }

        if (hasNamespace)
        {
            source.CloseBlock();
        }

        return source.ToString();
    }
}
