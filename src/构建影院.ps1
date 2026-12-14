param([switch]$Test)
# 只给本次编译进程提供编译器路径，所有输出和临时目录位于工程内。
$output=if($Test){'验证\LeidenCinema.dll'}else{'LeidenCinema.dll'}
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$compiler = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find 'VC\Tools\MSVC\**\bin\Hostx64\x64\cl.exe' | Select-Object -First 1
if (!$compiler) {throw '未找到 Visual Studio 的 C++ 编译工具'}
$tools = [IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $compiler) '..\..\..'))
$kits=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10'
$sdk=(Get-ChildItem -LiteralPath (Join-Path $kits 'Include') -Directory | Where-Object {Test-Path -LiteralPath (Join-Path $_.FullName 'um\mfmediaengine.h')} | Sort-Object Name -Descending | Select-Object -First 1).Name
$inc=Join-Path $kits "Include\$sdk"
$lib=Join-Path $kits "Lib\$sdk"
$oldTmp=$env:TMP
$oldTemp=$env:TEMP
try {
  $env:TMP=(Resolve-Path -LiteralPath '.\验证').Path
  $env:TEMP=$env:TMP
  & $compiler /nologo /utf-8 /O2 /MT /EHsc /LD /std:c++17 "/I$tools\include" "/I$inc\shared" "/I$inc\um" "/I$inc\ucrt" "/I$inc\winrt" '/Fo验证\影院.obj' 'src\影院.cpp' /link "/LIBPATH:$tools\lib\x64" "/LIBPATH:$lib\um\x64" "/LIBPATH:$lib\ucrt\x64" "/OUT:$output" '/IMPLIB:验证\影院.lib' mfplat.lib mfuuid.lib oleaut32.lib ole32.lib user32.lib uuid.lib
  if($LASTEXITCODE){throw '编译 Windows 放映模块失败'}
}finally{$env:TMP=$oldTmp;$env:TEMP=$oldTemp}
