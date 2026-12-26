#Requires -Version 7.0
param(
    [string]$GamePath = 'V:\EFToffline\EFToffline - 5.0debug',
    [string]$MergedQuestPath,
    [string]$ReportPath,
    [switch]$StrictExtensions
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$db = Join-Path $GamePath 'SPT_Runtime/SPT_Data/database/templates'
$mods = Join-Path $GamePath 'SPT_Runtime/user/mods'
if (!$ReportPath) { $ReportPath = Join-Path $project 'artifacts/condition-audit.json' }
$templates = @{}
$src = Get-Content (Join-Path $project 'Conditions/ConditionTemplateRegistry.cs') -Raw
foreach ($match in [regex]::Matches($src,'Register\("([^"]+)",\s*\(\)\s*=>\s*UiText\.\w+,\s*ObjectiveConditionRole\.(\w+)')) {
    $templates[$match.Groups[1].Value] = $match.Groups[2].Value
}
function Read-Data($path) { Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable -Depth 128 }
function Add-Count($table,[string]$key) { if ($key) { $table[$key] = 1 + [int]$table[$key] } }
function Get-Kind($node) {
    if ($node -is [Collections.IDictionary]) { return [string]($node.conditionType ?? $node._parent) }
}
function Visit-Condition($node,$scope,$stats,$id) {
    $kind = Get-Kind $node
    if (!$kind) { Add-Count $stats.untyped $scope; return }
    $body = $node._props ?? $node
    Add-Count $stats.types $kind
    if (!$stats.scopes[$scope]) { $stats.scopes[$scope] = @{} }
    Add-Count $stats.scopes[$scope] $kind
    if (!$stats.fields[$kind]) { $stats.fields[$kind] = @{} }
    foreach ($field in $body.Keys) {
        if ($field -in 'id','index','conditionType','props','dynamicLocale','globalQuestCounterId') { continue }
        $value = $body[$field]
        if ($value -is [Collections.IDictionary] -and $value.Contains('value')) { $value = $value.value }
        if ($value) { Add-Count $stats.fields[$kind] $field }
    }
    foreach ($v in $body.visibilityConditions) { Visit-Condition $v 'Visibility' $stats $id }
    $children = $body.counter.conditions
    if ($children) {
        # Keep repeated children. Two kills and one kill are distinct shapes.
        $shape = (@(foreach ($child in $children) { Get-Kind $child }) | Sort-Object) -join ' + '
        Add-Count $stats.combinations $shape
        if (!$stats.examples.Contains($shape)) { $stats.examples[$shape] = $id }
        foreach ($child in $children) { Visit-Condition $child "$scope/Counter" $stats $id }
    }
}
function Measure-Quests($list) {
    $stats = [ordered]@{ count=0; kinds=@{}; types=@{}; scopes=@{}; combinations=@{}; examples=@{}; fields=@{}; untyped=@{} }
    foreach ($quest in $list) {
        if ($quest.conditions -isnot [Collections.IDictionary]) { continue }
        $stats.count++
        Add-Count $stats.kinds $quest.type
        foreach ($scope in $quest.conditions.Keys) {
            foreach ($node in $quest.conditions[$scope]) { Visit-Condition $node $scope $stats $quest._id }
        }
    }
    $stats
}
$base = Read-Data "$db/quests.json"
$daily = Read-Data "$db/repeatableQuests.json"
$fixed = @(foreach ($pool in $daily.fixedPools.Values) { foreach ($q in $pool) { $q } })
$sources = [ordered]@{
    base = Measure-Quests $base.Values
    repeatable = Measure-Quests $daily.templates.Values
    fixedPools = Measure-Quests $fixed
}
if (Test-Path "$db/archivedQuests.json") { $sources.archive = Measure-Quests (Read-Data "$db/archivedQuests.json").Values }
if (Test-Path "$db/achievements.json") { $sources.achievements = Measure-Quests (Read-Data "$db/achievements.json") }
if (!$MergedQuestPath -and (Test-Path "$mods/EternalCycleServer/exportquest.json")) {
    $MergedQuestPath = "$mods/EternalCycleServer/exportquest.json"
}
function Get-QuestList($data) {
    if ($data -is [array]) { return $data }
    if ($data -isnot [Collections.IDictionary]) { return }
    if ($data.conditions) { return $data }
    if ($data.quests) { return Get-QuestList $data.quests }
    return $data.Values
}
if ($MergedQuestPath) {
    $sources.merged = Measure-Quests (Get-QuestList (Read-Data $MergedQuestPath))
    if (!$sources.merged.count) { throw 'Merged export has no readable quest conditions.' }
}
# Read candidate mod files as data only. The same quest can be present in a patch and an export.
$skipped = @()
foreach ($file in Get-ChildItem $mods -Recurse -File -Include '*.json','*.jsonc') {
    if ($file.FullName -eq $MergedQuestPath -or $file.FullName -notmatch '(?i)quest' -or $file.Length -gt 33554432) { continue }
    $key = 'mod/' + [IO.Path]::GetRelativePath($mods,$file.FullName)
    try {
        $stats = Measure-Quests (Get-QuestList (Read-Data $file.FullName))
        if ($stats.count) { $sources[$key] = $stats }
    } catch { $skipped += $key }
}
# Inspect metadata without starting a Unity runtime or depending on unrelated game DLLs.
$interop = Join-Path $GamePath 'BepInEx/interop/Assembly-CSharp.dll'
$native = @()
if (Test-Path $interop) {
    Add-Type -Path "$GamePath/BepInEx/core/Mono.Cecil.dll"
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($interop)
    try {
        $byName = @{}
        foreach ($type in $assembly.MainModule.Types) { $byName[$type.FullName] = $type }
        foreach ($type in $byName.Values) {
            if ($type.IsAbstract) { continue }
            $parent = $type.BaseType
            while ($parent) {
                if ($parent.FullName -eq 'EFT.Quests.Condition') { $native += ($type.Name -replace '^Condition',''); break }
                $parent = $byName[$parent.FullName].BaseType
            }
        }
    } finally { $assembly.Dispose() }
}
$active = @()
$external = @()
foreach ($key in $sources.Keys) {
    $s = $sources[$key]
    # Differences are review candidates. A field absent from stock samples can still be native.
    if ($key -like 'mod/*' -or $key -eq 'merged') {
        $s.unseenFields = [ordered]@{}
        foreach ($kind in $s.fields.Keys | Sort-Object) {
            $known = @($sources.base.fields[$kind].Keys) + @($sources.repeatable.fields[$kind].Keys) + @($sources.fixedPools.fields[$kind].Keys)
            $extra = @($s.fields[$kind].Keys | Where-Object { $_ -notin $known } | Sort-Object)
            if ($extra.Count) { $s.unseenFields[$kind] = $extra }
        }
        $s.newCombinations = @($s.combinations.Keys | Where-Object { !$sources.base.combinations.Contains($_) } | Sort-Object)
    }
    $s.missing = @($s.types.Keys | Where-Object { !$templates.Contains($_) } | Sort-Object)
    if ($key -in 'base','repeatable','fixedPools') { $active += $s.types.Keys }
    elseif ($key -notin 'archive','achievements') { $external += $s.missing }
    Write-Output "$key quests=$($s.count) types=$($s.types.Count) shapes=$($s.combinations.Count) unregistered=$($s.missing -join ',')"
}
$active = @($active | Sort-Object -Unique)
$missing = @($active | Where-Object { !$templates.Contains($_) })
$report = [ordered]@{
    sources=$sources; templates=$templates; clientTypes=@($native | Sort-Object)
    inactiveTemplates=@($templates.Keys | Where-Object { $_ -notin $active } | Sort-Object)
    clientWithoutTemplate=@($native | Where-Object { !$templates.Contains($_) } | Sort-Object)
    skippedFiles=$skipped
}
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($ReportPath)))
$report | ConvertTo-Json -Depth 24 | Set-Content -LiteralPath $ReportPath -Encoding utf8
Write-Output "Client=$($native.Count) templates=$($templates.Count) active=$($active.Count) report=$ReportPath"
if ($skipped) { Write-Warning "Unreadable candidate files: $($skipped -join ', ')" }
if (!$sources.base.count -or !$sources.base.types.Count -or $missing -or ($StrictExtensions -and $external)) {
    throw "Invalid catalog or missing templates: $(($missing + $external) -join ', ')"
}
Write-Output 'PASS: active template registration checked. Rendering must be validated separately.'
