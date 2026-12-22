[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$Package,
    [string]$ExpectedTag
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location -LiteralPath $PSScriptRoot
try {
    $runtime = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $runtime 'csc.exe'
    if (-not (Test-Path -LiteralPath $compiler)) {
        throw 'The .NET Framework 4.x compiler for 64-bit Windows is required.'
    }
    New-Item -Path build -ItemType Directory -Force | Out-Null

    $options = @(
        '/nologo', '/optimize+', '/codepage:65001', '/warn:4',
        '/r:System.Xaml.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
        '/r:System.Runtime.Serialization.dll'
    )
    foreach ($name in 'WindowsBase', 'PresentationCore', 'PresentationFramework') {
        $options += "/r:$runtime\WPF\$name.dll"
    }
    # Keep IDE-generated files in obj and bin out of the source list.
    $folders = 'src','src\Configuration','src\Device','src\Input','src\Properties','src\Shared','src\UI'
    $sources = @(Get-ChildItem -LiteralPath $folders -File -Filter '*.cs' |
        Sort-Object FullName | ForEach-Object { $_.FullName })

    & $compiler @options /target:winexe /win32icon:assets\Kick75Desk.ico /win32manifest:src\App.manifest /resource:LICENSE,LICENSE /out:build\Kick75Desk.exe @sources
    if ($LASTEXITCODE) { throw 'Application build failed.' }

    $version = (Get-Item -LiteralPath build\Kick75Desk.exe).VersionInfo.ProductVersion
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid product version: $version" }
    if ($ExpectedTag -and $ExpectedTag -cne "v$version") {
        throw "Tag $ExpectedTag does not match the build version v$version."
    }
    Write-Host "Built Kick75 Desk v$version"

    if ($Test -or $Package) {
        $tests = @(Get-ChildItem -LiteralPath tests -File -Filter '*.cs' |
            Sort-Object FullName | ForEach-Object { $_.FullName })
        & $compiler @options /target:exe /main:KickDesk.Tests /out:build\Tests.exe @sources @tests
        if ($LASTEXITCODE) { throw 'Test build failed.' }
        & .\build\Tests.exe
        if ($LASTEXITCODE) { throw 'Tests failed.' }
    }
    if ($Package) {
        & .\tools\Package.ps1 -Version $version
    }
}
finally {
    Pop-Location
}
