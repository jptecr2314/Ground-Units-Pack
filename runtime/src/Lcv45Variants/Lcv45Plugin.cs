using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Mirage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JpT.Mods.NuclearOption.Lcv45
{
    [BepInPlugin(Id, "LCV45 Variants", Version)]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed partial class Lcv45Plugin : BaseUnityPlugin
    {
        public const string Id = "br.jpt.mods.nuclearoption.lcv45variants";
        public const string Version = "0.1.4";
        public const string MmrKey = "jp_lcv45_mmr_s3";
        public const string AnvilKey = "jp_lcv45_anvil57";
        public const string MountSuffix = "_mount";
        Harmony harmony;
        static Lcv45Plugin instance;
        public static string RegistrationError { get; private set; }

        void Awake()
        {
            instance = this;
            harmony = new Harmony(Id);
            var loader = AccessTools.TypeByName("Blueprinter.Ops.EncyclopediaLoader");
            harmony.Patch(AccessTools.Method(loader,"Load"),
                postfix:new HarmonyMethod(typeof(Lcv45Plugin),nameof(Loaded)) {priority=Priority.Last});
        }

        void OnDestroy()
        {
            harmony?.UnpatchSelf();
            if (instance == this) instance = null;
        }

        internal static T Read<T>(object target,string name)
            => (T)AccessTools.Field(target.GetType(),name).GetValue(target);

        internal static void Set(object target,string name,object value)
            => AccessTools.Field(target.GetType(),name).SetValue(target,value);

        static void Loaded(Encyclopedia __0)
        {
            if (Encyclopedia.Lookup == null) return;
            var keys = new [] { MmrKey, AnvilKey };
            if (keys.Any(Encyclopedia.Lookup.ContainsKey)) return;
            GameObject holder = null;
            try
            {
                holder = new GameObject("LCV45 variant templates");
                holder.SetActive(false);
                DontDestroyOnLoad(holder);
                var donor = __0.vehicles.Single(d => d.jsonKey=="LCV45");
                var anvil = __0.vehicles.Single(d => d.jsonKey=="SPAAG2");
                var destroyer = ((ShipDefinition)Encyclopedia.Lookup["Destroyer1"]).unitPrefab;
                var samSource = destroyer.transform.Find("Hull_CF/SAM_mount_F/SAM_F").GetComponent<Turret>();
                var gunSource = anvil.unitPrefab.GetComponentInChildren<Turret>(true);
                var a = Build(donor,anvil,samSource,holder.transform,true);
                var b = Build(donor,anvil,gunSource,holder.transform,false);
                foreach (var def in new[] {a,b})
                {
                    Encyclopedia.Lookup.Add(def.jsonKey,def);
                    ((INetworkDefinition)def).LookupIndex = __0.IndexLookup.Count;
                    __0.IndexLookup.Add(def);
                    __0.vehicles.Add(def);
                }
                RegistrationError = null;
                instance.Logger.LogInfo("LCV45_VARIANTS_REGISTERED MMR-S3 and Anvil 57 mm");
            }
            catch (Exception error)
            {
                if (holder) DestroyImmediate(holder);
                RegistrationError = error.ToString();
                instance.Logger.LogError("LCV45_VARIANTS_REGISTRATION_FAILED " + error);
            }
        }

        static VehicleDefinition Build(VehicleDefinition donor, VehicleDefinition anvil,
            Turret source, Transform holder, bool mmr)
        {
            var key = mmr ? MmrKey : AnvilKey;
            var label = mmr ? "LCV45 MMR-S3" : "LCV45 Anvil 57 mm";
            var prefab = Instantiate(donor.unitPrefab,holder,false);
            prefab.name = key;
            var ground = prefab.GetComponent<GroundVehicle>();
            var originalTurret = prefab.GetComponentInChildren<Turret>(true);
            var oldPart = originalTurret.GetComponent<UnitPart>();
            var armor = Read<object>(oldPart,"armorProperties");
            float turretMass = oldPart.mass;
            var art = NativeArt(prefab, source, mmr);
            var turret = Instantiate(source,art.transform,false);
            turret.name = mmr ? "Native Dynamo MMR-S3" : "Native FGA-57 Anvil";
            turret.transform.SetPositionAndRotation(art.yaw.position,art.yaw.rotation);
            turret.transform.localScale = Vector3.one;
            DisableStockRenderers(turret.transform);
            var part = turret.GetComponent<UnitPart>();
            part.mass = turretMass;
            Set(part,"armorProperties",armor);
            Set(part,"rb",ground.GetComponent<Rigidbody>());
            part.parentUnit = ground;
            // Art follows the native traverse transform. The fixed roof plate stays on the chassis.
            art.yaw.SetParent(turret.transform,true);
            Weapon weapon = mmr ? ConfigureLauncher(turret,art) : ConfigureGun(turret,art);
            var detectors = turret.GetComponentsInChildren<TargetDetector>(true);
            if (detectors.Length==0)
            {
                var sourceDetector = originalTurret.GetComponentInChildren<TargetDetector>(true);
                var scan = new GameObject("LCV45 optical detector");
                scan.transform.SetParent(art.yaw,false);
                scan.transform.localPosition = new Vector3(0,.46f,0);
                var detector = scan.AddComponent<TargetDetector>();
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(sourceDetector),detector);
                Set(detector,"scanner",scan.transform);
                Set(detector,"part",part);
                detectors = new[] { detector };
            }
            Set(turret,"targetDetectors",detectors.ToList());
            Set(turret,"fireControl",null);
            Set(turret,"traverseRange",1000f);
            Set(turret,"criticalParts",new[]{part});
            Set(turret,"weaponStations",new [] { new WeaponStation(ground,false,false,false,false) {
                WeaponInfo=weapon.info,Weapons=new List<Weapon>{weapon},Turrets=new List<Turret>()
            }});
            AddDamageBox(turret.transform,art.pedestal,mmr,prefab.layer);
            DestroyImmediate(originalTurret.gameObject);
            if (prefab.GetComponentsInChildren<Weapon>(true).Length!=1 ||
                prefab.GetComponentsInChildren<Turret>(true).Length!=1)
                throw new InvalidOperationException("LCV45 variant has a duplicate turret or weapon");
            foreach(var setter in prefab.GetComponentsInChildren<SetGlobalParticles>(true))
                Set(setter,"systems",Read<List<ParticleSystem>>(setter,"systems").Where(p=>p).ToList());
            foreach(var collider in art.GetComponentsInChildren<Collider>(true))
                collider.gameObject.layer = prefab.layer;
            BindOwners(ground);
            var def = Instantiate(donor);
            def.name = def.jsonKey = key;
            def.unitName = ground.unitName = label;
            def.code = mmr ? "LCV45 S3" : "LCV45 57";
            def.description = mmr
                ? "LCV45 mobile point defense with two nine-cell MMR-S3 banks."
                : "LCV45 mobile air defense with the native FGA-57 Anvil 57 mm cannon.";
            def.roleIdentity = anvil.roleIdentity;
            def.vehicleType = anvil.vehicleType;
            def.value = 2.5f;
            def.unitPrefab = prefab;
            ground.definition = def;
            prefab.GetComponent<NetworkIdentity>().PrefabHash = mmr ? 0x6A450303 : 0x6A450057;
            MakeWreck(ground,holder,key);
            prefab.SetActive(true);
            return def;
        }

        static void DisableStockRenderers(Transform turret)
        {
            foreach(var r in turret.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.enabled = false;
                r.forceRenderingOff = true;
            }
            foreach(var c in turret.GetComponentsInChildren<Collider>(true))
                c.enabled = false;
            foreach(var lod in turret.GetComponentsInChildren<LODGroup>(true))
                lod.enabled = false;
        }

        static Weapon ConfigureLauncher(Turret turret,Lcv45Art art)
        {
            var launcher = turret.GetComponentInChildren<MissileLauncher>(true);
            var cells = Read<Transform[]>(launcher,"launchTransforms");
            if (cells.Length!=18 || cells.Any(t=>!t || !t.IsChildOf(launcher.transform)))
                throw new InvalidOperationException("Dynamo launch cells do not match the native 18-cell banks");
            launcher.transform.SetParent(art.pods,false);
            launcher.transform.localPosition = Vector3.zero;
            launcher.transform.localRotation = Quaternion.identity;
            launcher.transform.localScale = Vector3.one;
            launcher.ammo = cells.Length;
            return launcher;
        }

        static Weapon ConfigureGun(Turret turret,Lcv45Art art)
        {
            var gun = turret.GetComponentInChildren<Gun>(true);
            var recoil = Read<Transform>(gun,"recoilTransform");
            gun.transform.SetParent(art.gun,false);
            gun.transform.localPosition = Vector3.zero;
            gun.transform.localRotation = Quaternion.identity;
            gun.transform.localScale = Vector3.one;
            Set(gun,"recoilImpulse",Read<float>(gun,"recoilImpulse")*.25f);
            art.barrel.SetParent(recoil,true);
            Set(turret,"elevationTransform",art.gun);
            // The turret and gun meshes retain the approved scale. Muzzle FX
            // and recoil use the same native joint instead of per-frame copies.
            return gun;
        }

        internal static void BindOwners(GroundVehicle unit)
        {
            var rb = unit.GetComponent<Rigidbody>();
            foreach(var p in unit.GetComponentsInChildren<UnitPart>(true))
            {
                p.parentUnit=unit;
                Set(p,"rb",rb);
            }
            foreach(var w in unit.GetComponentsInChildren<Weapon>(true))
            {
                w.attachedUnit=unit;
                if(w is Gun) Set(w,"velocityInherit",rb);
            }
            foreach(var t in unit.GetComponentsInChildren<Turret>(true)) Set(t,"attachedUnit",unit);
            foreach(var t in unit.GetComponentsInChildren<TargetDetector>(true)) Set(t,"attachedUnit",unit);
        }

        static void AddDamageBox(Transform yaw,Transform visual,bool mmr,int unitLayer)
        {
            var mesh = visual.GetComponent<MeshFilter>().sharedMesh.bounds;
            var box = yaw.gameObject.AddComponent<BoxCollider>();
            box.center = yaw.InverseTransformPoint(visual.TransformPoint(mesh.center));
            // Represent the occupied base, keeping the barrels/cells clear of the
            // collider and preserving the same-object native UnitPart receiver.
            box.size = mmr ? new Vector3(1.32f,.53f,1.16f) : new Vector3(1.57f,.50f,1.33f);
            yaw.gameObject.layer = unitLayer;
        }

        static void MakeWreck(GroundVehicle ground,Transform holder,string key)
        {
            var template = Read<GameObject>(ground,"wreckage");
            var wreck = Instantiate(template,holder,false);
            wreck.name = key + " wreck";
            foreach(var r in wreck.GetComponentsInChildren<MeshRenderer>(true)) r.enabled=false;
            var materials = new Dictionary<Material,Material>();
            foreach (var renderer in ground.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (!renderer.enabled || renderer.forceRenderingOff || !filter || !filter.sharedMesh) continue;
                var ob = new GameObject(key+" wreck "+renderer.name);
                ob.transform.SetParent(wreck.transform,false);
                ob.transform.localPosition=ground.transform.InverseTransformPoint(renderer.transform.position);
                ob.transform.localRotation=Quaternion.Inverse(ground.transform.rotation)*renderer.transform.rotation;
                ob.transform.localScale=renderer.transform.lossyScale;
                ob.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                ob.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials.Select(m=>{
                    if (!materials.TryGetValue(m,out var burned))
                    {
                        materials[m]=burned=new Material(m);
                        // Some native Shader Graphs use this name for the atlas itself.
                        if (burned.HasColor("_BaseColor"))
                            burned.SetColor("_BaseColor",burned.GetColor("_BaseColor")*.30f);
                    }
                    return burned;
                }).ToArray();
            }
            Set(ground,"wreckage",wreck);
            wreck.SetActive(true);
        }
    }
}
