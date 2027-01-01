# Tests, builds and installs the mod as a local mod. Close the game first.
$ErrorActionPreference = 'Stop'
$target = 'C:\Games\ONI-mods\Local\StorageNetwork'
if (Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue) { throw 'Close Oxygen Not Included first.' }
dotnet run --project "$PSScriptRoot\tests\Tests.csproj" -v q
if ($LASTEXITCODE) { throw 'Tests failed.' }
dotnet build "$PSScriptRoot\StorageNetwork.csproj" -c Release -nologo -v q
if ($LASTEXITCODE) { throw 'Build failed.' }
# A Unity member the game does not use itself can be missing in the game of other players.
dotnet run --project "$PSScriptRoot\..\tools\UnityCalls" -v q -- 'C:\Games\Steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed' 'C:\Temp\StorageNetwork\StorageNetwork\bin\Release\StorageNetwork.dll'
if ($LASTEXITCODE) { throw 'The mod uses Unity members that the game does not.' }
New-Item -ItemType Directory -Force $target | Out-Null
Copy-Item 'C:\Temp\StorageNetwork\StorageNetwork\bin\Release\StorageNetwork.dll', "$PSScriptRoot\mod.yaml", "$PSScriptRoot\mod_info.yaml" $target -Force
if (Test-Path "$target\anim") { Remove-Item "$target\anim" -Recurse -Force }
Copy-Item "$PSScriptRoot\anim" $target -Recurse -Force
Write-Host "Installed in $target"
