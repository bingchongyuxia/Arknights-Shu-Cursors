# Windows PowerShell 5.1 or PowerShell 7 on Windows, .NET Framework 4.x.
# All inputs are local. No network, downloads, installation or cursor changes.
param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist\v1.1.1'))
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression.FileSystem
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path -LiteralPath $csc)) { throw 'A .NET Framework 4.x C# compiler is required.' }
if ((Test-Path -LiteralPath $OutputDirectory) -and (Get-ChildItem -LiteralPath $OutputDirectory -Force)) {
    throw 'Choose an empty output directory with -OutputDirectory.'
}
$out = [IO.Directory]::CreateDirectory($OutputDirectory).FullName
$stage = [IO.Directory]::CreateDirectory((Join-Path $out '_build')).FullName
$themes = 'Harvest', 'Paopao'
$guide = (-join [char[]](0x4f7f,0x7528,0x8bf4,0x660e)) + '.txt'
foreach ($theme in $themes) {
    $name = "Shu-$theme"
    $inputDir = Join-Path $PSScriptRoot $name
    $target = [IO.Directory]::CreateDirectory((Join-Path $stage $name)).FullName
    foreach ($file in 'Try.html', 'Preview.gif', $guide) {
        Copy-Item -LiteralPath (Join-Path $inputDir $file) -Destination $target
    }
    foreach ($size in 32,48,64) {
        $dir = [IO.Directory]::CreateDirectory((Join-Path $target "$size")).FullName
        $archive = [IO.Compression.ZipFile]::OpenRead((Join-Path $inputDir "$size.zip"))
        try {
            if ($archive.Entries.Count -ne 18) { throw "Unexpected files in $name $size" }
            foreach ($entry in $archive.Entries) {
                if ($entry.Name -notmatch '^(?:[A-Za-z]+\.ani|Install\.inf)$' -or
                    $entry.FullName -cne "$name-$size/$($entry.Name)") { throw 'Unexpected package member' }
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $dir $entry.Name))
            }
        } finally { $archive.Dispose() }
    }
}

# Reuse the first embedded cursor image as the application icon.
$ani = [IO.File]::ReadAllBytes((Join-Path $stage 'Shu-Paopao\64\Wait.ani'))
$pos = [Text.Encoding]::ASCII.GetString($ani).IndexOf('framicon', [StringComparison]::Ordinal)
if ($pos -lt 0) { throw 'No cursor found for the icon.' }
$len = [BitConverter]::ToInt32($ani, $pos+8)
[byte[]]$ico = $ani[($pos+12)..($pos+11+$len)]
$ico[2] = 1
$ico[10] = 1
$ico[11] = 0
$ico[12] = 32
$ico[13] = 0
$icon = Join-Path $stage 'Shu.ico'
[IO.File]::WriteAllBytes($icon,$ico)
$exe = Join-Path $stage 'ShuSize.exe'
$files = 'Program.cs','Window.cs','Engine.cs','Guard.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /warn:4 "/out:$exe" "/win32icon:$icon" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Core.dll $files
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$hashes = foreach ($variant in 'Harvest','Paopao','Bundle') {
    $name = "Shu-$variant"
    $folder = [IO.Directory]::CreateDirectory((Join-Path $stage "package-$variant")).FullName
    $pkg = [IO.Directory]::CreateDirectory((Join-Path $folder "$name-1.1.1")).FullName
    Copy-Item -LiteralPath $exe -Destination $pkg
    foreach ($theme in $themes) {
        if ($variant -eq 'Bundle' -or $theme -eq $variant) {
            Copy-Item -LiteralPath (Join-Path $stage "Shu-$theme") -Destination $pkg -Recurse
        }
    }
    $test = Start-Process -FilePath (Join-Path $pkg 'ShuSize.exe') -ArgumentList '--check' -Wait -PassThru -WindowStyle Hidden
    if ($test.ExitCode -ne 0) { throw "Read-only validation failed: $name" }
    $zip = Join-Path $out "$name.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($folder,$zip,[IO.Compression.CompressionLevel]::Optimal,$false,[Text.Encoding]::UTF8)
    (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant() + "  $name.zip"
}
[IO.File]::WriteAllLines((Join-Path $out 'SHA256SUMS.txt'),[string[]]$hashes,[Text.Encoding]::ASCII)
Write-Host "Validated: $out"
