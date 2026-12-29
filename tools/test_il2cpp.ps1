#Requires -Version 7.0
param(
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [Parameter(Mandatory)][string]$GamePath,
    [string]$MetadataPath
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$bep = Join-Path $GamePath 'BepInEx'
$dirs = @('core','interop','plugins','plugins/sptushonka') | ForEach-Object { Join-Path $bep $_ }
$resolver = [ResolveEventHandler]{
    param($sender,$argsInfo)
    $file = ([Reflection.AssemblyName]::new($argsInfo.Name)).Name + '.dll'
    foreach ($dir in $dirs) {
        $path = Join-Path $dir $file
        if (Test-Path -LiteralPath $path) { return [Reflection.Assembly]::LoadFrom($path) }
    }
    return $null
}.GetNewClosure()
$script:passed = 0
function Assert-Contract($value, $description) {
    if (!$value) { throw "FAIL: $description" }
    $script:passed++
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)
try {
    # Inspect generated wrappers without executing Unity native methods outside the game.
    $eft = [Reflection.Assembly]::LoadFrom((Join-Path $bep 'interop/Assembly-CSharp.dll'))
    $client = [Reflection.Assembly]::LoadFrom((Join-Path $project "IL2CPP/bin/$Configuration/net10.0/Volcano-QuestPreview.dll"))
    $flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
    $plugin = $client.GetType('ObjectsPreview.ObjectsPreviewPlugin',$true)
    Assert-Contract ($plugin.BaseType.FullName -eq 'BepInEx.Unity.IL2CPP.BasePlugin') 'BasePlugin entry'
    $registration = @($plugin.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInPlugin' })
    Assert-Contract ($registration.Count -eq 1 -and $registration[0].ConstructorArguments[0].Value -ceq 'com.volcano.questpreview') 'BepInPlugin GUID matches the Forge registration and server'
    Assert-Contract ($plugin.GetField('PluginVersion',$flags).GetRawConstantValue() -eq '1.2.0' -and $client.GetName().Version.ToString() -eq '1.2.0.0') 'release identity'
    $view = $eft.GetType('EFT.UI.QuestObjectiveView',$true)
    $show = $view.GetMethod('Show',$flags)
    $patch = $client.GetType('ObjectsPreview.Patches.QuestObjectiveViewShowPatch',$true).GetMethod('Postfix',$flags)
    foreach ($arg in $patch.GetParameters() | Select-Object -Skip 1) {
        $native = $show.GetParameters() | Where-Object Name -eq $arg.Name
        Assert-Contract ($native.ParameterType -eq $arg.ParameterType) "Show parameter $($arg.Name)"
    }
    Assert-Contract ($view.GetMethod('Close',$flags).DeclaringType -eq $view) 'Close patch'
    $story = $eft.GetType('EFT.UI.Quests.MainQuestTaskView',$true)
    $storyPatch = $client.GetType('ObjectsPreview.Patches.StoryObjectivePatch',$true).GetMethod('Postfix',$flags)
    $storyArgs = $story.GetMethod('Show',$flags).GetParameters()
    Assert-Contract ($storyPatch.GetParameters()[0].ParameterType -eq $story -and $storyArgs.Count -eq 3) 'chapter objective hook'
    for ($i=0;$i -lt 3;$i++) {
        Assert-Contract ($storyPatch.GetParameters()[$i+1].ParameterType -eq $storyArgs[$i].ParameterType) "chapter arg $i"
    }
    Assert-Contract ($story.GetMethod('UpdateVisibility',$flags).GetParameters().Count -eq 0) 'chapter visibility hook'
    $hidden = $client.GetType('ObjectsPreview.Patches.HiddenObjectiveVisibilityPatch',$true)
    # Resolve all SPT patches without applying any of them in the test process.
    # The optional tracker supplies a parameterless Update method at runtime.
    $standIn = $client.GetType('ObjectsPreview.ObjectsPreviewPlugin+PreviewUpdate',$true).GetMethod('Update',$flags)
    $targets = @{
        HiddenObjectiveVisibilityPatch = '_StartCreateViewListOperation_b__0'
        QuestObjectiveViewShowPatch = 'Show'
        QuestObjectiveViewClosePatch = 'Close'
        StoryObjectivePatch = 'Show'
        StoryVisibilityPatch = 'UpdateVisibility'
        LocationSummaryPatch = 'Show'
        TrackerClickPatch = 'Update'
        TasksSortPatch = 'Sort'
    }
    $patches = @($client.GetTypes() | Where-Object { $_.BaseType.FullName -eq 'SPTushonka.Reflection.Patching.ModulePatch' })
    Assert-Contract ($patches.Count -eq $targets.Count) 'all built-in and optional patches use SPT ModulePatch'
    $owners = [Collections.Generic.HashSet[string]]::new()
    $resolved = @{}
    foreach ($type in $patches) {
        $constructor = $type.GetConstructors($flags) | Where-Object { !$_.IsStatic }
        $arguments = [object[]]@()
        if ($type.Name -eq 'TrackerClickPatch') { $arguments = [object[]]@($standIn) }
        $instance = $constructor.Invoke($arguments)
        $method = $type.GetMethod('GetTargetMethod',$flags).Invoke($instance,$null)
        Assert-Contract ($method.Name -ceq $targets[$type.Name] -and !$instance.IsActive) "resolve $($type.Name) offline"
        Assert-Contract ($instance.HarmonyId.StartsWith('com.volcano.questpreview.') -and $owners.Add($instance.HarmonyId)) "unique SPT patch owner for $($type.Name)"
        $resolved[$type.Name] = $method
    }
    Assert-Contract ($resolved.QuestObjectiveViewShowPatch -eq $show -and $resolved.QuestObjectiveViewClosePatch.DeclaringType -eq $view) 'native quest view patch targets'
    Assert-Contract ($resolved.StoryObjectivePatch.DeclaringType -eq $story -and $resolved.StoryVisibilityPatch.DeclaringType -eq $story) 'native story patch targets'
    Assert-Contract ($resolved.TrackerClickPatch -eq $standIn) 'tracker uses only its supplied method'
    Assert-Contract ($resolved.TasksSortPatch.GetParameters()[0].ParameterType.Name -eq 'IComparer`1') 'task sorting adapter targets the comparer overload'
    $method = $resolved.HiddenObjectiveVisibilityPatch
    Assert-Contract ($method.ReturnType -eq [bool] -and $method.GetParameters()[0].ParameterType.Name -eq 'Condition') 'visibility predicate'
    Assert-Contract ($null -ne $hidden.GetField('ConditionsField',$flags).GetValue($null)) 'condition refresh member'
    $components = @($client.GetTypes() | Where-Object { $_.IsSubclassOf([UnityEngine.MonoBehaviour]) })
    Assert-Contract ($components.Count -ge 16) 'injected UI types'
    foreach ($t in $components) {
        Assert-Contract ($null -ne $t.GetConstructor([type[]]@([IntPtr]))) "native pointer constructor for $t"
    }
    # Test layout in canvas units, independent of Unity's native screen and text engine.
    $layout = $client.GetType('ObjectsPreview.UI.TooltipLayout',$true)
    $mode = $layout.GetMethod('MapMode',$flags)
    foreach ($case in @(
        @($true,$false,$true,$false,$true,1280,720,'Inline'),
        @($true,$false,$true,$true,$true,1280,720,'Overview'),
        @($true,$false,$true,$true,$false,1280,720,'Wide'),
        @($true,$true,$false,$false,$true,1280,720,'Wide'),
        @($true,$false,$true,$true,$true,650,500,'Wide'),
        @($true,$true,$false,$true,$true,350,240,'Inline'),
        @($false,$true,$true,$true,$true,1280,720,'Inline')
    )) {
        $result = $mode.Invoke($null,@($case[0],$case[1],$case[2],$case[3],$case[4],[single]$case[5],[single]$case[6]))
        Assert-Contract ($result.ToString() -eq $case[7]) "layout $($case[7]) at $($case[5])"
    }
    $listWidth = $layout.GetMethod('ListWidth',$flags)
    foreach ($case in @(
        @(1900,164,228,264), @(1900,279,154,315), @(1900,128,110,240),
        @(1900,89,362.2,399), @(1900,192,2300,748), @(320,310,490,320), @(195,110,85,195)
    )) {
        $actual = $listWidth.Invoke($null,@([single]$case[0],[single]$case[1],[single]$case[2],[single]18))
        Assert-Contract ($actual -eq $case[3]) "map tooltip fits title and widest row with canvas limit $case"
    }
    $hoverType = $client.GetType('ObjectsPreview.UI.HoverState',$true)
    $hover = [Activator]::CreateInstance($hoverType,$true)
    $modeType = $client.GetType('ObjectsPreview.DisplayMode',$true)
    $smart = [Enum]::Parse($modeType,'Smart')
    $manual = [Enum]::Parse($modeType,'Manual')
    $detailed = [Enum]::Parse($modeType,'Detailed')
    $advance = $hoverType.GetMethod('Advance',$flags)
    $begin = $hoverType.GetMethod('Begin',$flags)
    $reset = $hoverType.GetMethod('Reset',$flags)
    $begin.Invoke($hover,@([float]1))
    Assert-Contract (!$advance.Invoke($hover,@([float]1.05,[float]0.2,[float]1,$smart,$false))) 'fast hover ignored'
    Assert-Contract ($advance.Invoke($hover,@([float]1.25,[float]0.2,[float]1,$smart,$false))) 'normal hover opens'
    Assert-Contract (!$advance.Invoke($hover,@([float]1.5,[float]0.2,[float]1,$smart,$false))) 'no repeated open'
    Assert-Contract ($advance.Invoke($hover,@([float]2,[float]0.2,[float]1,$smart,$false))) 'expanded after hold'
    Assert-Contract (!$hoverType.GetMethod('Pin',$flags).Invoke($hover,$null) -and $hoverType.GetProperty('Pinned',$flags).GetValue($hover)) 'pin preserves expanded page'
    $reset.Invoke($hover,$null)
    Assert-Contract (!$advance.Invoke($hover,@([float]3,[float]0,[float]0,$smart,$true))) 'disabled owner cannot reopen'
    $begin.Invoke($hover,@([float]4))
    Assert-Contract ($advance.Invoke($hover,@([float]4,[float]1,[float]2,$manual,$true)) -and
        $hoverType.GetProperty('Expanded',$flags).GetValue($hover)) 'shift bypasses timer'
    $begin.Invoke($hover,@([float]5))
    Assert-Contract ($hoverType.GetMethod('Pin',$flags).Invoke($hover,$null)) 'pin from pending opens immediately'
    $begin.Invoke($hover,@([float]0))
    Assert-Contract (!$advance.Invoke($hover,@([float]0.1,[float]0.2,[float]1,$detailed,$false))) 'always detailed respects initial delay'
    Assert-Contract ($advance.Invoke($hover,@([float]0.2,[float]0.2,[float]1,$detailed,$false)) -and
        $hoverType.GetProperty('Expanded',$flags).GetValue($hover)) 'always detailed skips compact view'
    $begin.Invoke($hover,@([float]0))
    Assert-Contract ($advance.Invoke($hover,@([float]6,[float]0.2,[float]1,$manual,$false)) -and
        !$hoverType.GetProperty('Expanded',$flags).GetValue($hover)) 'manual stays compact after long hover'
    $next = $hoverType.GetMethod('NextPage',$flags)
    Assert-Contract ($next.Invoke($null,@(0,3,-1)) -eq 2 -and $next.Invoke($null,@(2,3,1)) -eq 0 -and
        $next.Invoke($null,@(0,0,1)) -eq 0) 'manual paging and wraparound'
    foreach ($size in @(@(300,180),@(520,400),@(1280,720),@(2560,1440))) {
        $w = [single]$size[0]
        $h = [single]$size[1]
        foreach ($minimum in 496,550,660) {
            $width = $layout.GetMethod('Width',$flags).Invoke($null,@($w,[single]$minimum))
            $height = $layout.GetMethod('Height',$flags).Invoke($null,@([single]660,$h,[single]520))
            $scale = $layout.GetMethod('Fit',$flags).Invoke($null,@($width,$height,$w,$h))
            Assert-Contract ($width -ge $minimum -and $height -ge 520 -and $scale -gt 0 -and
                $width*$scale -le $w+0.01 -and $height*$scale -le $h+0.01) "fit $minimum panel inside $w x $h"
        }
    }
    foreach ($case in @(@(270,2),@(360,3),@(460,4))) {
        $columns = $layout.GetMethod('Columns',$flags).Invoke($null,@([single]$case[0]))
        Assert-Contract ($columns -eq $case[1]) "thumbnail columns for width $($case[0])"
        $range = $layout.GetMethod('Range',$flags).Invoke($null,@($columns,$columns,($columns+1)))
        Assert-Contract ($range -eq "$($columns+1)–$($columns+1)/$($columns+1)") 'partial page label'
    }
    $scroll = $layout.GetMethod('Scroll',$flags)
    foreach ($case in @(@(1,0),@(4,50),@(7,100),@(8,0))) {
        Assert-Contract ($scroll.Invoke($null,@([single]$case[0],[single]100)) -eq $case[1]) 'long text pauses and loops'
    }
    $page = $client.GetType('ObjectsPreview.UI.TooltipPageLoadState',$true)
    $timer = [Activator]::CreateInstance($page,$true)
    $version = $page.GetMethod('Begin',$flags).Invoke($timer,@(1,[single]0,[single]3))
    $page.GetMethod('RestartInterval',$flags).Invoke($timer,@([single]8,[single]3))
    $page.GetMethod('Complete',$flags).Invoke($timer,@($version,[single]9,[single]3))
    Assert-Contract (!$page.GetMethod('CanAdvance',$flags).Invoke($timer,@([single]10)) -and
        $page.GetMethod('CanAdvance',$flags).Invoke($timer,@([single]11))) 'same-page rotation after load timeout'

    if (!('PreviewTestScreen' -as [type])) {
        Add-Type -TypeDefinition @"
public sealed class PreviewTestScreen {
    public PreviewTestDropdown _mapSelectDropdown = new PreviewTestDropdown();
}
public sealed class PreviewTestDropdown {
    public int Reads;
    public System.Collections.IEnumerable GetMapDefs() {
        Reads++;
        yield return "factory";
        yield return "factory_night";
    }
}
"@
    }
    $api = $client.GetType('ObjectsPreview.Integrations.DynamicMapsApi',$true)
    $defs = $api.GetMethod('Definitions',$flags)
    $screen = [PreviewTestScreen]::new()
    $firstMaps = $defs.Invoke($null,@($screen,1))
    $secondMaps = $defs.Invoke($null,@($screen,1))
    Assert-Contract ([object]::ReferenceEquals($firstMaps,$secondMaps) -and $screen._mapSelectDropdown.Reads -eq 1 -and
        $firstMaps[1] -eq 'factory_night') 'one ordered snapshot per dropdown per frame'
    $null = $defs.Invoke($null,@($screen,2))
    Assert-Contract ($screen._mapSelectDropdown.Reads -eq 2) 'next frame reads new definitions'
    $screen._mapSelectDropdown = [PreviewTestDropdown]::new()
    $null = $defs.Invoke($null,@($screen,2))
    Assert-Contract ($screen._mapSelectDropdown.Reads -eq 1) 'dropdown change invalidates snapshot'
    $api.GetMethod('Reset',$flags).Invoke($null,$null)
    $null = $defs.Invoke($null,@($screen,2))
    Assert-Contract ($screen._mapSelectDropdown.Reads -eq 2) 'plugin refresh invalidates snapshot'
    Assert-Contract ($null -eq $defs.Invoke($null,@($null,3))) 'absent map screen is optional'

    $registry = $client.GetType('ObjectsPreview.Conditions.ConditionTemplateRegistry',$true)
    $extension = $registry.GetMethod('ExtensionName',$flags)
    $describe = $client.GetType('ObjectsPreview.UI.ObjectiveCompositionFormatter',$true).GetMethod('DescribeTypes',$flags)
    $mixed = $describe.Invoke($null,(,[string[]]@('Equipment','Kills','Equipment','FutureModCondition')))
    Assert-Contract ($mixed -eq '装备限制 ×2 + 击杀 + FutureModCondition') 'repeated and unknown elements retained'
    $contentType = $client.GetType('ObjectsPreview.UI.TooltipContent',$true)
    $glyphType = $client.GetType('ObjectsPreview.UI.TooltipGlyph',$true)
    $newDoc = $contentType.GetConstructor($flags,$null,[type[]]@([string]),$null)
    $flow = $newDoc.Invoke(@('title'))
    foreach ($block in @(@(50,'original'),@(10,'failure'),@(30,'part1'),@(30,'part2'),@(30,'part2'),@(40,' '))) {
        $null = $contentType.GetMethod('Add',$flags).Invoke($flow,@($block[0],[Enum]::Parse($glyphType,'Link'),$block[1],$false,$null))
    }
    function Read-TooltipParts($doc) {
        foreach ($part in $contentType.GetField('Parts',$flags).GetValue($doc)) {
            $part.GetType().GetProperty('Text',$flags).GetValue($part)
        }
    }
    Assert-Contract (((Read-TooltipParts $flow) -join ',') -eq 'failure,part1,part2,part2,original') 'stable priority with repeated conditions'
    $compose = $client.GetType('ObjectsPreview.UI.ObjectiveModules',$true).GetMethod('Compose',$flags)
    function New-PreviewData([string]$kind) {
        [Activator]::CreateInstance($client.GetType("ObjectsPreview.Models.$kind",$true),$true)
    }
    $model = New-PreviewData ObjectivePreviewModel
    $model.GetType().GetField('HiddenByVisibilityCondition',$flags).SetValue($model,$true)
    $model.GetType().GetField('FoundInRaid',$flags).SetValue($model,$true)
    $model.GetType().GetField('Description',$flags).SetValue($model,'Future condition')
    $status = New-PreviewData StatusObjectivePreview
    $effect = New-PreviewData StatusEffectRequirement
    $effect.GetType().GetField('Effects',$flags).GetValue($effect).Add('Pain')
    $status.GetType().GetField('Effects',$flags).GetValue($status).Add($effect)
    $model.GetType().GetField('Status',$flags).SetValue($model,$status)
    $action = New-PreviewData ActionObjectivePreview
    $action.GetType().GetField('ExitStatuses',$flags).GetValue($action).Add('Survived')
    $model.GetType().GetField('Action',$flags).SetValue($model,$action)
    $combat = New-PreviewData CombatObjectivePreview
    $combat.GetType().GetField('Distance',$flags).SetValue($combat,100)
    $combat.GetType().GetField('DistanceCompareMethod',$flags).SetValue($combat,'Less')
    $combat.GetType().GetField('WeaponCalibers',$flags).GetValue($combat).Add('9x19')
    $model.GetType().GetField('Combat',$flags).SetValue($model,$combat)
    $doc = $compose.Invoke($null,@($model,$newDoc.Invoke(@('test'))))
    $parts = (Read-TooltipParts $doc) -join '|'
    Assert-Contract (!$parts.Contains('Future condition')) 'hide original description by default'
    Assert-Contract (!$parts.Contains('出战角色')) 'ordinary PMC objective has no Scav warning'
    $model.GetType().GetField('RequiresScav',$flags).SetValue($model,$true)
    $roleDoc = $compose.Invoke($null,@($model,$newDoc.Invoke(@('击杀 · PMC'))))
    Assert-Contract (((Read-TooltipParts $roleDoc) -join '|').Contains('必须以 Scav 身份完成')) 'Scav player independent of enemy role'
    $model.GetType().GetField('RequiresScav',$flags).SetValue($model,$false)
    $conversation = $client.GetType('ObjectsPreview.UI.ObjectivePreviewController',$true).GetMethod('IsConversation',$flags)
    foreach ($title in '和 Ragman 交谈','Talk to Ragman','Speak with Therapist') {
        Assert-Contract ($conversation.Invoke($null,@($title))) "story conversation $title"
    }
    Assert-Contract (!$conversation.Invoke($null,@('把现金交给 Therapist'))) 'handover is not a trader dialogue'
    $fitBody = $client.GetType('ObjectsPreview.UI.BodyDiagramLayout',$true).GetMethod('Fit',$flags)
    foreach ($bounds in @(@(40,40),@(200,240),@(110,450))) {
        $size = $fitBody.Invoke($null,@([float]$bounds[0],[float]$bounds[1],[float]0.52))
        Assert-Contract ($size.Item1 -le $bounds[0]+0.001 -and $size.Item2 -le $bounds[1]+0.001 -and
            [Math]::Abs($size.Item1/$size.Item2-0.52) -lt 0.0001) 'native body fits without stretching'
    }
    $access = $client.GetType('ObjectsPreview.Integrations.ExtractionAccess',$true).GetMethod('Allows',$flags)
    foreach ($case in @(@('Woods',195.6,259.2,$false,$true),@('Woods',93.2,-844,$true,$true),
        @('Woods',-389.2,11,$true,$false),@('Woods',347.2,360.1,$true,$true),
        @('bigmap',301.6,-197.9,$false,$true),@('bigmap',309.5,-174.3,$true,$false),
        @('Sandbox',26.2,-82.5,$true,$true),@('TarkovStreets',211.3,82.3,$false,$false))) {
        foreach ($scav in $false,$true) {
            $accepted = $access.Invoke($null,@($case[0],[float]$case[1],[float]$case[2],$scav,'localized',$false,$null))
            Assert-Contract ($accepted -eq $case[3+[int]$scav]) "exit access $case scav=$scav"
        }
    }
    $model.GetType().GetField('Guide',$flags).SetValue($model,'custom note')
    $doc = $compose.Invoke($null,@($model,$newDoc.Invoke(@('test'))))
    $parts = (Read-TooltipParts $doc) -join '|'
    Assert-Contract (!$parts.Contains('Future condition')) 'custom guide remains separate from original'
    $localeModel = $model
    foreach ($required in '战局中发现','疼痛','幸存','不足 100 米','9x19','custom note') {
        Assert-Contract ($parts.Contains($required)) "mixed typed requirements: $required"
    }
    $future = New-PreviewData ObjectivePreviewModel
    $composition = New-PreviewData ObjectiveConditionComposition
    $composition.GetType().GetField('UnknownConditionTypes',$flags).GetValue($composition).Add('FutureMod')
    $future.GetType().GetField('Composition',$flags).SetValue($future,$composition)
    $future.GetType().GetField('Description',$flags).SetValue($future,'Read this requirement')
    foreach ($hidden in $false,$true) {
        $future.GetType().GetField('HiddenByVisibilityCondition',$flags).SetValue($future,$hidden)
        $parts = (Read-TooltipParts $compose.Invoke($null,@($future,$newDoc.Invoke(@('test'))))) -join '|'
        Assert-Contract ($parts.Contains('Read this requirement') -eq !$hidden) "unknown objective fallback respects visibility $hidden"
    }
    $interaction = $client.GetType('ObjectsPreview.UI.TooltipInteraction',$true)
    $range = $interaction.GetMethod('Range',$flags)
    foreach ($entry in @(@('LessOrEqual','25 米内','≤25m'),@('MoreOrEqual','25 米外','≥25m'),
        @('Less','不足 25 米','<25m'),@('More','超过 25 米','>25m'),@('Equal','正好 25 米','=25m'),
        @('NotEqual','不等于 25 米','≠25m'),@('<=','25 米内','≤25m'),@('>=','25 米外','≥25m'))) {
        Assert-Contract ($range.Invoke($null,@($entry[0],25,$false)) -eq $entry[1]) "readable distance $($entry[0])"
        Assert-Contract ($range.Invoke($null,@($entry[0],25,$true)) -eq $entry[2]) "compact distance $($entry[0])"
    }
    $scroll = $interaction.GetMethod('ScrollPage',$flags)
    foreach ($entry in @(@(0,-1,162),@(162,-1,300),@(162,1,0),@(30,1,0),@(300,-1,300),@(42,0,42))) {
        $actual = $scroll.Invoke($null,@([float]$entry[0],[float]$entry[1],[float]200,[float]300))
        Assert-Contract ($actual -eq $entry[2]) "wheel clamped $entry"
    }
    $clickType = $client.GetType('ObjectsPreview.UI.TileClicks',$true)
    $clicks = [Activator]::CreateInstance($clickType,$true)
    $click = $clickType.GetMethod('Click',$flags)
    foreach ($entry in @(@('A/1',1,$false),@('B/1',1.1,$false),@('B/2',1.2,$false),
        @('B/2',1.4,$true),@('B/2',1.5,$false),@('B/2',2.3,$false))) {
        Assert-Contract ($click.Invoke($clicks,@($entry[0],[float]$entry[1],[float]0.35)) -eq $entry[2]) "tile identity $entry"
    }
    $clickType.GetMethod('Reset',$flags).Invoke($clicks,$null)
    Assert-Contract (!$click.Invoke($clicks,@('B/2',[float]2.4,[float]0.35))) 'rebinding cancels double click'
    $tile = $client.GetType('ObjectsPreview.UI.TooltipItemLink',$true)
    $follower = $client.GetType('ObjectsPreview.UI.TooltipPointerFollower',$true)
    Assert-Contract ([UnityEngine.EventSystems.IPointerEnterHandler].IsAssignableFrom($tile)) 'item name hover'
    Assert-Contract ([UnityEngine.EventSystems.IPointerExitHandler].IsAssignableFrom($tile)) 'item name cleanup'
    Assert-Contract ([UnityEngine.EventSystems.IPointerClickHandler].IsAssignableFrom($tile)) 'item link click handler'
    $menuClosed = $eft.GetType('EFT.UI.SimpleContextMenu',$true).GetProperty('OnMenuClosed',$flags).PropertyType
    Assert-Contract ($menuClosed.GetMethod('Subscribe', [type[]]@([Il2CppSystem.Action])).ReturnType -eq [Il2CppSystem.Action]) 'shared context menu close event supports unsubscribe'
    $tile.GetMethod('ReleaseMenu',$flags).Invoke($null,$null)
    Assert-Contract (!$tile.GetProperty('MenuOpen',$flags).GetValue($null)) 'releasing the preview menu clears tracking'
    $cellInput = $client.GetType('ObjectsPreview.UI.ObjectiveCellInput',$true)
    Assert-Contract (!$cellInput.GetProperty('HasOwner',$flags).GetValue($null)) 'idle hover check does not require a native Unity domain'
    $cellInput.GetMethod('TickHover',$flags).Invoke($null,$null)
    $buildModel = New-PreviewData ObjectivePreviewModel
    $requiredMods = $buildModel.GetType().GetField('AssemblyParts',$flags).GetValue($buildModel)
    $requiredMods.Add('owned')
    $requiredMods.Add('missing')
    $buildDoc = $newDoc.Invoke(@('Gunsmith'))
    $missingMods = [Collections.Generic.HashSet[string]]::new()
    [void]$missingMods.Add('missing')
    $contentType.GetProperty('MissingAssemblyParts',$flags).SetValue($buildDoc,$missingMods)
    $contentType.GetMethod('Group',$flags).Invoke($buildDoc,@('Needed',$missingMods,$false))
    $buildDoc = $compose.Invoke($null,@($buildModel,$buildDoc))
    $groups = $contentType.GetField('Groups',$flags).GetValue($buildDoc)
    Assert-Contract ($groups.Count -eq 2 -and $groups[0].Ids[0] -eq 'missing' -and
        $groups[1].Ids.Count -eq 1 -and $groups[1].Ids[0] -eq 'owned') 'missing mods first without repeated icons'
    $locationShow = $eft.GetType('EFT.UI.LocationButton',$true).GetMethod('Show',$flags)
    $buttonPatch = $client.GetType('ObjectsPreview.Patches.LocationSummaryPatch',$true).GetMethod('Postfix',$flags)
    Assert-Contract ($locationShow.GetParameters()[0].ParameterType -eq $buttonPatch.GetParameters()[1].ParameterType) 'map button location argument'
    Assert-Contract ($buttonPatch.DeclaringType.BaseType.FullName -eq 'SPTushonka.Reflection.Patching.ModulePatch' -and
        $buttonPatch.CustomAttributes.AttributeType.Name -contains 'PatchPostfixAttribute') 'native location binding uses the SPT postfix'
    $screenType = $eft.GetType('EFT.UI.Matchmaker.MatchMakerSelectionLocationScreen',$true)
    Assert-Contract ($screenType.GetProperty('_selectedDateTime',$flags).PropertyType -eq [JsonType.EDateTime] -and
        $screenType.GetProperty('_chosenSideType',$flags).PropertyType -eq [EFT.ESideType]) 'map screen time and role selectors'
    $mapSource = Get-Content -Raw (Join-Path $project 'UI/LocationSummaryScreen.cs')
    Assert-Contract ($mapSource.Contains('input.Configure(input.ShowTooltip, null,') -and !$mapSource.Contains('ShowPinned')) 'map left click previews without pinning'
    $summary = $client.GetType('ObjectsPreview.UI.RaidObjectives',$true)
    $visibility = $summary.GetMethod('ShowIcon',$flags)
    $iconsType = $client.GetType('ObjectsPreview.RaidIconMode',$true)
    foreach ($case in @(@('Off',$false,$false),@('WithObjectives',$false,$true),@('Always',$true,$true))) {
        $modeValue = [Enum]::Parse($iconsType,$case[0])
        Assert-Contract ($visibility.Invoke($null,@($modeValue,$false)) -eq $case[1]) "empty location $($case[0])"
        Assert-Contract ($visibility.Invoke($null,@($modeValue,$true)) -eq $case[2]) "matched location $($case[0])"
    }
    $targetType = $client.GetType('ObjectsPreview.UI.RaidObjectives+Target',$true)
    $accepts = $targetType.GetMethod('Accepts',$flags)
    foreach ($case in @(
        @('factory4_day','Pmc',$true,$false,'factory4_night',$false),
        @('factory4_night','Pmc',$true,$false,'factory4_night',$true),
        @('factory4_night','Savage',$true,$false,'factory4_night',$false),
        @('factory4_night','Savage',$false,$false,'factory4_night',$true),
        @('addon_island','Savage',$true,$true,'ADDON_ISLAND',$true),
        @('addon_island','Pmc',$true,$true,'addon-db-id',$false),
        @('addon_island','Random',$true,$true,'addon-db-id',$true),
        @('addon_island','Pmc',$false,$true,'any',$false)
    )) {
        $target = [Activator]::CreateInstance($targetType,[object[]]@($case[0],'addon-db-id','Map',[Enum]::Parse([EFT.ESideType],$case[1]),$case[2]))
        $keys = [System.Collections.Generic.List[string]]::new()
        $keys.Add('unrelated-map')
        $keys.Add($case[4])
        Assert-Contract ($accepts.Invoke($target,@($case[3],$keys)) -eq $case[5]) "shared summary and icon filters $case"
    }
    # An empty icon must never appear merely because the tooltip contains a
    # heading, a hint or an empty-state row. Exercise the production grouping.
    $snapshot = [Activator]::CreateInstance($summary,$true)
    $entries = $summary.GetField('_entries',$flags).GetValue($snapshot)
    $entryType = $client.GetType('ObjectsPreview.UI.RaidObjectives+Entry',$true)
    $hasMapRows = $summary.GetMethod('HasObjectives',$flags)
    $addMapRows = $summary.GetMethod('AddRows',$flags)
    foreach ($sample in @(
        @($true,'S1','factory4_night'),@($false,'P1','factory4_night'),
        @($true,'S2','factory4_night'),@($false,'P2','factory4_day'),@($false,'P3','any')
    )) {
        $keys = [System.Collections.Generic.List[string]]::new()
        $keys.Add($sample[2])
        $entries.Add([Activator]::CreateInstance($entryType,[object[]]@($sample[0],$sample[1],$keys,$null)))
    }
    foreach ($case in @(
        @('factory4_day','Pmc',$true,'PMC · 1|P2'),
        @('factory4_day','Savage',$true,''),
        @('factory4_night','Pmc',$true,'PMC · 1|P1'),
        @('factory4_night','Savage',$true,'Scav · 2|S1|S2'),
        @('factory4_night','Savage',$false,'PMC · 1|P1|Scav · 2|S1|S2'),
        @('empty_map','Pmc',$false,'')
    )) {
        $target = [Activator]::CreateInstance($targetType,[object[]]@($case[0],'db','Map',[Enum]::Parse([EFT.ESideType],$case[1]),$case[2]))
        $mapDoc = $newDoc.Invoke(@('map summary'))
        $addMapRows.Invoke($snapshot,@($mapDoc,$target))
        $expectedRows = if ($case[3]) { $case[3] } else { $client.GetType('ObjectsPreview.UiText').GetProperty('MapEmpty',$flags).GetValue($null) }
        Assert-Contract (((Read-TooltipParts $mapDoc) -join '|') -ceq $expectedRows) "map lines grouped by role $case"
        Assert-Contract ($hasMapRows.Invoke($snapshot,@($target)) -eq [bool]$case[3]) "map icon agrees with actual objectives $case"
    }
    $snapshot.GetType().GetMethod('Reset',$flags).Invoke($snapshot,$null)
    Assert-Contract ($entries.Count -eq 0) 'closing map selection releases the quest snapshot'
    $matchesLocation = $summary.GetMethod('Matches',$flags)
    foreach ($case in @(
        @('factory4_night','factory4_day','55f2d3fd4bdc2d5f408b4567',$false),
        @('factory4_day','factory4_night','59fc81d786f774390775787e',$false),
        @('factory4_night','factory4_night','59fc81d786f774390775787e',$true),
        @('Sandbox','Sandbox_high','65b8d6f5cdde2479cb2a3125',$false),
        @('factory_event','factory4_night','59fc81d786f774390775787e',$false),
        @('any','Woods','5704e3c2d2720bac5b8b4567',$false),
        @('addon_island','Addon_Island','abcd',$true),
        @('abcd','Addon_Island','abcd',$true)
    )) {
        Assert-Contract ($matchesLocation.Invoke($null,@($case[0],$case[1],$case[2])) -eq $case[3]) "map filter $case"
    }
    $role = $summary.GetMethod('ShowRole',$flags)
    foreach ($scav in $true,$false) {
        foreach ($side in [EFT.ESideType]::Pmc,[EFT.ESideType]::Savage) {
            Assert-Contract ($role.Invoke($null,@($scav,$true,$side)) -eq ($scav -eq ($side -eq [EFT.ESideType]::Savage))) "raid role $side"
            Assert-Contract ($role.Invoke($null,@($scav,$false,$side))) "both roles $side"
        }
    }
    $addonApi = $client.GetType('ObjectsPreview.Addons.QuestPreviewApi',$true)
    $resolve = $addonApi.GetMethod('Resolve',$flags)
    $mapCallback = [Func[string,string,string[]]]{param($q,$c) if ($q -eq 'Q' -and $c -eq 'C') { return ,([string[]]@('Island','Island')) }}
    $sub = $addonApi.GetMethod('RegisterMapResolver',$flags).Invoke($null,@($mapCallback))
    $maps = [System.Collections.Generic.List[string]]::new()
    $resolve.Invoke($null,@('Q','C',$maps))
    Assert-Contract ($maps.Count -eq 1 -and $maps[0] -eq 'Island') 'addon map registration and deduplication'
    $sub.Dispose()
    $maps.Clear()
    $resolve.Invoke($null,@('Q','C',$maps))
    Assert-Contract ($maps.Count -eq 0) 'addon map unsubscription'
    $noteCallback = [Func[string,string,string]]{param($q,$c) "<b>$q-$c</b>"}
    $noteSub = $addonApi.GetMethod('RegisterObjectiveNote',$flags).Invoke($null,@($noteCallback))
    $notes = $addonApi.GetMethod('Notes',$flags)
    $values = @($notes.Invoke($null,@('Q','C')))
    Assert-Contract ($values.Count -eq 1 -and $values[0] -eq '＜b＞Q-C＜/b＞') 'addon notes use plain text'
    $noteSub.Dispose()
    Assert-Contract (@($notes.Invoke($null,@('Q','C'))).Count -eq 0) 'addon note unsubscription'
    $raidWorld = $client.GetType('ObjectsPreview.RuntimeApi',$true).GetMethod('IsRaidWorld',$flags)
    foreach ($case in @(
        @($false,$false,'',$false),
        @($true,$true,'',$false),
        @($true,$false,'Hideout',$false),
        @($true,$false,'599319c986f7740dca3070a6',$false),
        @($true,$false,'Woods',$true),
        @($true,$false,'custom_raid_map',$true)
    )) {
        Assert-Contract ($raidWorld.Invoke($null,@($case[0],$case[1],$case[2])) -eq $case[3]) "wishlist and item menu raid guard $case"
    }
    $starType = $client.GetType('ObjectsPreview.UI.WishlistStar',$true)
    Assert-Contract ([UnityEngine.EventSystems.IPointerClickHandler].IsAssignableFrom($starType)) 'wishlist has its own click target'
    Assert-Contract ([UnityEngine.EventSystems.IPointerDownHandler].IsAssignableFrom($starType)) 'wishlist requires a press on the current page'
    $starScale = $starType.GetMethod('PulseScale',$flags)
    $toggle = $starType.GetMethod('ToggleTarget',$flags)
    Assert-Contract ($toggle.Invoke($null,@($false,$false)) -eq $true) 'empty star requests addition'
    Assert-Contract ($toggle.Invoke($null,@($true,$true)) -eq $false) 'gold star requests removal'
    Assert-Contract ($null -eq $toggle.Invoke($null,@($false,$true))) 'stale empty star cannot remove an item'
    Assert-Contract ($null -eq $toggle.Invoke($null,@($true,$false))) 'stale gold star cannot add an item'
    foreach ($elapsed in 0,0.26,1) {
        Assert-Contract ($starScale.Invoke($null,@([float]$elapsed)) -eq 1) "star resting scale at $elapsed"
    }
    $starPeak = $starScale.Invoke($null,@([float]0.13))
    Assert-Contract ($starPeak -gt 1 -and $starPeak -le 1.25) 'short wishlist confirmation pulse'
    Assert-Contract ([UnityEngine.EventSystems.IScrollHandler].IsAssignableFrom($follower)) 'root consumes wheel events'
    $auditFile = Join-Path $project 'artifacts/condition-audit.json'
    if (Test-Path $auditFile) {
        $audit = Get-Content $auditFile -Raw | ConvertFrom-Json -AsHashtable
        $shapes = $audit.sources.base.combinations
        foreach ($shape in $shapes.Keys) {
            $elements = [string[]]($shape -split ' \+ ')
            $summary = $describe.Invoke($null,(,$elements))
            Assert-Contract (($summary -split ' \+ ').Length -eq @($elements | Sort-Object -Unique).Count) "all elements summarized $shape"
            $mapOnly = !($elements | Where-Object { $_ -in 'Equipment','Kills','Shots','UseItem','HealthEffect' }) -and
                ($elements | Where-Object { $_ -in 'Location','InZone','ExitName','VisitPlace','LaunchFlare' })
            $point = [bool]($elements | Where-Object { $_ -in 'ExitName','VisitPlace','LaunchFlare' })
            foreach ($width in 340,680,960) {
                $result = $mode.Invoke($null,@([bool]$mapOnly,(!$point),$point,$true,$true,[single]$width,[single]640))
                $expected = if (!$mapOnly -or $width -lt 540) { 'Inline' } elseif ($point -and $width -ge 760) { 'Overview' } else { 'Wide' }
                Assert-Contract ($result.ToString() -eq $expected) "media plan $shape width=$width"
            }
        }
        Write-Output "Exercised $($shapes.Count) condition shapes with simulated media on three canvas widths."
    }
    Assert-Contract ($extension.Invoke($null,@('TransitionLocation')) -eq '地图转移' -and
        $extension.Invoke($null,@('FutureModCondition')) -eq 'FutureModCondition') 'extension labels and future fallback'
    $recommend = $client.GetType('ObjectsPreview.Models.WeaponBuildRecommendation',$true)
    $existing = [Activator]::CreateInstance($recommend,$true)
    $recommend.GetField('RequiredParts',$flags).GetValue($existing).Add('preset')
    $recommend.GetField('WeaponTemplateId',$flags).SetValue($existing,'outdated')
    $clone = $client.GetType('ObjectsPreview.Integrations.WeaponBuildRecommendationProvider',$true).GetMethod('CloneForTarget',$flags)
    $plan = $clone.Invoke($null,@($existing,[string[]]@('current'),[string[]]@('mandatory','preset')))
    Assert-Contract ($recommend.GetField('WeaponTemplateId',$flags).GetValue($plan) -eq 'current' -and
        ($recommend.GetField('RequiredParts',$flags).GetValue($plan) -join ',') -eq 'mandatory,preset' -and
        $recommend.GetField('RequiredParts',$flags).GetValue($existing).Count -eq 1) 'live assembly overrides stale recipe without mutating it'
    foreach ($kind in 'CompletableItem','HasItem','LocationTrigger','SearchAndDestroy','ExamineItem','TransitionLocation','Zone') {
        Assert-Contract ($registry.GetMethod('IsKnownType',$flags).Invoke($null,@($kind))) "template $kind"
        Assert-Contract ($null -ne $eft.GetType("EFT.Quests.Condition$kind")) "game type $kind"
    }
    Assert-Contract ('Newtonsoft.Json' -notin $client.GetReferencedAssemblies().Name) 'no IL2CPP JSON wrapper dependency'
    foreach ($case in @(
        @('CombatPortraitProvider','EnsureLoaded','AllEntries'),
        @('WeaponBuildRecommendationProvider','EnsureLoaded','ByQuest'),
        @('AreaGeometryProvider','EnsureKnownZonesLoaded','KnownZoneIds')
    )) {
        $type = $client.GetType("ObjectsPreview.Integrations.$($case[0])",$true)
        $type.GetMethod($case[1],$flags).Invoke($null,$null)
        $count = $type.GetField($case[2],$flags).GetValue($null).Count
        Assert-Contract ($count -gt 0) "read bundled data for $($case[0])"
        Write-Output "$($case[0]) loaded $count entries"
    }
    $guide = $client.GetType('ObjectsPreview.Integrations.ObjectiveGuideProvider',$true)
    $jsonReader = $client.GetType('ObjectsPreview.Integrations.PreviewJson',$true).GetMethod('Read',$flags)
    # Creating Unity Vector3 instances requires a live IL2CPP domain. Read the exact data contract here.
    $locationType = $client.GetType('ObjectsPreview.Integrations.StaticObjectiveLocationProvider+LocationDataFile',$true)
    $path = Join-Path (Split-Path $client.Location) 'data/objective_locations.jsonc'
    $locations = $jsonReader.MakeGenericMethod($locationType).Invoke($null,@([IO.File]::ReadAllText($path)))
    $outposts = @($locations.Locations | Where-Object ZoneId -eq 'prapor_outposts' | Select-Object -ExpandProperty Map -Unique)
    Assert-Contract (($outposts | Sort-Object) -join ',' -eq 'customs,shoreline,woods') '5.0 Capturing Outposts map coverage'
    $role = $client.GetType('ObjectsPreview.Integrations.CombatPortraitProvider',$true)
    $normalize = $role.GetMethod('NormalizeRoleName',$flags)
    $key = 'QuestCondition/Elimination/Kill/BotRole/bossBullyBlackDiv'
    Assert-Contract ($normalize.Invoke($null,@("Black`nDivision",$key,'bossBullyBlackDiv')) -eq 'Black Division') 'role line break'
    Assert-Contract ($null -eq $normalize.Invoke($null,@($key,$key,'bossBullyBlackDiv'))) 'reject echoed locale key'
    Assert-Contract ($role.GetMethod('FallbackRoleName',$flags).Invoke($null,@('bossStormtrooper')) -eq 'Stormtrooper') 'missing mod role fallback'
    $shortcut = $client.GetType('ObjectsPreview.UI.ObjectiveButtonLayout',$true)
    $rightEdge = $shortcut.GetMethod('LocationRightEdge',$flags)
    foreach ($left in @(0,-5,-10,-12,-16,-26)) {
        $right = $rightEdge.Invoke($null,@([single]$left))
        Assert-Contract ($right -le -18 -and $right -le $left - 6) "map hit area clears native marker and selection by six units at $left"
    }
    $glyphSize = $shortcut.GetField('IconSize',$flags).GetRawConstantValue()
    $hitSize = $shortcut.GetField('HitSize',$flags).GetRawConstantValue()
    Assert-Contract ($glyphSize -eq 24 -and $hitSize -eq 28) 'uniform shortcut glyph and transparent hit padding'
    Assert-Contract ($hitSize -lt 30 -and $hitSize -lt 32) 'shortcut fits map and minimum item rows'
    # Sample the vector shapes without requiring a live Unity graphics device.
    $icons = $client.GetType('ObjectsPreview.UI.ObjectiveButtonIcons',$true)
    foreach ($sample in @(
        @('EyeMask',0,0,0), @('EyeMask',0.51,0,1), @('EyeMask',0.9,0,0),
        @('EyeMask',0.8,0.5,-1), @('EyeMask',-0.105,0.105,1),
        @('PinMask',0,0.32,0), @('PinMask',0.32,0.32,1), @('PinMask',0,-0.8,0),
        @('PinMask',0.4,-0.65,-1), @('PinMask',0,0.98,-1)
    )) {
        $mask = $icons.GetMethod($sample[0],$flags).Invoke($null,@([float]$sample[1],[float]$sample[2]))
        Assert-Contract ($mask -eq $sample[3]) "objective button icon $sample"
    }
    $bridge = $client.GetType('ObjectsPreview.Integrations.DynamicMapsBridge',$true)
    $buttonLayout = $bridge.GetNestedType('MapButtonLayout',$flags)
    $position = $buttonLayout.GetMethod('Position',$flags)
    foreach ($width in 320,460,1280,1920,3840) {
        foreach ($bottom in -32,-60,-88) {
            $back = $position.Invoke($null,@([float]$width,[float]-8,[float]$bottom,$false))
            $next = $position.Invoke($null,@([float]$width,[float]-8,[float]$bottom,$true))
            Assert-Contract ($back.Item2 -lt $bottom -and $next.Item2 -lt $bottom) "map actions below tabs $width/$bottom"
            Assert-Contract ($next.Item1 - 210 -ge -$width -and $back.Item1 -le 0 -and
                ($next.Item1 -le $back.Item1 - 210 -or $next.Item2 -le $back.Item2 - 40)) "map actions separated $width/$bottom"
        }
    }
    Assert-Contract ($client.GetType('ObjectsPreview.Settings',$true).GetProperty('FocusGlowEnabled',$flags).GetValue($null)) 'glow enabled by default'
    $pulse = $bridge.GetMethod('GlowAlpha',$flags)
    $peak = $pulse.Invoke($null,@([float]0))
    $low = $pulse.Invoke($null,@([float]1.2))
    Assert-Contract ($peak -gt $low -and $low -gt 0) 'pulse dims without disappearing'
    Assert-Contract ($pulse.Invoke($null,@([float]2.4)) -gt $low) 'pulse recovers'
    foreach ($elapsed in 6,12,60,3600) {
        Assert-Contract ($pulse.Invoke($null,@([float]$elapsed)) -gt 0) "persistent glow at $elapsed seconds"
    }
    $radial = $bridge.GetMethod('GlowProfile',$flags)
    $rim = $radial.Invoke($null,@([float]0.68))
    $edge = $radial.Invoke($null,@([float]0.58))
    Assert-Contract ($rim -gt 0.9 -and $edge -gt 0.1 -and $edge -lt $rim) 'soft ring edge'
    Assert-Contract ($radial.Invoke($null,@([float]0)) -lt 0.001 -and $radial.Invoke($null,@([float]1)) -lt 0.01) 'clear center and faded outside'
    $size = $bridge.GetMethod('GlowSize',$flags)
    $factor = $bridge.GetMethod('EllipseFactor',$flags)
    $fit = $factor.Invoke($null,@([float]70,[float]10,[float]70,[float]10))
    Assert-Contract ([Math]::Abs($fit - [Math]::Sqrt(2)) -lt 0.0001) 'cover rectangle corners'
    Assert-Contract ($factor.Invoke($null,@([float]0,[float]10,[float]0,[float]10)) -eq 1) 'collapsed axis remains finite'
    foreach ($zoom in 0.25,1,4) {
        $pointDiameter = $size.Invoke($null,@([float]0,[float]$zoom)) * $zoom * 0.68
        $areaRadius = $size.Invoke($null,@([float](70*$fit),[float]$zoom)) * 0.34
        Assert-Contract ([Math]::Abs($pointDiameter-80) -lt 0.01) "marker stays visible at zoom $zoom"
        Assert-Contract ($areaRadius -gt 70*$fit) "area padding at zoom $zoom"
    }
    $header = $client.GetType('ObjectsPreview.UI.StoryObjectiveBinding',$true).GetMethod('HeaderHeight',$flags)
    $storyDone = $client.GetType('ObjectsPreview.UI.ObjectivePreviewController+ItemRenderer',$true).GetMethod('IsStoryComplete',$flags)
    $storyStatus = $storyDone.GetParameters()[0].ParameterType
    foreach ($state in 'Active','Completed','Incomplete','Failed','Skipped') {
        $marked = $storyDone.Invoke($null,@([Enum]::Parse($storyStatus,$state)))
        Assert-Contract ($marked -eq ($state -eq 'Completed')) "story item check follows native state $state"
    }
    foreach ($cell in 32,46,72) {
        $rowHeight = $header.Invoke($null,@([float]$cell,[float]-1))
        Assert-Contract ($rowHeight -eq $cell + 4) "story row leaves room for the full $cell cell"
        Assert-Contract ($header.Invoke($null,@([float]$cell,[float]90)) -eq 90) 'retain native height when taller'
    }
    $hostSource = Get-Content -Raw (Join-Path $project 'UI/ObjectivePreviewController.Host.cs')
    Assert-Contract ($hostSource -notmatch '28f / size') 'story host does not compress the configured cell'
    $bindingSource = Get-Content -Raw (Join-Path $project 'UI/StoryObjectiveBinding.cs')
    Assert-Contract ($bindingSource.Contains('_host.sizeDelta.y') -and $bindingSource -notmatch '_slot\.localScale\s*=') 'no secondary multiplier on story cell or auxiliary controls'
    Assert-Contract ($bindingSource.Contains('_height.minHeight = _originalHeight') -and $bindingSource.Contains('_markers.minHeight = _originalMarkerHeight')) 'release restores story header and marker heights'
    Assert-Contract ($bindingSource -notmatch '\.margin\s*=' -and $bindingSource.Contains('ignoreLayout = true')) 'story overlay never consumes native text width'
    Assert-Contract (!$client.GetType('ObjectsPreview.Settings',$true).GetProperty('AllowUnexaminedPreview',$flags).GetValue($null)) 'preview unexamined opt-in'
    $copy = $tile.GetMethod('InspectionCopy',$flags)
    Assert-Contract ($copy.ReturnType -eq $eft.GetType('EFT.InventoryLogic.Item',$true)) 'inspection uses an item instance'
    Assert-Contract ($copy.ReturnType.GetProperty('_Template_k__BackingField',$flags).CanWrite) 'detached item accepts a private template'
    $showGround = $bridge.GetMethod('ShowGroundFloor',$flags)
    $contextAlpha = $bridge.GetMethod('ContextAlpha',$flags)
    Assert-Contract ($contextAlpha.Invoke($null,@(-1,0,[float]0.5)) -eq 0.25) 'basement uses dim ground context'
    Assert-Contract ($contextAlpha.Invoke($null,@(-1,0,[float]0)) -eq 0) 'disable basement context'
    $floorNumber = $bridge.GetMethod('FloorNumber',$flags)
    $opacity = $client.GetType('ObjectsPreview.Settings',$true).GetProperty('GroundFloorAlpha',$flags).GetValue($null)
    Assert-Contract ($opacity -eq 0.5) 'half opacity by default'
    foreach ($case in @(@(-1,0,-1,$true),@(0,0,1,$false),@(1,0,2,$true),@(2,0,3,$true),
        @(1,1,1,$false),@(2,1,2,$true),@(-2,0,-2,$false))) {
        $level,$baseLevel,$display,$enabled = $case
        Assert-Contract ($showGround.Invoke($null,@($level,$baseLevel,$opacity)) -eq $enabled) "context $level over $baseLevel"
        Assert-Contract ($floorNumber.Invoke($null,@($level,$baseLevel)) -eq $display) "floor label $display"
    }
    Assert-Contract (-not $showGround.Invoke($null,@(2,0,[float]0))) 'disable context with zero opacity'
    Assert-Contract (-not $showGround.Invoke($null,@(1,-1,$opacity))) 'never use underground as context'
    $layerDll = Join-Path $bep 'plugins/mpstark-dynamicmaps/DynamicMaps.dll'
    if (Test-Path -LiteralPath $layerDll) {
        $dmAssembly = [Reflection.Assembly]::LoadFrom($layerDll)
        $layer = $dmAssembly.GetType('DynamicMaps.Data.MapLayerDef',$true)
        $api.GetMethod('Reset',$flags).Invoke($null,$null)
        $capabilities = $api.GetMethod('DescribeCapabilities',$flags).Invoke($null,$null)
        Write-Output $capabilities
        Assert-Contract ($capabilities -match 'svg=True' -and $capabilities -match 'overlay=True') 'installed map capabilities'
        $factory = $api.GetMethod('LayerFactory',$flags).Invoke($null,@($layer))
        Assert-Contract ($null -ne $factory) 'Dynamic Maps native SVG layer factory'
        $viewType = $dmAssembly.GetType('DynamicMaps.UI.Components.MapView',$true)
        Assert-Contract ($viewType.GetProperty('MapMarkerContainer',$flags).PropertyType.FullName -eq 'UnityEngine.GameObject') 'area overlay parent'
        Assert-Contract ($viewType.GetEvent('OnLevelSelected',$flags).EventHandlerType -eq [Action[int]]) 'area floor changes'
    }
    $art = $client.GetType('ObjectsPreview.Integrations.ArtilleryAreaProvider',$true)
    $grid = $art.GetMethod('GridCorners',$flags)
    $rotated = $grid.Invoke($null,[object[]][float[]]@(10,20,3,5,2,3,90))
    Assert-Contract ($rotated.Length -eq 8 -and $rotated[0] -eq 4 -and $rotated[1] -eq 22) 'shelling grid x/z rotation'
    Assert-Contract ($null -eq $grid.Invoke($null,[object[]][float[]]@(0,0,1,5,2,3,0))) 'degenerate shelling grid'
    $globals = Join-Path $GamePath 'SPT_Runtime/SPT_Data/database/globals.json'
    if (Test-Path -LiteralPath $globals) {
        $configs = (Get-Content $globals -Raw | ConvertFrom-Json -AsHashtable).config.ArtilleryShelling.ArtilleryMapsConfigs
        $activeZones = 0
        foreach ($map in $configs.Values) {
            foreach ($zone in $map.ShellingZones) {
                if (!$zone.UsedInPlanedShelling -or !$zone.IsActive) { continue }
                $argsGrid = [object[]][float[]]@($zone.Center.x,$zone.Center.z,$zone.Points.x,$zone.Points.y,$zone.GridStep.x,$zone.GridStep.y,$zone.Rotate)
                $corners = $grid.Invoke($null,$argsGrid)
                Assert-Contract ($corners.Length -eq 8 -and [Math]::Abs($corners[0]+$corners[4]-2*$zone.Center.x) -lt 0.001 -and
                    [Math]::Abs($corners[1]+$corners[5]-2*$zone.Center.z) -lt 0.001) "shelling grid center $($zone.ID)"
                $activeZones++
            }
        }
        Write-Output "Validated $activeZones enabled planned shelling grids."
    }
    Assert-Contract ($locations.Locations.Count -gt 0 -and $locations.Locations[0].ObjectiveId -and $locations.Locations[0].Map) 'location JSONC and short property names'
    $readObject = $jsonReader.MakeGenericMethod([Text.Json.Nodes.JsonObject])
    $sample = $readObject.Invoke($null,@('{/* guide */"questId":"test","steps":["first",],"replaceOriginal":true,}'))
    $guide.GetMethod('ReadEntry',$flags).Invoke($null,(,$sample))
    $entry = $guide.GetField('ByQuest',$flags).GetValue($null)['test'][0]
    Assert-Contract ($entry.GetType().GetField('ReplaceOriginal',$flags).GetValue($entry)) 'JSONC comments, trailing commas and guide replacement'
    $provider = $client.GetType('ObjectsPreview.Integrations.ServerMetadataProvider',$true)
    $apply = $provider.GetMethod('ApplyJson',$flags)
    Assert-Contract ($apply.Invoke($null,@('{"schemaVersion":1,"full":true,"revision":90,"quests":[{"id":"dynamic","map":"Woods"}]}'))) 'custom quest map assigned'
    Assert-Contract ($apply.Invoke($null,@('{"schemaVersion":1,"full":false,"baseRevision":90,"revision":91,"quests":[{"id":"dynamic","map":""}]}')) -and
        !$provider.GetField('_mapsByQuest',$flags).GetValue($null).ContainsKey('dynamic')) 'map removal clears stale map'
    Assert-Contract (-not $apply.Invoke($null,@('{"schemaVersion":'))) 'malformed metadata supports recovery'
    Assert-Contract (-not $apply.Invoke($null,@('{"schemaVersion":2}'))) 'reject unknown protocol'
    $grouped = '{"schemaVersion":1,"zones":[{"id":"site","map":"bigmap","groups":[{"position":{"x":2.5,"y":1,"z":3}}]}]}'
    Assert-Contract ($apply.Invoke($null,@($grouped))) 'read grouped zone response'
    $zones = [object[]]@(-1,0,$null)
    Assert-Contract ($provider.GetMethod('TryGetZonesAfter',$flags).Invoke($null,$zones)) 'new zone snapshot'
    Assert-Contract ($zones[2][0].Groups[0].Position.X -eq 2.5) 'nested zone transforms survive transport'
    $sampleLocations = '{"schemaVersion":1,"full":true,"revision":103,"zones":[{"id":"@pickup/spt/doc","map":"RezervBase","type":"quest-item","position":{"x":1,"y":-7,"z":4},"groups":[{"position":{"x":1,"y":-3,"z":4}}],"objectiveIds":["find","hand"]},{"id":"Witness_3_visit","type":"story-trigger","map":"TarkovStreets","position":{"x":100,"y":1,"z":132},"rotation":{"y":17},"scale":{"x":2,"y":3,"z":2},"objectiveIds":["room"]}]}'
    Assert-Contract ($apply.Invoke($null,@($sampleLocations))) 'read pickup and story metadata'
    # Exercise transport and world-space geometry before Unity's native Vector3 is needed.
    $entries = $provider.GetField('_zones',$flags).GetValue($null)
    $pickup = $entries[0]
    $room = $entries[1]
    Assert-Contract ($pickup.Type -eq 'quest-item' -and ($pickup.ObjectiveIds -join ',') -eq 'find,hand') 'pickup links both stages'
    Assert-Contract ($pickup.Position.Y -eq -7 -and $pickup.Groups[0].Position.Y -eq -3) 'different basement heights preserved'
    $geometry = $client.GetType('ObjectsPreview.Integrations.AreaGeometryProvider',$true)
    $record = [Activator]::CreateInstance($geometry.GetNestedType('AreaRecord',$flags),$true)
    $geometry.GetMethod('AddServerBox',$flags).Invoke($null,@($record,$room.Position,$room.Rotation,$room.Scale))
    Assert-Contract ($room.Type -eq 'story-trigger' -and $record.Shapes[0].Points.Count -eq 4 -and $record.CenterY -eq 1) 'story box and elevation'
    Assert-Contract ($apply.Invoke($null,@('{"schemaVersion":1,"full":false,"baseRevision":103,"revision":104,"removedZoneKeys":["RezervBase\u0000@pickup/spt/doc"]}'))) 'pickup delta'
    $remaining = $provider.GetField('_zones',$flags).GetValue($null)
    Assert-Contract ($remaining.Count -eq 1 -and $remaining[0].Id -eq 'Witness_3_visit') 'removed pickup no longer available'
    $payload = if ($MetadataPath) { Get-Content -Raw -LiteralPath $MetadataPath } else {
        '{"schemaVersion":1,"quests":[{"id":"test","map":"Sandbox"}],"locationZoneIds":["test-zone"]}'
    }
    Assert-Contract ($apply.Invoke($null,@([string]$payload))) 'accept server response'
    $decoded = $payload | ConvertFrom-Json
    $first = $decoded.quests | Where-Object map | Select-Object -First 1
    Assert-Contract ($null -ne $first) 'at least one quest has a map'
    $actual = $provider.GetField('_mapsByQuest',$flags).GetValue($null)
    foreach ($quest in $decoded.quests) {
        if ($quest.id -and $quest.map -and !$actual[$quest.id].Contains($quest.map)) {
            throw "Missing map for $($quest.id)"
        }
    }
    $geometry = $client.GetType('ObjectsPreview.Integrations.AreaGeometryProvider',$true)
    $zoneIds = $geometry.GetField('KnownZoneIds',$flags).GetValue($null)
    foreach ($zoneId in $decoded.locationZoneIds) {
        if ($zoneId -and !$zoneIds.Contains($zoneId)) { throw "Missing zone $zoneId" }
    }
    Write-Output "Checked $($decoded.quests.Count) quest records and $($decoded.locationZoneIds.Count) zone IDs."
    $maps = [Collections.Generic.List[string]]::new()
    $provider.GetMethod('AddQuestMaps',$flags).Invoke($null,@([string]$first.id,$maps))
    Assert-Contract ($maps.Contains($first.map)) 'read map for quest ID'
    $refresh = $provider.GetMethod('ConsumeRefreshRequest',$flags)
    Assert-Contract ($refresh.Invoke($null,$null) -and !$refresh.Invoke($null,$null)) 'refresh exactly once'
    $baseline = '{"schemaVersion":1,"revision":7,"etag":"r7","full":true,"quests":[{"id":"copy-check","map":"Woods"}]}'
    $noChanges = '{"schemaVersion":1,"revision":7,"baseRevision":7,"etag":"r7","full":false}'
    Assert-Contract ($apply.Invoke($null,@($baseline)) -and $refresh.Invoke($null,$null)) 'new metadata baseline'
    $beforeMaps = $provider.GetField('_mapsByQuest',$flags).GetValue($null)
    $beforeZones = $provider.GetField('_zones',$flags).GetValue($null)
    foreach ($reply in $noChanges,$baseline) {
        Assert-Contract ($apply.Invoke($null,@($reply)) -and !$refresh.Invoke($null,$null) -and
            [object]::ReferenceEquals($beforeMaps,$provider.GetField('_mapsByQuest',$flags).GetValue($null)) -and
            [object]::ReferenceEquals($beforeZones,$provider.GetField('_zones',$flags).GetValue($null))) 'unchanged metadata reuses both collections'
    }
    Assert-Contract (!$apply.Invoke($null,@($noChanges.Replace('r7','different')))) 'reject stale delta'
    Assert-Contract ($apply.Invoke($null,@($baseline.Replace('r7','different'))) -and $refresh.Invoke($null,$null)) 'same revision after restart refreshes data'
    $bepCore = [Reflection.Assembly]::LoadFrom((Join-Path $bep 'core/BepInEx.Core.dll'))
    $testFolder = Join-Path $project ("artifacts/menu-tests/" + [guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $testFolder)
    $legacyConfig = Join-Path $testFolder 'com.volcano.objects-preview.cfg'
    $oldConfig = Join-Path $testFolder 'com.volcano.objectpreview.cfg'
    Set-Content -LiteralPath $legacyConfig -Value @('[3. 界面]', '物品格大小 = 39')
    $newConfig = Join-Path $testFolder 'com.volcano.questpreview.cfg'
    Set-Content -LiteralPath $oldConfig -Value @('[3. 界面]', '物品格大小 = 32','双击间隔 = 0.5','[2. 地图联动]','定位黄光 = false',
        '[5. 悬停与阅读]','停留后展开 = false','提示框自动轮播 = false','选图页任务汇总 = false','[3. 界面]','提示框 显示组合方式 = true')
    $oldHash = (Get-FileHash $oldConfig).Hash
    $configType = $bepCore.GetType('BepInEx.Configuration.ConfigFile',$true)
    $cfg = [Activator]::CreateInstance($configType,[object[]]@([string]$newConfig,$false,$null))
    $settingsType = $client.GetType('ObjectsPreview.Settings',$true)
    $menu = $client.GetType('ObjectsPreview.ConfigMenu',$true)
    $bindSettings = $settingsType.GetMethod('Bind',$flags)
    $bindSettings.Invoke($null,[object[]]@(,$cfg))
    function Read-Setting([string]$name) { $settingsType.GetField($name,$flags).GetValue($null) }
    function Read-Option([string]$name) { $settingsType.GetProperty($name,$flags).GetValue($null) }
    Assert-Contract ((Read-Option 'RaidIcons').ToString() -eq 'Off') 'legacy selection summary off remains off'
    (Read-Setting 'RaidObjectivesEntry').Value = [Enum]::Parse($iconsType,'Always')
    Assert-Contract ((Read-Option 'Display') -eq $manual -and (Read-Option 'RotateRows') -and
        !(Read-Option 'Rotate') -and (Read-Setting 'ShowTooltipCombination').Value.ToString() -eq 'Always') 'legacy bool migration'
    $cellSize = $settingsType.GetMethod('CellSizeFor',$flags)
    $change = $menu.GetMethod('ApplyCulture',$flags)
    Assert-Contract (($cellSize.Invoke($null,@($false)) -eq 32) -and ($cellSize.Invoke($null,@($true)) -eq 46)) 'import legacy trader size and separate story default'
    Assert-Contract (!$settingsType.GetProperty('FocusGlowEnabled',$flags).GetValue($null)) 'legacy boolean preserved'
    $settingsType.GetField('StoryItemCellSize',$flags).GetValue($null).Value = [float]62
    $cfg.Save()
    $hash = (Get-FileHash $newConfig).Hash
    Assert-Contract ($plugin.GetField('PluginName',$flags).GetRawConstantValue() -ceq "Volcano-QuestPreview") 'English plugin identity'
    Assert-Contract ($hostSource.Contains('GetComponentInParent<EFT.UI.Quests.MainQuestTaskView>') -and $hostSource.Contains('Settings.CellSizeFor(')) 'nested and standalone story cells'
    Assert-Contract ($eft.GetType('EFT.LocalizationManager',$true).GetProperty('Culture',$flags).PropertyType -eq [string]) 'EFT menu locale source'
    $cmPath = Join-Path $bep 'plugins/sptushonka/ConfigurationManager/ConfigurationManager.dll'
    $cmEntry = if (Test-Path $cmPath) {
        $cmAssembly = [Reflection.Assembly]::LoadFrom($cmPath)
        $cmAssembly.GetType('ConfigurationManager.ConfigSettingEntry',$true)
    }
    $uiText = $client.GetType('ObjectsPreview.UiText',$true)
    $formats = @{}
    foreach ($lang in 'ch','en','zh-CN','fr','zh_TW','en') {
        [void]$change.Invoke($null,@($lang))
        $zh = $lang -in 'ch','zh-CN','zh_TW'
        $title = if ($zh) { '火山家的任务目标预览' } else { "Volcano-QuestPreview" }
        $expected = if ($zh) { '装备限制 ×2 + 击杀 + FutureModCondition' } else { 'Gear restrictions ×2 + Kill + FutureModCondition' }
        $localized = $describe.Invoke($null,(,[string[]]@('Equipment','Kills','Equipment','FutureModCondition')))
        Assert-Contract ($localized -ceq $expected) "cached condition labels $lang"
        $localizedDoc = $compose.Invoke($null,@($localeModel,$newDoc.Invoke(@('test'))))
        $localizedParts = (Read-TooltipParts $localizedDoc) -join '|'
        $terms = if ($zh) { '战局中发现','疼痛','幸存','不足 100 米' } else { 'Found in raid','Pain','Survived','Under 100 m' }
        foreach ($term in $terms + @('custom note','9x19')) {
            Assert-Contract ($localizedParts.Contains($term)) "localized tooltip $lang $term ($localizedParts)"
        }
        foreach ($prop in $uiText.GetProperties($flags)) {
            if ($prop.PropertyType -ne [string]) {continue}
            $value = $prop.GetValue($null)
            if (!$zh -and $value -match '[\u4e00-\u9fff]') {throw "Chinese in English UI: $($prop.Name)"}
            $tokens = ([regex]::Matches($value,'\{\d+[^}]*\}') | ForEach-Object Value | Sort-Object) -join ','
            if ($formats.ContainsKey($prop.Name) -and $formats[$prop.Name] -cne $tokens) {throw "Format mismatch: $($prop.Name)"}
            $formats[$prop.Name] = $tokens
        }
        $labels = foreach ($pair in $cfg.GetEnumerator()) {
            $setting = $pair.Value
            $tag = $setting.Description.Tags[0]
            $display = if ($cmEntry) {
                [Activator]::CreateInstance($cmEntry,$flags,$null,[object[]]@($setting,$null),$null)
            } else { $tag }
            if ($display.PluginInfo.Name -cne $title -or $display.PluginInfo.GUID -cne 'com.volcano.questpreview') { throw "bad title: $lang $($display.PluginInfo.Name)" }
            if ($display.Description.Length -lt $(if ($zh) {28} else {75})) {throw "Incomplete F12 help: $lang $($display.DispName)"}
            foreach ($part in $display.Category,$display.DispName,$display.Description) {
                if (!$part -or ($part -match '[\u4e00-\u9fff]') -ne $zh) {throw "bad label: $lang $part"}
            }
            $display
        }
        Assert-Contract (@($labels | Where-Object IsAdvanced).Count -eq 11) "F12 $lang advanced filter"
        Assert-Contract (@($labels | Where-Object CustomDrawer).Count -eq 5) "F12 $lang percentage sliders"
        foreach ($name in 'DisplayMode','CycleMode','SummaryMode','AreaLearningMode','RaidIconMode') {
            $enum = $client.GetType("ObjectsPreview.$name",$true)
            foreach ($field in $enum.GetFields([Reflection.BindingFlags]'Static,Public')) {
                $choice = $field.GetCustomAttributes([ComponentModel.DescriptionAttribute],$false)[0].Description
                Assert-Contract ($choice -and ($choice -match '[\u4e00-\u9fff]') -eq $zh) "choice $lang $name $field"
            }
        }
        Assert-Contract ($labels.Count -eq 35 -and ($labels.Category|Sort-Object -Unique).Count -eq 6) "F12 $lang categories and settings"
        Assert-Contract (($labels.DispName|Sort-Object -Unique).Count -eq 35) "unique F12 $lang labels"
        Assert-Contract (!$change.Invoke($null,@($lang))) "no rebuild on unchanged locale $lang"
    }
    Assert-Contract ((Get-FileHash $newConfig).Hash -eq $hash -and (Get-FileHash $oldConfig).Hash -eq $oldHash) 'locale switch does not rewrite configuration'
    $cfg = [Activator]::CreateInstance($configType,[object[]]@([string]$newConfig,$false,$null))
    $bindSettings.Invoke($null,[object[]]@(,$cfg))
    Assert-Contract (($cellSize.Invoke($null,@($true)) -eq 62) -and ($cellSize.Invoke($null,@($false)) -eq 32)) 'new settings win on reload'
    Assert-Contract ((Read-Option 'RaidIcons').ToString() -eq 'Always') 'always visible survives config reload'
    $oldOn = Join-Path $testFolder 'old-on.cfg'
    Set-Content -LiteralPath $oldOn -Value @('[5. 悬停与阅读]','选图页任务汇总 = true')
    $oldOnConfig = [Activator]::CreateInstance($configType,[object[]]@([string]$oldOn,$false,$null))
    $bindSettings.Invoke($null,[object[]]@(,$oldOnConfig))
    Assert-Contract ((Read-Option 'RaidIcons').ToString() -eq 'WithObjectives') 'legacy selection summary on defaults to matched locations'
    $bindSettings.Invoke($null,[object[]]@(,$cfg))
    $legacyOnly = Join-Path $testFolder 'legacy-only'
    [void](New-Item -ItemType Directory -Path $legacyOnly)
    Assert-Contract ((Read-Option 'Display') -eq $manual -and (Read-Setting 'AutoPlay').Value.ToString() -eq 'Rows' -and
        (Read-Setting 'ShowTooltipCombination').Value.ToString() -eq 'Always') 'mode roundtrip'
    Copy-Item -LiteralPath $legacyConfig -Destination $legacyOnly
    $legacyTarget = Join-Path $legacyOnly 'com.volcano.questpreview.cfg'
    $legacyCfg = [Activator]::CreateInstance($configType,[object[]]@([string]$legacyTarget,$false,$null))
    $bindSettings.Invoke($null,[object[]]@(,$legacyCfg))
    Assert-Contract ($cellSize.Invoke($null,@($false)) -eq 39) 'oldest config still imports when intermediate GUID is absent'
    Assert-Contract ((Read-Option 'RaidIcons').ToString() -eq 'WithObjectives' -and (Read-Option 'SelectedRoleOnly')) 'only matching objectives for selected role by default'
    Assert-Contract ((Read-Option 'Display') -eq $smart -and (Read-Option 'Hints') -and
        (Read-Setting 'AutoPlay').Value.ToString() -eq 'Both' -and (Read-Setting 'ShowTooltipCombination').Value.ToString() -eq 'ExpandedOnly') 'fresh mode defaults'
    foreach ($test in @(@('Off',$false,$false),@('Tooltips',$false,$true),@('Rows',$true,$false),@('Both',$true,$true))) {
        $cycle = Read-Setting 'AutoPlay'
        $cycle.Value = [Enum]::Parse($cycle.SettingType,$test[0])
        Assert-Contract ((Read-Option 'RotateRows') -eq $test[1] -and (Read-Option 'Rotate') -eq $test[2]) "cycling $test"
    }
    $showSummary = $settingsType.GetMethod('ShowCombination',$flags)
    foreach ($test in @(@('Hidden',$false,$false),@('Always',$true,$true),@('ExpandedOnly',$false,$true))) {
        $summary = Read-Setting 'ShowTooltipCombination'
        $summary.Value = [Enum]::Parse($summary.SettingType,$test[0])
        Assert-Contract ($showSummary.Invoke($null,@($false)) -eq $test[1] -and $showSummary.Invoke($null,@($true)) -eq $test[2]) "summary $test"
    }
    $changesFor = $settingsType.GetMethod('ChangesFor',$flags)
    Assert-Contract ((Read-Option 'Learning').ToString() -eq 'OnDemand' -and !(Read-Option 'MeasurePerformance')) 'no automatic scan or performance logging by default'
    foreach ($name in 'AreaLearning','PerformanceLogging') {
        Assert-Contract ([int]$changesFor.Invoke($null,[object[]]@(,(Read-Setting $name))) -eq 0) "$name does not rebuild the UI"
    }
    foreach ($test in @(@('DebugLogging',0),@('DoubleClickSeconds',0),@('HoverDelay',0),@('IconBudget',32),
        @('ItemCellSize',64),@('ProgressPreviewSize',128),@('AnalyzeBuilds',256),@('ShowHiddenObjectives',6),
        @('ShowControls',1),@('RaidObjectivesEntry',1),@('SelectedRoleOnlyEntry',1),@('MapZoom',1),@('EnableFocusGlow',16),@('ModEnabled',14))) {
        $impact = $changesFor.Invoke($null,[object[]]@(,(Read-Setting $test[0])))
        Assert-Contract ([int]$impact -eq $test[1]) "refresh scope $test"
    }
    [string]$packFolder = Join-Path $testFolder 'languages'
    [void](New-Item -ItemType Directory -Path $packFolder)
    $switchPack = $menu.GetMethod('ApplyCultureFrom',$flags)
    [void]$switchPack.Invoke($null,@('en',[string]$packFolder))
    $catalog = Get-Content -Raw (Join-Path $project 'Languages/en.template.json') | ConvertFrom-Json -AsHashtable
    foreach ($prop in $uiText.GetProperties($flags)) {
        if ($prop.PropertyType -eq [string] -and (!$catalog.Contains($prop.Name) -or
            $catalog[$prop.Name] -cne $prop.GetValue($null))) { throw "Language template mismatch $($prop.Name)" }
    }
    foreach ($pair in $legacyCfg.GetEnumerator()) {
        $label = $pair.Value.Description.Tags[0]
        foreach ($str in $label.Category,$label.DispName,$label.Description,$label.PluginInfo.Name) {
            if ($str -cnotin $catalog.Values) { throw "Missing F12 translation: $str" }
        }
    }
    foreach ($name in 'DisplayMode','CycleMode','SummaryMode','AreaLearningMode','RaidIconMode') {
        foreach ($field in $client.GetType("ObjectsPreview.$name",$true).GetFields([Reflection.BindingFlags]'Static,Public')) {
            $choice = $field.GetCustomAttributes([ComponentModel.DescriptionAttribute],$false)[0].Description
            Assert-Contract ($catalog["F12.Choice.$name.$($field.Name)"] -ceq $choice) "English mode label $name $field"
        }
    }
    Assert-Contract ($catalog.Count -eq 483) 'complete language pack template'
    Copy-Item (Join-Path $project 'Languages/fr.example.json') (Join-Path $packFolder 'fr.json')
    Set-Content (Join-Path $packFolder 'fr-ca.json') '{"F12.Title":"Test titre","Kill":"Cible","CycleTargets":"{3}","MetGreen":"<b>x</b>","FloorFormat":"{2} {1} {0}","Gear":42}'
    Assert-Contract ($switchPack.Invoke($null,@('fr_CA',[string]$packFolder))) 'load language plus region'
    $manualLabel = $modeType.GetField('Manual',$flags).GetCustomAttributes([ComponentModel.DescriptionAttribute],$false)[0].Description
    Assert-Contract ($manualLabel -ceq 'Manuel') 'translated native dropdown option'
    $target = $legacyCfg.GetEnumerator() | Where-Object { $_.Key.Key -eq '启用模组' } | Select-Object -First 1
    $entry = $target.Value.Description.Tags[0]
    Assert-Contract ($entry.PluginInfo.Name -ceq 'Test titre' -and $entry.DispName -ceq 'Activer le mod' -and $entry.Description.Contains('Afficher')) 'F12 pack'
    Assert-Contract ($uiText.GetProperty('Kill',$flags).GetValue($null) -ceq 'Cible' -and
        $uiText.GetProperty('BackToQuest',$flags).GetValue($null) -ceq 'Retour' -and
        $uiText.GetProperty('FloorFormat',$flags).GetValue($null) -ceq '{2} {1} {0}') 'partial and reordered translations'
    Assert-Contract ($uiText.GetProperty('CycleTargets',$flags).GetValue($null) -ceq $catalog.CycleTargets -and
        $uiText.GetProperty('MetGreen',$flags).GetValue($null) -ceq $catalog.MetGreen) 'invalid format and markup ignored'
    Set-Content (Join-Path $packFolder 'de.json') '{"Kill":'
    [void]$switchPack.Invoke($null,@('de',[string]$packFolder))
    Assert-Contract ($uiText.GetProperty('Kill',$flags).GetValue($null) -ceq 'Kill' -and $entry.PluginInfo.Name -ceq 'Volcano-QuestPreview') 'malformed pack falls back without stale title'
    [void]$switchPack.Invoke($null,@('ch',[string]$packFolder))
    Assert-Contract ($uiText.GetProperty('Kill',$flags).GetValue($null) -ceq '击杀') 'return to native locale'
    Write-Output "Verified bilingual F12 entries (installed manager: $($null -ne $cmEntry))."
    Write-Output "PASS: $script:passed IL2CPP client assertions ($Configuration)."
} finally {
    [AppDomain]::CurrentDomain.remove_AssemblyResolve($resolver)
}
