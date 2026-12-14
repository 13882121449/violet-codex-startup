# 仅匹配商店版 Codex 的应用启动记录，保持任务可见，不保存密码。
[CmdletBinding()]
param([switch]$Enable)
$ErrorActionPreference = 'Stop'
$base = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $base '1214_薇尔莉特_Codex随窗主题_v3.exe'
$name = '暮港来信 - Codex 打开时恢复主题'
$arguments = '--watch --app-start'
$query = @'
<QueryList><Query Id="0" Path="Microsoft-Windows-AppModel-Runtime/Admin"><Select Path="Microsoft-Windows-AppModel-Runtime/Admin">*[System[Provider[@Name='Microsoft-Windows-AppModel-Runtime'] and EventID=201] and EventData[Data[@Name='ApplicationName']='OpenAI.Codex_2p2nqsd0c76g0!App']]</Select></Query></QueryList>
'@
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw '未找到随窗主题程序。' }
$scheduler = New-Object -ComObject Schedule.Service
$scheduler.Connect()
$root = $scheduler.GetFolder('\')
$user = [Security.Principal.WindowsIdentity]::GetCurrent()
$account = $user.Name
$task = $null
try { $task = $root.GetTask($name) } catch {
    if ($_.Exception.GetBaseException().HResult -ne -2147024894) { throw }
}
if ($Enable -and !$task) {
    $job = $scheduler.NewTask(0)
    $job.RegistrationInfo.Author = $account
    $job.RegistrationInfo.Description = '当前用户正常打开 Codex 时恢复暮港来信主题。只等待前台主窗口，不主动打开 Codex。在任务计划程序中禁用本任务即可停用此入口。'
    $job.Principal.UserId = $account
    $job.Principal.LogonType = 3
    $job.Principal.RunLevel = 0
    $job.Settings.Hidden = $false
    $job.Settings.Enabled = $true
    $job.Settings.DisallowStartIfOnBatteries = $false
    $job.Settings.StopIfGoingOnBatteries = $false
    $job.Settings.WakeToRun = $false
    $job.Settings.RunOnlyIfIdle = $false
    $job.Settings.StartWhenAvailable = $false
    $job.Settings.ExecutionTimeLimit = 'PT0S'
    $job.Settings.MultipleInstances = 2
    $event = $job.Triggers.Create(0)
    $event.Subscription = $query
    $event.Enabled = $true
    $action = $job.Actions.Create(0)
    $action.Path = $exe
    $action.WorkingDirectory = $base
    $action.Arguments = $arguments
    # 只创建新任务。同名任务已存在时不覆盖。
    $task = $root.RegisterTaskDefinition($name,$job,2,$account,$null,3)
}
if (!$task) { throw '尚未注册事件任务。' }
$task = $root.GetTask($name)
$def = $task.Definition
$id = $def.Principal.UserId
# 计划服务可能把本机账户回写为短名。统一解析为安全标识再核对身份。
$taskSid = if ($id -like 'S-1-*') { $id } else {
    ([Security.Principal.NTAccount]$id).Translate([Security.Principal.SecurityIdentifier]).Value
}
if ($taskSid -ne $user.User.Value -or $def.Principal.LogonType -ne 3 -or $def.Principal.RunLevel -ne 0 -or
    $def.Actions.Count -ne 1 -or $def.Actions.Item(1).Path -ne $exe -or
    $def.Actions.Item(1).Arguments -ne $arguments -or $def.Actions.Item(1).WorkingDirectory -ne $base -or
    $def.Triggers.Count -ne 1 -or $def.Triggers.Item(1).Type -ne 0 -or !$def.Triggers.Item(1).Enabled -or
    $def.Triggers.Item(1).Subscription.Trim() -ne $query.Trim() -or $def.Settings.Hidden -or
    $def.Settings.DisallowStartIfOnBatteries -or $def.Settings.StopIfGoingOnBatteries -or
    $def.Settings.MultipleInstances -ne 2 -or $def.Settings.ExecutionTimeLimit -ne 'PT0S') {
    throw '任务配置与当前项目不一致，已停止操作。'
}
if ($Enable -and !$task.Enabled) { $task.Enabled = $true }
[pscustomobject]@{
    名称 = $name
    已启用 = $task.Enabled
    仅当前账户普通权限 = $true
    任务可见 = !$def.Settings.Hidden
    触发条件 = 'Codex 应用启动事件 201'
    目标 = $def.Actions.Item(1).Path
    参数 = $def.Actions.Item(1).Arguments
    上次运行 = $task.LastRunTime
    状态 = $task.State
    上次结果 = $task.LastTaskResult
}
