param([switch]$Test,[switch]$Redraw,[switch]$Stage)
$ErrorActionPreference="Stop"
Push-Location "$PSScriptRoot\src"
try {
  $compiler=(Get-ChildItem 'C:\Program Files\Microsoft Visual Studio\2022\*\MSBuild\Current\Bin\Roslyn\csc.exe' | Select-Object -First 1).FullName
  if (!$compiler){throw 'Visual Studio 2022 C# compiler required'}
  $fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
  if ($Redraw) {
    & $compiler /nologo /out:..\test\Art.exe Art.cs
    if($LASTEXITCODE){ throw 'Artwork compilation failed' }
    & ..\test\Art.exe
    if($LASTEXITCODE){throw 'Artwork rendering failed'}
  }
  $argsCommon=@('/nologo','/utf8output','/codepage:65001','/optimize+','/platform:anycpu','/win32icon:brand.ico','/resource:brand.png','/resource:sky.jpg','/resource:Main.xaml',
    "/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\WindowsBase.dll","/r:$fx\System.Xaml.dll","/r:$fx\System.Windows.Forms.dll","/r:$fx\System.Drawing.dll",
    'Main.cs','Dialogs.cs','Icons.cs','Library.cs','Groups.cs','GroupDrag.cs')
  $target=if($Stage){'..\test\星港启动器.exe'}else{'..\星港启动器.exe'}
  & $compiler @argsCommon /target:winexe "/out:$target"
  if($LASTEXITCODE){throw 'Launcher build failed'}
  if ($Test) {
    & $compiler @argsCommon /target:exe /main:Orbit.Smoke /out:..\test\Smoke.exe ..\test\Smoke.cs
    if($LASTEXITCODE){throw 'Test build failed'}
    Set-Location ..\test
    & .\Smoke.exe
    if($LASTEXITCODE){throw 'Tests failed'}
  }
} finally { Pop-Location }
