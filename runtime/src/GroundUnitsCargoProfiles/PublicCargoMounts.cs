using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    public sealed partial class CargoProfilesPlugin
    {
        private const string CargoPrefix = "jp_ground_units_cargo_";
        private const string RetroPluginId = "br.jpt.mods.nuclearoption.type12retro";
        private const string RetroPrefix = "JP_RDK_";
        private const string NativeDonorId = "6x6_1_APC";
        private static readonly AccessTools.FieldRef<GroundVehicle, GameObject> ParachuteSystem =
            AccessTools.FieldRefAccess<GroundVehicle, GameObject>("parachuteSystem");
        private static readonly AccessTools.FieldRef<CargoDeploymentSystem, List<Parachute>> Parachutes =
            AccessTools.FieldRefAccess<CargoDeploymentSystem, List<Parachute>>("listParachutes");

        private static CargoProfilesPlugin instance;
        private Harmony harmony;
        private Transform templates;
        private Coroutine registration;

        private void Awake()
        {
            instance = this;
            harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix: new HarmonyMethod(typeof(CargoProfilesPlugin), nameof(CatalogLoaded)) { priority = Priority.Last });
            IbisCargoDelivery.Install(harmony, Config, this, ParachuteSystem);
            AircraftRetroExit.Install(harmony);
            harmony.Patch(AccessTools.Method(typeof(CargoDeploymentSystem), "Initialize"),
                postfix: new HarmonyMethod(typeof(CargoProfilesPlugin), nameof(BalanceHeavyChutes)));
            harmony.Patch(AccessTools.Method(typeof(CarriedUnit), "Initialize"),
                postfix: new HarmonyMethod(typeof(CargoProfilesPlugin), nameof(ApplyTransportPose)));
        }

        private static readonly AccessTools.FieldRef<Parachute, float> CanopyMass =
            AccessTools.FieldRefAccess<Parachute, float>("canopyMass");
        private static readonly AccessTools.FieldRef<Parachute, float> LineSpring =
            AccessTools.FieldRefAccess<Parachute, float>("lineSpring");

        // Native drag scales with cargo mass but canopy inertia does not. Preserve
        // the light rig's response on heavy loads without changing the shared asset.
        private static void BalanceHeavyChutes(CargoDeploymentSystem __instance, Unit __0)
        {
            if (__0 is not GroundVehicle vehicle || !vehicle.definition ||
                vehicle.definition.mass <= 10000f ||
                // The Warlord scales its own private rig once in ConfigureDrop.
                vehicle.definition.jsonKey == "jp_vxt42_warlord" ||
                !CargoProfiles.VehicleIds.Contains(vehicle.definition.jsonKey, StringComparer.OrdinalIgnoreCase)) return;
            var chutes = Parachutes(__instance);
            if (chutes == null || chutes.Count != 6) return;
            float scale = vehicle.definition.mass / 10000f;
            foreach (var chute in chutes)
            {
                if (!chute) continue;
                CanopyMass(chute) *= scale;
                LineSpring(chute) *= scale;
            }
        }

        // UnitCargo flattens the prefab into individual renderers, losing the arm hinges.
        // Copy the folded local transforms only to the carried visual, never the live vehicle.
        private static void ApplyTransportPose(CarriedUnit __instance, UnitDefinition __0)
        {
            if (!__0 || (__0.jsonKey != "JP_AFV8_NL98" && __0.jsonKey != "jp_afv8_rgm98")) return;
            if (!Encyclopedia.WeaponLookup.TryGetValue(CargoPrefix + __0.jsonKey.ToLowerInvariant(), out var mount) ||
                !mount || !mount.prefab) return;

            var poses = mount.prefab.GetComponentsInChildren<MeshFilter>(true)
                .GroupBy(m => (m.name, m.sharedMesh))
                .ToDictionary(g => g.Key, g => new Queue<MeshFilter>(g));
            foreach (var mesh in __instance.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mesh.transform.parent != __instance.transform ||
                    !poses.TryGetValue((mesh.name, mesh.sharedMesh), out var matches) || matches.Count == 0) continue;
                var source = matches.Dequeue().transform;
                mesh.transform.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            }
        }

        private static void CatalogLoaded(Encyclopedia __0)
        {
            if (instance.registration != null)
                instance.StopCoroutine(instance.registration);
            instance.registration = instance.StartCoroutine(instance.RegisterCargo(__0));
        }

        private IEnumerator RegisterCargo(Encyclopedia catalog)
        {
            // Give the other catalog postfixes time to bind native assets and register the RGM-98.
            yield return null;
            var available = new Dictionary<string, VehicleDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (var vehicle in catalog.vehicles)
                if (vehicle && !available.ContainsKey(vehicle.jsonKey))
                    available.Add(vehicle.jsonKey, vehicle);
            if (!available.TryGetValue(NativeDonorId, out var baseVehicle) ||
                !baseVehicle.unitPrefab.TryGetComponent<GroundVehicle>(out var baseGroundVehicle))
            {
                Logger.LogWarning("The native parachute vehicle was not registered.");
                yield break;
            }

            var donorChutes = ParachuteSystem(baseGroundVehicle);
            if (!HasChutes(donorChutes))
            {
                Logger.LogWarning("The native parachute deployment prefab was not available.");
                yield break;
            }

            // 0.35 uses a multi-unit bay. Clone only its metadata for individual rails.
            var donor = catalog.weaponMounts.FirstOrDefault(m => m && m.info &&
                (m.name == "UnitCargo" || (m.prefab && m.prefab.GetComponentInChildren<UnitCargo>(true))));
            if (!donor)
            {
                Logger.LogWarning("Native UnitCargo template unavailable.");
                yield break;
            }
            var normalMounts = new List<WeaponMount>();
            foreach (string key in CargoProfiles.VehicleIds.OrderBy(id => id, StringComparer.OrdinalIgnoreCase))
            {
                if (!available.TryGetValue(key, out var definition) ||
                    !definition.unitPrefab.TryGetComponent<GroundVehicle>(out var groundVehicle))
                {
                    Logger.LogWarning("No vehicle for cargo profile " + key);
                    continue;
                }
                if (!HasChutes(ParachuteSystem(groundVehicle)))
                    ParachuteSystem(groundVehicle) = donorChutes;

                string mountKey = CargoPrefix + definition.jsonKey.ToLowerInvariant();
                if (Encyclopedia.WeaponLookup.TryGetValue(mountKey, out var existing))
                {
                    if (existing && existing.ammo == 1 && existing.prefab.GetComponentInChildren<MountedCargo>(true)?.cargo == definition)
                        normalMounts.Add(existing);
                    else
                        Logger.LogWarning("The public cargo key is already taken: " + mountKey);
                    continue;
                }

                try
                {
                    var mount = BuildCargo(donor, definition, mountKey);
                    var lookup = catalog.IndexLookup;
                    ((INetworkDefinition)mount).LookupIndex = lookup.Count;
                    lookup.Add(mount);
                    catalog.weaponMounts.Add(mount);
                    Encyclopedia.WeaponLookup.Add(mountKey, mount);
                    normalMounts.Add(mount);
                }
                catch (Exception error)
                {
                    Logger.LogWarning("Cargo mount " + mountKey + ": " + error.Message);
                }
            }
            Logger.LogInfo($"Registered {normalMounts.Count} single-unit parachute mounts.");
            AircraftCargoStations.Add(catalog, normalMounts);

            if (!Chainloader.PluginInfos.TryGetValue(RetroPluginId, out var retroPlugin) || !retroPlugin.Instance)
                yield break;
            var api = retroPlugin.Instance.GetType().Assembly.GetType("JpT.Mods.NuclearOption.Type12Retro.RetroKitApi");
            var register = api?.GetMethod("RegisterProvidedCargo", BindingFlags.Public | BindingFlags.Static,
                null, new[] { typeof(WeaponMount) }, null);
            if (register == null)
            {
                Logger.LogWarning("The installed Retro Kit does not expose the public cargo API.");
                yield break;
            }

            var pending = new List<WeaponMount>(normalMounts);
            var retroMounts = new List<WeaponMount>();
            float deadline = Time.realtimeSinceStartup + 12f;
            while (pending.Count != 0 && Time.realtimeSinceStartup < deadline && Encyclopedia.i == catalog)
            {
                for (int i = 0; i < pending.Count;)
                {
                    var normal = pending[i];
                    try
                    {
                        var equipped = register.Invoke(null, new object[] { normal }) as WeaponMount;
                        if (!equipped)
                        {
                            i++;
                            continue;
                        }

                        var original = normal.prefab.GetComponentInChildren<MountedCargo>(true);
                        var cargo = equipped.prefab.GetComponentInChildren<MountedCargo>(true);
                        if (equipped.jsonKey != RetroPrefix + normal.jsonKey || equipped.ammo != 1 || cargo?.cargo != original.cargo)
                        {
                            Logger.LogWarning("The Retro Kit returned incompatible cargo for " + normal.jsonKey);
                        }
                        else
                        {
                            if (ReferenceEquals(equipped.info, normal.info))
                                equipped.info = Instantiate(normal.info);
                            if (!cargo.info || ReferenceEquals(cargo.info, normal.info))
                                cargo.info = equipped.info;
                            string label = original.cargo.unitName + " [RK]";
                            equipped.mountName = label;
                            equipped.info.weaponName = cargo.info.weaponName = label;
                            equipped.info.weaponIcon = cargo.info.weaponIcon = normal.info.weaponIcon;
                            retroMounts.Add(equipped);
                        }
                    }
                    catch (Exception error)
                    {
                        Logger.LogWarning("Retro Kit registration for " + normal.jsonKey + ": " + error.GetBaseException().Message);
                    }
                    pending.RemoveAt(i);
                }
                if (pending.Count != 0) yield return new WaitForSecondsRealtime(.25f);
            }
            if (Encyclopedia.i == catalog)
                AircraftCargoStations.Add(catalog, retroMounts);
            if (pending.Count != 0)
                Logger.LogWarning($"Retro Kit registration was still pending for {pending.Count} cargo mounts.");
        }

        private static bool HasChutes(GameObject prefab)
        {
            return prefab && prefab.TryGetComponent<CargoDeploymentSystem>(out var deployment) &&
                Parachutes(deployment)?.Any(chute => chute) == true;
        }

        private WeaponMount BuildCargo(WeaponMount donor, VehicleDefinition vehicle, string key)
        {
            if (!templates)
            {
                var root = new GameObject("Jp.T Ground Units public cargo templates");
                root.SetActive(false);
                DontDestroyOnLoad(root);
                templates = root.transform;
            }

            var source = vehicle.unitPrefab;
            GameObject posed = null;
            GameObject visual = null;
            WeaponInfo info = null;
            WeaponMount mount = null;
            try
            {
                if (vehicle.jsonKey == "JP_AFV8_NL98" || vehicle.jsonKey == "jp_afv8_rgm98")
                {
                    posed = Instantiate(source, templates, false);
                    FoldDefenseArms(posed);
                    source = posed;
                }
                visual = CopyVisual(source, key);
                info = Instantiate(donor.info);
                info.name = key;
                info.weaponName = vehicle.unitName + " [Parachute]";
                info.description = vehicle.description;
                info.weaponIcon = CargoProfiles.TryGetSprite(vehicle.jsonKey, out var profile) ? profile : vehicle.friendlyIcon;
                info.massPerRound = vehicle.mass;
                info.costPerRound = vehicle.value;

                var cargo = visual.AddComponent<MountedCargo>();

                cargo.cargo = vehicle;
                cargo.info = info;

                mount = Instantiate(donor);
                mount.ammo = 1;
                mount.Cargo = true;
                mount.name = mount.jsonKey = key;
                mount.mountName = info.weaponName;
                mount.prefab = visual;
                mount.info = info;
                mount.mass = vehicle.mass;
                return mount;
            }
            catch
            {
                if (mount) Destroy(mount);
                if (info) Destroy(info);
                if (visual) Destroy(visual);
                throw;
            }
            finally
            {
                if (posed) Destroy(posed);
            }
        }

        private static void FoldDefenseArms(GameObject source)
        {
            var armType = AccessTools.TypeByName("JpT.Mods.NuclearOption.Nl98.IrmSelfDefenseLauncher");
            var rest = armType == null ? null : AccessTools.Method(armType, "ReturnToRest", new[] { typeof(float) });
            var angle = armType == null ? null : AccessTools.Property(armType, "ArmFoldAngle");
            if (rest == null || angle == null) throw new InvalidOperationException("Native IRM transport pose is unavailable.");
            var arms = source.GetComponentsInChildren(armType, true);
            if (arms.Length != 2) throw new InvalidOperationException("Expected both IRM launchers.");
            foreach (var arm in arms)
            {
                rest.Invoke(arm, new object[] { 2f });
                if ((float)angle.GetValue(arm) < 89.9f)
                    throw new InvalidOperationException("The IRM launcher did not reach its native transport pose.");
            }
        }

        private GameObject CopyVisual(GameObject source, string key)
        {
            var visual = new GameObject(key);
            visual.transform.SetParent(templates, false);
            var lod0 = new HashSet<Renderer>();
            var lower = new HashSet<Renderer>();
            foreach (var group in source.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = group.GetLODs();
                if (lods.Length == 0) continue;
                lod0.UnionWith(lods[0].renderers);
                foreach (var lod in lods.Skip(1)) lower.UnionWith(lod.renderers);
            }
            lower.ExceptWith(lod0);

            var root = source.transform;
            var bounds = new Bounds();
            bool any = false;
            foreach (var original in source.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!original.enabled || original.forceRenderingOff || lower.Contains(original) ||
                    !IsVisible(original.transform, root) ||
                    !original.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
                    continue;
                var part = new GameObject(original.name);
                part.transform.SetParent(visual.transform, false);
                part.transform.localPosition = root.InverseTransformPoint(original.transform.position);
                part.transform.localRotation = Quaternion.Inverse(root.rotation) * original.transform.rotation;
                var scale = original.transform.lossyScale;
                var baseScale = root.lossyScale;
                part.transform.localScale = new Vector3(scale.x / baseScale.x, scale.y / baseScale.y, scale.z / baseScale.z);
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = original.sharedMaterials;
                var meshBounds = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var vertex = new Vector3((corner & 1) == 0 ? meshBounds.min.x : meshBounds.max.x,
                        (corner & 2) == 0 ? meshBounds.min.y : meshBounds.max.y,
                        (corner & 4) == 0 ? meshBounds.min.z : meshBounds.max.z);
                    var point = visual.transform.InverseTransformPoint(part.transform.TransformPoint(vertex));
                    if (any) bounds.Encapsulate(point);
                    else { bounds = new Bounds(point, Vector3.zero); any = true; }
                }
            }
            if (!any)
            {
                Destroy(visual);
                throw new InvalidOperationException("No visible vehicle meshes for the transport mount.");
            }
            visual.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            return visual;
        }

        private static bool IsVisible(Transform part, Transform root)
        {
            for (; part != root; part = part.parent)
                if (!part.gameObject.activeSelf)
                    return false;
            return true;
        }

        private void OnDestroy()
        {
            harmony?.UnpatchSelf();
            if (templates) Destroy(templates.gameObject);
            CargoProfiles.ReleaseSprites();
            instance = null;
        }
    }
}
