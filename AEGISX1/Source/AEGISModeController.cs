using System;
using UnityEngine;

namespace AEGISX1
{
    /// <summary>
    /// Selects one of three ModuleEnginesFX modules (NervMode, HybridMode, DawnMode),
    /// keeps the other two disabled and shut down, and generates ElectricCharge while
    /// The Nerv mode is running. Thrust, propellant draw, Isp and flameout are all
    /// left to the stock engine modules.
    /// </summary>
    public class AEGISModeController : PartModule
    {
        public const int ModeNerv = 0;
        public const int ModeHybrid = 1;
        public const int ModeDawn = 2;
        private const int ModeCount = 3;
        private const string LogTag = "[AEGISX1] ";

        private static readonly string[] ModeNames = { "The Nerv", "Nerv + Dawn", "The Dawn" };
        private static readonly string[] ModeSummaries =
        {
            "LiquidFuel; generates +5.0 EC/s",
            "LiquidFuel + XenonGas + 10.0 EC/s used",
            "XenonGas + 8.74 EC/s used"
        };
        private static readonly string[] EngineFieldNames =
            { "status", "finalThrust", "fuelFlowGui", "realIsp", "thrustPercentage" };
        private static readonly string[] EngineActionNames =
            { "ActivateAction", "ShutdownAction", "OnAction" };

        [KSPField] public string nervEngineID = "NervMode";
        [KSPField] public string hybridEngineID = "HybridMode";
        [KSPField] public string dawnEngineID = "DawnMode";
        [KSPField] public float nervElectricRate = 5.0f;

        [KSPField(isPersistant = true)] public int selectedMode = ModeNerv;

        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Propulsion Mode")]
        public string modeDisplay = "";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Uses")]
        public string resourceDisplay = "";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Mode Switching")]
        public string switchStatus = "";

        private readonly ModuleEnginesFX[] engines = new ModuleEnginesFX[ModeCount];

        // ------------------------------------------------------------ lifecycle

        public override void OnStart(StartState state)
        {
            base.OnStart(state);
            try
            {
                CacheEngines();
                if (selectedMode < 0 || selectedMode >= ModeCount) selectedMode = ModeNerv;
                ApplyMode();
                RefreshUi();
                if (HighLogic.LoadedSceneIsFlight) CreatePlume();
            }
            catch (Exception ex)
            {
                Debug.LogError(LogTag + "OnStart failed: " + ex);
            }
        }

        public void Update()
        {
            if (!HighLogic.LoadedSceneIsFlight && !HighLogic.LoadedSceneIsEditor) return;
            RefreshUi();
            if (HighLogic.LoadedSceneIsFlight) UpdatePlume();
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            try
            {
                EnforceExclusivity();
                GenerateNervElectricity();
            }
            catch (Exception ex)
            {
                Debug.LogError(LogTag + "FixedUpdate failed: " + ex);
            }
        }

        public override string GetInfo()
        {
            return "Three selectable modes: The Nerv, Nerv + Dawn, The Dawn.\n"
                 + "The Nerv generates " + nervElectricRate.ToString("F1") + " EC/s while running.\n"
                 + "Shut the engine down before changing mode.";
        }

        // ------------------------------------------------------------ player interface

        [KSPEvent(guiActive = true, guiActiveEditor = true, guiName = "Select The Nerv")]
        public void SelectNerv() { SetModeInternal(ModeNerv, true); }

        [KSPEvent(guiActive = true, guiActiveEditor = true, guiName = "Select Nerv + Dawn")]
        public void SelectHybrid() { SetModeInternal(ModeHybrid, true); }

        [KSPEvent(guiActive = true, guiActiveEditor = true, guiName = "Select The Dawn")]
        public void SelectDawn() { SetModeInternal(ModeDawn, true); }

        [KSPAction("Select The Nerv")]
        public void SelectNervAction(KSPActionParam param) { SetModeInternal(ModeNerv, true); }

        [KSPAction("Select Nerv + Dawn")]
        public void SelectHybridAction(KSPActionParam param) { SetModeInternal(ModeHybrid, true); }

        [KSPAction("Select The Dawn")]
        public void SelectDawnAction(KSPActionParam param) { SetModeInternal(ModeDawn, true); }

        [KSPAction("Activate Engine")]
        public void ActivateEngineAction(KSPActionParam param)
        {
            ModuleEnginesFX e = Selected();
            if (e != null && e.isEnabled && !e.EngineIgnited) e.Activate();
        }

        [KSPAction("Shutdown Engine")]
        public void ShutdownEngineAction(KSPActionParam param)
        {
            ModuleEnginesFX e = Selected();
            if (e != null && e.EngineIgnited) e.Shutdown();
        }

        [KSPAction("Toggle Engine")]
        public void ToggleEngineAction(KSPActionParam param)
        {
            ModuleEnginesFX e = Selected();
            if (e == null || !e.isEnabled) return;
            if (e.EngineIgnited) e.Shutdown(); else e.Activate();
        }

        // ------------------------------------------------------------ mode logic

