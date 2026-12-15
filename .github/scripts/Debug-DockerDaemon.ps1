<#
    .SYNOPSIS
    Records why the Docker daemon on a GitHub-hosted Windows runner does not
    answer, and tries to recover it.

    .DESCRIPTION
    Debug-only helper for the 'Debug Windows Docker Daemon' workflow. Each
    action writes its findings to '$env:RUNNER_TEMP/docker-debug'. The workflow
    uploads that directory as an artifact, and the 'Summarize' action builds one
    table from the artifacts of all jobs.

    Snapshot    Records the runner image, the Docker installation, and the
                state of the Docker service at job start.
    Wait        Polls the daemon like the CI does, but logs every attempt: the
                service state, the dockerd PIDs, the named pipes, a raw
                '/_ping' over the pipe, and the 'docker info' error. Each
                'docker info' call is killed after 30 seconds, so a hanging CLI
                shows up too.
    Restart     Restarts the Docker service and polls again.
    Foreground  Stops the service and runs dockerd in the foreground with
                '--debug' to capture its startup log.
    Collect     Collects Windows event logs, service and feature state, and
                writes the job summary.
    Summarize   Builds one table from the 'result.json' files under -Path.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('Snapshot', 'Wait', 'Restart', 'Foreground', 'Collect', 'Summarize')]
    [string] $Action,

    [int] $TimeoutSeconds = 600,

    [string] $Path
)

$ErrorActionPreference = 'Continue'
$ProgressPreference = 'SilentlyContinue'

$OutDir = Join-Path ($env:RUNNER_TEMP ?? [IO.Path]::GetTempPath()) 'docker-debug'
$ResultPath = Join-Path $OutDir 'result.json'
$LogPath = Join-Path $OutDir "$($Action.ToLowerInvariant()).log"
$Clock = [Diagnostics.Stopwatch]::StartNew()
$DockerCli = (Get-Command -Name docker -ErrorAction SilentlyContinue).Source ?? 'docker'

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

function Write-Log([string] $Message) {
    $line = '{0:HH:mm:ss.fff} +{1,6:0.0}s {2}' -f (Get-Date), $Clock.Elapsed.TotalSeconds, $Message
    Write-Host $line
    Add-Content -LiteralPath $LogPath -Value $line
}

# Runs the block, writes its full output to a file in the output directory, and
# prints the last lines to the job log in a collapsed group.
function Write-Section([string] $Title, [scriptblock] $Block, [string] $File = 'diagnostics.log', [int] $Tail = 200) {
    $sectionText = try { & $Block *>&1 | Out-String -Width 4096 } catch { "ERROR: $_" }
    $sectionLines = $sectionText.TrimEnd() -split "`r?`n"
    Write-Host "::group::$Title"
    if ($sectionLines.Count -gt $Tail) {
        Write-Host "(last $Tail of $($sectionLines.Count) lines, see the '$File' artifact file for all lines)"
    }
    $sectionLines | Select-Object -Last $Tail | ForEach-Object { Write-Host $_ }
    Write-Host '::endgroup::'
    Add-Content -LiteralPath (Join-Path $OutDir $File) -Value "===== $Title ($(Get-Date -Format o)) =====", $sectionText
}

function Read-Result {
    if (Test-Path -LiteralPath $ResultPath) {
        return Get-Content -LiteralPath $ResultPath -Raw | ConvertFrom-Json -AsHashtable
    }
    return [ordered]@{}
}

function Save-Result($Result) {
    $Result | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $ResultPath
}

function Set-Output([string] $Name, [string] $Value) {
    if ($env:GITHUB_OUTPUT) {
        Add-Content -LiteralPath $env:GITHUB_OUTPUT -Value "$Name=$Value"
    }
}

