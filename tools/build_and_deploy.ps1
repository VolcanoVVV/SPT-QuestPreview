#Requires -Version 7.0
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [string]$GamePath = 'V:\EFToffline\EFToffline - 5.0debug'
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$game = (Resolve-Path -LiteralPath $GamePath).Path
$pluginsDirectory = Join-Path $game 'BepInEx/plugins'
$clientDirectory = Join-Path $pluginsDirectory 'Volcano-QuestPreview'
$previousClient = Join-Path $pluginsDirectory 'Volcano-ObjectsPreview'
$legacyClientDirectory = Join-Path $pluginsDirectory 'ObjectsPreview'
$modsDirectory = Join-Path $game 'SPT_Runtime/user/mods'
$previousServer = Join-Path $modsDirectory 'Volcano-ObjectsPreview'
$serverDirectory = Join-Path $modsDirectory 'Volcano-QuestPreview'
$legacyDirectory = Join-Path $modsDirectory 'ObjectsPreview.Server'
foreach ($required in @($pluginsDirectory, $modsDirectory)) {
    if (-not (Test-Path -LiteralPath $required -PathType Container)) { throw "Missing game directory: $required" }
}

function Run-Checked([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command failed with exit code $LASTEXITCODE" }
}
function Assert-SameFile([string]$Source, [string]$Installed) {
    $expected = (Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash
    $actual = (Get-FileHash -LiteralPath $Installed -Algorithm SHA256).Hash
    if ($expected -ne $actual) { throw "Deployment hash mismatch: $Installed" }
    return $actual
}

Push-Location $project
try {
    # Validate before publishing files into either game's mod directory.
    # A Mono install can contain unused IL2CPP loader DLLs from other mods.
    $version = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $game 'SPT_Runtime/SPTarkov.Server.Core.dll')).Version
    $be = $version.Major -eq 5 -and $version.Minor -eq 0
    if ($be) {
        if (!(Test-Path (Join-Path $game 'GameAssembly.dll'))) { throw 'SPT 5.0 requires the IL2CPP client.' }
    } elseif ($version.Major -ne 4 -or $version.Minor -ne 1 -or
        !(Test-Path (Join-Path $game 'EscapeFromTarkov_Data/Managed/Assembly-CSharp.dll'))) {
        throw "Unsupported client/server combination at $game (server $version)"
    }
    $projects = if ($be) {
        'ObjectsPreview.sln'
    } else {
        @('ObjectsPreview.csproj','ServerMod/ObjectsPreview.Server/ObjectsPreview.Server.csproj')
    }
    $clientOutput = if ($be) { "IL2CPP/bin/$Configuration/net10.0" } else { "bin/$Configuration/Volcano-QuestPreview" }
    $serverTarget = if ($be) { 'BE/' } else { '' }
    $buildArguments = @('-c', $Configuration, "-p:GamePath=$game", "-p:SPTRoot=$game")
    foreach ($file in $projects) {
        Run-Checked 'dotnet' (@('build', $file) + $buildArguments + '-p:DeployToGame=false')
    }
    if ($be) {
        Run-Checked 'pwsh' @('-NoProfile','-File',(Join-Path $PSScriptRoot 'audit_condition_templates.ps1'),'-GamePath',$game)
    }
    $tests = if ($be) { 'test_il2cpp.ps1','test_server_component.ps1' } else { 'test_regressions.ps1','test_server_component.ps1' }
    foreach ($test in $tests) {
        Run-Checked 'pwsh' @('-NoProfile', '-File', (Join-Path $PSScriptRoot $test),
            '-Configuration', $Configuration, '-GamePath', $game)
    }
    Run-Checked 'dotnet' @('run','--project','tools/IconCacheRegression','-c',$Configuration)
    if ($be) {
        Run-Checked 'dotnet' @('run','--project','tools/RaidRegression','-c',$Configuration)
        Run-Checked 'dotnet' @('run','--project','tools/TooltipRegression','-c',$Configuration,'--',
            (Join-Path $game 'SPT_Runtime/SPT_Data/database/templates/quests.json'))
    }
    $clientInstalled = Join-Path $clientDirectory 'Volcano-QuestPreview.dll'
    $serverInstalled = Join-Path $serverDirectory 'Volcano-QuestPreview.Server.dll'
    $serverSource = Join-Path $project "ServerMod/ObjectsPreview.Server/bin/$serverTarget$Configuration/net10.0/Volcano-QuestPreview.Server.dll"
    $sameServer = (Test-Path -LiteralPath $serverInstalled -PathType Leaf) -and
        ((Get-FileHash -LiteralPath $serverSource).Hash -eq (Get-FileHash -LiteralPath $serverInstalled).Hash)
    if ($sameServer) { Write-Output 'Server SHA256 already matches. Backing up and verifying without rewriting identical bytes.' }
    # Check both destinations before changing either installation.
    $checkPaths = @(
        $clientInstalled, $serverInstalled
        (Join-Path $previousClient 'Volcano-ObjectsPreview.dll')
        (Join-Path $previousServer 'Volcano-ObjectsPreview.Server.dll')
        (Join-Path $clientDirectory 'Volcano-ObjectsPreview.dll')
        (Join-Path $serverDirectory 'Volcano-ObjectsPreview.Server.dll')
    )
    $blocked = foreach ($path in $checkPaths) {
        if ($path -eq $serverInstalled -and $sameServer) { continue }
        if (Test-Path -LiteralPath $path -PathType Leaf) {
            try {
                $stream = [IO.File]::Open($path, 'Open', 'Write', 'Read')
                $stream.Dispose()
            } catch {
                "$path ($($_.Exception.GetBaseException().Message))"
            }
        }
    }
    if ($blocked) { throw "Deployment blocked before copying either mod. Locked or read-only files: $($blocked -join ', ')" }

    $backup = Join-Path $project ('artifacts/deployment-backups/' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    foreach ($entry in @(
        @($clientDirectory, 'client'),
        @($previousClient, 'previous-client'),
        @($previousServer, 'previous-server'),
        @($legacyClientDirectory, 'legacy-client-directory'),
        @($serverDirectory, 'server'),
        @($legacyDirectory, 'legacy-server'),
        @((Join-Path $pluginsDirectory 'ObjectsPreview.dll'), 'legacy-client.dll')
    )) {
        if (Test-Path -LiteralPath $entry[0]) {
            Copy-Item -LiteralPath $entry[0] -Destination (Join-Path $backup $entry[1]) -Recurse
        }
    }
    # Rename in place only when the exact old mod is installed. If both folders
    # exist, leave unrelated files untouched and prefer the new player's files.
    foreach ($pair in @(
        @($previousClient, $clientDirectory, 'Volcano-ObjectsPreview.dll'),
        @($previousServer, $serverDirectory, 'Volcano-ObjectsPreview.Server.dll')
    )) {
        $old, $new, $dll = $pair
        if ((Test-Path -LiteralPath (Join-Path $old $dll) -PathType Leaf) -and !(Test-Path -LiteralPath $new)) {
            $dir = Get-Item -LiteralPath $old
            if ($dir.LinkType -or $dir.Parent.FullName -ne (Split-Path -Parent $new)) { throw "Invalid migration path: $old" }
            Rename-Item -LiteralPath $old -NewName (Split-Path -Leaf $new)
        }
    }
    $oldLanguages = Join-Path $previousClient 'languages'
    if (Test-Path -LiteralPath $oldLanguages -PathType Container) {
        $languages = Join-Path $clientDirectory 'languages'
        New-Item -ItemType Directory -Path $languages -Force | Out-Null
        foreach ($pack in Get-ChildItem -LiteralPath $oldLanguages -File -Filter '*.json') {
            $dest = Join-Path $languages $pack.Name
            if (!(Test-Path -LiteralPath $dest)) { Copy-Item -LiteralPath $pack.FullName -Destination $dest }
        }
    }
    $guide = Join-Path $clientDirectory 'data/objective_guides.jsonc'
    $legacyGuide = Join-Path $legacyClientDirectory 'data/objective_guides.jsonc'
    $previousGuide = Join-Path $previousClient 'data/objective_guides.jsonc'
    $customGuideSource = if (Test-Path -LiteralPath $guide) { $guide } elseif (Test-Path -LiteralPath $previousGuide) { $previousGuide } elseif (Test-Path -LiteralPath $legacyGuide) { $legacyGuide } else { $null }
    $guideBefore = if ($customGuideSource) { (Get-FileHash -LiteralPath $customGuideSource).Hash } else { $null }
    if ($customGuideSource -and -not [IO.Path]::GetFullPath($customGuideSource).Equals(
        [IO.Path]::GetFullPath($guide), [StringComparison]::OrdinalIgnoreCase)) {
        New-Item -ItemType Directory -Path (Split-Path $guide -Parent) -Force | Out-Null
        Copy-Item -LiteralPath $customGuideSource -Destination $guide
    }

    # Both projects deploy; exact known legacy DLLs are removed by the server target.
    foreach ($file in $projects) {
        Run-Checked 'dotnet' (@('build', $file) + $buildArguments + @('-p:DeployToGame=true', '--no-restore'))
    }

    $clientSource = Join-Path $project "$clientOutput/Volcano-QuestPreview.dll"
    $clientHash = Assert-SameFile $clientSource $clientInstalled
    $serverHash = Assert-SameFile $serverSource $serverInstalled
    $sourceData = Join-Path $project "$clientOutput/data"
    foreach ($file in Get-ChildItem -LiteralPath $sourceData -File -Recurse) {
        $relative = [IO.Path]::GetRelativePath($sourceData, $file.FullName)
        if ($relative -eq 'objective_guides.jsonc' -and $guideBefore) { continue }
        [void](Assert-SameFile $file.FullName (Join-Path $clientDirectory "data/$relative"))
    }
    if ($be) {
        foreach ($name in 'en.template.json','fr.example.json') {
            [void](Assert-SameFile (Join-Path $project "Languages/$name") (Join-Path $clientDirectory "languages/$name"))
        }
    }
    if ($guideBefore -and (Get-FileHash -LiteralPath $guide).Hash -ne $guideBefore) {
        throw 'Custom objective guide changed during deployment.'
    }
    # Leave any unrelated files in the legacy folder intact.
    if ((Test-Path -LiteralPath $legacyClientDirectory) -and
        @(Get-ChildItem -LiteralPath $legacyClientDirectory -Force).Count -eq 0) {
        Remove-Item -LiteralPath $legacyClientDirectory
    }
    $clientAssemblies = @(Get-ChildItem -LiteralPath $pluginsDirectory -Filter '*.dll' -File -Recurse |
        Where-Object Name -In 'ObjectsPreview.dll','ObjectsPreview.Server.dll','Volcano-ObjectsPreview.dll','Volcano-ObjectsPreview.Server.dll','Volcano-QuestPreview.dll','Volcano-QuestPreview.Server.dll')
    if ($clientAssemblies.Count -ne 1 -or $clientAssemblies[0].FullName -ne $clientInstalled) {
        throw "Unexpected QuestPreview client assemblies remain: $($clientAssemblies.FullName -join ', ')"
    }
    $assemblies = @(Get-ChildItem -LiteralPath $modsDirectory -Filter '*.dll' -File -Recurse |
        Where-Object Name -In 'ObjectsPreview.dll','ObjectsPreview.Server.dll','Volcano-ObjectsPreview.dll','Volcano-ObjectsPreview.Server.dll','Volcano-QuestPreview.dll','Volcano-QuestPreview.Server.dll')
    if ($assemblies.Count -ne 1 -or $assemblies[0].FullName -ne $serverInstalled) {
        throw "Unexpected QuestPreview server assemblies remain: $($assemblies.FullName -join ', ')"
    }

    # Only remove the exact former install directory if it is empty, never recursively.
    if ((Test-Path -LiteralPath $legacyDirectory) -and
        [IO.Path]::GetFullPath($legacyDirectory) -eq [IO.Path]::GetFullPath((Join-Path $modsDirectory 'ObjectsPreview.Server')) -and
        @(Get-ChildItem -LiteralPath $legacyDirectory -Force).Count -eq 0) {
        Remove-Item -LiteralPath $legacyDirectory
    }
    $report = [ordered]@{
        Timestamp = (Get-Date).ToString('o')
        Configuration = $Configuration
        Client = $clientInstalled
        ClientSHA256 = $clientHash
        Server = $serverInstalled
        ServerSHA256 = $serverHash
        ServerAlreadyMatched = $sameServer
        CustomGuidePreserved = [bool]$guideBefore
        Backup = $backup
    }
    $report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $backup 'deployment.json') -Encoding utf8
    Write-Output "PASS: both mods deployed; DLL/data hashes verified; backup: $backup"
    Write-Output "Client: $clientInstalled"
    Write-Output "Server: $serverInstalled"
}
finally {
    Pop-Location
}
