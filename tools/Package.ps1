[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root "dist\v$Version"
$exe = Join-Path $root 'build\Kick75Desk.exe'
if ((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion -cne $Version) {
    throw 'The application version does not match the release version.'
}

# Explicit allowlist: never package a workspace, a backup folder, or a test run.
$entries = [ordered]@{
    'Kick75Desk.exe' = $exe
    'Guide.md' = Join-Path $root 'docs\guide.md'
    'LICENSE' = Join-Path $root 'LICENSE'
}
$names = Get-Content -LiteralPath (Join-Path $root 'assets\palettes.txt') -Encoding UTF8
foreach ($name in $names) {
    if ($name -notmatch '^[\p{L}\p{N}_-]+\.k75rgb$') { throw "Invalid preset name: $name" }
    $preset = Join-Path $root "assets\palettes\$name"
    if ((Get-Item -LiteralPath $preset).Length -ne 240) { throw "Invalid preset: $name" }
    $entries.Add("palettes/$name", $preset)
}

$stage = Join-Path $root ('build\package-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
$exeName = "Kick75Desk-$Version.exe"
$zipName = "Kick75Desk-$Version-portable.zip"
$archive = Join-Path $stage $zipName
Copy-Item -LiteralPath $exe -Destination (Join-Path $stage $exeName)
$zip = [IO.Compression.ZipFile]::Open($archive, [IO.Compression.ZipArchiveMode]::Create, [Text.Encoding]::UTF8)
try {
    foreach ($entry in $entries.GetEnumerator()) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $entry.Value, $entry.Key) | Out-Null
    }
}
finally { $zip.Dispose() }

$zip = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    if ($zip.Entries.Count -ne $entries.Count) { throw 'Unexpected ZIP contents.' }
    foreach ($name in $entries.Keys) {
        $item = $zip.GetEntry($name)
        if ($null -eq $item) { throw "Missing ZIP entry: $name" }
        $stream = $item.Open()
        try { $actual = (Get-FileHash -Algorithm SHA256 -InputStream $stream).Hash }
        finally { $stream.Dispose() }
        if ($actual -ne (Get-FileHash -Algorithm SHA256 -LiteralPath $entries[$name]).Hash) {
            throw "Corrupt ZIP entry: $name"
        }
    }
}
finally { $zip.Dispose() }

$hashes = foreach ($file in $exeName, $zipName) {
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $stage $file)).Hash
    $hash.ToLowerInvariant() + '  ' + $file
}
$hashes | Set-Content -Encoding ASCII -LiteralPath (Join-Path $stage 'SHA256SUMS.txt')
New-Item -ItemType Directory -Path $outDir -Force | Out-Null
foreach ($file in $exeName, $zipName, 'SHA256SUMS.txt') {
    Copy-Item -LiteralPath (Join-Path $stage $file) -Destination (Join-Path $outDir $file) -Force
}
Write-Host "Release verified: $outDir"