# Runs a process with a hard timeout. The CI step pipes 'docker info' to $null,
# so it cannot tell a failing call from a hanging one.
function Invoke-Process {
    param(
        [string] $FilePath,
        [string[]] $ArgumentList = @(),
        [int] $TimeoutSeconds = 30,
        [string[]] $RemoveEnvironment = @()
    )

    $startInfo = [Diagnostics.ProcessStartInfo]::new($FilePath)
    $ArgumentList | ForEach-Object { $startInfo.ArgumentList.Add($_) }
    $RemoveEnvironment | ForEach-Object { [void] $startInfo.Environment.Remove($_) }
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.UseShellExecute = $false

    $watch = [Diagnostics.Stopwatch]::StartNew()

    try {
        $process = [Diagnostics.Process]::Start($startInfo)
    } catch {
        return [pscustomobject]@{ ExitCode = -1; TimedOut = $false; Seconds = 0; StdOut = ''; StdErr = $_.Exception.Message }
    }

    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()
    $exited = $process.WaitForExit($TimeoutSeconds * 1000)

    if (-not $exited) {
        try { $process.Kill($true) } catch { }
    }

    $process.WaitForExit()

    return [pscustomobject]@{
        ExitCode = $exited ? $process.ExitCode : $null
        TimedOut = -not $exited
        Seconds  = [math]::Round($watch.Elapsed.TotalSeconds, 1)
        StdOut   = $stdout.Result
        StdErr   = $stderr.Result
    }
}

function Get-ErrorLine($Result) {
    if ($Result.TimedOut) {
        return "hung, killed after $($Result.Seconds)s"
    }

    $lines = "$($Result.StdErr)`n$($Result.StdOut)" -split "`r?`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ }
    $line = $lines | Where-Object { $_ -match '(?i)error|cannot|denied|too old|refused|timeout|not found|failed' } | Select-Object -First 1
    $line ??= ($lines | Select-Object -First 1)
    $line ??= "exit code $($Result.ExitCode), no output"

    return $line.Length -gt 240 ? $line.Substring(0, 240) + '...' : $line
}

