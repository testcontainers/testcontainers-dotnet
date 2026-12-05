; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
TCSG001 | Testcontainers | Error | The type declaring [Container] members is not partial
TCSG002 | Testcontainers | Error | The [Container] member type does not implement IContainer
TCSG003 | Testcontainers | Error | A static [Container] member is declared in a base type
TCSG004 | Testcontainers | Error | The type already implements the xUnit.net lifecycle interfaces
TCSG005 | Testcontainers | Warning | The type declares its own NUnit setup or teardown methods
TCSG006 | Testcontainers | Warning | No single supported test framework is referenced
TCSG007 | Testcontainers | Error | A static [Container] member is declared in a type with more than one NUnit fixture
TCSG008 | Testcontainers | Error | A derived NUnit fixture uses a different FixtureLifeCycle than the base type that declares [Container] members
