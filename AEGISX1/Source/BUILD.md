# Building AEGISX1.dll

The DLL is not shipped: it has not been compiled by the author. Build it yourself against your own KSP 1.12.x.

Option A - .NET SDK (needs the net472 targeting pack; on Linux/macOS it comes from the
Microsoft.NETFramework.ReferenceAssemblies package, restored automatically if online):

    dotnet build Source/AEGISX1.csproj -c Release -p:KSPRoot="<your KSP folder>" -p:CopyToGameData=true

Option B - Mono compiler (no SDK):

    mcs -target:library -out:GameData/AEGISX1/Plugins/AEGISX1.dll -langversion:7 \
        -r:"<KSP>/KSP_x64_Data/Managed/Assembly-CSharp.dll" \
        -r:"<KSP>/KSP_x64_Data/Managed/UnityEngine.dll" \
        -r:"<KSP>/KSP_x64_Data/Managed/UnityEngine.CoreModule.dll" \
        Source/AEGISModeController.cs

Then copy GameData/AEGISX1 into <KSP>/GameData/.

## If compilation fails
Every compile error means my recollection of the KSP API was wrong at that line. The API members
the code relies on (check these first): PartModule.OnStart/isEnabled/enabled/FindModulesImplementing,
ModuleEnginesFX.engineID/EngineIgnited/flameout/isOperational/currentThrottle/Activate()/Shutdown(),
Part.RequestResource(string,double), Part.symmetryCounterparts, BaseEvent/BaseField/BaseAction
(.active/.guiActive), ScreenMessages.PostScreenMessage, TimeWarp.fixedDeltaTime,
GameEvents.onEditorShipModified, EditorLogic.fetch.ship.

## Debugging
Search KSP.log (Alt+F2 in game, or <KSP>/KSP.log) for "[AEGISX1]". Messages: missing engineID,
"Inactive mode ... was activated; shutting it down" (staging/action group tried a disabled mode),
OnStart/FixedUpdate exceptions.
