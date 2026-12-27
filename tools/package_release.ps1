#Requires -Version 7.0
[CmdletBinding()]
param([string]$DeploymentReport)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$client = Join-Path $root 'IL2CPP/bin/Release/net10.0'
$server = Join-Path $root 'ServerMod/ObjectsPreview.Server/bin/BE/Release/net10.0'
$clientPath = 'BepInEx/plugins/Volcano-QuestPreview/'
$serverPath = 'SPT_Runtime/user/mods/Volcano-QuestPreview/'
$version = '1.1.0'
if (!$DeploymentReport) {
    $DeploymentReport = Get-ChildItem (Join-Path $root 'artifacts/deployment-backups/*/deployment.json') -File |
        Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1 -ExpandProperty FullName
}
$report = Get-Content -Raw -LiteralPath $DeploymentReport | ConvertFrom-Json
if ($report.Configuration -ne 'Release') { throw 'Run build_and_deploy.ps1 in Release before packaging.' }
$files = [ordered]@{}
function Add-ReleaseBinary([string]$prefix,[string]$folder,[string]$name,[string]$expected) {
    $file = Join-Path $folder $name
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($file)
    if ($info.ProductVersion.Split('+')[0] -ne $version -or (Get-FileHash $file).Hash -ne $expected) {
        throw "Version or deployed hash mismatch for $name"
    }
    $files[$prefix+$name] = $file
}
Add-ReleaseBinary $clientPath $client 'Volcano-QuestPreview.dll' $report.ClientSHA256
Add-ReleaseBinary $serverPath $server 'Volcano-QuestPreview.Server.dll' $report.ServerSHA256

# Never collect files from the player's installation or from an unfiltered build directory.
$resources = @('data/combat_area_zones.jsonc','data/combat_portraits.jsonc','data/objective_locations.jsonc',
    'data/weapon_build_recommendations.jsonc','languages/en.template.json','languages/fr.example.json')
$portraits = 'basmach bear big_pipe birdeye cultist_warrior cultist glukhar_assault glukhar_scout glukhar_security glukhar gus kaban_assault kaban_sniper kaban killa knight kollontay_assault kollontay_security kollontay partisan raider reshala_follower reshala rogue sanitar_follower sanitar scav shadow_tagilla shturman_follower shturman tagilla usec vengeful_killa zryachiy_follower zryachiy' -split ' '
foreach ($portrait in $portraits) { $resources += "data/portraits/$portrait.png" }
foreach ($item in $resources) {
    $file = Join-Path $client $item
    if ((Get-FileHash $file).Hash -ne (Get-FileHash (Join-Path $root $item)).Hash) { throw "Stale resource $item" }
    $files[$clientPath+$item] = $file
}
$files[$clientPath+'LICENSE'] = Join-Path $root 'LICENSE'
$guide = Join-Path $root 'Data/objective_guides.jsonc'
if ((Get-Content -Raw -LiteralPath $guide | ConvertFrom-Json).guides.Count -ne 0) {
    throw 'Use the empty project guide template, never a populated player guide.'
}
$dest = Join-Path $root ("artifacts/releases/$version/" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
[void](New-Item -ItemType Directory -Path $dest)
$files[$clientPath+'data/objective_guides.jsonc'] = $guide
$name = "Volcano-QuestPreview-$version-SPT5-Full.zip"
$path = Join-Path $dest $name
$archive = [IO.Compression.ZipFile]::Open($path,'Create')
try {
    foreach ($key in $files.Keys) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$files[$key],$key)
    }
} finally { $archive.Dispose() }
$archive = [IO.Compression.ZipFile]::OpenRead($path)
try {
    if ($archive.Entries.Count -ne $files.Count) { throw 'Unexpected archive size' }
    foreach ($key in $files.Keys) {
        if ((!$key.StartsWith($clientPath) -and !$key.StartsWith($serverPath)) -or $key -match '\.(md|markdown)$') {
            throw "Unexpected release path: $key"
        }
        $stream = $archive.GetEntry($key).Open()
        try { $actual = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
        if ($actual -ne (Get-FileHash $files[$key]).Hash) { throw "Invalid archive entry $key" }
    }
    Write-Host "Verified $($files.Count) entries in $name"
} finally { $archive.Dispose() }
$path
(Get-FileHash -LiteralPath $path).Hash
