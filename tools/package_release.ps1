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
$common = [ordered]@{}
function Add-ReleaseBinary([string]$prefix,[string]$folder,[string]$name,[string]$expected) {
    $file = Join-Path $folder $name
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($file)
    if ($info.ProductVersion.Split('+')[0] -ne $version -or (Get-FileHash $file).Hash -ne $expected) {
        throw "Version or deployed hash mismatch for $name"
    }
    $common[$prefix+$name] = $file
}
Add-ReleaseBinary $clientPath $client 'Volcano-QuestPreview.dll' $report.ClientSHA256
Add-ReleaseBinary $serverPath $server 'Volcano-QuestPreview.Server.dll' $report.ServerSHA256

# Never collect files from the player's installation or from an unfiltered build directory.
$resources = @('data/combat_area_zones.jsonc','data/combat_portraits.jsonc','data/objective_locations.jsonc',
    'data/weapon_build_recommendations.jsonc','data/CUSTOM_CONTENT_GUIDE.md','data/NOTICE.md',
    'data/portraits/NOTICE.md','languages/en.template.json','languages/fr.example.json')
$portraits = 'basmach bear big_pipe birdeye cultist_warrior cultist glukhar_assault glukhar_scout glukhar_security glukhar gus kaban_assault kaban_sniper kaban killa knight kollontay_assault kollontay_security kollontay partisan raider reshala_follower reshala rogue sanitar_follower sanitar scav shadow_tagilla shturman_follower shturman tagilla usec vengeful_killa zryachiy_follower zryachiy' -split ' '
foreach ($portrait in $portraits) { $resources += "data/portraits/$portrait.png" }
foreach ($item in $resources) {
    $file = Join-Path $client $item
    if ((Get-FileHash $file).Hash -ne (Get-FileHash (Join-Path $root $item)).Hash) { throw "Stale resource $item" }
    $common[$clientPath+$item] = $file
}
$common['README.md'] = Join-Path $root 'docs/INSTALL.zh.md'
$common['README.en.md'] = Join-Path $root 'docs/README.en.md'
foreach ($doc in 'LANGUAGES.md','FEEDBACK.md','CHANGELOG.md') { $common[$doc] = Join-Path $root "docs/$doc" }
$common['LICENSE'] = Join-Path $root 'LICENSE'
$guide = Join-Path $root 'Data/objective_guides.jsonc'
if ((Get-Content -Raw -LiteralPath $guide | ConvertFrom-Json).guides.Count -ne 0) {
    throw 'Use the empty project guide template, never a populated player guide.'
}
$dest = Join-Path $root ("artifacts/releases/$version/" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
[void](New-Item -ItemType Directory -Path $dest)
$hashes = foreach ($kind in 'Full','Update') {
    $files = [ordered]@{}
    foreach ($key in $common.Keys) { $files[$key] = $common[$key] }
    if ($kind -eq 'Full') { $files[$clientPath+'data/objective_guides.jsonc'] = $guide }
    $name = "Volcano-QuestPreview-$version-SPT5-$kind.zip"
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
            $stream = $archive.GetEntry($key).Open()
            try { $actual = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
            if ($actual -ne (Get-FileHash $files[$key]).Hash) { throw "Invalid archive entry $key" }
        }
        Write-Host "Verified $($files.Count) entries in $name"
    } finally { $archive.Dispose() }
    (Get-FileHash $path).Hash + '  ' + $name
}
$hashes | Set-Content -LiteralPath (Join-Path $dest 'SHA256SUMS.txt') -Encoding ascii
$dest
$hashes