        private ModuleEnginesFX Selected()
        {
            return (selectedMode >= 0 && selectedMode < ModeCount) ? engines[selectedMode] : null;
        }

        private void CacheEngines()
        {
            string[] ids = { nervEngineID, hybridEngineID, dawnEngineID };
            for (int i = 0; i < ModeCount; i++) engines[i] = null;
            var found = part.FindModulesImplementing<ModuleEnginesFX>();
            for (int m = 0; m < found.Count; m++)
                for (int i = 0; i < ModeCount; i++)
                    if (found[m].engineID == ids[i]) engines[i] = found[m];
            for (int i = 0; i < ModeCount; i++)
                if (engines[i] == null)
                    Debug.LogError(LogTag + "No ModuleEnginesFX with engineID '" + ids[i] + "' on part " + part.name);
        }

        // ------------------------------------------------------------ purple plume (same colour in every mode)

        [KSPField] public float plumeOffsetZ = 0.2f;
        [KSPField] public bool plumeFlip = false;
        [KSPField] public float plumeRate = 140f;

        private static readonly float[] ModePlumeScale = { 1.0f, 0.85f, 0.5f };
        private static Texture2D softTexture;
        private ParticleSystem plume;
        private Material plumeMaterial;

        private static Texture2D GetSoftTexture()
        {
            if (softTexture != null) return softTexture;
            const int n = 64;
            Texture2D t = new Texture2D(n, n, TextureFormat.ARGB32, false);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            t.wrapMode = TextureWrapMode.Clamp;
            t.Apply();
            softTexture = t;
            return t;
        }

        private static Shader FindParticleShader()
        {
            string[] names = { "KSP/Particles/Additive", "Legacy Shaders/Particles/Additive", "Particles/Additive", "Sprites/Default" };
            for (int i = 0; i < names.Length; i++)
            {
                Shader sh = Shader.Find(names[i]);
                if (sh != null) return sh;
            }
            return null;
        }

        private bool HasWaterfall()
        {
            for (int i = 0; i < part.Modules.Count; i++)
                if (part.Modules[i] != null && part.Modules[i].moduleName == "ModuleWaterfallFX") return true;
            return false;
        }

