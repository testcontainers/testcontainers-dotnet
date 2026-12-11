<#
    .SYNOPSIS
    Retrieves the GitHub Actions 'runs-on' and container runtime configuration for
    each test project and ensures all test projects have a valid configuration.

    .DESCRIPTION
    Scans all test projects under 'tests', reads '.runs-on' for CI runner configuration
    and the optional '.container-runtimes' for the container runtimes to run against,
    throws an error if a configuration is missing or invalid, and outputs filtered
    projects as compressed JSON, one entry per test project and container runtime.
#>

$SUPPORTED_CONTAINER_RUNTIMES = @(
    "docker",
    "podman"
)

# Get 'runs-on' and container runtime configuration for each test project.
# A test project runs against Docker unless its optional '.container-runtimes'
# file lists other container runtimes (one per line). An empty file results in
# an empty container runtime, which the validation below reports.
$testProjects = Get-ChildItem -Path 'tests' -Directory `
    | ? { $_.Name -Match '\.Tests$' } `
    | % { $testProject = $_; Join-Path -Path $_.FullName -ChildPath '.runs-on' } `
    | % { If (Test-Path -LiteralPath $_) { Get-Content -LiteralPath $_ } Else { $Null } } `
    | % { $runsOn = [string]$_; Join-Path -Path $testProject.FullName -ChildPath '.container-runtimes' } `
    | % { If (Test-Path -LiteralPath $_) { "$(Get-Content -LiteralPath $_ -Raw)".Trim() -Split '\s+' } Else { 'docker' } } `
    | % { [PSCustomObject]@{ 'name' = ($testProject.Name -Replace '\.Tests$', ''); 'runs-on' = $runsOn; 'container-runtime' = $_ } }

# Validate that all projects have a '.runs-on' configuration.
$runsOnNotFound = $testProjects `
    | Where-Object 'runs-on' -Eq '' `
    | Select-Object -ExpandProperty 'name' -Unique

If ($runsOnNotFound) {
    Write-Error "Please add a '.runs-on' configuration file to the test project:`n  $($runsOnNotFound -Join "`n  ")"
    Exit 1
}

# Validate that all projects list supported container runtimes only. The CI does not
# fail on container runtimes other than Docker, so it would hide a misspelled one.
# Contains() compares ordinally. -CNotIn would accept invisible characters such as U+200B.
$containerRuntimeNotSupported = $testProjects `
    | ? { -Not $SUPPORTED_CONTAINER_RUNTIMES.Contains($_.'container-runtime') } `
    | % { "$($_.name) ('$($_.'container-runtime')')" }

If ($containerRuntimeNotSupported) {
    Write-Error "Please add one or more supported container runtimes ($($SUPPORTED_CONTAINER_RUNTIMES -Join ', ')) to the '.container-runtimes' configuration file of the test project:`n  $($containerRuntimeNotSupported -Join "`n  ")"
    Exit 1
}

# Filter projects and output as compressed JSON.
$filteredTestProjects = $testProjects | & (Join-Path $PSScriptRoot 'Filter-TestProjects.ps1') | ConvertTo-Json -AsArray -Compress
$filteredTestProjects ?? "[]"
