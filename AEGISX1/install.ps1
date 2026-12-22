# Builds AEGISX1.dll and installs the mod into KSP. Run from this folder:
#   powershell -ExecutionPolicy Bypass -File .\install.ps1
param([string]$KSP = "C:\Program Files (x86)\Steam\steamapps\common\Kerbal Space Program")
$ErrorActionPreference = "Stop"
if (-not (Test-Path "$KSP\KSP_x64_Data")) { throw "KSP not found at $KSP - pass -KSP '<path>'" }
dotnet build "$PSScriptRoot\Source\AEGISX1.csproj" -c Release -p:KSPRoot="$KSP" -p:CopyToGameData=true
$dll = "$PSScriptRoot\GameData\AEGISX1\Plugins\AEGISX1.dll"
if (-not (Test-Path $dll)) { throw "Build failed - AEGISX1.dll was not produced. Send me the error text above." }
Copy-Item -Recurse -Force "$PSScriptRoot\GameData\AEGISX1" "$KSP\GameData\"
"Installed. DLL: " + (Test-Path "$KSP\GameData\AEGISX1\Plugins\AEGISX1.dll") + " | CFG: " + (Test-Path "$KSP\GameData\AEGISX1\Parts\AEGIS-X1\AEGIS-X1.cfg")
