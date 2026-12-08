<#
    .SYNOPSIS
    Retrieves the GitHub Actions 'runs-on' configuration for each test project
    and ensures all test projects have a valid configuration.

    .DESCRIPTION
    Scans all test projects under 'tests', reads '.runs-on' for CI runner configuration,
    throws an error if missing, and outputs filtered projects as compressed JSON.
#>

# Get 'runs-on' and container runtime configuration for each test project.
# A test project runs against Docker unless its optional '.container-runtimes'
# file lists other container runtimes (one per line).
$testProjects = Get-ChildItem -Path 'tests' -Directory `
    | ? { $_.Name -Match '\.Tests$' } `
    | % {
        $name = $_.Name -Replace '\.Tests$', ''

        $runsOnFilePath = Join-Path -Path $_.FullName -ChildPath '.runs-on'
        $runsOn = If (Test-Path -LiteralPath $runsOnFilePath) { [string](Get-Content -LiteralPath $runsOnFilePath) } Else { '' }

        $containerRuntimesFilePath = Join-Path -Path $_.FullName -ChildPath '.container-runtimes'
        $containerRuntimes = If (Test-Path -LiteralPath $containerRuntimesFilePath) { @(Get-Content -LiteralPath $containerRuntimesFilePath | % { $_.Trim() } | ? { $_ }) } Else { @('docker') }

        # An empty '.container-runtimes' file would silently remove the test project from the CI.
        If ($containerRuntimes.Count -Eq 0) {
            Write-Error "Please add at least one container runtime to the '.container-runtimes' configuration file of the test project: $name"
            Exit 1
        }

        ForEach ($containerRuntime In $containerRuntimes) {
            [PSCustomObject]@{ 'name' = $name; 'runs-on' = $runsOn; 'container-runtime' = $containerRuntime }
        }
    }

# Validate that all projects have a '.runs-on' configuration.
$runsOnNotFound = $testProjects `
    | Where-Object 'runs-on' -Eq '' `
    | Select-Object -ExpandProperty 'name' -Unique

If ($runsOnNotFound) {
    Write-Error "Please add a '.runs-on' configuration file to the test project:`n  $($runsOnNotFound -Join "`n  ")"
    Exit 1
}

# Filter projects and output as compressed JSON.
$filteredTestProjects = $testProjects | & (Join-Path $PSScriptRoot 'Filter-TestProjects.ps1') | ConvertTo-Json -AsArray -Compress
$filteredTestProjects ?? "[]"
