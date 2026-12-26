using System;
using System.Collections;
using System.Runtime.CompilerServices;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    internal static class IbisCargoDelivery
    {
        private const string Ibis = "UtilityHelo1";
        private const string CargoPrefix = "jp_ground_units_cargo_";
        private const string RetroPluginId = "br.jpt.mods.nuclearoption.type12retro";
        private const float MinDropHeight = 75f;
        private const float MaxRetroHeight = 350f;
        private const float MaxReleaseSpeed = 40f;
        private static CargoProfilesPlugin host;
        private static ConfigEntry<KeyCode> retroModifier;
        private static AccessTools.FieldRef<GroundVehicle, GameObject> parachuteSystem;
        private static readonly ConditionalWeakTable<HUDSlingState, Image> Silhouettes = new();
        private static Func<Unit, MountedCargo, bool> armRetro;
        private static PredictRetro predictRetro;

        private delegate bool PredictRetro(MountedCargo mount, Vector3 position, Vector3 velocity,
            out Vector3 point, out float impact, out bool safe, out float seconds);

        private sealed class Drop
        {
            public GroundVehicle Vehicle;
            public MountedCargo RetroMount;
        }

        internal static void Install(Harmony harmony, ConfigFile config, CargoProfilesPlugin plugin,
            AccessTools.FieldRef<GroundVehicle, GameObject> nativeChutes)
        {
            host = plugin;
            parachuteSystem = nativeChutes;
            retroModifier = config.Bind("Ibis cargo", "RetroModifier", KeyCode.LeftAlt,
                "Hold while releasing an eligible sling load to select its Retro Kit.");
            harmony.Patch(AccessTools.Method(typeof(SlingloadHook), nameof(SlingloadHook.SetState)),
                prefix: new HarmonyMethod(typeof(IbisCargoDelivery), nameof(BeforeRelease)),
                postfix: new HarmonyMethod(typeof(IbisCargoDelivery), nameof(AfterRelease)));
            harmony.Patch(AccessTools.Method(typeof(HUDSlingState), nameof(HUDSlingState.UpdateWeaponDisplay)),
                postfix: new HarmonyMethod(typeof(IbisCargoDelivery), nameof(ShowCurrentChoice)));
        }

        private static GroundVehicle Eligible(SlingloadHook hook)
        {
            if (!hook || hook.attachedUnit is not Aircraft aircraft || aircraft.definition?.jsonKey != Ibis ||
                !aircraft.LocalSim || GameManager.gameState != GameState.SinglePlayer ||
                hook.deployState != SlingloadHook.DeployState.Connected ||
                hook.GetSuspendedUnit() is not GroundVehicle vehicle || vehicle.disabled || !vehicle.LocalSim)
                return null;
            string id = vehicle.definition?.jsonKey;
            if (id != "jp_lcv25_radar" && id != "jp_lcv25_aa23") return null;
            return FindMount(vehicle, false) ? vehicle : null;
        }

        private static MountedCargo FindMount(GroundVehicle vehicle, bool retro)
        {
            string id = (retro ? "JP_RDK_" : "") + CargoPrefix + vehicle.definition.jsonKey.ToLowerInvariant();
            if (Encyclopedia.WeaponLookup?.TryGetValue(id, out var mount) != true || !mount || !mount.prefab)
                return null;
            var cargo = mount.prefab.GetComponentInChildren<MountedCargo>(true);
            return cargo && cargo.cargo == vehicle.definition ? cargo : null;
        }

        private static bool TryReadHeight(GroundVehicle vehicle, out float height)
        {
            height = 0;
            if (!Physics.Raycast(vehicle.rb.position, Vector3.down, out var hit, 10000f,
                PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore) || hit.point.y <= Datum.LocalSeaY + .2f)
                return false;
            height = hit.distance;
            return true;
        }

        private static bool BindRetro()
        {
            if (armRetro != null && predictRetro != null) return true;
            if (!Chainloader.PluginInfos.TryGetValue(RetroPluginId, out var plugin) || !plugin.Instance) return false;
            var type = plugin.Instance.GetType().Assembly.GetType("JpT.Mods.NuclearOption.Type12Retro.RetroKitApi");
            var arm = type?.GetMethod("ArmNaturalUnit", new[] { typeof(Unit), typeof(MountedCargo) });
            var predict = type?.GetMethod("Predict");
            if (arm == null || predict == null) return false;
            armRetro = (Func<Unit, MountedCargo, bool>)arm.CreateDelegate(typeof(Func<Unit, MountedCargo, bool>));
            predictRetro = (PredictRetro)predict.CreateDelegate(typeof(PredictRetro));
            return true;
        }

        private static bool BeforeRelease(SlingloadHook __instance, out Drop __state)
        {
            __state = null;
            var vehicle = Eligible(__instance);
            if (!vehicle || !TryReadHeight(vehicle, out var height) || height < MinDropHeight)
                return true;
            if (vehicle.rb.velocity.sqrMagnitude > MaxReleaseSpeed * MaxReleaseSpeed)
            {
                Report("Slow down before cargo delivery");
                return false;
            }
            bool retro = RetroRequested();
            var kit = retro ? FindMount(vehicle, true) : null;
            if (retro &&
                (!kit || !BindRetro() || height > MaxRetroHeight ||
                    !predictRetro(kit, vehicle.rb.position, vehicle.rb.velocity, out _, out _, out bool safe, out _) || !safe))
            {
                Report("Retro Kit unavailable for this release");
                return false;
            }
            if (!kit && !parachuteSystem(vehicle)) return true;
            __state = new Drop { Vehicle = vehicle, RetroMount = kit };
            return true;
        }

        private static bool RetroRequested() => Input.GetKey(retroModifier.Value);

        private static void AfterRelease(SlingloadHook __instance, Drop __state)
        {
            // SetState is the deliberate release. Rope failures go through BreakRope.
            if (__state != null && __instance.deployState == SlingloadHook.DeployState.Retracting)
                host.StartCoroutine(DeployAfterDetach(__state));
        }

        private static IEnumerator DeployAfterDetach(Drop drop)
        {
            yield return null;
            var unit = drop.Vehicle;
            if (!unit || unit.disabled || unit.IsSlung() || !unit.LocalSim) yield break;
            if (drop.RetroMount)
            {
                if (armRetro(unit, drop.RetroMount)) Report("Cargo released [RK]");
                yield break;
            }
            var source = parachuteSystem(unit);
            if (!source || unit.GetComponentInChildren<CargoDeploymentSystem>(true)) yield break;
            Object.Instantiate(source, unit.transform).GetComponent<CargoDeploymentSystem>().Initialize(unit);
            Report("Cargo released [Parachute]");
        }

        private static void Report(string message)
        {
            var report = SceneSingleton<AircraftActionsReport>.i;
            if (report) report.ReportText(message, 4f);
        }

        private static void ShowCurrentChoice(HUDSlingState __instance, SlingloadHook ___hook,
            TextMeshProUGUI ___vehicleInfo)
        {
            var unit = Eligible(___hook);
            if (!unit || !___vehicleInfo || !CargoProfiles.TryGetSprite(unit.definition.jsonKey, out var sprite))
            {
                if (Silhouettes.TryGetValue(__instance, out var previous) && previous) previous.enabled = false;
                return;
            }
            var icon = Silhouettes.GetValue(__instance, _ => CreateIcon(___vehicleInfo));
            icon.sprite = sprite;
            icon.enabled = ___vehicleInfo.enabled;
            if (!TryReadHeight(unit, out var height) || height < MinDropHeight) return;
            bool retro = RetroRequested() && FindMount(unit, true);
            ___vehicleInfo.text += retro ? "\n[RK]" : $"\n[Parachute]  ·  {retroModifier.Value} + Fire for [RK]";
        }

        private static Image CreateIcon(TextMeshProUGUI label)
        {
            var image = new GameObject("Ground Units cargo profile", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(label.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, .5f);
            rect.pivot = new Vector2(0f, .5f);
            rect.anchoredPosition = new Vector2(12f, 0f);
            rect.sizeDelta = new Vector2(116f, 58f);
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }
    }
}
