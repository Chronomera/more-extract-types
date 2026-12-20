param(
    [Parameter(Mandatory)][string]$GameDirectory,
    [Parameter(Mandatory)][string]$LoaderCore,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'release')
)
$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GameDirectory).Path
$loader = (Resolve-Path -LiteralPath $LoaderCore).Path
$project = Join-Path $PSScriptRoot 'MoreExtractTypes.csproj'
$metadata = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'package/manifest.json') | ConvertFrom-Json
$projectVersion = ([xml](Get-Content -Raw -LiteralPath $project)).Project.PropertyGroup.Version
if ($metadata.name -cnotmatch '^[A-Za-z0-9_]+$' -or
    $metadata.version_number -cnotmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$' -or
    $metadata.version_number -cne $projectVersion -or $metadata.description.Length -gt 250) {
    throw 'Check the Thunderstore package name, version, and description. The manifest and project versions must agree.'
}

$icon = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'package/icon.png'))
# Read the PNG signature and the two big-endian 32-bit dimensions in its IHDR chunk.
if ($icon.Length -lt 24 -or [BitConverter]::ToString($icon, 0, 8) -cne '89-50-4E-47-0D-0A-1A-0A' -or
    [Text.Encoding]::ASCII.GetString($icon, 12, 4) -cne 'IHDR' -or
    [BitConverter]::ToString($icon, 16, 8) -cne '00-00-01-00-00-00-01-00') {
    throw 'package/icon.png must be a 256 by 256 PNG.'
}

dotnet build $project -c Release --disable-build-servers "-p:GameDirectory=$game" "-p:LoaderCore=$loader"
if ($LASTEXITCODE) { throw 'More Extract Types build failed.' }

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$output = (Resolve-Path -LiteralPath $OutputDirectory).Path
$zip = Join-Path $output "MoreExtractTypes-$($metadata.version_number).zip"
$files = [ordered]@{
    'manifest.json' = 'package/manifest.json'
    'README.md' = 'package/README.md'
    'CHANGELOG.md' = 'package/CHANGELOG.md'
    'icon.png' = 'package/icon.png'
    'BepInEx/plugins/MoreExtractTypes/MoreExtractTypes.dll' = 'bin/Release/netstandard2.1/MoreExtractTypes.dll'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$temporary = Join-Path $output ("more-extract-types-" + [Guid]::NewGuid() + ".zip")
try {
    $archive = [IO.Compression.ZipFile]::Open($temporary, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in $files.GetEnumerator()) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, (Join-Path $PSScriptRoot $file.Value), $file.Key, [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $archive.Dispose() }

    $check = [IO.Compression.ZipFile]::OpenRead($temporary)
    try {
        if (Compare-Object @($check.Entries.FullName | Sort-Object) @($files.Keys | Sort-Object) -CaseSensitive) {
            throw 'Release ZIP has unexpected contents.'
        }
    } finally { $check.Dispose() }
    Move-Item -LiteralPath $temporary -Destination $zip -Force
    Get-Item -LiteralPath $zip
} finally {
    if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary }
}
