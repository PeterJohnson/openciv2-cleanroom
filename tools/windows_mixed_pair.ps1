# Interactive, local Windows pair. Create a file named STOP in the run directory
# after saving checkpoints. Closing either peer also ends the experiment.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Original,
    [Parameter(Mandatory)][string]$Desktop,
    [Parameter(Mandatory)][string]$Content,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidateRange(1,240)][int]$Minutes = 15
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($OutputDirectory)
$Content = (Resolve-Path -LiteralPath $Content).Path
foreach ($dir in "$PSScriptRoot\..",$Original,$Desktop,$Content) {
    if ($root.StartsWith((Resolve-Path -LiteralPath $dir).Path + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Keep private test files outside the checkout and source directories.'
    }
}
if (Test-Path -LiteralPath $root) { throw 'Use a fresh private output directory.' }
if (Get-Process -Name civ2,OpenCiv2.Desktop,OpenCiv2.Desktop.Automation -ErrorAction SilentlyContinue) {
    throw 'An existing game needs review. No process was closed.'
}
New-Item -ItemType Directory -Path "$root\store","$root\wire" | Out-Null
Copy-Item -LiteralPath $Original -Destination "$root\original" -Recurse
$exe = (Resolve-Path -LiteralPath "$Desktop\OpenCiv2.Desktop.exe").Path
$game = (Resolve-Path -LiteralPath "$root\original\civ2.exe").Path
Get-FileHash -LiteralPath $game,"$root\original\XDaemon.dll",$exe,"$Desktop\OpenCiv2.Desktop.dll",
    "$Desktop\OpenCiv2.Session.dll" | Export-Csv "$root\hashes.csv" -NoTypeInformation
$owned = @()
$capture = $env:OPENCIV2_NETWORK_CAPTURE
try {
    foreach ($file in $game,$exe) {
        $options = @{ FilePath = $file; WorkingDirectory = Split-Path $file; PassThru = $true }
        if ($file -eq $exe) {
            $env:OPENCIV2_NETWORK_CAPTURE = "$root\wire"
            $options.ArgumentList = "--game new --storage-directory ""$root\store"" --checkout-content ""$Content"" --map-renderer cpu --observe ""$root\state.json"""
            $options.RedirectStandardError = "$root\desktop.err"
        }
        $p = Start-Process @options
        $owned += $p
        [pscustomobject]@{ Id=$p.Id; Path=$file; Start=$p.StartTime.Ticks } |
            Export-Csv "$root\processes.csv" -NoTypeInformation -Append
    }
    $deadline = (Get-Date).AddMinutes($Minutes)
    while ((Get-Date) -lt $deadline -and !(Test-Path -LiteralPath "$root\STOP")) {
        if ($owned[0].HasExited -or $owned[1].HasExited) { break }
        Start-Sleep -Milliseconds 500
    }
}
finally {
    $env:OPENCIV2_NETWORK_CAPTURE = $capture
    foreach ($name in 'state.json','state.json.tmp','original\XDaemon.log') {
        $path = Join-Path $root $name
        if (Test-Path -LiteralPath $path) {
            Copy-Item -LiteralPath $path -Destination "$path.before-close" -ErrorAction Continue
        }
    }
    # Use only the original process objects. Never look up a replacement by PID.
    foreach ($p in $owned) {
        try { if (!$p.HasExited) { $null = $p.CloseMainWindow() } }
        catch { Write-Warning $_ }
    }
    foreach ($p in $owned) {
        try {
            if (!$p.WaitForExit(8000) -and !$p.Responding) {
                $p.Kill($true)
                $null = $p.WaitForExit(5000)
            }
            "$($p.Id) exited=$($p.HasExited)" | Add-Content "$root\cleanup.txt"
        } catch { Write-Warning $_ }
    }
    if ($owned | Where-Object { !$_.HasExited }) { throw 'Check processes.csv for a remaining confirmation dialog.' }
}
