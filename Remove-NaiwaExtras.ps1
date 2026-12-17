#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess)]
param()

$ErrorActionPreference = 'Stop'
$taskName = 'NaiwaCursors - Extra App Cursors'
$task = Get-ScheduledTask -TaskName $taskName -TaskPath '\' -ErrorAction SilentlyContinue
if (-not $task) { Write-Output 'The extra app cursor helper is not installed.'; return }
$root = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Cursors\NaiwaCursors\extensions'
$prefix = [IO.Path]::GetFullPath($root).TrimEnd('\') + '\'
if ($task.Actions.Count -ne 1 -or -not $task.Actions[0].Execute -or
    -not [IO.Path]::GetFullPath($task.Actions[0].Execute).StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The task does not point to the Naiwa app extension.'
}
if (-not $PSCmdlet.ShouldProcess($taskName, 'Stop and remove the extra app cursor helper')) { return }
if ($task.State -eq 'Running') { Stop-ScheduledTask -TaskName $taskName -TaskPath '\' }
Unregister-ScheduledTask -TaskName $taskName -TaskPath '\' -Confirm:$false
Write-Output 'The extra app cursor helper has been disabled. The original 17 cursor roles remain installed.'
