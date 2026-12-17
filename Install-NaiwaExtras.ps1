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
$sourceRoot = Join-Path $PSScriptRoot 'extension'
$manifestPath = Join-Path $sourceRoot 'extension-manifest.json'
$manifest = Get-Content -LiteralPath $manifestPath -Encoding UTF8 -Raw | ConvertFrom-Json
$cursorDirectory = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Cursors\NaiwaCursors'
$extraDirectory = Join-Path $cursorDirectory 'extras'
$programRoot = Join-Path $cursorDirectory 'extensions'
$programDirectory = Join-Path $programRoot ('v1-' + $manifest.dllSha256.Substring(0, 12).ToLowerInvariant())
$keeperFile = Join-Path $programDirectory 'NaiwaCursorAppKeeper.exe'
$taskName = 'NaiwaCursors - Extra App Cursors'
$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
$activeScheme = (Get-Item -LiteralPath 'HKCU:\Control Panel\Cursors').GetValue('')
if ($activeScheme -ne 'NaiwaCursors') { throw 'Restore the NaiwaCursors scheme before adding its app cursors.' }
if (@($manifest.files).Count -ne 23) { throw 'The extension must include 21 cursors and two program files.' }

$files = foreach ($item in $manifest.files) {
    if ($item.path -notmatch '^(cursors|bin)/[a-zA-Z0-9._-]+$') { throw 'Invalid package path.' }
    $source = Join-Path $sourceRoot ($item.path.Replace('/', '\'))
    if (-not (Test-Path -LiteralPath $source -PathType Leaf) -or
        (Get-VerifiedFileHash $source) -ne $item.sha256) {
        throw "Integrity check failed for $($item.path)."
    }
    $targetFolder = if ($item.path.StartsWith('cursors/')) { $extraDirectory } else { $programDirectory }
    [pscustomobject]@{ Source = $source; Destination = Join-Path $targetFolder ([IO.Path]::GetFileName($source)); Hash = $item.sha256 }
}

$existing = Get-ScheduledTask -TaskName $taskName -TaskPath '\' -ErrorAction SilentlyContinue
if ($existing) {
    $prefix = [IO.Path]::GetFullPath($programRoot).TrimEnd('\') + '\'
    $oldAction = if ($existing.Actions.Count -eq 1) { $existing.Actions[0].Execute } else { '' }
    if (-not $oldAction -or -not [IO.Path]::GetFullPath($oldAction).StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "An unrelated scheduled task already uses the name '$taskName'."
    }
}
if (-not $PSCmdlet.ShouldProcess($identity.Name, 'Install 21 extra cursors and the app cursor helper')) { return }

$changes = @($files | Where-Object {
    -not (Test-Path -LiteralPath $_.Destination -PathType Leaf) -or
    (Get-VerifiedFileHash $_.Destination) -ne $_.Hash
})
$stopped = $false
if ($existing -and $existing.State -eq 'Running' -and ($changes.Count -gt 0 -or $oldAction -ne $keeperFile)) {
    Stop-ScheduledTask -TaskName $taskName -TaskPath '\'
    $stopped = $true
    for ($attempt = 0; $attempt -lt 50; $attempt++) {
        $running = @(Get-Process -Name NaiwaCursorAppKeeper -ErrorAction SilentlyContinue |
                     Where-Object { $_.Path -eq $oldAction })
        if ($running.Count -eq 0) { break }
        Start-Sleep -Milliseconds 100
    }
    if ($running.Count -gt 0) {
        Start-ScheduledTask -TaskName $taskName -TaskPath '\' -ErrorAction SilentlyContinue
        throw 'The previous cursor helper did not stop; no cursor files were changed.'
    }
}
$changedFiles = [Collections.Generic.List[object]]::new()
$registered = $false
try {
    $null = New-Item -ItemType Directory -Path $extraDirectory, $programDirectory -Force
    $backupDirectory = $null
    foreach ($file in $changes) {
        $previousFile = $null
        if (Test-Path -LiteralPath $file.Destination -PathType Leaf) {
            if (-not $backupDirectory) {
                $backupDirectory = Join-Path $cursorDirectory ('extras-backup-' + (Get-Date -Format 'yyyyMMddHHmmssfff'))
                $null = New-Item -ItemType Directory -Path $backupDirectory -Force
            }
            $previousFile = Join-Path $backupDirectory ([IO.Path]::GetFileName($file.Destination))
            Copy-Item -LiteralPath $file.Destination -Destination $previousFile
        }
        $temporary = Join-Path ([IO.Path]::GetDirectoryName($file.Destination)) ([IO.Path]::GetRandomFileName())
        try {
            Copy-Item -LiteralPath $file.Source -Destination $temporary
            Move-Item -LiteralPath $temporary -Destination $file.Destination -Force
            $changedFiles.Add([pscustomobject]@{ Destination = $file.Destination; Backup = $previousFile })
        } finally {
            if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary }
        }
    }

    $action = New-ScheduledTaskAction -Execute $keeperFile -WorkingDirectory $programDirectory
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $identity.Name
    $principal = New-ScheduledTaskPrincipal -UserId $identity.User.Value -LogonType Interactive -RunLevel Limited
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
        -MultipleInstances IgnoreNew -StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero) `
        -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)
    $task = New-ScheduledTask -Action $action -Trigger $trigger -Principal $principal -Settings $settings `
        -Description 'Adds Naiwa cursor images to recognized Office, browser, and WeChat cursor states while the NaiwaCursors scheme is active.'
    Register-ScheduledTask -TaskName $taskName -TaskPath '\' -InputObject $task -Force | Out-Null
    $registered = $true
    Start-ScheduledTask -TaskName $taskName -TaskPath '\'
    Write-Output 'Installed 21 Naiwa app cursors and enabled the current-user logon helper.'
} catch {
    foreach ($file in $changedFiles) {
        if ($file.Backup) { Copy-Item -LiteralPath $file.Backup -Destination $file.Destination -Force }
        elseif (Test-Path -LiteralPath $file.Destination) { Remove-Item -LiteralPath $file.Destination -Force }
    }
    if ($registered -and $existing) {
        Register-ScheduledTask -TaskName $taskName -TaskPath '\' -InputObject $existing -Force -ErrorAction SilentlyContinue | Out-Null
    } elseif ($registered) {
        Unregister-ScheduledTask -TaskName $taskName -TaskPath '\' -Confirm:$false -ErrorAction SilentlyContinue
    }
    if ($stopped) { Start-ScheduledTask -TaskName $taskName -TaskPath '\' -ErrorAction SilentlyContinue }
    throw
}
