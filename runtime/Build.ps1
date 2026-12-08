[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$GameRoot,
    [Parameter(Mandatory)][string]$BlueprinterDll,
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameRoot 'NuclearOption_Data/Managed'
if (!(Test-Path -LiteralPath $managed -PathType Container)) { throw 'Pass an installed Nuclear Option game root.' }
$references = @(Get-ChildItem -LiteralPath $managed -Filter '*.dll' | ForEach-Object { "/reference:$($_.FullName)" })
foreach ($path in @("$GameRoot/BepInEx/core/BepInEx.dll","$GameRoot/BepInEx/core/0Harmony.dll",$BlueprinterDll,$Compiler)) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required local file missing: $path" }
}
$references += @("/reference:$GameRoot/BepInEx/core/BepInEx.dll","/reference:$GameRoot/BepInEx/core/0Harmony.dll","/reference:$BlueprinterDll")
$directory = (New-Item -ItemType Directory -Force $Output).FullName
$components = @(Get-Content -Raw -LiteralPath "$PSScriptRoot/components.json" | ConvertFrom-Json)
foreach ($component in $components) {
    $assembly = "$directory/$($component.compiledAs).dll"
    $sources = @($component.sources | ForEach-Object { Join-Path $PSScriptRoot $_ })
    $resources = @($component.resources | ForEach-Object { "/resource:$PSScriptRoot/resources/$($component.name)/$_,$_" })
    $flags = @($component.flags | Where-Object { $_ })
    $componentRefs = @($component.componentReferences | Where-Object { $_ } | ForEach-Object { "/reference:$directory/$_.dll" })
    & $Compiler /noconfig /nologo /target:library /langversion:latest /nostdlib+ "/out:$assembly" @references @componentRefs @resources @sources @flags
    if ($LASTEXITCODE) { throw "Build failed for $($component.name)" }
    if ($component.compiledAs -cne $component.name) { Move-Item -LiteralPath $assembly -Destination "$directory/$($component.name).dll" -Force }
}
