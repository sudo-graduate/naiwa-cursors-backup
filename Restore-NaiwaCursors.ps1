#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess)]
param()

$ErrorActionPreference = 'Stop'
function Get-VerifiedFileHash([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') }
    finally { $stream.Dispose(); $sha.Dispose() }
}
$config = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'settings.json') -Encoding UTF8 -Raw | ConvertFrom-Json
$cursorDirectory = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Cursors\NaiwaCursors'
$keeperFile = Join-Path $cursorDirectory 'NaiwaCursorKeeper.exe'
$taskName = 'NaiwaCursors - Keep Cursor Theme'
$userIdentity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
$cursorKey = 'HKCU:\Control Panel\Cursors'
$themeKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes'
$accessibilityKey = 'HKCU:\Software\Microsoft\Accessibility'

if ($config.scheme -ne 'NaiwaCursors' -or @($config.cursors).Count -ne 17) {
    throw 'The package must contain the 17-role NaiwaCursors scheme.'
}

$files = @($config.cursors | ForEach-Object {
    [pscustomobject]@{
        Source = Join-Path (Join-Path $PSScriptRoot 'cursors') $_.file
        Destination = Join-Path $cursorDirectory $_.file
        Sha256 = $_.sha256
    }
})
$files += [pscustomobject]@{
    Source = Join-Path (Join-Path $PSScriptRoot 'keeper') 'NaiwaCursorKeeper.exe'
    Destination = $keeperFile
    Sha256 = $config.personSelectKeeper.sha256
}
foreach ($file in $files) {
    if ((Get-VerifiedFileHash $file.Source) -ne $file.Sha256) {
        throw "Backup integrity check failed for $($file.Source)"
    }
}

$existingTask = Get-ScheduledTask -TaskName $taskName -TaskPath '\' -ErrorAction SilentlyContinue
if ($existingTask -and ($existingTask.Actions.Count -ne 1 -or $existingTask.Actions[0].Execute -ne $keeperFile)) {
    throw "The task named '$taskName' points to a different program."
}
if (-not $PSCmdlet.ShouldProcess($userIdentity.Name, 'Restore the 17 NaiwaCursors files, settings and size recovery task')) {
    return
}

$null = New-Item -ItemType Directory -Path $cursorDirectory -Force
$changes = @($files | Where-Object {
    -not (Test-Path -LiteralPath $_.Destination -PathType Leaf) -or
    (Get-VerifiedFileHash $_.Destination) -ne $_.Sha256
})
$existingKeeperWillChange = $existingTask -and $keeperFile -in $changes.Destination
try {
    if ($existingKeeperWillChange) {
        Stop-ScheduledTask -TaskName $taskName -TaskPath '\'
        for ($attempt = 0; $attempt -lt 30; $attempt++) {
            $running = Get-Process -Name NaiwaCursorKeeper -ErrorAction SilentlyContinue | Where-Object Path -eq $keeperFile
            if (-not $running) { break }
            Start-Sleep -Milliseconds 100
        }
        if ($running) { throw 'The previous cursor helper is still running.' }
    }

    foreach ($file in $changes) {
        $temporary = Join-Path $cursorDirectory ([IO.Path]::GetRandomFileName())
        try {
            Copy-Item -LiteralPath $file.Source -Destination $temporary
            if (Test-Path -LiteralPath $file.Destination -PathType Leaf) {
                $previousFile = "$($file.Destination).previous-$(Get-Date -Format 'yyyyMMddHHmmssfff')"
                [IO.File]::Replace($temporary, $file.Destination, $previousFile)
            } else {
                [IO.File]::Move($temporary, $file.Destination)
            }
        } finally {
            if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary }
        }
    }

    $schemesKey = Join-Path $cursorKey 'Schemes'
    foreach ($key in @($cursorKey, $schemesKey, $themeKey, $accessibilityKey)) {
        if (-not (Test-Path -LiteralPath $key)) { $null = New-Item -Path $key -Force }
    }
    $paths = foreach ($entry in $config.cursors) {
        $path = Join-Path $cursorDirectory $entry.file
        $null = New-ItemProperty -LiteralPath $cursorKey -Name $entry.role -Value $path -PropertyType ExpandString -Force
        $path
    }
    $null = New-ItemProperty -LiteralPath $schemesKey -Name $config.scheme -Value ($paths -join ',') -PropertyType ExpandString -Force
    Set-Item -LiteralPath $cursorKey -Value $config.scheme
    $null = New-ItemProperty -LiteralPath $cursorKey -Name 'Scheme Source' -Value $config.schemeSource -PropertyType DWord -Force
    $null = New-ItemProperty -LiteralPath $cursorKey -Name CursorBaseSize -Value $config.cursorBaseSize -PropertyType DWord -Force
    $null = New-ItemProperty -LiteralPath $accessibilityKey -Name CursorSize -Value $config.accessibilityCursorSize -PropertyType DWord -Force
    $null = New-ItemProperty -LiteralPath $accessibilityKey -Name CursorType -Value $config.accessibilityCursorType -PropertyType DWord -Force
    $null = New-ItemProperty -LiteralPath $themeKey -Name ThemeChangesMousePointers -Value $config.themeChangesMousePointers -PropertyType DWord -Force

    if (-not ('NaiwaBackup.CursorRefresh' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace NaiwaBackup {
    public static class CursorRefresh {
        [DllImport("user32.dll")]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll", ExactSpelling = true)]
        public static extern bool SystemParametersInfoW(uint action, uint parameter, IntPtr value, uint flags);
    }
}
'@
    }
    $null = [NaiwaBackup.CursorRefresh]::SetProcessDpiAwarenessContext([IntPtr](-4))
    $refreshSucceeded = [NaiwaBackup.CursorRefresh]::SystemParametersInfoW(0x0057, 0, [IntPtr]::Zero, 0)

    $action = New-ScheduledTaskAction -Execute $keeperFile -WorkingDirectory $cursorDirectory
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $userIdentity.Name
    $principal = New-ScheduledTaskPrincipal -UserId $userIdentity.User.Value -LogonType Interactive -RunLevel Limited
    $taskSettings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
        -MultipleInstances IgnoreNew -StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero) `
        -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)
    $task = New-ScheduledTask -Action $action -Trigger $trigger -Principal $principal -Settings $taskSettings `
        -Description 'Keeps the 17 NaiwaCursors states at the chosen size and restores them after theme reloads.'
    Register-ScheduledTask -TaskName $taskName -TaskPath '\' -InputObject $task -Force | Out-Null
    Start-ScheduledTask -TaskName $taskName -TaskPath '\'
    $extraInstaller = Join-Path $PSScriptRoot 'Install-NaiwaExtras.ps1'
    if (Test-Path -LiteralPath $extraInstaller -PathType Leaf) { & $extraInstaller }
    if (-not $refreshSucceeded) { Write-Warning 'Windows declined the immediate refresh. The cursor settings have been saved.' }
    Write-Output 'NaiwaCursors restored for the current Windows account.'
} catch {
    if ($existingKeeperWillChange -and (Test-Path -LiteralPath $keeperFile -PathType Leaf)) {
        Start-ScheduledTask -TaskName $taskName -TaskPath '\' -ErrorAction SilentlyContinue
    }
    throw
}
