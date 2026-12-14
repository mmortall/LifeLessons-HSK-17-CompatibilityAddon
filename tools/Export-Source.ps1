[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
$out = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $out | Out-Null
$target = Join-Path $out 'LifeLessons-HSK-17-addon-source-without-history.zip'
if (Test-Path -LiteralPath $target) { throw "Archive already exists: $target" }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$paths = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'source-manifest.json') | ConvertFrom-Json
$zip = [IO.Compression.ZipFile]::Open($target,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach($path in $paths) {
        if($path -match '(^/|^\w:|\.\.|(^|/)\.git/|\.dll$|changes\.json$|restore\.py$|record\.py$)') { throw "Forbidden source path: $path" }
        $absolute = [IO.Path]::GetFullPath((Join-Path $repo $path))
        if(-not $absolute.StartsWith($repo + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) { throw "Source outside repository: $path" }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$absolute,"LifeLessonsHskAddonSource/$path",[IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally { $zip.Dispose() }
Write-Output "Exported $($paths.Count) explicit source files without Git history or dependency binaries."
Get-FileHash -LiteralPath $target -Algorithm SHA256
