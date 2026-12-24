# PowerShell 7 on Windows. Smoke test only. No socket or policy changes.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Original,
    [Parameter(Mandatory)][string]$Desktop,
    [Parameter(Mandatory)][string]$Runtime,
    [Parameter(Mandatory)][string]$Content,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot\..").Path + '\'
$output = [IO.Path]::GetFullPath($OutputDirectory)
if ($output.StartsWith($repo, [StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $output)) {
    throw 'Choose a new private output directory outside the checkout.'
}
if ((wsb list --raw | ConvertFrom-Json).WindowsSandboxEnvironments.Count -or $LASTEXITCODE) {
    throw 'An existing guest must be left alone.'
}
$paths = [ordered]@{ Original = $Original; Desktop = $Desktop; Runtime = $Runtime; Content = $Content }
foreach ($file in 'Original\civ2.exe','Original\XDaemon.dll','Desktop\OpenCiv2.Desktop.exe',
                  'Runtime\host\fxr','Content\assets','Content\fonts') {
    $key, $relative = $file.Split('\', 2)
    if (!(Test-Path -LiteralPath (Join-Path $paths[$key] $relative))) { throw "Missing $file" }
}
New-Item -ItemType Directory -Path $output | Out-Null
$paths.Results = $output
$folders = foreach ($key in $paths.Keys) {
    $path = [Security.SecurityElement]::Escape((Resolve-Path -LiteralPath $paths[$key]).Path)
    $readOnly = if ($key -eq 'Results') { 'false' } else { 'true' }
    "<MappedFolder><HostFolder>$path</HostFolder><SandboxFolder>C:\M6$key</SandboxFolder><ReadOnly>$readOnly</ReadOnly></MappedFolder>"
}
$config = "<Configuration><Networking>Disable</Networking><ClipboardRedirection>Disable</ClipboardRedirection><MappedFolders>$($folders -join '')</MappedFolders></Configuration>"
$probe = {
    $ErrorActionPreference = 'Stop'
    if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path C:\M6Results)) { throw 'Wrong guest' }
    $log = 'C:\M6Results\launch.txt'
    $started = Get-Date
    $owned = @()
    $env:DOTNET_ROOT = $env:DOTNET_ROOT_X64 = 'C:\M6Runtime'
    try {
        Copy-Item C:\M6Original C:\Game -Recurse
        New-Item -ItemType Directory C:\Store | Out-Null
        $runtime = Get-ChildItem C:\Windows\WinSxS\x86*directplay4*\dplayx.dll | Where-Object {
            (Get-FileHash $_.FullName).Hash -eq 'FB780F6029F0BD474A4A2D49F9D9D9F2653ED884C5A9B7AA2A564919447941C8' -and
            (Get-AuthenticodeSignature $_.FullName).Status -eq 'Valid'
        } | Select-Object -First 1
        if (!$runtime) { throw 'Missing verified guest DirectPlay runtime from increment 202' }
        Copy-Item -LiteralPath $runtime.FullName -Destination C:\Game -ErrorAction Stop
        foreach ($file in 'C:\Game\civ2.exe','C:\Game\XDaemon.dll','C:\M6Desktop\OpenCiv2.Desktop.exe',
                          'C:\M6Desktop\OpenCiv2.Desktop.dll','C:\M6Desktop\OpenCiv2.Session.dll') {
            "$file $((Get-FileHash $file).Hash)" | Add-Content $log
        }
        foreach ($file in 'C:\Game\civ2.exe','C:\M6Desktop\OpenCiv2.Desktop.exe') {
            $options = @{ FilePath = $file; WorkingDirectory = Split-Path $file; PassThru = $true }
            if ($file -like '*Desktop.exe') {
                $options.ArgumentList = '--game new --storage-directory C:\Store --checkout-content C:\M6Content --map-renderer cpu --observe C:\M6Results\state.json'
                $options.RedirectStandardError = 'C:\M6Results\desktop.err'
            }
            try {
                $p = Start-Process @options
                $owned += $p
                "started $($p.Id) $file $($p.StartTime.ToUniversalTime().ToString('o'))" | Add-Content $log
            } catch { "launch failed $file $_" | Add-Content $log }
        }
        $deadline = (Get-Date).AddSeconds(45)
        do {
            Start-Sleep -Seconds 1
            foreach ($p in $owned) { $p.Refresh() }
        } while ((Get-Date) -lt $deadline -and @($owned | Where-Object { !$_.HasExited -and !$_.MainWindowHandle }).Count)
        foreach ($p in $owned) {
            if ($p.HasExited) { "exit $($p.Id) $($p.ExitCode)" | Add-Content $log }
            elseif ($p.MainWindowHandle -and $p.Responding) { "window $($p.Id) $($p.MainWindowTitle)" | Add-Content $log }
        }
    } catch { "error $_" | Add-Content $log }
    finally {
        Get-WinEvent -FilterHashtable @{ LogName='Microsoft-Windows-CodeIntegrity/Operational'; Id=3077; StartTime=$started } -ErrorAction SilentlyContinue |
            Select-Object TimeCreated,Id,Message | Export-Csv C:\M6Results\blocked.csv -NoTypeInformation
        foreach ($p in $owned) {
            if (!$p.HasExited) { $null = $p.CloseMainWindow() }
        }
        foreach ($p in $owned) {
            if (!$p.WaitForExit(5000)) { $p.Kill(); $null = $p.WaitForExit(5000) }
            "closed $($p.Id) $($p.HasExited)" | Add-Content $log
        }
        'finished' | Add-Content $log
    }
}
$id = $null
try {
    $result = wsb start --config $config
    if ($LASTEXITCODE -or "$result" -notmatch '(?i)\b[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}\b') { throw "$result" }
    $id = $Matches[0]
    $id | Set-Content "$output\guest.txt"
    wsb connect --id $id
    if ($LASTEXITCODE) { throw 'Cannot open guest desktop' }
    $body = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($probe.ToString()))
    $deadline = (Get-Date).AddSeconds(90)
    do {
        Start-Sleep -Seconds 4
        $worker = Start-Process -FilePath wsb.exe -WindowStyle Hidden -PassThru -ArgumentList @(
            'exec','--id',$id,'-r','ExistingLogin','-c',"`"powershell.exe -NoProfile -EncodedCommand $body`""
        ) -RedirectStandardOutput "$output\exec.txt" -RedirectStandardError "$output\exec.err"
        try {
            [pscustomobject]@{ Id=$worker.Id; Path=$worker.Path; Start=$worker.StartTime.Ticks } |
                Export-Csv "$output\workers.csv" -Append -NoTypeInformation
            if (!$worker.WaitForExit(120000)) { throw 'Guest launch check timed out' }
        } finally {
            if (!$worker.HasExited) { $worker.Kill(); $worker.WaitForExit() }
            $worker.Dispose()
        }
        $reply = Get-Content "$output\exec.txt","$output\exec.err"
        if ("$reply" -notmatch '0x80070520') { break }
    } while ((Get-Date) -lt $deadline)
    if (!(Test-Path "$output\launch.txt")) { throw "Guest launch did not produce evidence. $reply" }
    $report = Get-Content "$output\launch.txt"
    $report
    if (@($report -match '^window ').Count -ne 2 -or $report[-1] -ne 'finished') { throw 'Peer launch check failed' }
}
finally {
    if ($id) {
        wsb stop --id $id
        if ($LASTEXITCODE) { throw "Check guest cleanup for $id" }
    }
}