function Get-DockerPipe {
    try {
        return @([IO.Directory]::GetFiles('\\.\pipe\') | ForEach-Object { $_.Substring(9) } | Where-Object { $_ -match 'docker' })
    } catch {
        return @("error: $($_.Exception.Message)")
    }
}

# Sends an unversioned 'GET /_ping' over the named pipe. It needs neither the
# CLI nor API version negotiation, so it separates a daemon that does not answer
# from a CLI that cannot talk to it.
function Test-DockerPipe([string] $Name = $DockerPipeName, [int] $TimeoutMilliseconds = 5000) {
    if ((Get-DockerPipe) -notcontains $Name) {
        return 'no pipe'
    }

    $pipe = [IO.Pipes.NamedPipeClientStream]::new('.', $Name, [IO.Pipes.PipeDirection]::InOut, [IO.Pipes.PipeOptions]::Asynchronous)

    try {
        $pipe.Connect($TimeoutMilliseconds)
        $request = [Text.Encoding]::ASCII.GetBytes("GET /_ping HTTP/1.1`r`nHost: docker`r`nConnection: close`r`n`r`n")
        $pipe.Write($request, 0, $request.Length)
        $pipe.Flush()

        $buffer = [byte[]]::new(2048)
        $read = $pipe.ReadAsync($buffer, 0, $buffer.Length)

        if (-not $read.Wait($TimeoutMilliseconds)) {
            return 'connected, no response'
        }

        $response = [Text.Encoding]::ASCII.GetString($buffer, 0, $read.Result) -split "`r?`n"
        $apiVersion = $response | Where-Object { $_ -match '^Api-Version:\s*(.+)$' } | ForEach-Object { $Matches[1] } | Select-Object -First 1
        return $apiVersion ? "$($response[0]) (Api-Version $apiVersion)" : $response[0]
    } catch {
        $exception = $_.Exception
        while ($exception.InnerException) { $exception = $exception.InnerException }
        return "$($exception.GetType().Name): $($exception.Message)"
    } finally {
        $pipe.Dispose()
    }
}

function Get-BootTime {
    return (Get-CimInstance -ClassName Win32_OperatingSystem).LastBootUpTime
}

function Get-DockerServiceState([datetime] $BootTime) {
    $service = Get-CimInstance -ClassName Win32_Service -Filter "Name='docker'" -ErrorAction SilentlyContinue

    if (-not $service) {
        return [ordered]@{ exists = $false }
    }

    $process = $service.ProcessId ? (Get-Process -Id $service.ProcessId -ErrorAction SilentlyContinue) : $null

    return [ordered]@{
        exists                = $true
        state                 = $service.State
        start_mode            = $service.StartMode
        delayed_auto_start    = $service.DelayedAutoStart
        process_id            = $service.ProcessId
        started_after_boot_s  = $process ? [int] ($process.StartTime - $BootTime).TotalSeconds : $null
        win32_exit_code       = $service.ExitCode
        service_exit_code     = $service.ServiceSpecificExitCode
        path_name             = $service.PathName
    }
}

function Split-CommandLine([string] $CommandLine) {
    if ($CommandLine -match '^\s*"([^"]+)"\s*(.*)$' -or $CommandLine -match '^\s*(.+?\.exe)\s*(.*)$') {
        return [pscustomobject]@{ FilePath = $Matches[1]; Arguments = $Matches[2] }
    }

    return $null
}

function Get-LoadSnapshot {
    $cores = [Environment]::ProcessorCount

    (Get-Counter -Counter '\Processor(_Total)\% Processor Time', '\PhysicalDisk(_Total)\% Disk Time', '\PhysicalDisk(_Total)\Avg. Disk Queue Length', '\Memory\Available MBytes' -ErrorAction SilentlyContinue).CounterSamples |
        Select-Object -Property Path, @{ Name = 'Value'; Expression = { [math]::Round($_.CookedValue, 1) } } |
        Format-Table -AutoSize

    (Get-Counter -Counter '\Process(*)\% Processor Time' -ErrorAction SilentlyContinue).CounterSamples |
        Where-Object InstanceName -NotIn '_total', 'idle' |
        Sort-Object -Property CookedValue -Descending |
        Select-Object -First 12 -Property @{ Name = 'Process'; Expression = { $_.InstanceName } }, @{ Name = 'CPU %'; Expression = { [math]::Round($_.CookedValue / $cores, 1) } } |
        Format-Table -AutoSize
}

function Get-DockerProcess {
    Get-Process -Name dockerd, docker, containerd, vmcompute, vmmem* -ErrorAction SilentlyContinue |
        Select-Object -Property Id, Name, StartTime, CPU, @{ Name = 'WS (MB)'; Expression = { [int] ($_.WorkingSet64 / 1MB) } } |
        Format-Table -AutoSize
}

function Get-RelatedService {
    Get-Service -Name docker, hns, vmcompute, vmms, WinNat, nvagent, sharedaccess -ErrorAction SilentlyContinue |
        Select-Object -Property Name, DisplayName, Status, StartType |
        Format-Table -AutoSize
}

function Format-Event {
    process {
        '{0:yyyy-MM-dd HH:mm:ss.fff} {1,-11} {2} {3}: {4}' -f $_.TimeCreated, $_.LevelDisplayName, $_.ProviderName, $_.Id, ($_.Message -replace '\s*\r?\n\s*', ' | ')
    }
}

function Stop-DockerService {
    Write-Log 'Stopping the docker service.'
    Write-Log ((sc.exe stop docker | Out-String) -replace '\s+', ' ').Trim()

    $watch = [Diagnostics.Stopwatch]::StartNew()

    while ((Get-Service -Name docker -ErrorAction SilentlyContinue).Status -ne 'Stopped' -and $watch.Elapsed.TotalSeconds -lt 60) {
        Start-Sleep -Seconds 1
    }

    Write-Log "The docker service is '$((Get-Service -Name docker -ErrorAction SilentlyContinue).Status)' after $([int] $watch.Elapsed.TotalSeconds)s."

    $dockerd = @(Get-Process -Name dockerd -ErrorAction SilentlyContinue)

    if ($dockerd) {
        Write-Log "Killing the remaining dockerd process(es) $($dockerd.Id -join ', ')."
        $dockerd | Stop-Process -Force
    }
}

function Wait-DockerDaemon([string] $Phase, [int] $Timeout) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $errors = [ordered]@{}
    $dockerdIds = [Collections.Generic.SortedSet[int]]::new()
    $attempts = 0
    $hung = 0
    $firstPing = $null
    $ready = $false
    $nextLoadSnapshot = 0

    Write-Log "[$Phase] Polling the Docker daemon for up to $Timeout seconds."

    while ($watch.Elapsed.TotalSeconds -lt $Timeout) {
        $attempts++

        $service = Get-Service -Name docker -ErrorAction SilentlyContinue
        $dockerd = @(Get-Process -Name dockerd -ErrorAction SilentlyContinue)
        $dockerd | ForEach-Object { [void] $dockerdIds.Add($_.Id) }
        $pipes = Get-DockerPipe
        $ping = Test-DockerPipe

        if ($null -eq $firstPing -and $ping -like 'HTTP/1.1 200*') {
            $firstPing = [math]::Round($watch.Elapsed.TotalSeconds, 1)
        }

        $info = Invoke-Process -FilePath $DockerCli -ArgumentList 'info' -TimeoutSeconds 30
        $ok = $info.ExitCode -eq 0
        $message = $ok ? 'ok' : (Get-ErrorLine $info)

        if ($info.TimedOut) {
            $hung++
        }

        if (-not $ok) {
            $errors[$message] = 1 + ($errors[$message] ?? 0)
        }

        Write-Log ("[{0}] #{1} service={2} dockerd={3} pipes={4} ping='{5}' info={6}s {7}" -f
            $Phase,
            $attempts,
            ($service ? $service.Status : 'missing'),
            ($dockerd ? ($dockerd.Id -join ',') : '-'),
            ($pipes ? ($pipes -join ',') : '-'),
            $ping,
            $info.Seconds,
            $message)

        if ($ok) {
            $ready = $true
            break
        }

        if ($watch.Elapsed.TotalSeconds -ge $nextLoadSnapshot) {
            Write-Section "[$Phase] Load at +$([int] $watch.Elapsed.TotalSeconds)s" { Get-LoadSnapshot; Get-DockerProcess } "$Phase-load.log"
            $nextLoadSnapshot += 60
        }

        Start-Sleep -Seconds 2
    }

    $result = [ordered]@{
        ready           = $ready
        seconds         = [math]::Round($watch.Elapsed.TotalSeconds, 1)
        attempts        = $attempts
        hung_attempts   = $hung
        first_ping_ok_s = $firstPing
        dockerd_pids    = @($dockerdIds)
        errors          = @($errors.GetEnumerator() | ForEach-Object { [ordered]@{ message = $_.Key; count = $_.Value } })
    }

    if ($ready) {
        Write-Log "[$Phase] The Docker daemon answered after $($result.seconds)s and $attempts attempt(s)."
    } else {
        Write-Host "::warning::[$Phase] The Docker daemon did not answer within $Timeout seconds."
        Write-Log "[$Phase] The Docker daemon did not answer within $Timeout seconds."

        # Rules out an API version the daemon rejects.
        $withoutApiVersion = Invoke-Process -FilePath $DockerCli -ArgumentList 'info' -TimeoutSeconds 30 -RemoveEnvironment 'DOCKER_API_VERSION'
        $result.info_without_api_version = $withoutApiVersion.ExitCode -eq 0 ? 'ok' : (Get-ErrorLine $withoutApiVersion)
        Write-Log "[$Phase] 'docker info' without DOCKER_API_VERSION: $($result.info_without_api_version)"
    }

    if ($dockerdIds.Count -gt 1) {
        Write-Log "[$Phase] Saw $($dockerdIds.Count) dockerd PIDs ($($dockerdIds -join ', ')): dockerd exited and started again."
    }

    return $result
}

function Save-EngineInfo($Result) {
    $version = Invoke-Process -FilePath $DockerCli -ArgumentList 'version', '--format', '{{json .}}'

    try {
        $json = $version.StdOut | ConvertFrom-Json
        $Result.engine_version = $json.Server.Version
        $Result.engine_api_version = $json.Server.ApiVersion
        $Result.engine_min_api_version = $json.Server.MinAPIVersion
        $Result.engine_os = $json.Server.Os
    } catch {
        Write-Log "Cannot parse 'docker version': $($_.Exception.Message)"
    }

    Write-Section 'docker version' { (Invoke-Process -FilePath $DockerCli -ArgumentList 'version').StdOut } 'engine.log'
    Write-Section 'docker info' { (Invoke-Process -FilePath $DockerCli -ArgumentList 'info').StdOut } 'engine.log'
}

function Invoke-Snapshot {
    $result = Read-Result
    $boot = Get-BootTime
    $now = Get-Date
    $service = Get-DockerServiceState $boot
    $dockerd = $service.exists ? (Split-CommandLine $service.path_name) : $null
    $currentVersion = Get-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' -ErrorAction SilentlyContinue

    $result.runner = $env:RUNNER_LABEL ?? $env:ImageOS
    $result.run = $env:RUN_INDEX
    $result.image_os = $env:ImageOS
    $result.image_version = $env:ImageVersion
    $result.runner_name = $env:RUNNER_NAME
    $result.os_build = "$($currentVersion.CurrentBuild).$($currentVersion.UBR)"
    $result.boot_time = $boot.ToString('o')
    $result.snapshot_time = $now.ToString('o')
    $result.uptime_at_snapshot_s = [int] ($now - $boot).TotalSeconds
    $result.cpu_count = [Environment]::ProcessorCount
    $result.memory_gb = [math]::Round((Get-CimInstance -ClassName Win32_ComputerSystem).TotalPhysicalMemory / 1GB, 1)
    $result.service_at_start = $service
    $result.pipes_at_start = @(Get-DockerPipe)
    $result.ping_at_start = Test-DockerPipe
    $result.docker_endpoint = $DockerEndpoint
    $result.docker_cli_path = $DockerCli
    $result.docker_cli_version = (Invoke-Process -FilePath $DockerCli -ArgumentList '--version').StdOut.Trim()
    $result.dockerd_version = $dockerd ? (Invoke-Process -FilePath $dockerd.FilePath -ArgumentList '--version').StdOut.Trim() : $null
    $result.docker_env = @(Get-ChildItem -Path env: | Where-Object Name -Like 'DOCKER*' | ForEach-Object { "$($_.Name)=$($_.Value)" })

    Save-Result $result

    Write-Section 'Runner' { $result | ConvertTo-Json -Depth 5 }
    Write-Section 'Docker service' {
        $service | ConvertTo-Json
        sc.exe qc docker
        sc.exe queryex docker
        sc.exe qfailure docker
    }
    Write-Section 'Related services' { Get-RelatedService }
    Write-Section 'Docker processes' { Get-DockerProcess }
    Write-Section 'Docker configuration' {
        'Environment:'
        $result.docker_env
        ''
        $daemonConfig = Join-Path $env:ProgramData 'docker\config\daemon.json'
        "${daemonConfig}:"
        try { Get-Content -LiteralPath $daemonConfig -Raw -ErrorAction Stop } catch { "($($_.Exception.Message))" }
        ''
        $cliConfig = Join-Path ($env:DOCKER_CONFIG ?? (Join-Path $HOME '.docker')) 'config.json'
        "${cliConfig} (auths redacted):"
        if (Test-Path -LiteralPath $cliConfig) {
            $config = Get-Content -LiteralPath $cliConfig -Raw | ConvertFrom-Json -AsHashtable
            if ($config.auths) { $config.auths = @($config.auths.Keys) }
            $config | ConvertTo-Json -Depth 5
        } else {
            '(missing)'
        }
        ''
        'docker context ls:'
        (Invoke-Process -FilePath $DockerCli -ArgumentList 'context', 'ls').StdOut
    }
    Write-Section 'Load at job start' { Get-LoadSnapshot }
}

function Invoke-Wait {
    $result = Read-Result
    $wait = Wait-DockerDaemon -Phase 'initial' -Timeout $TimeoutSeconds
    $result.initial = $wait

    if ($wait.ready) {
        Save-EngineInfo $result
    }

    Save-Result $result
    Set-Output 'ready' ($wait.ready ? 'true' : 'false')
}

function Invoke-Restart {
    $result = Read-Result

    Stop-DockerService
    Write-Log 'Starting the docker service.'
    Write-Log ((sc.exe start docker | Out-String) -replace '\s+', ' ').Trim()

    $wait = Wait-DockerDaemon -Phase 'restart' -Timeout $TimeoutSeconds
    $result.restart = $wait

    if ($wait.ready) {
        Save-EngineInfo $result
    }

    Save-Result $result
    Set-Output 'ready' ($wait.ready ? 'true' : 'false')
}

function Invoke-Foreground {
    $result = Read-Result
    $service = Get-DockerServiceState (Get-BootTime)
    $command = $service.exists ? (Split-CommandLine $service.path_name) : $null

    if (-not $command) {
        Write-Log "Cannot read the dockerd command line from the docker service: '$($service.path_name)'."
        return
    }

    $arguments = "$(($command.Arguments -replace '--run-service', '').Trim()) --debug".Trim()
    $stdoutPath = Join-Path $OutDir 'dockerd-foreground.stdout.log'
    $stderrPath = Join-Path $OutDir 'dockerd-foreground.stderr.log'

    Stop-DockerService

    Write-Log "Starting '$($command.FilePath) $arguments' in the foreground."
    $process = Start-Process -FilePath $command.FilePath -ArgumentList $arguments -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath -NoNewWindow -PassThru
    # Caches the handle, otherwise ExitCode is empty after the process exits.
    $null = $process.Handle

    $watch = [Diagnostics.Stopwatch]::StartNew()
    $ready = $false

    while ($watch.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        if ($process.HasExited) {
            Write-Log "dockerd exited with code $($process.ExitCode)."
            break
        }

        $ping = Test-DockerPipe
        $info = Invoke-Process -FilePath $DockerCli -ArgumentList 'info' -TimeoutSeconds 30
        $ok = $info.ExitCode -eq 0
        Write-Log "[foreground] ping='$ping' info=$($info.Seconds)s $($ok ? 'ok' : (Get-ErrorLine $info))"

        if ($ok) {
            $ready = $true
            break
        }

        Start-Sleep -Seconds 2
    }

    $result.foreground = [ordered]@{
        ready     = $ready
        seconds   = [math]::Round($watch.Elapsed.TotalSeconds, 1)
        exited    = $process.HasExited
        exit_code = $process.HasExited ? $process.ExitCode : $null
    }

    if (-not $process.HasExited) {
        Stop-Process -Id $process.Id -Force
    }

    Save-Result $result

    Write-Section 'dockerd --debug stderr' { Get-Content -LiteralPath $stderrPath -ErrorAction SilentlyContinue } 'foreground.log' 300
    Write-Section 'dockerd --debug stdout' { Get-Content -LiteralPath $stdoutPath -ErrorAction SilentlyContinue } 'foreground.log' 50
}

function Invoke-Collect {
    $result = Read-Result
    $boot = Get-BootTime

    Write-Section 'Docker service now' {
        Get-DockerServiceState $boot | ConvertTo-Json
        Get-RelatedService
    }
    Write-Section 'Docker processes now' { Get-DockerProcess }
    Write-Section 'Docker named pipes now' { Get-DockerPipe; "ping: $(Test-DockerPipe)" }
    Write-Section 'Load now' { Get-LoadSnapshot }
    Write-Section 'Windows features' {
        'Containers', 'Microsoft-Hyper-V' | ForEach-Object { Get-WindowsOptionalFeature -Online -FeatureName $_ -ErrorAction SilentlyContinue } |
            Select-Object -Property FeatureName, State |
            Format-Table -AutoSize
    }
    Write-Section 'Microsoft Defender' {
        Get-MpComputerStatus -ErrorAction SilentlyContinue |
            Select-Object -Property AMRunningMode, RealTimeProtectionEnabled, QuickScanStartTime, QuickScanEndTime, FullScanStartTime, AntivirusSignatureLastUpdated |
            Format-List
        'Exclusions:'
        (Get-MpPreference -ErrorAction SilentlyContinue).ExclusionPath
    }

    $panicLog = Join-Path $env:ProgramData 'docker\panic.log'
    Write-Section "dockerd panic log ($panicLog)" {
        try { Get-Content -LiteralPath $panicLog -ErrorAction Stop } catch { "($($_.Exception.Message))" }
    } 'panic.log'

    # dockerd logs to the Application log with the source 'docker' when it runs
    # as a Windows service. Get-WinEvent fails if a provider does not exist, so
    # the query uses only the providers it finds.
    Write-Section 'Application log: docker' {
        $providers = @((Get-WinEvent -ListProvider '*docker*' -ErrorAction SilentlyContinue).Name)
        "Event providers: $($providers ? ($providers -join ', ') : '(none)')"
        if ($providers) {
            Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = $providers; StartTime = $boot } -ErrorAction SilentlyContinue |
                Sort-Object -Property TimeCreated |
                Format-Event
        }
    } 'events-docker.log' 300

    Write-Section 'System log: Service Control Manager (Docker, HNS, Hyper-V)' {
        Get-WinEvent -FilterHashtable @{ LogName = 'System'; ProviderName = 'Service Control Manager'; StartTime = $boot } -ErrorAction SilentlyContinue |
            Where-Object Message -Match 'docker|Host Network|Hyper-V|vmcompute|hns|WinNat' |
            Sort-Object -Property TimeCreated |
            Format-Event
    } 'events-scm.log'

    Write-Section 'System log: errors and warnings since boot' {
        Get-WinEvent -FilterHashtable @{ LogName = 'System'; Level = 1, 2, 3; StartTime = $boot } -ErrorAction SilentlyContinue |
            Sort-Object -Property TimeCreated |
            Format-Event
    } 'events-system.log' 100

    $channels = Get-WinEvent -ListLog '*Hyper-V-Compute*', '*Host-Network-Service*', '*Containers*', '*Hyper-V-VmSwitch*' -ErrorAction SilentlyContinue |
        Where-Object RecordCount -GT 0

    foreach ($channel in $channels) {
        $channelName = $channel.LogName
        Write-Section "Event log: $channelName" {
            Get-WinEvent -FilterHashtable @{ LogName = $channelName; StartTime = $boot } -MaxEvents 300 -ErrorAction SilentlyContinue |
                Sort-Object -Property TimeCreated |
                Format-Event
        } "events-$($channelName -replace '[\\/ ]', '_').log" 50
    }

    if ($env:GITHUB_STEP_SUMMARY) {
        Format-SummaryTable @($result) | Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY
    }
}

