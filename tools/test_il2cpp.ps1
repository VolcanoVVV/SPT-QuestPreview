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
    $client = [Reflection.Assembly]::LoadFrom((Join-Path $project "IL2CPP/bin/$Configuration/net10.0/Volcano-ObjectsPreview.dll"))
    $flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
    $plugin = $client.GetType('ObjectsPreview.ObjectsPreviewPlugin',$true)
    Assert-Contract ($plugin.BaseType.FullName -eq 'BepInEx.Unity.IL2CPP.BasePlugin') 'BasePlugin entry'
    Assert-Contract ($plugin.GetField('PluginGuid',$flags).GetRawConstantValue() -eq 'com.volcano.questpreview') 'plugin identity'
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
    $method = $hidden.GetMethod('TargetMethod',$flags).Invoke($null,$null)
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
    $hoverType = $client.GetType('ObjectsPreview.UI.HoverState',$true)
    $hover = [Activator]::CreateInstance($hoverType,$true)
    $advance = $hoverType.GetMethod('Advance',$flags)
    $begin = $hoverType.GetMethod('Begin',$flags)
    $reset = $hoverType.GetMethod('Reset',$flags)
    $begin.Invoke($hover,@([float]1))
    Assert-Contract (!$advance.Invoke($hover,@([float]1.05,[float]0.2,[float]1,$true,$false))) 'fast hover ignored'
    Assert-Contract ($advance.Invoke($hover,@([float]1.25,[float]0.2,[float]1,$true,$false))) 'normal hover opens'
    Assert-Contract (!$advance.Invoke($hover,@([float]1.5,[float]0.2,[float]1,$true,$false))) 'no repeated open'
    Assert-Contract ($advance.Invoke($hover,@([float]2,[float]0.2,[float]1,$true,$false))) 'expanded after hold'
    Assert-Contract (!$hoverType.GetMethod('Pin',$flags).Invoke($hover,$null) -and $hoverType.GetProperty('Pinned',$flags).GetValue($hover)) 'pin preserves expanded page'
    $reset.Invoke($hover,$null)
    Assert-Contract (!$advance.Invoke($hover,@([float]3,[float]0,[float]0,$true,$true))) 'disabled owner cannot reopen'
    $begin.Invoke($hover,@([float]4))
    Assert-Contract ($advance.Invoke($hover,@([float]4,[float]1,[float]2,$false,$true)) -and
        $hoverType.GetProperty('Expanded',$flags).GetValue($hover)) 'shift bypasses timer'
    $begin.Invoke($hover,@([float]5))
    Assert-Contract ($hoverType.GetMethod('Pin',$flags).Invoke($hover,$null)) 'pin from pending opens immediately'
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
    $model.GetType().GetField('Guide',$flags).SetValue($model,'custom note')
    $doc = $compose.Invoke($null,@($model,$newDoc.Invoke(@('test'))))
    $parts = (Read-TooltipParts $doc) -join '|'
    Assert-Contract (!$parts.Contains('Future condition')) 'custom guide remains separate from original'
    $localeModel = $model
    foreach ($required in '战局中发现','疼痛','幸存','不足 100 米','9x19','custom note') {
        Assert-Contract ($parts.Contains($required)) "mixed typed requirements: $required"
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
    $bepCore = [Reflection.Assembly]::LoadFrom((Join-Path $bep 'core/BepInEx.Core.dll'))
    $testFolder = Join-Path $project ("artifacts/menu-tests/" + [guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $testFolder)
    $legacyConfig = Join-Path $testFolder 'com.volcano.objects-preview.cfg'
    $oldConfig = Join-Path $testFolder 'com.volcano.objectpreview.cfg'
    Set-Content -LiteralPath $legacyConfig -Value @('[3. 界面]', '物品格大小 = 39')
    $newConfig = Join-Path $testFolder 'com.volcano.questpreview.cfg'
    Set-Content -LiteralPath $oldConfig -Value @('[3. 界面]', '物品格大小 = 32','双击间隔 = 0.5','[2. 地图联动]','定位黄光 = false')
    $oldHash = (Get-FileHash $oldConfig).Hash
    $configType = $bepCore.GetType('BepInEx.Configuration.ConfigFile',$true)
    $cfg = [Activator]::CreateInstance($configType,[object[]]@([string]$newConfig,$false,$null))
    $settingsType = $client.GetType('ObjectsPreview.Settings',$true)
    $menu = $client.GetType('ObjectsPreview.ConfigMenu',$true)
    $bindSettings = $settingsType.GetMethod('Bind',$flags)
    $bindSettings.Invoke($null,[object[]]@(,$cfg))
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
        Assert-Contract ($labels.Count -eq 29 -and ($labels.Category|Sort-Object -Unique).Count -eq 6) "F12 $lang categories and settings"
        Assert-Contract (($labels.DispName|Sort-Object -Unique).Count -eq 29) "unique F12 $lang labels"
        Assert-Contract (!$change.Invoke($null,@($lang))) "no rebuild on unchanged locale $lang"
    }
    Assert-Contract ((Get-FileHash $newConfig).Hash -eq $hash -and (Get-FileHash $oldConfig).Hash -eq $oldHash) 'locale switch does not rewrite configuration'
    $cfg = [Activator]::CreateInstance($configType,[object[]]@([string]$newConfig,$false,$null))
    $bindSettings.Invoke($null,[object[]]@(,$cfg))
    Assert-Contract (($cellSize.Invoke($null,@($true)) -eq 62) -and ($cellSize.Invoke($null,@($false)) -eq 32)) 'new settings win on reload'
    $legacyOnly = Join-Path $testFolder 'legacy-only'
    [void](New-Item -ItemType Directory -Path $legacyOnly)
    Copy-Item -LiteralPath $legacyConfig -Destination $legacyOnly
    $legacyTarget = Join-Path $legacyOnly 'com.volcano.questpreview.cfg'
    $legacyCfg = [Activator]::CreateInstance($configType,[object[]]@([string]$legacyTarget,$false,$null))
    $bindSettings.Invoke($null,[object[]]@(,$legacyCfg))
    Assert-Contract ($cellSize.Invoke($null,@($false)) -eq 39) 'oldest config still imports when intermediate GUID is absent'
    Write-Output "Verified bilingual F12 entries (installed manager: $($null -ne $cmEntry))."
    Write-Output "PASS: $script:passed IL2CPP client assertions ($Configuration)."
} finally {
    [AppDomain]::CurrentDomain.remove_AssemblyResolve($resolver)
}
