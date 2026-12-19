param([string]$Version = '1.0.0')
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a numeric version like 1.0.0' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$out = Join-Path $PSScriptRoot 'download'
$null = New-Item -ItemType Directory -Path $out -Force
$exe = Join-Path $out 'OrbitDock.exe'
$zip = Join-Path $out "OrbitDock-v$Version-win.zip"
$app = Join-Path $PSScriptRoot '星港启动器.exe'
Copy-Item -LiteralPath $app -Destination $exe -Force
$stream = [IO.File]::Open($zip,[IO.FileMode]::Create)
try {
    $archive = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create,$true,[Text.Encoding]::UTF8)
    try {
        $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$exe,'星港启动器.exe')
        foreach ($file in @(
            @{Source='使用说明.md'; Name='使用说明.txt'; Encoding=[Text.Encoding]::UTF8},
            @{Source='tools\DesktopShortcut.vbs'; Name='创建桌面快捷方式.vbs'; Encoding=[Text.Encoding]::Unicode}
        )) {
            $text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $file.Source),[Text.Encoding]::UTF8)
            $entry = $archive.CreateEntry($file.Name)
            $writer = [IO.StreamWriter]::new($entry.Open(),$file.Encoding)
            try { $writer.Write(($text -replace "\r?\n",[Environment]::NewLine)) } finally { $writer.Dispose() }
        }
    } finally { $archive.Dispose() }
} finally { $stream.Dispose() }
$hashes = foreach ($file in @($exe,$zip)) {
    $digest = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    "$digest  $([IO.Path]::GetFileName($file))"
}
Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Value $hashes -Encoding ASCII
$hashes
