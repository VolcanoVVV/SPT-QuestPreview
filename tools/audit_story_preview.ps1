#Requires -Version 7.0
param(
    [string]$GamePath = 'V:\EFToffline\EFToffline - 5.0debug',
    [string]$ReportPath = (Join-Path $PSScriptRoot '../artifacts/story-preview.json')
)
$ErrorActionPreference = 'Stop'
# Read data and generated wrapper signatures only. Never instantiate Unity or fetch player state.
$database = Join-Path $GamePath 'SPT_Runtime/SPT_Data/database/templates'
$quests = Get-Content "$database/quests.json" -Raw | ConvertFrom-Json -Depth 128 -AsHashtable
$chapters = (Get-Content "$database/mainQuests.json" -Raw | ConvertFrom-Json -AsHashtable).chapters
$story = @($quests.Values | Where-Object isStoryQuest)
$roots = @($story | ForEach-Object { $_.conditions.AvailableForFinish })
function Get-NestedConditions($conditions) {
    foreach ($entry in $conditions) {
        if ($entry.counter.conditions) {
            $entry.counter.conditions
            Get-NestedConditions $entry.counter.conditions
        }
    }
}
$nested = @(Get-NestedConditions $roots)
$registered = [regex]::Matches((Get-Content (Join-Path $PSScriptRoot '../Conditions/ConditionTemplateRegistry.cs') -Raw),
    'Register\("([^"]+)",\s*\(\)\s*=>\s*UiText\.\w+,\s*ObjectiveConditionRole\.(\w+)') | ForEach-Object { $_.Groups[1].Value }
$counts = @($roots + $nested | Group-Object conditionType | ForEach-Object {
    [ordered]@{ condition = $_.Name; count = $_.Count; registered = $registered -contains $_.Name }
})

Add-Type -Path (Join-Path $GamePath 'BepInEx/core/Mono.Cecil.dll')
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $GamePath 'BepInEx/interop/Assembly-CSharp.dll'))
try {
    $names = @('EFT.UI.QuestObjectiveView', 'EFT.Quests.MainQuest', 'EFT.Quests.QuestChapter',
        'EFT.UI.Quests.MainQuestTaskView', 'EFT.UI.Quests.MainQuestChapterTasksView',
        'EFT.UI.Quests.MainQuestTaskListView', 'EFT.UI.Quests.MainQuestLinkedItemView',
        'EFT.UI.Quests.IChaptersViewController')
    $views = foreach ($name in $names) {
        $type = $assembly.MainModule.GetType($name)
        if (!$type) { [ordered]@{ name = $name; found = $false }; continue }
        [ordered]@{
            name = $name; found = $true; baseType = $type.BaseType.FullName
            methods = @($type.Methods | Where-Object Name -in @('Show','Close','GetAllVisibleConditions',
                'UpdateVisibility','UpdateText','ConditionChangeHandler','ProgressChangeHandler','GetActiveLinks') |
                ForEach-Object FullName)
            properties = @($type.Properties | ForEach-Object { "$($_.Name) $($_.PropertyType.FullName)" })
        }
    }
} finally { $assembly.Dispose() }

$batya = '68da36cf7cff54fc6109874a'
$phone = '68d271fc17de6a40270d5657'
$subIds = @($quests[$batya].conditions.AvailableForFinish | Where-Object conditionType -eq Quest |
    ForEach-Object target | Sort-Object -Unique)
$phoneConditions = foreach ($id in $subIds) {
    foreach ($node in $quests[$id].conditions.AvailableForFinish) {
        if ($node.target -contains $phone) {
            [ordered]@{ quest = $id; condition = $node.id; type = $node.conditionType; parent = $node.parentId }
        }
    }
}
$report = [ordered]@{
    scope = 'Offline templates and interop metadata. No runtime UI coverage inferred.'
    chapters = $chapters.Count; storyTemplates = $story.Count; finishRoots = $roots.Count
    nested = $nested.Count; conditionTypes = $counts; views = $views
    batya = @{ chapter = $batya; childQuests = $subIds.Count; phone = $phone; matches = @($phoneConditions) }
}
$null = New-Item -ItemType Directory -Path (Split-Path -Parent ([IO.Path]::GetFullPath($ReportPath))) -Force
$report | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $ReportPath -Encoding utf8
Write-Output "Chapters=$($report.chapters) story=$($story.Count) roots=$($roots.Count) nested=$($nested.Count) types=$($counts.Count) unregistered=$(@($counts|Where-Object {!$_.registered}).Count)"
Write-Output "Batya children=$($subIds.Count) phone conditions=$(@($phoneConditions).Count) missing wrappers=$(@($views|Where-Object {!$_.found}).Count)"
Write-Output "Report: $ReportPath"
