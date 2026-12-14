[CmdletBinding()]
param([Parameter(Mandatory)][string]$Archive, [Parameter(Mandatory)][string]$TestRoot)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($TestRoot)
New-Item -ItemType Directory -Force -Path $root | Out-Null
$cases = @('LifeLessonsHskAddon/Assemblies/LifeLessons.dll', 'LifeLessonsHskAddon/changes.json', 'LifeLessonsHskAddon/../outside.xml', 'LifeLessonsHskAddon/README.md')
$index = 0
foreach ($name in $cases) {
    $path = Join-Path $root "negative-$index.zip"
    if (Test-Path -LiteralPath $path) { throw "Use a fresh TestRoot; file exists: $path" }
    Copy-Item -LiteralPath $Archive -Destination $path
    $zip = [IO.Compression.ZipFile]::Open($path, [IO.Compression.ZipArchiveMode]::Update)
    try {
        $entry = $zip.CreateEntry($name)
        $writer = [IO.StreamWriter]::new($entry.Open())
        try { $writer.Write('Deliberately invalid package fixture.') } finally { $writer.Dispose() }
    } finally { $zip.Dispose() }
    $rejected = $false
    try { & (Join-Path $PSScriptRoot 'Test-Package.ps1') -Archive $path } catch { $rejected = $true }
    if (-not $rejected) { throw "Package rule failed to reject: $name" }
    Write-Output "PASS rejected $name"
    $index++
}