        private void CreatePlume()
        {
            if (HasWaterfall())
            {
                Debug.Log(LogTag + "Waterfall plumes present; built-in plume disabled.");
                return;
            }
            Transform nozzle = part.FindModelTransform("thrustTransform");
            if (nozzle == null)
            {
                Debug.LogError(LogTag + "thrustTransform not found; purple plume disabled.");
                return;
            }
            Shader shader = FindParticleShader();
            if (shader == null)
            {
                Debug.LogError(LogTag + "No particle shader found; purple plume disabled.");
                return;
            }

            GameObject go = new GameObject("AEGISX1_PurplePlume");
            go.transform.SetParent(nozzle, false);
            go.transform.localPosition = new Vector3(0f, 0f, plumeOffsetZ);
            go.transform.localRotation = plumeFlip ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

            plume = go.AddComponent<ParticleSystem>();
            plume.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = plume.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.55f;
            main.startSpeed = 9f;
            main.startSize = 0.9f;
            main.startColor = new Color(1f, 1f, 1f, 1f);
            main.maxParticles = 400;

            ParticleSystem.EmissionModule emission = plume.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = plume.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 4f;
            shape.radius = 0.18f;

            // Gradient: bright lilac core -> #A020F0 purple -> transparent
            ParticleSystem.ColorOverLifetimeModule col = plume.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.88f, 0.70f, 1.0f), 0.0f),
                    new GradientColorKey(new Color(0.627f, 0.125f, 0.941f), 0.35f),
                    new GradientColorKey(new Color(0.627f, 0.125f, 0.941f), 1.0f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.9f, 0.0f),
                    new GradientAlphaKey(0.6f, 0.5f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystem.SizeOverLifetimeModule size = plume.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.5f));

            ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
            plumeMaterial = new Material(shader);
            plumeMaterial.mainTexture = GetSoftTexture();
            if (plumeMaterial.HasProperty("_TintColor")) plumeMaterial.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            rend.material = plumeMaterial;
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            plume.Play();
        }

        private void UpdatePlume()
        {
            if (plume == null) return;
            ModuleEnginesFX e = Selected();
            bool firing = e != null && e.isEnabled && e.EngineIgnited && !e.flameout;
            float throttle = firing ? Mathf.Clamp01(e.currentThrottle) : 0f;

            float sc = ModePlumeScale[Mathf.Clamp(selectedMode, 0, ModeCount - 1)];
            plume.transform.localScale = new Vector3(sc, sc, sc);

            ParticleSystem.EmissionModule em = plume.emission;
            em.rateOverTime = throttle * plumeRate;
            ParticleSystem.MainModule main = plume.main;
            main.startSpeed = 3f + 6f * throttle;
        }

        private bool AnyEngineIgnited()
        {
            for (int i = 0; i < ModeCount; i++)
                if (engines[i] != null && engines[i].EngineIgnited) return true;
            return false;
        }

        private bool SetModeInternal(int mode, bool propagate)
        {
            if (mode < 0 || mode >= ModeCount) return false;
            if (mode == selectedMode) return true;

            if (HighLogic.LoadedSceneIsFlight && AnyEngineIgnited())
            {
                ScreenMessages.PostScreenMessage(
                    "AEGIS-X1: shut the engine down before changing mode.", 3f, ScreenMessageStyle.UPPER_CENTER);
                return false;
            }

            selectedMode = mode;
            ApplyMode();
            RefreshUi();

            if (HighLogic.LoadedSceneIsEditor)
            {
                if (propagate && part.symmetryCounterparts != null)
                {
                    for (int p = 0; p < part.symmetryCounterparts.Count; p++)
                    {
                        Part other = part.symmetryCounterparts[p];
                        if (other == null) continue;
                        AEGISModeController c = other.FindModuleImplementing<AEGISModeController>();
                        if (c != null) c.SetModeInternal(mode, false);
                    }
                }
                try { GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship); }
                catch (Exception) { }
            }
            else if (HighLogic.LoadedSceneIsFlight)
            {
                ScreenMessages.PostScreenMessage(
                    "AEGIS-X1 mode: " + ModeNames[selectedMode], 2f, ScreenMessageStyle.UPPER_CENTER);
            }
            return true;
        }

        /// <summary>Enable only the selected engine module; shut down and disable the others.</summary>
        private void ApplyMode()
        {
            for (int i = 0; i < ModeCount; i++)
            {
                ModuleEnginesFX e = engines[i];
                if (e == null) continue;
                bool selected = (i == selectedMode);

                if (!selected)
                {
                    DisableEngine(e);
                }
                else
                {
                    e.isEnabled = true;
                    e.enabled = true;
                    SetEngineUi(e, true);
                }
                HideEngineActions(e);
            }
        }

        private static void DisableEngine(ModuleEnginesFX e)
        {
            try { if (e.EngineIgnited) e.Shutdown(); }
            catch (Exception ex) { Debug.LogWarning(LogTag + "Shutdown of inactive mode failed: " + ex.Message); }
            e.isEnabled = false;
            e.enabled = false;
            SetEngineUi(e, false);
        }

        /// <summary>Per-physics-frame guard: covers staging/action groups that activate a disabled mode.</summary>
        private void EnforceExclusivity()
        {
            for (int i = 0; i < ModeCount; i++)
            {
                ModuleEnginesFX e = engines[i];
                if (e == null || i == selectedMode) continue;
                if (e.EngineIgnited || e.isEnabled)
                {
                    Debug.LogWarning(LogTag + "Inactive mode " + ModeNames[i] + " was activated; shutting it down.");
                    DisableEngine(e);
                }
            }
        }

        /// <summary>+nervElectricRate EC/s scaled by throttle, only while The Nerv is the running selected mode.</summary>
        private void GenerateNervElectricity()
        {
            if (selectedMode != ModeNerv) return;
            ModuleEnginesFX e = engines[ModeNerv];
            if (e == null || !e.isEnabled) return;
            if (!e.EngineIgnited || e.flameout || !e.isOperational) return;

            double throttle = Mathf.Clamp01(e.currentThrottle);
            double amount = nervElectricRate * throttle * TimeWarp.fixedDeltaTime;
            if (amount > 0.0) part.RequestResource("ElectricCharge", -amount);
        }

        // ------------------------------------------------------------ UI helpers

        private void RefreshUi()
        {
            if (selectedMode < 0 || selectedMode >= ModeCount) return;
            modeDisplay = ModeNames[selectedMode];
            resourceDisplay = ModeSummaries[selectedMode];
            bool locked = HighLogic.LoadedSceneIsFlight && AnyEngineIgnited();
            switchStatus = locked ? "Locked - shut engine down" : "Ready";

            SetEventActive("SelectNerv", selectedMode != ModeNerv);
            SetEventActive("SelectHybrid", selectedMode != ModeHybrid);
            SetEventActive("SelectDawn", selectedMode != ModeDawn);
        }

        private void SetEventActive(string name, bool active)
        {
            BaseEvent ev = Events[name];
            if (ev != null) ev.active = active;
        }

        private static void SetEngineUi(ModuleEnginesFX e, bool visible)
        {
            BaseEvent act = e.Events["Activate"];
            if (act != null) act.guiActive = visible;
            BaseEvent shut = e.Events["Shutdown"];
            if (shut != null) shut.guiActive = visible;
            for (int i = 0; i < EngineFieldNames.Length; i++)
            {
                BaseField f = e.Fields[EngineFieldNames[i]];
                if (f != null) f.guiActive = visible;
            }
        }

        private static void HideEngineActions(ModuleEnginesFX e)
        {
            for (int i = 0; i < EngineActionNames.Length; i++)
            {
                BaseAction a = e.Actions[EngineActionNames[i]];
                if (a != null) a.active = false;
            }
        }
    }
}
