[CmdletBinding()]
param([Parameter(Mandatory)][string]$Archive)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead([IO.Path]::GetFullPath($Archive))
try {
    $required = @('About/About.xml','Assemblies/LifeLessonsHskAddon.dll','Defs/Teachers.xml','Patches/Textbooks.xml','README.md','LICENSE','docs/DISTRIBUTION.md','docs/INSTALL-RU.md','docs/KNOWLEDGE.md','docs/SCENARIOS.md')
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $xmlCount = 0
    foreach ($entry in $zip.Entries) {
        $name = $entry.FullName.Replace('\','/')
        if ($name.EndsWith('/')) { continue }
        if (-not $name.StartsWith('LifeLessonsHskAddon/')) { throw "Unexpected archive root: $name" }
        $relative = $name.Substring('LifeLessonsHskAddon/'.Length)
        if ($relative.Split('/') -contains '..' -or -not $seen.Add($relative)) { throw "Unsafe or duplicate path: $name" }
        $allowed = $relative -in $required -or $relative -match '^Languages/(English|Russian|Ukrainian|Spanish|PortugueseBrazilian|ChineseSimplified|Korean)/(Keyed|DefInjected/[^/]+)/[^/]+\.xml$'
        if (-not $allowed) { throw "Forbidden distribution input: $relative" }
        if ($relative.EndsWith('.xml')) {
            $reader = [IO.StreamReader]::new($entry.Open())
            try {
                $document = [Xml.XmlDocument]::new()
                $document.XmlResolver = $null
                $document.LoadXml($reader.ReadToEnd())
                $xmlCount++
            } finally { $reader.Dispose() }
        }
        if ($relative -eq 'Assemblies/LifeLessonsHskAddon.dll') {
            $stream = $entry.Open(); $memory = [IO.MemoryStream]::new()
            try {
                $stream.CopyTo($memory); $memory.Position = 0
                $pe = [Reflection.PortableExecutable.PEReader]::new($memory)
                try {
                    $metadata = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
                    $definition = $metadata.GetAssemblyDefinition()
                    if ($metadata.GetString($definition.Name) -ne 'LifeLessonsHskAddon') { throw 'Unexpected DLL assembly identity.' }
                    if ($metadata.ManifestResources.Count -ne 0) { throw 'Embedded binary resources are not allowed.' }
                    foreach ($handle in $metadata.AssemblyReferences) {
                        $reference = $metadata.GetAssemblyReference($handle)
                        if ($metadata.GetString($reference.Name) -eq 'LifeLessons') { throw 'Compile-time Life Lessons dependency is forbidden.' }
                    }
                } finally { $pe.Dispose() }
            } finally { $stream.Dispose(); $memory.Dispose() }
        }
    }
    foreach ($file in $required) { if (-not $seen.Contains($file)) { throw "Required addon file absent: $file" } }
    if ($xmlCount -lt 2) { throw 'Localization files absent.' }
    Write-Output "PASS: $($seen.Count) allowed files; $xmlCount XML files; only addon DLL packaged."
} finally { $zip.Dispose() }
