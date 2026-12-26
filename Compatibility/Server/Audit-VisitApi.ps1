#Requires -Version 7.0
# Offline diagnostic only. Use the compiled reader, never load a pack's DLL or execute its scripts.
param(
    [string]$GamePath = 'V:\EFToffline\EFToffline - 5.0debug',
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [string]$ReportPath
)
$ErrorActionPreference = 'Stop'
$project = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$runtime = Join-Path $GamePath 'SPT_Runtime'
$mods = Join-Path $runtime 'user/mods'
$packs = Join-Path $mods 'VisitAPI-Server/packs'
if (!(Test-Path $packs)) { Write-Output 'VisitAPI not installed.'; return }
if (!$ReportPath) { $ReportPath = Join-Path $project 'artifacts/visitapi-audit.json' }
$serverDll = Join-Path $project "ServerMod/ObjectsPreview.Server/bin/BE/$Configuration/net10.0/Volcano-ObjectsPreview.Server.dll"
$server = [Reflection.Assembly]::LoadFrom($serverDll)
$type = $server.GetType('ObjectsPreview.Server.ZoneMetadataSourceDiscovery+VisitPackReader',$true)
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
$links = [Collections.Generic.Dictionary[string,Collections.Generic.Dictionary[string,Collections.Generic.HashSet[string]]]]::new()
$rows = [Collections.Generic.List[object]]::new()
$skipped = [Collections.Generic.List[string]]::new()
$questIds = [Collections.Generic.HashSet[string]]::new()
function Add-Objective($node, $root, $quest, $pack) {
    $targets = @($node.zoneId) + @($node.zoneIds) + @($node.zones)
    if ($node.conditionType -in 'VisitPlace','LocationTrigger','SearchAndDestroy','InZone','LaunchFlare') {
        $targets += @($node.target)
    }
    foreach ($id in @($targets | Where-Object { $_ -is [string] -and $_.Trim() } | Sort-Object -Unique)) {
        if (!$links.ContainsKey($quest)) { $links[$quest] = [Collections.Generic.Dictionary[string,Collections.Generic.HashSet[string]]]::new() }
        if (!$links[$quest].ContainsKey($id)) { $links[$quest][$id] = [Collections.Generic.HashSet[string]]::new() }
        foreach ($key in $root,$node.id) { if ($key) { [void]$links[$quest][$id].Add($key) } }
        $rows.Add([ordered]@{pack=$pack;quest=$quest;objective=$root;condition=$node.id;target=$id;kind=$node.conditionType})
    }
    foreach ($child in $node.counter.conditions) { Add-Objective $child $root $quest $pack }
}
$files = @(Get-ChildItem -LiteralPath $packs -File -Recurse | Where-Object {
    $_.Extension -in '.json','.jsonc' -and $_.Length -le 16777216
} | Sort-Object FullName)
foreach ($file in $files) {
    $relative = [IO.Path]::GetRelativePath($packs,$file.FullName).Replace('\','/').Split('/')
    if ($relative[1] -ne 'quests') { continue }
    try {
        $doc = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json -AsHashtable -Depth 128
        $list = if ($doc -is [array]) { $doc } elseif ($doc.conditions) { $doc } else { $doc.Values }
        foreach ($q in $list) {
            if (!$q._id) { continue }
            [void]$questIds.Add($q._id)
            foreach ($node in $q.conditions.AvailableForFinish) { Add-Objective $node $node.id $q._id $relative[0] }
        }
    } catch { $skipped.Add($relative -join '/') }
}
$reader = [Activator]::CreateInstance($type,[object[]]@($links))
foreach ($file in $files) {
    $relative = [IO.Path]::GetRelativePath($mods,$file.FullName)
    try { [void]$type.GetMethod('TryRead',$flags).Invoke($reader,@($relative,$file.FullName)) }
    catch { $skipped.Add($relative) }
}
$zones = @($type.GetMethod('Resolve',$flags).Invoke($reader,$null) | ForEach-Object { $_ })
foreach ($row in $rows) {
    $matches = @($zones | Where-Object {
        if ($_.ObjectiveIds.Count) { $_.ObjectiveIds -contains $row.condition }
        else { $_.Id -eq $row.target }
    })
    $row.matches = @($matches | Select-Object Id,Map,Type)
    $row.result = if (!$matches.Count) { 'noSpatialMatch' } elseif ($matches.Type -contains 'dialog') { 'event' } else { 'direct' }
}
$report = [ordered]@{scope='offline pack files';quests=$questIds.Count;targets=$rows.Count;skipped=$skipped;objectives=$rows}
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($ReportPath)))
$report | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $ReportPath -Encoding utf8
Write-Output "VisitAPI quests=$($questIds.Count) targets=$($rows.Count) skipped=$($skipped.Count) report=$ReportPath"
$rows | Group-Object -Property { $_.result } | Select-Object Name,Count
if ($skipped.Count) { Write-Warning ($skipped -join ', ') }
