[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$BuildRoot,
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\RimWorld',
    [switch]$UseReferenceAssemblies
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
& (Join-Path $PSScriptRoot 'Test-Languages.ps1')
$out = [IO.Path]::GetFullPath($OutputDirectory)
$build = [IO.Path]::GetFullPath($BuildRoot)
if ($out -eq $build -or $out.StartsWith($build + [IO.Path]::DirectorySeparatorChar)) { throw 'OutputDirectory must be outside disposable BuildRoot.' }
if (Test-Path -LiteralPath (Join-Path $build 'package')) { throw 'Use a fresh task-specific BuildRoot; existing package staging is preserved.' }
New-Item -ItemType Directory -Force -Path $out,$build | Out-Null
$arguments = @('build', (Join-Path $repo 'Source/LifeLessonsHskAddon.csproj'), '--configuration', 'Release', '--nologo', '--output', (Join-Path $build 'bin'), "-p:BaseIntermediateOutputPath=$build/obj/", "-p:GameDir=$GameDir")
if ($UseReferenceAssemblies) { $arguments += '-p:UseReferenceAssemblies=true' }
& dotnet @arguments
if ($LASTEXITCODE -ne 0) { throw 'Addon compilation failed.' }
$stage = Join-Path $build 'package/LifeLessonsHskAddon'
New-Item -ItemType Directory -Force -Path "$stage/Assemblies" | Out-Null
foreach ($directory in @('About','Defs','Languages','Patches')) { Copy-Item -LiteralPath (Join-Path $repo $directory) -Destination $stage -Recurse }
foreach ($file in @('README.md','LICENSE')) { Copy-Item -LiteralPath (Join-Path $repo $file) -Destination $stage }
New-Item -ItemType Directory -Path "$stage/docs" | Out-Null
foreach ($file in @('DISTRIBUTION.md','INSTALL-RU.md','KNOWLEDGE.md','SCENARIOS.md')) { Copy-Item -LiteralPath (Join-Path $repo "docs/$file") -Destination "$stage/docs/" }
Copy-Item -LiteralPath (Join-Path $build 'bin/LifeLessonsHskAddon.dll') -Destination "$stage/Assemblies/"
$archive = Join-Path $out 'LifeLessons-HSK-17-CompatibilityAddon-candidate.zip'
if (Test-Path -LiteralPath $archive) { throw "Archive already exists: $archive" }
Compress-Archive -LiteralPath $stage -DestinationPath $archive -CompressionLevel Optimal
& (Join-Path $PSScriptRoot 'Test-Package.ps1') -Archive $archive
if (-not $?) { throw 'Distribution boundary validation failed.' }
Get-FileHash -Algorithm SHA256 -LiteralPath $archive
