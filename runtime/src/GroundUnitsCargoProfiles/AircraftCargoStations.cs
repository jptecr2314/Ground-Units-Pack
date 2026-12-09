using System;
using System.Collections.Generic;
using System.Linq;
using Mirage;
using UnityEngine;

namespace Japensou.NuclearOption.GroundUnits
{
    internal static class AircraftCargoStations
    {
        private const string Chimera = "Aryx_CargoPlane1";
        private const string Tarantula = "QuadVTOL1";

        internal static void Add(Encyclopedia catalog, List<WeaponMount> mounts)
        {
            // Measured envelopes relative to the native floor attachment. Only the
            // single full-length Chimera position and the Tarantula's rear position
            // are used, so an added load never needs to cross another occupied bay.
            AddToStation(catalog, Chimera, "MissionBay", new Vector3(1.88f, 3.51f, 5.25f), 59000f, mounts);
            AddToStation(catalog, Tarantula, "cargoBayRearMount", new Vector3(1.47f, 3.56f, 3.05f), 10000f, mounts);
        }

        private static void AddToStation(Encyclopedia catalog, string key, string anchor, Vector3 clearance,
            float massLimit, List<WeaponMount> mounts)
        {
            var definition = catalog.aircraft.FirstOrDefault(item => item && item.jsonKey == key);
            if (!definition || !definition.unitPrefab.TryGetComponent<Aircraft>(out var aircraft)) return;
            var set = aircraft.weaponManager.hardpointSets.FirstOrDefault(candidate =>
                candidate.hardpoints.Count == 1 && candidate.hardpoints[0].transform &&
                candidate.hardpoints[0].transform.name == anchor &&
                candidate.hardpoints[0].bayDoors.Any(door => door is CargoRamp));
            if (set == null) return;
            foreach (var mount in mounts)
            {
                if (!mount || !mount.Cargo || !mount.prefab || !mount.info || mount.info.sling ||
                    ((INetworkDefinition)mount).LookupIndex is not int index || index < 0 ||
                    index >= catalog.IndexLookup.Count || !ReferenceEquals(catalog.IndexLookup[index], mount) ||
                    set.weaponOptions.Any(option => option && option.jsonKey == mount.jsonKey))
                    continue;
                var cargo = mount.prefab.GetComponentInChildren<MountedCargo>(true);
                if (!cargo || !(cargo.cargo is VehicleDefinition unit) || !unit.unitPrefab ||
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
