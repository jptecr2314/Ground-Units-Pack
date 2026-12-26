using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    internal static class AircraftRetroExit
    {
        private const string CargoPrefix = "JP_RDK_jp_ground_units_cargo_";
        private static readonly ConditionalWeakTable<Aircraft, Release> Leaving = new();
        private static readonly ConditionalWeakTable<GroundVehicle, Release> RetroVehicles = new();
        private static readonly AccessTools.FieldRef<Weapon, Hardpoint> CargoHardpoint =
            AccessTools.FieldRefAccess<Weapon, Hardpoint>("hardpoint");

        private sealed class Release
        {
            internal UnitDefinition Definition;
            internal float Expires;
        }

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(MountedCargo), nameof(MountedCargo.Fire)),
                prefix: new HarmonyMethod(typeof(AircraftRetroExit), nameof(QueueRelease)));
            harmony.Patch(AccessTools.Method(typeof(Spawner), nameof(Spawner.SpawnUnit)),
                postfix: new HarmonyMethod(typeof(AircraftRetroExit), nameof(FindVehicle)));
            harmony.Patch(AccessTools.Method(typeof(CargoDeploymentSystem), nameof(CargoDeploymentSystem.Initialize)),
                prefix: new HarmonyMethod(typeof(AircraftRetroExit), nameof(SuppressPrematureParachutes)));
        }

        private static bool QueueRelease(MountedCargo __instance, Unit __0)
        {
            if (__0 is not Aircraft aircraft) return true;
            string aircraftId = aircraft.definition?.jsonKey;
            bool blocked = aircraftId switch
            {
                AircraftCargoStations.Chimera => RearBayObstructs(aircraft, __instance,
                    AircraftCargoStations.ChimeraFrontBay, AircraftCargoStations.ChimeraRearBay),
                AircraftCargoStations.Tarantula => RearBayObstructs(aircraft, __instance,
                    AircraftCargoStations.TarantulaFrontBay, AircraftCargoStations.TarantulaRearBay),
                _ => false
            };
            if (blocked)
            {
                if (GameManager.IsLocalAircraft(aircraft) && SceneSingleton<AircraftActionsReport>.i)
                    SceneSingleton<AircraftActionsReport>.i.ReportText("Release the rear cargo first", 4f);
                return false;
            }
            if (!aircraft.IsServer ||
                (aircraftId != AircraftCargoStations.Chimera && aircraftId != AircraftCargoStations.Tarantula) ||
                !__instance.info || !__instance.cargo || __instance.GetAmmoLoaded() != 1 ||
                !__instance.info.name.StartsWith(CargoPrefix, StringComparison.Ordinal))
                return true;
            var release = Leaving.GetOrCreateValue(aircraft);
            release.Definition = __instance.cargo;
            release.Expires = Time.time + 30f;
            return true;
        }

        private static bool RearBayObstructs(Aircraft aircraft, MountedCargo frontCargo, string frontBay, string rearBay)
        {
            if (!IsAt(frontCargo, frontBay)) return false;
            bool frontIsLcv = AircraftCargoStations.IsShortBayCargo(frontCargo.cargo);
            foreach (var station in aircraft.weaponStations)
                foreach (var weapon in station.Weapons)
                    if (weapon && weapon.gameObject.activeInHierarchy && IsAt(weapon, rearBay) &&
                        ((weapon is UnitCargo bay && bay.GetAmmoLoaded() > 0) ||
                         (weapon is MountedCargo rearCargo && (frontIsLcv || AircraftCargoStations.IsShortBayCargo(rearCargo.cargo)))))
                        return true;
            return false;
        }

        private static bool IsAt(Weapon cargo, string bay)
        {
            var anchor = CargoHardpoint(cargo)?.transform;
            return anchor && anchor.name == bay;
        }

        private static void FindVehicle(UnitDefinition __0, Unit __4, Unit __result)
        {
            if (__4 is not Aircraft aircraft || __result is not GroundVehicle vehicle ||
                !Leaving.TryGetValue(aircraft, out var release) || release.Definition != __0)
                return;
            Leaving.Remove(aircraft);
            if (Time.time >= release.Expires) return;
            release.Expires = Time.time + 4f;
            RetroVehicles.Add(vehicle, release);
        }

        private static bool SuppressPrematureParachutes(CargoDeploymentSystem __instance, Unit __0)
        {
            // Native vehicle spawn starts its parachute timer before a long rail run
            // finishes. The Retro Kit itself attaches at native cargo activation.
            if (__0 is not GroundVehicle vehicle || !RetroVehicles.TryGetValue(vehicle, out var release)) return true;
            RetroVehicles.Remove(vehicle);
            if (Time.time >= release.Expires) return true;
            UnityEngine.Object.Destroy(__instance.gameObject);
            return false;
        }
    }
}
