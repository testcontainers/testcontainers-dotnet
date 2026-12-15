<#
    .SYNOPSIS
    Retrieves the 'runs-on' and 'runs-against' configuration for each test
    project and ensures all test projects have a valid configuration.

    .DESCRIPTION
    Scans all test projects under 'tests', reads '.runs-on' for CI runner configuration
    and the optional '.runs-against' for container runtime configuration, throws an
    error if a configuration is missing or invalid, and outputs filtered projects as
    compressed JSON, one entry per test project and container runtime.
#>

$DEFAULT_CONTAINER_RUNTIME = "docker"

$SUPPORTED_CONTAINER_RUNTIMES = @(
    "docker",
    "podman"
)

# Get 'runs-on' and 'runs-against' configuration for each test project.
# A test project runs against Docker unless its optional '.runs-against' file
# lists other container runtimes (one per line).
$testProjects = Get-ChildItem -Path 'tests' -Directory `
    | ? { $_.Name -Match '\.Tests$' } `
    | % {
        $name = $_.Name -Replace '\.Tests$', ''
        $runsOnFilePath = Join-Path -Path $_.FullName -ChildPath '.runs-on'
        $runsAgainstFilePath = Join-Path -Path $_.FullName -ChildPath '.runs-against'
        $runsOn = If (Test-Path -LiteralPath $runsOnFilePath) { Get-Content -LiteralPath $runsOnFilePath } Else { '' }
        $runsAgainst = If (Test-Path -LiteralPath $runsAgainstFilePath) { "$(Get-Content -LiteralPath $runsAgainstFilePath -Raw)".Trim() -Split '\s+' } Else { $DEFAULT_CONTAINER_RUNTIME }
        $runsOn | % { $runner = [string]$_; $runsAgainst | % { [PSCustomObject]@{ 'name' = $name; 'runs-on' = $runner; 'container-runtime' = $_ } } }
    }

# Validate that all projects have a '.runs-on' configuration.
$runsOnNotFound = $testProjects `
    | Where-Object 'runs-on' -Eq '' `
    | Select-Object -ExpandProperty 'name' -Unique

If ($runsOnNotFound) {
    Write-Error "Please add a '.runs-on' configuration file to the test project:`n  $($runsOnNotFound -Join "`n  ")"
    Exit 1
}

# Validate that all projects have a valid '.runs-against' configuration. The CI
# does not fail on container runtimes other than Docker and would hide a misspelled one.
# Contains() compares ordinally. -CNotIn would accept invisible characters.
$containerRuntimeNotSupported = $testProjects `
    | ? { -Not $SUPPORTED_CONTAINER_RUNTIMES.Contains($_.'container-runtime') } `
    | % { "$($_.name) ('$($_.'container-runtime')')" }

If ($containerRuntimeNotSupported) {
    Write-Error "Please use one or more supported container runtimes ($($SUPPORTED_CONTAINER_RUNTIMES -Join ', ')) in the '.runs-against' configuration file of the test project:`n  $($containerRuntimeNotSupported -Join "`n  ")"
    Exit 1
}

# Filter projects and output as compressed JSON.
$filteredTestProjects = $testProjects | & (Join-Path $PSScriptRoot 'Filter-TestProjects.ps1') | ConvertTo-Json -AsArray -Compress
$filteredTestProjects ?? "[]"
