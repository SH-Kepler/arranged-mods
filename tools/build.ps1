# Compila o Arranged Mods com o compilador que ja vem no Windows (.NET Framework 4.8)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$src = Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName
$refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Management.dll','Microsoft.VisualBasic.dll' | ForEach-Object { "/r:$_" }
# tela nova (WPF, tambem ja vem no Windows)
$wpf = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs += "/r:$wpf\WPF\PresentationFramework.dll", "/r:$wpf\WPF\PresentationCore.dll", "/r:$wpf\WPF\WindowsBase.dll", "/r:$wpf\System.Xaml.dll"
$res = @("/resource:$root\src\janela.xaml,janela.xaml", "/resource:$root\docs\icon.png,logo.png")
$res += Get-ChildItem "$root\src\art\*.png" | ForEach-Object { "/resource:$($_.FullName),art.$($_.Name)" }
$res += "/win32icon:$root\icon.ico", "/win32manifest:$root\src\app.manifest"
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
& $csc /nologo /optimize+ /target:winexe "/out:$root\dist\ArrangedMods.exe" $refs $res $src
if ($LASTEXITCODE) { throw 'falhou (programa)' }
& $csc /nologo /target:exe "/out:$root\dist\test\ArrangedMods-teste.exe" $refs $res $src
if ($LASTEXITCODE) { throw 'falhou (teste)' }
Get-Item "$root\dist\ArrangedMods.exe" | ForEach-Object { "{0}  {1:N0} KB" -f $_.Name, ($_.Length / 1KB) }