function Format-Phase($Phase) {
    if (-not $Phase) {
        return '-'
    }

    return $Phase.ready ? "ready after $($Phase.seconds)s" : "**not ready** after $($Phase.seconds)s"
}

function Format-Cell($Value) {
    return "$($Value ?? '-')" -replace '\|', '\|' -replace '\r?\n', ' '
}

function Format-SummaryTable($Results) {
    '| Job | Image | OS build | Uptime at start | Service at start | dockerd started after boot | Initial wait | Hung `docker info` | Most frequent error | Restart | Foreground | Engine |'
    '|---|---|---|---|---|---|---|---|---|---|---|---|'

    foreach ($result in $Results) {
        $service = $result.service_at_start
        $topError = $result.initial.errors | Sort-Object -Property { $_.count } -Descending | Select-Object -First 1

        '| {0} | {1} | {2} | {3}s | {4} | {5} | {6} | {7} | {8} | {9} | {10} | {11} |' -f
            (Format-Cell "$($result.runner) #$($result.run)"),
            (Format-Cell $result.image_version),
            (Format-Cell $result.os_build),
            (Format-Cell $result.uptime_at_snapshot_s),
            (Format-Cell ($service.exists ? "$($service.state) ($($service.start_mode))" : 'missing')),
            (Format-Cell ($null -ne $service.started_after_boot_s ? "$($service.started_after_boot_s)s" : $null)),
            (Format-Phase $result.initial),
            (Format-Cell $result.initial.hung_attempts),
            (Format-Cell ($topError ? "$($topError.message) (x$($topError.count))" : $null)),
            (Format-Phase $result.restart),
            (Format-Phase $result.foreground),
            (Format-Cell $result.engine_version)
    }
}

