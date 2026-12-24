# Registers XingXia-KachaPolaroid logon task with Highest Privileges (Administrator)
# and launches KachaPolaroid.exe elevated immediately.
$ErrorActionPreference = 'Stop'
$exe = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'KachaPolaroid.exe'))
$workDir = [System.IO.Path]::GetDirectoryName($exe)
$taskName = 'XingXia-KachaPolaroid'

$action = New-ScheduledTaskAction -Execute $exe -WorkingDirectory $workDir
$trigger = New-ScheduledTaskTrigger -AtLogOn -User "$env:USERDOMAIN\$env:USERNAME"
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit ([TimeSpan]::Zero)
$principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Highest

Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Settings $settings -Principal $principal -Description '咔嚓拍立得 像素风截图工具 (最高权限自启)' -Force | Out-Null

# Replace any existing non-elevated instance and launch via elevated task
Get-Process -Name 'KachaPolaroid' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300
Start-ScheduledTask -TaskName $taskName
