using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace JpT.Mods.NuclearOption.StrategicLaser300M
{
    [BepInPlugin("br.jpt.mods.nuclearoption.strategiclaser300m", "Strategic Laser 300 m", "0.1.18")]
    [BepInDependency("com.nikkorap.blueprinter")]
    [BepInDependency("br.jpt.mods.nuclearoption.strategiclaser15tj", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("br.jpt.mods.nuclearoption.afv8spg127", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class StrategicLaserPlugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<float> PulseSeconds, CooldownSeconds, MaxRange, ClearRange, CloudyRange, StormRange, FallbackRange, MinAircraftLength, MinAircraftSpan;
        internal static ConfigEntry<float> SoundVolume,VisualStrength,FullPowerTargetLength,MinimumShotPower,WindupSeconds,CinematicGain,VentSeconds;
        internal static ConfigEntry<bool> EnableVisual;
        internal static bool VisualEnabled => EnableVisual==null||EnableVisual.Value;
        internal static float VisualLevel => Value(VisualStrength,1);
        internal static float AudioLevel => Value(SoundVolume,.75f);
        Harmony harmony;
        void Awake()
        {
            // Import a single legacy file on first launch. Existing choices take precedence.
            try {
                var previous = System.Array.FindAll(System.IO.Directory.GetFiles(BepInEx.Paths.ConfigPath, "*.nuclearoption.strategiclaser300m.cfg"),
                    f => System.Text.RegularExpressions.Regex.IsMatch(System.IO.Path.GetFileName(f),
                        @"\Abr\.[a-zA-Z0-9_-]+\.nuclearoption\.strategiclaser300m\.cfg\z") &&
                        (System.IO.File.GetAttributes(f) & System.IO.FileAttributes.ReparsePoint)==0);
                if(!System.IO.File.Exists(Config.ConfigFilePath) && previous.Length==1){
                    string temp=Config.ConfigFilePath+"."+System.Guid.NewGuid().ToString("N")+".tmp";
                    try {
                        System.IO.File.Copy(previous[0],temp,false);
                        System.IO.File.Move(temp,Config.ConfigFilePath);
                        Config.Reload();
                        Logger.LogInfo("Imported previous settings for strategiclaser300m.");
                    } finally { if(System.IO.File.Exists(temp)) System.IO.File.Delete(temp); }
                }
            } catch(System.Exception ex){ Logger.LogWarning("Configuration import failed: "+ex.Message); }

            Log = Logger;
            EnableVisual=Config.Bind("Visual","ExposureEnabled",true,"Native optical exposure and HDR beam effects.");VisualStrength=Config.Bind("Visual","ExposureStrength",1f,new ConfigDescription("Brightness contribution of this laser;0 disables glare.",new AcceptableValueRange<float>(0,1.5f)));
            SoundVolume=Config.Bind("Audio","Volume",.75f,new ConfigDescription("Master level for this weapon, routed through native heavy SFX. Zero mutes it.",new AcceptableValueRange<float>(0,1)));
            WindupSeconds=Config.Bind("Sequence","FullPowerWindupSeconds",11f,new ConfigDescription("Locked-target energizing sequence before beam release. Pause menu follows native game time.",new AcceptableValueRange<float>(2,15)));
            CinematicGain=Config.Bind("Audio","CinematicGain",1.25f,new ConfigDescription("Local cinematic SFX gain; combined with Audio.Volume and clamped to native source limits.",new AcceptableValueRange<float>(0,2)));
            VentSeconds=Config.Bind("Sequence","CoolingVapourSeconds",8f,new ConfigDescription("Visible cooling vent period after a real pulse.",new AcceptableValueRange<float>(2,15)));
            PulseSeconds = Config.Bind("Weapon", "PulseSeconds", 1f, new ConfigDescription("Duration of a complete nominal 3 TJ pulse in game seconds. Game damage is balanced separately from joules.", new AcceptableValueRange<float>(.25f, 10f)));
            CooldownSeconds = Config.Bind("Weapon", "RechargeSeconds", 900f, new ConfigDescription("Recovery for a full-power pulse; smaller target profiles scale this interval.", new AcceptableValueRange<float>(1f, 3600f)));
            if(CooldownSeconds.Value==30f){CooldownSeconds.Value=900f;Config.Save();} // migrate the original generated default
            FullPowerTargetLength=Config.Bind("Weapon","FullPowerTargetLengthMetres",80f,new ConfigDescription("Targets at or above this native definition length use full power. Smaller targets scale by length squared.",new AcceptableValueRange<float>(20,300)));
            MinimumShotPower=Config.Bind("Weapon","MinimumShotPowerFraction",.05f,new ConfigDescription("Smallest allowed power/energy/recovery fraction. Default5percent means45seconds at the default900second full-power recovery.",new AcceptableValueRange<float>(.01f,1)));
            MaxRange = Config.Bind("Targeting", "MaxRangeMetres", 120000f, new ConfigDescription("Absolute firing and acquisition ceiling. Effective range is also limited by the native weather profile; terrain and intervening units block the laser.", new AcceptableValueRange<float>(1000f, 120000f)));
            ClearRange = Config.Bind("Weather", "ClearRangeMetres", 120000f, new ConfigDescription("Experimental range in the native clear-sky preset. This is game balance, not a physical propagation calculation.", new AcceptableValueRange<float>(1000f, 120000f)));
            CloudyRange = Config.Bind("Weather", "CloudyRangeMetres", 80000f, new ConfigDescription("Experimental range for native scattered, moderate and overcast cloud presets.", new AcceptableValueRange<float>(1000f, 120000f)));
            StormRange = Config.Bind("Weather", "StormRangeMetres", 40000f, new ConfigDescription("Experimental range for the native thunderstorm preset (lightning or almost complete cloud cover). Independent rain/fog readings are not exposed by this game build.", new AcceptableValueRange<float>(1000f, 120000f)));
            FallbackRange = Config.Bind("Weather", "UnavailableWeatherRangeMetres", 60000f, new ConfigDescription("Conservative fallback while the native LevelInfo/CloudLayer weather data is unavailable.", new AcceptableValueRange<float>(1000f, 120000f)));
            MinAircraftLength = Config.Bind("Targeting", "MinimumAircraftLengthMetres", 25f, new ConfigDescription("An aircraft is eligible if its definition meets this length OR the minimum wingspan.", new AcceptableValueRange<float>(1f, 200f)));
            MinAircraftSpan = Config.Bind("Targeting", "MinimumAircraftWingspanMetres", 24f, new ConfigDescription("Minimum width/wingspan alternative for aircraft eligibility. Ships are eligible; ground vehicles and missiles are not.", new AcceptableValueRange<float>(1f, 200f)));
            harmony = new Harmony("br.jpt.mods.nuclearoption.strategiclaser300m");
            InstallPatches(harmony, Logger);
        }
        public static void InstallPatches(Harmony patcher, ManualLogSource logger = null)
        {
            StrategicNativeSurfaces.Install(patcher);
            StrategicStationPower.Install(patcher);
            StrategicDisintegration.Install(patcher);
            StrategicCapacitorDisplay.Install(patcher);
            patcher.Patch(AccessTools.Method(typeof(AimSolver), "GetAimVector"), prefix: new HarmonyMethod(typeof(StrategicBeamAim), nameof(StrategicBeamAim.Solve)));
            patcher.Patch(AccessTools.Method(typeof(Laser), "FixedUpdate"), transpiler: new HarmonyMethod(typeof(StrategicBeamAim), nameof(StrategicBeamAim.NativeImpactPoint)));
            patcher.Patch(AccessTools.Method(typeof(Turret), "AimTurret",new[]{typeof(WeaponStation)}), prefix: new HarmonyMethod(typeof(StrategicBeamAim), nameof(StrategicBeamAim.AimStation)));
            patcher.Patch(AccessTools.Method(typeof(Laser), "Fire"), prefix: new HarmonyMethod(typeof(StrategicLaserPatches), nameof(StrategicLaserPatches.AuthorizeLaserFire)));
            patcher.Patch(AccessTools.Method(typeof(Turret), "AssessTargetPriority"), prefix: new HarmonyMethod(typeof(StrategicLaserPatches), nameof(StrategicLaserPatches.FilterCandidate)));
            patcher.Patch(AccessTools.Method(typeof(Turret), "SetTargetFromController"), prefix: new HarmonyMethod(typeof(StrategicLaserPatches), nameof(StrategicLaserPatches.FilterControllerTarget)));
            patcher.Patch(AccessTools.Method(typeof(Laser), "FixedUpdate"), prefix:new HarmonyMethod(typeof(StrategicThermalTransfer), nameof(StrategicThermalTransfer.Begin)), postfix:new HarmonyMethod(typeof(StrategicLaserVisual), nameof(StrategicLaserVisual.CaptureNativeBeam)), finalizer:new HarmonyMethod(typeof(StrategicThermalTransfer), nameof(StrategicThermalTransfer.End)));
            patcher.Patch(AccessTools.Method(typeof(UnitPart), "TakeDamage"), prefix:new HarmonyMethod(typeof(StrategicThermalTransfer), nameof(StrategicThermalTransfer.Before)), postfix:new HarmonyMethod(typeof(StrategicThermalTransfer), nameof(StrategicThermalTransfer.After)));
            patcher.Patch(AccessTools.Method(typeof(Laser),"LaserSound"),prefix:new HarmonyMethod(typeof(StrategicLaserSound),nameof(StrategicLaserSound.NativeSoundAllowed)));
            patcher.Patch(AccessTools.Method(typeof(Turret),"DatalinkTargetSearch"),prefix:new HarmonyMethod(typeof(StrategicAutomaticPatches),nameof(StrategicAutomaticPatches.DatalinkSearch)));
            var fixedUpdate = AccessTools.Method(typeof(Turret), "FixedUpdate");
            var patches = Harmony.GetPatchInfo(fixedUpdate);
            MethodInfo sharedTrace = null;
            foreach (var typeName in new[]{"JpT.Mods.NuclearOption.StrategicLaser15TJ.StrategicLaserPatches","JpT.Mods.NuclearOption.Spg127.Spg127FireSafety"}) {
                var sharedType=AccessTools.TypeByName(typeName);
                if(sharedType==null||patches==null)continue;
                foreach(var patch in patches.Transpilers)if(patch.PatchMethod.DeclaringType==sharedType)sharedTrace=AccessTools.Method(sharedType,"Trace");
                if(sharedTrace!=null)break;
            }
            if(sharedTrace!=null){patcher.Patch(sharedTrace,prefix:new HarmonyMethod(typeof(StrategicLaserPatches),nameof(StrategicLaserPatches.PrefixSpgTrace)));logger?.LogInfo("300 m laser shares existing scoped obstruction wrapper: "+sharedTrace.DeclaringType.FullName);}
            else patcher.Patch(fixedUpdate,transpiler:new HarmonyMethod(typeof(StrategicLaserPatches),nameof(StrategicLaserPatches.TranspileObstruction)));
            logger?.LogInfo("Strategic Laser 3 TJ ready: native beam/damage, large aircraft and ships, weather-limited range, scoped pulse and obstruction gates.");
        }
        System.Collections.IEnumerator Start(){
            while(Encyclopedia.Lookup==null||!Encyclopedia.Lookup.ContainsKey(StrategicLaserController.DefinitionKey))yield return null;
            var def=Encyclopedia.Lookup[StrategicLaserController.DefinitionKey];
            def.description="An independent 300-metre strategic laser for large aircraft and ships. Its native capacitor stores3TJ. Full power supports a one-second nominal3TJ pulse and "+Value(CooldownSeconds,900).ToString("0")+"-second recovery. Smaller targets receive proportionally reduced power, energy draw and recovery, based on their native length. Requires faction tracking, mechanical alignment and unobstructed line of sight. Weather-limited range;360-degree traverse and -5to80-degree elevation. Selected-unit HUD shows actual charge and current target.";
            var weapon=def.unitPrefab.GetComponentInChildren<Laser>(true);
            if(weapon&&weapon.info){var f=AccessTools.Field(typeof(WeaponInfo),"description");var text=f.GetValue(weapon.info) as string;if(text!=null)f.SetValue(weapon.info,"Native-capacitor strategic laser. Full-power nominal3TJ pulse, one-second maximum burst. Target-sized power profiles reduce energy draw and recovery for smaller units; full power recovers in "+Value(CooldownSeconds,900).ToString("0")+" seconds. Ships and large aircraft only; physical line of sight required.");}
        }
        void OnDestroy() { harmony?.UnpatchSelf(); }
        internal static float Value(ConfigEntry<float> entry, float fallback) => entry != null ? entry.Value : fallback;
    }

    public enum StrategicWeatherProfile { Unavailable, Clear, Cloudy, Storm }

    public struct StrategicWeatherSample
    {
        public bool Available;
        public float Coverage;
        public bool Lightning;
        public StrategicWeatherSample(bool available, float coverage, bool lightning)
        { Available = available; Coverage = coverage; Lightning = lightning; }
    }

    public static class StrategicWeatherRange
    {
        public const float MaxSupportedRangeMetres = 120000f;
        // Verified native presets: clear=0, scattered=.25, moderate=.75,
        // overcast=.9, thunderstorm=1 with lightning. These thresholds separate
        // those actual presets; they do not estimate rain/fog or laser physics.
        public static StrategicWeatherProfile Classify(StrategicWeatherSample sample)
        {
            if (!sample.Available || float.IsNaN(sample.Coverage) || float.IsInfinity(sample.Coverage) || sample.Coverage < 0 || sample.Coverage > 1)
                return StrategicWeatherProfile.Unavailable;
            if (sample.Lightning || sample.Coverage >= .95f) return StrategicWeatherProfile.Storm;
            return sample.Coverage <= .1f ? StrategicWeatherProfile.Clear : StrategicWeatherProfile.Cloudy;
        }
        public static float RangeMetres(StrategicWeatherSample sample, float clear = 120000f, float cloudy = 80000f, float storm = 40000f, float fallback = 60000f)
        {
            var profile = Classify(sample);
            float range = profile == StrategicWeatherProfile.Clear ? clear :
                profile == StrategicWeatherProfile.Cloudy ? cloudy : profile == StrategicWeatherProfile.Storm ? storm : fallback;
            if (float.IsNaN(range) || float.IsInfinity(range) || range <= 0) range = 60000f;
            return Math.Max(1000f, Math.Min(MaxSupportedRangeMetres, range));
        }
        public static StrategicWeatherSample ReadNative()
        {
            // Same preset table and index as CloudLayer.UpdateWeatherSets in 0.35.
            var level = LevelInfo.i;
            if (!level || !level.volumetricCloudSettings || float.IsNaN(level.conditions) || float.IsInfinity(level.conditions))
                return default(StrategicWeatherSample);
            var sets = level.volumetricCloudSettings.weatherSets;
            if (sets == null || sets.Length == 0) return default(StrategicWeatherSample);
            int index = Mathf.Clamp(Mathf.FloorToInt(level.conditions * sets.Length), 0, sets.Length - 1);
            var set = sets[index];
            return set ? new StrategicWeatherSample(true, set.coverage, set.lightning) : default(StrategicWeatherSample);
        }
    }

    // Explicit gameplay conversion, NOT a measured physical material model.
    // One nominal MJ maps to one native thermal-damage unit before native armor.
    public static class StrategicThermalBudget
    {
        public const double JoulesPerNativeUnit = 1e6;
        public static float Rate(float duration) => (float)(StrategicPulseCycle.CapacityJ / JoulesPerNativeUnit / duration);
    }
    // Approximation: heat that exceeds a component's native thermal destruction
    // budget propagates into its actual attached parent, never other units/AOE.
    public static class StrategicThermalTransfer
    {
        [ThreadStatic] static Laser active;
        [ThreadStatic] static int depth;
        [ThreadStatic] static HashSet<UnitPart> visited;
        [ThreadStatic] static StrategicThermalNeighbours spatial;
        public static int SpatialTransferCount{get;private set;}
        public static int NativeTransferCount{get;private set;}
        public struct Spill {public UnitPart[] parents;public float fire;}
        public static void Begin(Laser __instance) {
            var u=__instance.attachedUnit;
            active=StrategicLaserController.Owns(u)?__instance:null;depth=0;if(visited==null)visited=new HashSet<UnitPart>();visited.Clear();
        }
        public static Exception End(Exception __exception){active=null;depth=0;return __exception;}
        public static void Before(UnitPart __instance,float __3,PersistentID __5,out Spill __state) {
            __state=default(Spill);
            if(!active||!active.attachedUnit||__5!=active.attachedUnit.persistentID||__3<=0||depth>=32)return;
            var owner=__instance.parentUnit;
            if(!owner||owner==active.attachedUnit||owner!=active.GetTarget()||owner.disabled)return;
            if(depth==0){StrategicOverloadImpact.Queue(active);StrategicDisintegration.Mark(active,__instance);}
            if(visited==null)visited=new HashSet<UnitPart>();if(!visited.Add(__instance))return;
            var candidates=new List<UnitPart>();
            var info=AccessTools.Field(typeof(UnitPart),"attachInfo").GetValue(__instance);
            var parent=info==null?null:AccessTools.Field(info.GetType(),"parentPart").GetValue(info) as UnitPart;
            if(parent&&parent!=__instance&&parent.parentUnit==owner&&!visited.Contains(parent))candidates.Add(parent);
            if(candidates.Count==0&&__instance is ShipPart shipPart){var connected=AccessTools.Field(typeof(ShipPart),"connectedCompartments").GetValue(shipPart) as ShipPart[];if(connected!=null)foreach(var next in connected)if(next&&next!=__instance&&next.parentUnit==owner&&!visited.Contains(next)&&!candidates.Contains(next))candidates.Add(next);}
            bool spatialFallback=false;
            if(candidates.Count==0&&owner is Ship&&__instance is ShipPart section){if(spatial==null)spatial=new StrategicThermalNeighbours();spatial.Add(owner,section,visited,candidates);spatialFallback=candidates.Count>0;}
            if(candidates.Count==0)return;
            var armor=__instance.GetArmorProperties();
            float hp=Convert.ToSingle(AccessTools.Field(typeof(UnitPart),"hitPoints").GetValue(__instance));
            float consumed=Mathf.Max(0,hp)*Mathf.Max(.01f,armor.fireTolerance)+Mathf.Max(0,armor.fireArmor);
            if(__3>consumed){__state=new Spill{parents=candidates.ToArray(),fire=(__3-consumed)/candidates.Count};if(spatialFallback)SpatialTransferCount+=candidates.Count;else NativeTransferCount+=candidates.Count;}
        }
        public static void After(Spill __state,PersistentID __5){
            if(!active||__state.parents==null||__state.fire<=0)return;
            depth++;try{foreach(var p in __state.parents)if(p&&!visited.Contains(p))((IDamageable)p).TakeDamage(0,0,0,__state.fire,0,__5);}finally{depth--;}
        }
    }
    public enum StrategicPulseState { Ready, Firing, Recharging }

    // Each pulse holds a target-sized power profile and recovery interval.
    // Native PowerSupply owns real stored energy; this cycle owns cadence.
    public sealed class StrategicPulseCycle
    {
        public const double CapacityJ = 3e12;
        public readonly float PulseSeconds, RechargeSeconds;
        public StrategicPulseState State { get; private set; }
        public float ChargeFraction { get; private set; }
        public double DeliveredLastPulseJ { get; private set; }
        public float ShotPowerFraction {get;private set;}=1;
        public float ActiveRechargeSeconds {get;private set;}
        public float PulseElapsedSeconds => State==StrategicPulseState.Firing?Math.Max(0,observedNow-started):0;
        public int ShotsStarted { get; private set; }
        public int InterruptedPulses { get; private set; }
        float started, rechargeStarted, observedNow;
        public StrategicPulseCycle(float pulseSeconds, float rechargeSeconds)
        {
            if (float.IsNaN(pulseSeconds) || float.IsInfinity(pulseSeconds) || pulseSeconds <= 0 ||
                float.IsNaN(rechargeSeconds) || float.IsInfinity(rechargeSeconds) || rechargeSeconds <= 0)
                throw new ArgumentOutOfRangeException("Pulse and recharge durations must be finite and positive.");
            PulseSeconds = pulseSeconds; RechargeSeconds = rechargeSeconds; ActiveRechargeSeconds=rechargeSeconds; State = StrategicPulseState.Ready; ChargeFraction = 1;
        }
        public float SecondsUntilReady => State == StrategicPulseState.Ready ? 0 :
            State == StrategicPulseState.Firing ? Math.Max(0, started + PulseSeconds - observedNow) + ActiveRechargeSeconds : Math.Max(0, rechargeStarted + ActiveRechargeSeconds - observedNow);
        public bool TryStart(float now,float powerFraction=1)
        {
            Advance(now);
            if (State != StrategicPulseState.Ready) return false;
            ShotPowerFraction=Math.Max(.01f,Math.Min(1,powerFraction));ActiveRechargeSeconds=RechargeSeconds*ShotPowerFraction;
            started = now; ChargeFraction = 0; DeliveredLastPulseJ = 0; State = StrategicPulseState.Firing; ShotsStarted++; return true;
        }
        public void Advance(float now)
        {
            if (float.IsNaN(now) || float.IsInfinity(now)) throw new ArgumentOutOfRangeException(nameof(now));
            observedNow = now;
            if (State == StrategicPulseState.Firing)
            {
                DeliveredLastPulseJ = CapacityJ * ShotPowerFraction * Math.Max(0, Math.Min(1, (now - started) / PulseSeconds));
                if (now >= started + PulseSeconds) { DeliveredLastPulseJ = CapacityJ*ShotPowerFraction; rechargeStarted = started + PulseSeconds; State = StrategicPulseState.Recharging; }
            }
            if (State == StrategicPulseState.Recharging)
            {
                ChargeFraction = Math.Max(0, Math.Min(1, (now - rechargeStarted) / ActiveRechargeSeconds));
                if (ChargeFraction >= 1) State = StrategicPulseState.Ready;
            }
        }
        public void Interrupt(float now)
        {
            Advance(now);
            if (State != StrategicPulseState.Firing) return;
            InterruptedPulses++; rechargeStarted = now; ChargeFraction = 0; State = StrategicPulseState.Recharging;
        }
    }

    public sealed partial class StrategicLaserController : MonoBehaviour
    {
        public const string DefinitionKey = "JP_STRATEGIC_LASER_300M";
        public const string OverpoweredKey = "JP_STRATEGIC_LASER_300M_OP";
        public static bool Owns(Unit unit)=>unit&&unit.definition&&(unit.definition.jsonKey==DefinitionKey||unit.definition.jsonKey==OverpoweredKey);
        public bool IsOverpowered=>owner&&owner.definition&&owner.definition.jsonKey==OverpoweredKey;
        public Unit owner;
        public Turret turret;
        public Laser laser;
        public Transform yaw, elevation, muzzle;
        public Transform[] axes = new Transform[0], fixedAnchors = new Transform[0], movingAnchors = new Transform[0], middles = new Transform[0], rods = new Transform[0];
        StrategicPulseCycle cycle;
        Unit pulseTarget;
        string loggedState;
        float nextRetarget, nextRejectLog;
        float nextWeatherSample;
        bool weatherSampled, unavailableWeatherLogged, weatherProfileLogged;
        StrategicWeatherSample cachedWeatherSample;
        StrategicWeatherProfile loggedWeatherProfile;
        static readonly FieldInfo FireCommanded = AccessTools.Field(typeof(Laser), "fireCommanded");
        static readonly FieldInfo BeamRenderer = AccessTools.Field(typeof(Laser), "beamRenderer");
        static readonly FieldInfo CurrentTargetTransform = AccessTools.Field(typeof(Laser), "currentTargetTransform");
        static readonly MethodInfo ChooseTarget = AccessTools.Method(typeof(Turret), "ChooseTarget");
        [ThreadStatic] static RaycastHit[] losHits;
        public StrategicPulseCycle Cycle => cycle ?? (cycle = new StrategicPulseCycle(StrategicLaserPlugin.Value(StrategicLaserPlugin.PulseSeconds, 1), StrategicLaserPlugin.Value(StrategicLaserPlugin.CooldownSeconds, 900)));
        public StrategicPulseState FireState => Cycle.State;
        public StrategicStationPower NativePower {get;private set;}
        public StrategicLaserSequence Sequence {get;private set;}
        public StrategicLaserVisual Visual {get;private set;}
        public float ChargeFraction => NativePower&&NativePower.Supply?NativePower.Supply.GetCharge():Cycle.ChargeFraction;
        public float SecondsUntilReady => Cycle.SecondsUntilReady;
        public bool IsOwned => Owns(owner);
        // The override is only a deterministic test seam; production reads the
        // native mission weather. No serialized prefab field enables it.
        public Func<StrategicWeatherSample> WeatherSampleOverride { get; set; }
        public float EffectiveRangeMetres
        {
            get
            {
                var sample = ReadWeatherSample();
                var profile = StrategicWeatherRange.Classify(sample);
                float range = Math.Min(StrategicLaserPlugin.Value(StrategicLaserPlugin.MaxRange, 120000),
                    StrategicWeatherRange.RangeMetres(sample,
                        StrategicLaserPlugin.Value(StrategicLaserPlugin.ClearRange, 120000),
                        StrategicLaserPlugin.Value(StrategicLaserPlugin.CloudyRange, 80000),
                        StrategicLaserPlugin.Value(StrategicLaserPlugin.StormRange, 40000),
                        StrategicLaserPlugin.Value(StrategicLaserPlugin.FallbackRange, 60000)));
                if (profile == StrategicWeatherProfile.Unavailable && !unavailableWeatherLogged)
                {
                    unavailableWeatherLogged = true;
                    StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER_3TJ native weather unavailable; using configured fallback range.");
                }
                if (!weatherProfileLogged || profile != loggedWeatherProfile)
                {
                    weatherProfileLogged = true; loggedWeatherProfile = profile;
                    StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER_3TJ weather=" + profile + ", range=" + (range / 1000f).ToString("0.#") + " km.");
                }
                return range;
            }
        }
        public StrategicWeatherSample ReadWeatherSample()
        {
            if (WeatherSampleOverride != null) return WeatherSampleOverride();
            if (!weatherSampled || Time.unscaledTime >= nextWeatherSample)
            {
                cachedWeatherSample = StrategicWeatherRange.ReadNative();
                weatherSampled = true; nextWeatherSample = Time.unscaledTime + 1f;
            }
            return cachedWeatherSample;
        }
        void Awake()
        {
            if (!owner) owner = GetComponent<Unit>();
            if (!turret && yaw) turret = yaw.GetComponent<Turret>();
            if (!laser) laser = GetComponentInChildren<Laser>(true);
            if (IsOwned) { transform.rotation=StrategicLaserGrounding.LevelRotation(transform.rotation); if (laser) { AccessTools.Field(typeof(Laser), "maxAngle").SetValue(laser, 0f); AccessTools.Field(typeof(Laser), "fireDamage").SetValue(laser, StrategicThermalBudget.Rate(Cycle.PulseSeconds)); } if(laser){StrategicLaserSound.Prepare(laser);var sound=GetComponent<StrategicLaserSound>()??gameObject.AddComponent<StrategicLaserSound>();sound.controller=this;Visual=GetComponent<StrategicLaserVisual>()??gameObject.AddComponent<StrategicLaserVisual>();Visual.controller=this;} NativePower=StrategicStationPower.Attach(this);Sequence=GetComponent<StrategicLaserSequence>()??gameObject.AddComponent<StrategicLaserSequence>();Sequence.controller=this; LogState("Ready"); }
        }
        public static bool IsStrategicTarget(Unit target, float minimumLength, float minimumSpan)
        {
            if (!target || target.disabled || !target.definition) return false;
            if (target is Ship) return true;
            var aircraft = target.definition as AircraftDefinition;
            return target is Aircraft && aircraft && (aircraft.length >= minimumLength || aircraft.width >= minimumSpan);
        }
        public float TargetPowerFraction(Unit target){
            if(!target||!target.definition)return 1;
            float size=target.definition.length;
            if(float.IsNaN(size)||float.IsInfinity(size)||size<=0)return 1;
            float relative=size/StrategicLaserPlugin.Value(StrategicLaserPlugin.FullPowerTargetLength,80);
            return Mathf.Clamp(relative*relative,StrategicLaserPlugin.Value(StrategicLaserPlugin.MinimumShotPower,.05f),1);
        }
        public bool TargetCategoryAllowed(Unit target) => IsStrategicTarget(target,
            StrategicLaserPlugin.Value(StrategicLaserPlugin.MinAircraftLength, 25), StrategicLaserPlugin.Value(StrategicLaserPlugin.MinAircraftSpan, 24));
        readonly StrategicBodyAim bodyAim=new StrategicBodyAim();
        Vector3 TargetPoint(Unit target, bool firing)
        {
            if(!target)return Vector3.zero;
            if(!firing&&(!turret||turret.GetTarget()!=target))return target.transform.position;
            return bodyAim.Point(target,muzzle.position);
        }
        public Vector3 BeamAimPoint(Unit target) => TargetPoint(target, true);
        bool TargetEnvelope(Unit target, Vector3 point, out string reason)
        {
            if (!IsOwned || owner.disabled || !turret || !laser || !muzzle || !yaw) { reason = "Unavailable"; return false; }
            if (!TargetCategoryAllowed(target)) { reason = "Target category"; return false; }
            if (!owner.NetworkHQ || !target.NetworkHQ || owner.NetworkHQ == target.NetworkHQ) { reason = "Friendly or unassigned target"; return false; }
            Vector3 delta = point - muzzle.position;
            float range = delta.magnitude, maximum = EffectiveRangeMetres;
            if (float.IsNaN(range) || float.IsInfinity(range) || range < Mathf.Max(150f, laser.info ? laser.info.targetRequirements.minRange : 150f) || range > maximum) { reason = "Range"; return false; }
            // Relative to the fixed installation up vector, not current barrel pitch.
            float angle = Mathf.Asin(Mathf.Clamp(Vector3.Dot(delta / range, yaw.up), -1, 1)) * Mathf.Rad2Deg;
            if (angle < -5 || angle > 80) { reason = "Elevation"; return false; }
            if (!HasClearTargetRay(target, point)) { reason = "Obstruction"; return false; }
            reason = null; return true;
        }
        public string DescribeTarget(Unit target) {
            if(!target||!muzzle)return "target=none";
            Vector3 point=TargetPoint(target,true),delta=point-muzzle.position;string reason;TargetEnvelope(target,point,out reason);RaycastHit ray;
            bool found=NearestExternalHit(muzzle.position,muzzle.forward,delta.magnitude+Mathf.Max(1,target.maxRadius),~PhysicsLayers.ExclusionZonesMask.value,owner,out ray);
            float miss=Vector3.Cross(muzzle.forward,delta).magnitude;
            return "target="+target.unitName+", body_sections="+bodyAim.BodySections+", centre_local="+bodyAim.GeometricCentreLocal.ToString("F2")+", aim_local="+target.transform.InverseTransformPoint(point).ToString("F2")+", range_m="+delta.magnitude.ToString("F1")+", envelope="+(reason??"valid")+", axis_miss_m="+miss.ToString("F3")+", first_hit="+(found?ray.collider.name:"none")+", hit_range_m="+(found?ray.distance.ToString("F1"):"none");
        }
        public bool CandidateAllowed(Unit target)
        {
            if (!target) return false;
            string reason; return TargetEnvelope(target, TargetPoint(target, false), out reason);
        }
        bool FireConditions(Unit target, out string reason)
        {
            if (!target) { reason = "No target"; return false; }
            Vector3 point = TargetPoint(target, true);
            if (!TargetEnvelope(target, point, out reason)) return false;
            if (!turret.IsOnTarget() || Vector3.Angle(muzzle.forward, point - muzzle.position) > .15f) { reason = "Alignment"; return false; }
            RaycastHit impact;
            float distance = Mathf.Min(EffectiveRangeMetres,
                (point - muzzle.position).magnitude + Mathf.Max(1, target.maxRadius));
            if (!NearestExternalHit(muzzle.position, muzzle.forward, distance, ~PhysicsLayers.ExclusionZonesMask.value, owner, out impact) || !HitBelongsTo(impact, target))
            { reason = "Physical beam alignment"; return false; }
            var damageable = impact.collider.GetComponent<IDamageable>();
            if (damageable == null || damageable.GetUnit() != target)
            { reason = "No damageable surface"; return false; }
            reason = null; return true;
        }
        public bool TryAuthorizeFire(Unit target, float now)
        {
            if (!IsOwned) return false;
            Cycle.Advance(now);
            string reason;
            if (!FireConditions(target, out reason))
            {
                if (Cycle.State == StrategicPulseState.Firing) StopPulse(now, reason);
                StopNativeEmission();
                if ((reason == "Target category" || reason == "Range" || reason == "Elevation" || reason == "Obstruction") && now >= nextRetarget)
                { nextRetarget = now + 1; ChooseTarget.Invoke(turret, new object[] { false }); }
                if (now >= nextRejectLog) { nextRejectLog = now + 15; StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER waiting: " + reason + "; " + DescribeTarget(target)); }
                return false;
            }
            if (Cycle.State == StrategicPulseState.Recharging) { StopNativeEmission(); LogState("Recharging"); return false; }
            if (Cycle.State == StrategicPulseState.Firing)
            {
                if (pulseTarget != target) { StopPulse(now, "Target changed"); return false; }
                return true;
            }
            if (NativePower&&(NativePower.Supply.GetChargeKJ()<=0||NativePower.Supply.GetPowerAvailable()<=0)) {if(now>=nextRejectLog){nextRejectLog=now+15;StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER waiting: native capacitor "+(ChargeFraction*100).ToString("F1")+"%");}return false;}
            if(Sequence&&!Sequence.Authorize(target,now))return false;
            float shotPower=TargetPowerFraction(target);
            if (!Cycle.TryStart(now,shotPower)) return false;
            if(NativePower)NativePower.ConfigureShot(shotPower);
            StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER profile: target="+target.unitName+", length_m="+target.definition.length.ToString("F1")+", power="+(shotPower*100).ToString("F1")+"%, budget_TJ="+(3*shotPower).ToString("F3")+", recovery_s="+Cycle.ActiveRechargeSeconds.ToString("F1"));
            bodyAim.LockPulse(target,muzzle.position);
            StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER aim locked: "+DescribeTarget(target));
            pulseTarget = target;if(Sequence)Sequence.Release(); GetComponent<StrategicLaserVisual>()?.PulseStart(target); GetComponent<StrategicLaserSound>()?.BeginPulse(); LogState("Firing"); return true;
        }
        public void UpdateState(float now)
        {
            var before = Cycle.State; Cycle.Advance(now);

            if (before == StrategicPulseState.Firing && Cycle.State != StrategicPulseState.Firing)
            { StopNativeEmission(); pulseTarget = null; LogState("Recharging"); }
            if (Cycle.State == StrategicPulseState.Firing)
            {
                string reason; if (!FireConditions(pulseTarget, out reason)) StopPulse(now, reason);
            }
            else if (Cycle.State == StrategicPulseState.Ready&&!(Sequence&&Sequence.IsCharging)) LogState("Ready");
        }
        void FixedUpdate() { if (IsOwned) {UpdateState(Time.timeSinceLevelLoad);TickAutomaticAcquisition();RefreshOperationalStatus();} }
        void StopPulse(float now, string reason)
        {
            Cycle.Interrupt(now); StopNativeEmission(); pulseTarget = null; LogState("Recharging", reason);
        }
        void StopNativeEmission()
        {
            bodyAim.UnlockPulse();
            if (!laser || !owner || laser.attachedUnit != owner) return;
            GetComponent<StrategicLaserVisual>()?.PulseEnd();GetComponent<StrategicLaserSound>()?.EndPulse();if(Sequence)Sequence.AfterPulse();
            FireCommanded.SetValue(laser, false);
            var renderer = BeamRenderer.GetValue(laser) as Renderer;
            if (renderer) renderer.enabled = false;
        }
        void LogState(string state, string reason = null)
        {
            if (state == loggedState) return;
            loggedState = state;
            StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER " + state + (reason == null ? "" : " (" + reason + ")"));
        }
        public void UpdateMechanisms()
        {
            if (!IsOwned || axes == null || fixedAnchors == null || movingAnchors == null || middles == null || rods == null) return;
            int count = Math.Min(axes.Length, Math.Min(fixedAnchors.Length, Math.Min(movingAnchors.Length, Math.Min(middles.Length, rods.Length))));
            for (int i = 0; i < count; i++)
            {
                if (!axes[i] || !fixedAnchors[i] || !movingAnchors[i]) continue;
                Vector3 delta = movingAnchors[i].position - fixedAnchors[i].position;
                float distance = delta.magnitude; if (distance < 1e-5f) continue;
                axes[i].position = fixedAnchors[i].position;
                axes[i].rotation = Quaternion.FromToRotation(Vector3.up, delta / distance);
                if (middles[i]) { var p = middles[i].localPosition; p.y = 6.4f + .5f * (distance - 13.8f); middles[i].localPosition = p; }
                if (rods[i]) { var p = rods[i].localPosition; p.y = 7.4f + distance - 13.8f; rods[i].localPosition = p; }
            }
        }
        void LateUpdate() { UpdateMechanisms(); }
        void OnDisable() { if (cycle != null && cycle.State == StrategicPulseState.Firing) StopPulse(Time.timeSinceLevelLoad, "Disabled"); else StopNativeEmission(); }
        void OnDestroy() { StopNativeEmission(); }
        bool HasClearTargetRay(Unit target, Vector3 point)
        {
            Vector3 delta = point - muzzle.position;
            RaycastHit hit;
            if (!NearestExternalHit(muzzle.position, delta.normalized, delta.magnitude + .5f, ~PhysicsLayers.ExclusionZonesMask.value, owner, out hit)) return false;
            return HitBelongsTo(hit, target);
        }
        static bool HitBelongsTo(RaycastHit hit, Unit target)
        {
            if (!hit.collider || !target) return false;
            var direct = hit.collider.GetComponent<IDamageable>();
            if (direct != null && direct.GetUnit() == target) return true;
            if (hit.collider.transform.IsChildOf(target.transform)) return true;
            var part = hit.collider.GetComponentInParent<UnitPart>();
            return part && part.parentUnit == target;
        }
        internal static bool NearestExternalHit(Vector3 start, Vector3 direction, float length, int mask, Unit owner, out RaycastHit nearestHit)
        {
            if (losHits == null) losHits = new RaycastHit[64];
            int count = Physics.RaycastNonAlloc(start, direction, losHits, length, mask, QueryTriggerInteraction.UseGlobal);
            var hits = losHits;
            if (count == hits.Length) { hits = Physics.RaycastAll(start, direction, length, mask, QueryTriggerInteraction.UseGlobal); count = hits.Length; }
            nearestHit = default(RaycastHit); float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i]; if (!hit.collider || hit.collider.transform.IsChildOf(owner.transform) || hit.distance >= nearest) continue;
                var part = hit.collider.GetComponentInParent<UnitPart>(); if (part && part.parentUnit == owner) continue;
                nearestHit = hit; nearest = hit.distance;
            }
            return nearest < float.PositiveInfinity;
        }
    }

    public static class StrategicLaserPatches
    {
        static readonly MethodInfo NativeLinecast = AccessTools.Method(typeof(Physics), "Linecast", new[] { typeof(Vector3), typeof(Vector3), typeof(RaycastHit).MakeByRefType(), typeof(int) });
        static StrategicLaserController Find(Unit owner)
        {
            if (!StrategicLaserController.Owns(owner)) return null;
            var controller = owner.GetComponent<StrategicLaserController>(); return controller && controller.IsOwned ? controller : null;
        }
        public static bool AuthorizeLaserFire(Laser __instance, Unit __0, Unit __1)
        {
            var owner = __instance.attachedUnit;
            if (!StrategicLaserController.Owns(owner)) return true;
            var c = Find(owner);
            return c && c.laser == __instance && __0 == owner && c.TryAuthorizeFire(__1, Time.timeSinceLevelLoad);
        }
        public static bool FilterCandidate(Turret __instance, Unit __0)
        {
            var owner = __instance.GetAttachedUnit();
            if (!StrategicLaserController.Owns(owner)) return true;
            var c = Find(owner);
            return c && c.turret == __instance && c.CandidateAllowed(__0);
        }
        public static bool FilterControllerTarget(Turret __instance, Unit __0)
        {
            var c = Find(__instance.GetAttachedUnit());
            return !c || c.turret != __instance || !__0 || c.CandidateAllowed(__0);
        }
        public static IEnumerable<CodeInstruction> TranspileObstruction(IEnumerable<CodeInstruction> source)
        {
            var codes = new List<CodeInstruction>(source); int count = 0;
            foreach (var c in codes) if (c.Calls(NativeLinecast)) count++;
            if (count != 1) throw new InvalidOperationException("Strategic laser: unsupported native obstruction ABI; expected one Linecast, got " + count);
            foreach (var c in codes)
            {
                if (!c.Calls(NativeLinecast)) { yield return c; continue; }
                var owner = new CodeInstruction(OpCodes.Ldarg_0); owner.labels.AddRange(c.labels); owner.blocks.AddRange(c.blocks); c.labels.Clear(); c.blocks.Clear();
                yield return owner; yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(StrategicLaserPatches), nameof(Trace)));
            }
        }
        // With the SPG installed first, its transpiler already owns the only
        // native Linecast. Intercept that managed wrapper only for this building.
        public static bool PrefixSpgTrace(Vector3 __0, Vector3 __1, ref RaycastHit __2, int __3, Turret __4, ref bool __result)
        {
            var c = __4 ? Find(__4.GetAttachedUnit()) : null;
            if (!c || c.turret != __4 || !c.muzzle) return true;
            __result = StrategicLaserController.NearestExternalHit(c.muzzle.position, c.muzzle.forward, (__1 - __0).magnitude, __3, c.owner, out __2);
            return false;
        }
        public static bool Trace(Vector3 start, Vector3 end, out RaycastHit hit, int mask, Turret turret)
        {
            var c = turret ? Find(turret.GetAttachedUnit()) : null;
            if (!c || c.turret != turret || !c.muzzle) return Physics.Linecast(start, end, out hit, mask);
            return StrategicLaserController.NearestExternalHit(c.muzzle.position, c.muzzle.forward, (end - start).magnitude, mask, c.owner, out hit);
        }
    }
    // Native rays query IDamageable on the collider GameObject, so lightweight
    // child hitboxes delegate to registered parts without a second health model.
    public sealed class StrategicLaserDamageHitbox : MonoBehaviour, IDamageable
    {
        public UnitPart part;
        public void TakeDamage(float a, float b, float c, float d, float e, PersistentID source) { if (part) ((IDamageable)part).TakeDamage(a, b, c, d, e, source); }
        public void ApplyDamage(float a, float b, float c, float d) { if (part) ((IDamageable)part).ApplyDamage(a, b, c, d); }
        public void TakeShockwave(Vector3 a, float b, float c) { if (part) ((IDamageable)part).TakeShockwave(a, b, c); }
        public void Break(Vector3 a, Vector3 b) { if (part) ((IDamageable)part).Break(a, b); }
        public ArmorProperties GetArmorProperties() { return part ? ((IDamageable)part).GetArmorProperties() : default(ArmorProperties); }
        public Unit GetUnit() { return part ? ((IDamageable)part).GetUnit() : null; }
        public float GetMass() { return part ? ((IDamageable)part).GetMass() : 0; }
        public Transform GetTransform() { return part ? ((IDamageable)part).GetTransform() : transform; }
    }
}
