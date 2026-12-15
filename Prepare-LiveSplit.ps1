# Create local copies without changing the templates or overwriting saved runs.
# Compatible with Windows PowerShell 5.1 and PowerShell 7.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$scriptFile = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'LiveSplit.GTAVCSPC.asl')).Path
$output = Join-Path $PSScriptRoot 'local'
$n = 1
while (Test-Path -LiteralPath $output) {
    $n++
    $output = Join-Path $PSScriptRoot "local-$n"
}
$null = New-Item -ItemType Directory -Path $output

function Read-VcsTemplate([string]$FileName) {
    $xml = New-Object System.Xml.XmlDocument
    $xml.XmlResolver = $null
    $xml.Load((Join-Path $PSScriptRoot $FileName))
    return $xml
}

$standard = 'GTA VCS PC.lsl'
$optional = 'GTA VCS PC - NMG AutoSkip.lsl'
foreach ($layout in $standard, $optional) {
    $doc = Read-VcsTemplate $layout
    $node = $doc.SelectSingleNode("//Component[Path='LiveSplit.ScriptableAutoSplit.dll']/Settings/ScriptPath")
    $node.InnerText = $scriptFile
    $doc.Save((Join-Path $output $layout))
}

foreach ($route in 'Story 59', 'NMG 62', 'NMG AutoSkip') {
    $layout = $standard
    $template = $route
    if ($route -eq 'NMG AutoSkip') {
        $layout = $optional
        $template = 'NMG 62'
    }
    $doc = Read-VcsTemplate "GTA VCS PC - $template.lss"
    $doc.SelectSingleNode('/Run/LayoutPath').InnerText = Join-Path $output $layout
    $doc.Save((Join-Path $output "GTA VCS PC - $route.lss"))
}
Write-Output "Open a .lss file in LiveSplit from $output"