function Invoke-Summarize {
    $results = @(Get-ChildItem -LiteralPath $Path -Filter 'result.json' -Recurse -ErrorAction SilentlyContinue |
        ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json -AsHashtable } |
        Sort-Object -Property { $_.runner }, { [int] $_.run })

    $lines = @('# Windows Docker daemon', '')

    foreach ($group in ($results | Group-Object -Property { $_.runner })) {
        $notReady = @($group.Group | Where-Object { -not $_.initial.ready }).Count
        $lines += "- **$($group.Name)**: the daemon did not answer within the initial wait in $notReady of $($group.Count) jobs."
    }

    $lines += ''
    $lines += Format-SummaryTable $results

    $lines | ForEach-Object { Write-Host $_ }

    if ($env:GITHUB_STEP_SUMMARY) {
        $lines | Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY
    }
}

$DockerEndpoint = $null
$DockerPipeName = 'docker_engine'

if ($Action -ne 'Summarize') {
    # The ping uses the pipe of the CLI's current context, so it tests the same
    # endpoint as 'docker info'.
    $DockerEndpoint = (Invoke-Process -FilePath $DockerCli -ArgumentList 'context', 'inspect', '--format', '{{.Endpoints.docker.Host}}').StdOut.Trim()

    if ($DockerEndpoint -match '/pipe/(\S+)$') {
        $DockerPipeName = $Matches[1]
    }
}

switch ($Action) {
    'Snapshot' { Invoke-Snapshot }
    'Wait' { Invoke-Wait }
    'Restart' { Invoke-Restart }
    'Foreground' { Invoke-Foreground }
    'Collect' { Invoke-Collect }
    'Summarize' { Invoke-Summarize }
}

# The Actions pwsh wrapper exits with $LASTEXITCODE, which sc.exe may have set.
exit 0
