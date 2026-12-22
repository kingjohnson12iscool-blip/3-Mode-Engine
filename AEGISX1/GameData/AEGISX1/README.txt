AEGIS-X1 - Advanced Three-Mode Propulsion Engine (KSP 1.12.x)
REQUIRES: ReStock (the part uses ReStock's Nerv model and exhaust assets) and
ModuleManager. Install: run install.ps1 (builds AEGISX1.dll, copies to GameData).

MODES: The Nerv 60 kN LF (+5 EC/s) | Nerv + Dawn 30 kN LF+Xe+EC | The Dawn 2 kN Xe+EC.
Shut the engine down to change mode. Propulsion numbers: see Tools/validate.py.

EXHAUST (this build)
 The Nerv  : ReStock's own fx-nerv-running effect, copied verbatim (ReStock FX
             models + smoke). NOTE: with WaterfallRestock installed, stock Nerv
             on your install uses Waterfall plumes instead; those are NOT used here yet.
 The Dawn  : stock IonPlume (Squad/FX/IonPlume), verbatim from ionEngine.cfg.
 Nerv+Dawn : placeholder blue/yellow, not purple. Needs Waterfall template files.
 Not included: ReStock engine glow modules, Nerv fairing jettison.
STATUS: not tested in KSP by the author.

EXHAUST: purple (#A020F0) plume on every mode.
 With Waterfall installed: Patches/AEGISX1_Waterfall.cfg adds one Waterfall plume per engine mode (template
 Waterfall/aegis-ntr-purple-1.cfg); each uses a THROTTLECONTROLLER bound to its own engineID.
 Without Waterfall: AEGISModeController draws a simple particle plume of the same colour.
 REQUIRES REBUILDING AEGISX1.dll (install.ps1 does this). Unverified in game.
