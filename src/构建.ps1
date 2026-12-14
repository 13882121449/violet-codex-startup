param([switch]$Proof,[switch]$Test,[switch]$Music)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if ($Music) {
    node 'src/配乐.js'
    if ($LASTEXITCODE) { throw '配乐合成失败' }
}
$options=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/win32manifest:src/应用.manifest',
    "/reference:$framework\WPF\WindowsBase.dll","/reference:$framework\WPF\PresentationFramework.dll",
    "/reference:$framework\WPF\PresentationCore.dll",'/reference:System.Xaml.dll','/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll','/resource:assets/1214_祖母绿_v1.png,gem',
    '/resource:assets/1214_打字机_v1.png,type','/resource:assets/1214_晚钟_v1.png,port',
    '/resource:assets/1214_暮港来信_v1.png,wall','/resource:assets/1214_暮港原声_v1.wav,score',
    '/resource:1214_暮港深色主题_v1.txt,theme','src/画室.cs','src/放映.cs','src/画面布局.cs')
if ($Proof) {
    $options += @('/target:exe','/define:PROOF','/out:验证/校片_v3.exe','src/校片.cs')
} else {
    if (!(Test-Path -LiteralPath 'assets/1214_翡翠邮徽_v1.ico')) { & "$PSScriptRoot/图标.ps1" }
    $options += @('/win32icon:assets/1214_翡翠邮徽_v1.ico','src/窗口.cs','src/启动器.cs','src/开场状态.cs')
    $library=if($Test){'验证/LeidenCinema.dll'}else{'LeidenCinema.dll'}
    if (!(Test-Path -LiteralPath $library) -or (Get-Item -LiteralPath 'src/影院.cpp').LastWriteTime -gt (Get-Item -LiteralPath $library).LastWriteTime) { & "$PSScriptRoot/构建影院.ps1" -Test:$Test }
    $options+=@('src/播放窗口.cs','src/放映浮层.cs')
    if ($Test) {
        $testName='验证/验收_v3.exe'
        $options+=@('/target:exe','/define:TEST','/main:Leiden.Checks',"/out:$testName",'src/验收.cs','src/屏幕验收.cs','src/校片.cs')
    } else {
        $options+=@('/target:winexe','/out:1214_薇尔莉特_Codex随窗主题_v3.exe')
    }
}
$inputs = @($options | Where-Object { $_ -like '*.cs' } | ForEach-Object { $_.Replace('/','\') })
$flags = @($options | Where-Object { $_ -notlike '*.cs' } | ForEach-Object { $_.Substring(0,1)+$_.Substring(1).Replace('/','\') })
& $compiler @flags @inputs
if ($LASTEXITCODE) { throw '编译失败，请检查上方诊断' }
