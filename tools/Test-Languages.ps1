[CmdletBinding()]
param([string]$Root)
# $PSScriptRoot is empty in a param default under powershell -File on Windows PowerShell 5.1.
if (-not $Root) { $Root = Join-Path (Split-Path $PSScriptRoot) 'Languages' }
$ErrorActionPreference = 'Stop'
function Get-Translations([string]$Language) {
    $items = @{}
    foreach ($file in Get-ChildItem (Join-Path $Root $Language) -Recurse -File -Filter '*.xml') {
        [xml]$xml = Get-Content -Raw -Encoding UTF8 -LiteralPath $file.FullName
        foreach ($node in $xml.LanguageData.ChildNodes) {
            if ($node.NodeType -ne 'Element') { continue }
            $key = $node.Name
            if ($items.ContainsKey($key)) { throw "$Language duplicate key $key" }
            $items[$key] = @($node.SelectNodes('descendant-or-self::*[not(*)]') | ForEach-Object { $_.InnerText })
        }
    }
    return $items
}
function Get-Markers([string]$Text) {
    return ([regex]::Matches($Text, '\{[^}]+\}|\[[^\]]+\]|\\n|Target[A-C]|r_logentry->|\d+|%') |
        ForEach-Object { $_.Value } | Sort-Object) -join '|'
}
$base = Get-Translations Russian
$english = Get-Translations English
foreach ($language in 'Russian','Ukrainian','Spanish','PortugueseBrazilian','ChineseSimplified','Korean') {
    $items = Get-Translations $language
    if ($items.Count -ne $base.Count) { throw "$language differs from Russian key count" }
    foreach ($key in $base.Keys) {
        $ref = $base[$key]
        if ($english.ContainsKey($key)) { $ref = $english[$key] }
        if ($items[$key].Count -ne $ref.Count) { throw "$language missing values for $key" }
        for ($i=0; $i -lt $ref.Count; $i++) {
            $value = $items[$key][$i]
            if ([string]::IsNullOrWhiteSpace($value) -or (Get-Markers $value) -cne (Get-Markers $ref[$i])) {
                throw "$language placeholder mismatch in $key entry $i"
            }
        }
    }
    foreach ($key in $english.Keys) {
        if (!$items.ContainsKey($key)) { throw "$language missing addon setting $key" }
    }
    Write-Output "PASS $language $($items.Count) keys"
}
