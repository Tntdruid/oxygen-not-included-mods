# Tests, builds and installs the mod as a local mod. Close the game first.
$ErrorActionPreference = 'Stop'
$target = 'C:\Games\ONI-mods\Local\LagMeter'
if (Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue) { throw 'Close Oxygen Not Included first.' }
dotnet run --project "$PSScriptRoot\tests\Tests.csproj" -v q -- "$PSScriptRoot\src"
if ($LASTEXITCODE) { throw 'Tests failed.' }
dotnet run --project "$PSScriptRoot\hooktests\HookTests.csproj" -v q
if ($LASTEXITCODE) { throw 'Hook tests failed.' }
dotnet build "$PSScriptRoot\LagMeter.csproj" -c Release -nologo -v q
if ($LASTEXITCODE) { throw 'Build failed.' }
# A Unity member the game does not use itself can be missing in the game of other players.
dotnet run --project "$PSScriptRoot\..\tools\UnityCalls" -v q -- 'C:\Games\Steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed' 'C:\Temp\LagMeter\LagMeter\bin\Release\LagMeter.dll'
if ($LASTEXITCODE) { throw 'The mod uses Unity members that the game does not.' }
New-Item -ItemType Directory -Force $target | Out-Null
Copy-Item 'C:\Temp\LagMeter\LagMeter\bin\Release\LagMeter.dll', "$PSScriptRoot\mod.yaml", "$PSScriptRoot\mod_info.yaml" $target -Force
Write-Host "Installed in $target"
