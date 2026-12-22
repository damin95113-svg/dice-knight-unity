# Registers (or with -Remove, deletes) the "DiceKnight WebBuild" scheduled task for the current user.
# It runs webbuild-watch.ps1 every 2 minutes, hidden, only while the user is logged on (Unity license + git credentials).
param([switch]$Remove)
$name = "DiceKnight WebBuild"
if ($Remove) { Unregister-ScheduledTask -TaskName $name -Confirm:$false; "removed"; exit 0 }
New-Item -ItemType Directory -Force -Path "C:\Users\User\Documents\dk-webbuild\Build\Inbox" | Out-Null
$watch = Join-Path $PSScriptRoot "webbuild-watch.ps1"
$act = New-ScheduledTaskAction -Execute "powershell.exe" -Argument "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$watch`""
$trg = New-ScheduledTaskTrigger -Once -At (Get-Date) -RepetitionInterval (New-TimeSpan -Minutes 2)
$set = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 40) -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
$pri = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Limited
Register-ScheduledTask -TaskName $name -Action $act -Trigger $trg -Settings $set -Principal $pri -Force | Out-Null
"installed: $name"
