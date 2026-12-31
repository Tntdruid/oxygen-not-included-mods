# Tests, builds and installs the mod as a local mod. Close the game first.
$ErrorActionPreference = 'Stop'
$target = 'C:\Games\ONI-mods\Local\Minimap'
if (Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue) { throw 'Close Oxygen Not Included first.' }
dotnet run --project "$PSScriptRoot\tests\Tests.csproj" -v q
if ($LASTEXITCODE) { throw 'Tests failed.' }
dotnet build "$PSScriptRoot\Minimap.csproj" -c Release -nologo -v q
if ($LASTEXITCODE) { throw 'Build failed.' }
New-Item -ItemType Directory -Force $target | Out-Null
Copy-Item 'C:\Temp\Minimap\Minimap\bin\Release\Minimap.dll', "$PSScriptRoot\mod.yaml", "$PSScriptRoot\mod_info.yaml" $target -Force
Write-Host "Installed in $target"
