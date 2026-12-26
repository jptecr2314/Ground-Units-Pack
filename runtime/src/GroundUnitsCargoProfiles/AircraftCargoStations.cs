using System;
using System.Collections.Generic;
using System.Linq;
using Mirage;
using UnityEngine;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    internal static class AircraftCargoStations
    {
        internal const string Chimera = "Aryx_CargoPlane1";
        internal const string ChimeraRearBay = "CargoBay_Rear";
        internal const string ChimeraFrontBay = "CargoBay_Front";
        internal const string Tarantula = "QuadVTOL1";
        internal const string TarantulaRearBay = "cargoBayRearMount";
        internal const string TarantulaFrontBay = "cargoBayFrontMount";

        internal static void Add(Encyclopedia catalog, List<WeaponMount> mounts)
        {
            // The LCV-25 uses the stock light truck's footprint. The short stations
            // are 7.44 m apart and the loaded LCV-25 envelope is 5.45 m long.
            var shortBayClearance = new Vector3(1.88f, 3.51f, 3.05f);
            AddToStation(catalog, Chimera, ChimeraRearBay, shortBayClearance, 10000f, mounts, IsShortBayCargo);
            AddToStation(catalog, Chimera, ChimeraFrontBay, shortBayClearance, 10000f, mounts, IsShortBayCargo);
            AddToStation(catalog, Chimera, "MissionBay", new Vector3(1.88f, 3.51f, 5.25f), 59000f, mounts,
                unit => !IsShortBayCargo(unit));
            var tarantulaClearance = new Vector3(1.47f, 3.56f, 3.05f);
            AddToStation(catalog, Tarantula, TarantulaRearBay, tarantulaClearance, 10000f, mounts);
            AddToStation(catalog, Tarantula, TarantulaFrontBay, tarantulaClearance, 10000f, mounts, IsShortBayCargo);
        }

        internal static bool IsShortBayCargo(UnitDefinition unit) =>
            unit?.jsonKey is "jp_lcv25_aa23" or "jp_lcv25_radar";

        private static void AddToStation(Encyclopedia catalog, string key, string anchor, Vector3 clearance,
            float massLimit, List<WeaponMount> mounts, Func<UnitDefinition, bool> allowedCargo = null)
        {
            var definition = catalog.aircraft.FirstOrDefault(item => item && item.jsonKey == key);
            if (!definition || !definition.unitPrefab.TryGetComponent<Aircraft>(out var aircraft)) return;
            var set = aircraft.weaponManager.hardpointSets.FirstOrDefault(candidate =>
                candidate.hardpoints.Count == 1 && candidate.hardpoints[0].transform &&
                candidate.hardpoints[0].transform.name == anchor &&
                candidate.hardpoints[0].bayDoors.Any(door => door is CargoRamp));
            if (set == null) return;
            // 0.35 already lists the vehicle in Manage Cargo; keep only the explicit retro option here.
            if (set.weaponOptions.Any(o => o && o.prefab && o.prefab.GetComponentInChildren<UnitCargo>(true)) &&
                !mounts.Any(m => m && m.jsonKey.StartsWith("JP_RDK_", StringComparison.Ordinal))) return;
            foreach (var mount in mounts)
            {
                if (!mount || !mount.Cargo || !mount.prefab || !mount.info || mount.info.sling ||
                    ((INetworkDefinition)mount).LookupIndex is not int index || index < 0 ||
                    index >= catalog.IndexLookup.Count || !ReferenceEquals(catalog.IndexLookup[index], mount) ||
                    set.weaponOptions.Any(option => option && option.jsonKey == mount.jsonKey))
                    continue;
                var cargo = mount.prefab.GetComponentInChildren<MountedCargo>(true);
                if (!cargo || !(cargo.cargo is VehicleDefinition unit) || !unit.unitPrefab ||
                    (allowedCargo != null && !allowedCargo(unit)) ||
                    !unit.unitPrefab.TryGetComponent<GroundVehicle>(out var ground) ||
                    !unit.unitPrefab.TryGetComponent<BoxCollider>(out var releaseShape) ||
                    Mathf.Max(ground.GetPrefabMass(), mount.mass) > massLimit ||
                    !Fits(mount.prefab, cargo, releaseShape, clearance))
                    continue;
                set.weaponOptions.Add(mount);
            }
        }

        private static bool Fits(GameObject prefab, MountedCargo cargo, BoxCollider released, Vector3 clearance)
        {
            var root = prefab.transform;
            var relative = Matrix4x4.TRS(root.localPosition, root.localRotation, root.localScale) * root.worldToLocalMatrix;
            var limits = new Bounds();
            limits.SetMinMax(new Vector3(-clearance.x, -.12f, -clearance.z),
                new Vector3(clearance.x, clearance.y, clearance.z));
            bool any = false;
            foreach (var mesh in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mesh.sharedMesh || !mesh.TryGetComponent<MeshRenderer>(out var renderer) ||
                    !renderer.enabled || renderer.forceRenderingOff)
                    continue;
                any = true;
                if (!Contains(limits, mesh.sharedMesh.bounds, relative * mesh.transform.localToWorldMatrix))
                    return false;
            }
            return any && Contains(limits, new Bounds(released.center, released.size),
                relative * cargo.transform.localToWorldMatrix);
        }

        private static bool Contains(Bounds limits, Bounds part, Matrix4x4 matrix)
        {
            for (int corner = 0; corner < 8; corner++)
            {
                var p = new Vector3((corner & 1) == 0 ? part.min.x : part.max.x,
                    (corner & 2) == 0 ? part.min.y : part.max.y, (corner & 4) == 0 ? part.min.z : part.max.z);
                if (!limits.Contains(matrix.MultiplyPoint3x4(p))) return false;
            }
            return true;
        }
    }
}
