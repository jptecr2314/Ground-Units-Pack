using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Mirage;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    [BepInPlugin(Id, "Anvil Twin 57 mm variants", "0.2.3")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed partial class AnvilTwin57Plugin : BaseUnityPlugin
    {
        public const string Id = "br.jpt.mods.nuclearoption.groundunits.anviltwin57";
        public const string Key = "jp_anvil_twin57";
        public const string AeroSentryKey = "jp_aerosentry_57_2";
        static AnvilTwin57Plugin instance;
        Harmony harmony;

        void Awake()
        {
            instance = this;
            harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix: new HarmonyMethod(typeof(AnvilTwin57Plugin), nameof(Register)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(Gun), "SpawnBullet"),
                prefix: new HarmonyMethod(typeof(AnvilTwin57Plugin), nameof(SelectBarrel)));
        }

        void OnDestroy() => harmony?.UnpatchSelf();

        static T Read<T>(object obj, string field) => (T)AccessTools.Field(obj.GetType(), field).GetValue(obj);
        static void Set(object obj, string field, object value) => AccessTools.Field(obj.GetType(), field).SetValue(obj, value);

        static void Register(Encyclopedia __0)
        {
            if (Encyclopedia.Lookup == null) return;
            RegisterAnvil(__0);
            RegisterAeroSentry(__0);
        }

        static void RegisterAnvil(Encyclopedia encyclopedia)
        {
            if (Encyclopedia.Lookup == null || Encyclopedia.Lookup.ContainsKey(Key)) return;
            var holder = new GameObject("Anvil Twin inactive templates");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);
            try
            {
                var donor = (VehicleDefinition)Encyclopedia.Lookup["SPAAG2"];
                var donorTurret = donor.unitPrefab.GetComponentsInChildren<Turret>(true).Single();
                var prefab = Instantiate(donor.unitPrefab, holder.transform, false);
                prefab.name = Key;
                var unit = prefab.GetComponent<GroundVehicle>();
                var turret = prefab.GetComponentsInChildren<Turret>(true).Single();
                var gun = turret.GetComponentsInChildren<Gun>(true).Single();
                var pitch = Read<Transform>(turret, "elevationTransform");
                if (!pitch) pitch = gun.transform;
                Set(turret, "elevationTransform", pitch);
                var material = turret.GetComponent<MeshRenderer>().sharedMaterial;
                var muzzle = Read<Transform[]>(gun, "muzzles").Single();
                var effects = Read<ParticleSystem[]>(gun, "muzzleParticles").Where(effect => effect).ToArray();
                foreach (var lod in turret.GetComponentsInChildren<LODGroup>(true)) lod.enabled = false;
                var hiddenMesh = new Mesh { name = "Anvil Twin hidden stock tower" };
                foreach (var renderer in turret.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.forceRenderingOff = true;
                    renderer.enabled = false;
                    if (renderer.TryGetComponent<MeshFilter>(out var filter)) filter.sharedMesh = hiddenMesh;
                }

                var cycle = gun.gameObject.AddComponent<AnvilBarrelCycle>();
                cycle.Configure(pitch, muzzle, effects, Read<float>(gun, "recoilTravel"),
                    Read<float>(gun, "recoilRate"), Read<float>(gun, "recoilReturnRate"));
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                    LoadGeometry(BuildNativeArt(donorTurret, ArtRecipe.anvil),
                        turret.transform, pitch, cycle.Barrels, material, null);
                ConfigureGun(turret, gun, cycle);

                var definition = Instantiate(donor);
                definition.name = definition.jsonKey = Key;
                definition.unitName = unit.unitName = "FGA-57 Anvil Twin";
                definition.code = "FGA-57 Twin";
                definition.description = "Anvil variant with two alternating 57 mm barrels sharing 500 rounds.";
                definition.unitPrefab = prefab;
                unit.definition = definition;
                prefab.GetComponent<NetworkIdentity>().PrefabHash = 0x6A570257;

                Publish(encyclopedia, definition, prefab);
                instance.Logger.LogInfo("ANVIL_TWIN_REGISTERED");
            }
            catch (Exception error)
            {
                DestroyImmediate(holder);
                instance.Logger.LogError("ANVIL_TWIN_REGISTRATION_FAILED " + error);
            }
        }

        static void RegisterAeroSentry(Encyclopedia encyclopedia)
        {
            if (Encyclopedia.Lookup.ContainsKey(AeroSentryKey)) return;
            var holder = new GameObject("AeroSentry-57-2 inactive template");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);
            try
            {
                var donor = (VehicleDefinition)Encyclopedia.Lookup["SPAAG1"];
                var anvil = (VehicleDefinition)Encyclopedia.Lookup["SPAAG2"];
                var prefab = Instantiate(donor.unitPrefab, holder.transform, false);
                prefab.name = AeroSentryKey;
                var unit = prefab.GetComponent<GroundVehicle>();
                var turret = prefab.GetComponentsInChildren<Turret>(true).Single();
                var oldGun = turret.GetComponentsInChildren<Gun>(true).Single();
                var sourceTurret = anvil.unitPrefab.GetComponentsInChildren<Turret>(true).Single();
                var sourceGun = sourceTurret.GetComponentsInChildren<Gun>(true).Single();
                var steel = sourceTurret.GetComponent<MeshRenderer>().sharedMaterial;
                var art = ArtRecipe.aero;
                Geometry[] parts = null;
                Material paint = null;
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    parts = BuildNativeArt(sourceTurret, art.parts);
                    paint = LoadAeroPaint(steel, prefab.GetComponent<MeshRenderer>().sharedMaterial, parts,
                        Vectors(art.pitch).Single());
                }

                HideStockArt(turret);
                turret.transform.localPosition = Vectors(art.yaw).Single();
                var gun = Instantiate(sourceGun, turret.transform, false);
                gun.name = "AeroSentry-57-2 elevation";
                HideStockArt(gun);
                var pitch = gun.transform;
                pitch.localPosition = Vectors(art.pitch).Single();
                pitch.localRotation = Quaternion.identity;
                pitch.localScale = Vector3.one;
                gun.attachedUnit = unit;
                Set(gun, "velocityInherit", unit.GetComponent<Rigidbody>());
                Set(turret, "elevationTransform", pitch);
                if (Read<Weapon>(turret, "aimSafetyWeapon") == oldGun)
                    Set(turret, "aimSafetyWeapon", gun);
                Set(turret, "weaponStations", new[] { new WeaponStation(unit, false, false, false, false)
                {
                    Weapons = new List<Weapon> { gun }, Turrets = new List<Turret>(), WeaponInfo = gun.info
                }});
                DestroyImmediate(oldGun.gameObject);
                foreach (var setter in prefab.GetComponentsInChildren<SetGlobalParticles>(true))
                    Set(setter, "systems", Read<List<ParticleSystem>>(setter, "systems").Where(p => p).ToList());

                var cycle = gun.gameObject.AddComponent<AnvilBarrelCycle>();
                cycle.Configure(pitch, Read<Transform[]>(gun, "muzzles").Single(),
                    Read<ParticleSystem[]>(gun, "muzzleParticles").Where(effect => effect).ToArray(),
                    Read<float>(gun, "recoilTravel"), Read<float>(gun, "recoilRate"),
                    Read<float>(gun, "recoilReturnRate"), art.muzzle.Select(row => Vectors(row).Single()).ToArray());
                if (parts != null) LoadGeometry(parts, turret.transform, pitch, cycle.Barrels, steel, paint);
                ConfigureGun(turret, gun, cycle);

                var definition = Instantiate(donor);
                definition.name = definition.jsonKey = AeroSentryKey;
                definition.unitName = unit.unitName = "AeroSentry-57-2";
                definition.code = "AeroSentry-57-2";
                definition.description = "AeroSentry with one 500-round station and two alternating 57 mm barrels.";
                definition.unitPrefab = prefab;
                unit.definition = definition;
                prefab.GetComponent<NetworkIdentity>().PrefabHash = 0x6A510257;
                Publish(encyclopedia, definition, prefab);
                instance.Logger.LogInfo("AEROSENTRY_57_2_REGISTERED");
            }
            catch (Exception error)
            {
                DestroyImmediate(holder);
                instance.Logger.LogError("AEROSENTRY_57_2_REGISTRATION_FAILED " + error);
            }
        }

        static void Publish(Encyclopedia encyclopedia, VehicleDefinition definition, GameObject prefab)
        {
            ((INetworkDefinition)definition).LookupIndex = encyclopedia.IndexLookup.Count;
            encyclopedia.IndexLookup.Add(definition);
            encyclopedia.vehicles.Add(definition);
            Encyclopedia.Lookup.Add(definition.jsonKey, definition);
            prefab.SetActive(true);
        }

        static void HideStockArt(Component owner)
        {
            foreach (var lod in owner.GetComponentsInChildren<LODGroup>(true)) lod.enabled = false;
            foreach (var renderer in owner.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.forceRenderingOff = true;
                renderer.enabled = false;
            }
        }

        static void ConfigureGun(Turret turret, Gun gun, AnvilBarrelCycle cycle)
        {
            Set(gun, "muzzles", cycle.Muzzles[0]);
            Set(gun, "muzzleParticles", cycle.Flashes[0]);
            Set(gun, "fireRate", 2f * Read<float>(gun, "fireRate"));
            // Let Gun time the rounds while the station accepts a held trigger.
            // A positive interval preserves the game's discrete shot replication.
            var info = Instantiate(gun.info);
            info.name = gun.info.name;
            info.fireInterval = Mathf.Min(info.fireInterval, Time.fixedDeltaTime * .5f);
            gun.info = info;
            Set(gun, "magazineCapacity", 500);
            Set(gun, "magazines", 0);
            Set(gun, "startLoaded", true);
            gun.ammo = 500;
            Set(turret, "minElevation", -7f);
            Set(turret, "maxElevation", 65f);
        }

        static void SelectBarrel(Gun __instance, ref Transform[] ___muzzles, ref ParticleSystem[] ___muzzleParticles)
        {
            if (!__instance.TryGetComponent<AnvilBarrelCycle>(out var cycle)) return;
            int side = cycle.BeginShot();
            ___muzzles = cycle.Muzzles[side];
            ___muzzleParticles = cycle.Flashes[side];
        }

        sealed class Geometry
        {
            public string name { get; set; }
            public string kind { get; set; }
            public bool painted { get; set; }
            public string source { get; set; }
            public string edit { get; set; }
            public bool steelUV { get; set; }
            public float[][] verticesFrom { get; set; }
            public float[] vertices { get; set; }
            public float[] normals { get; set; }
            public float[] uv { get; set; }
            public int[] triangles { get; set; }
        }

        sealed class AeroGeometry
        {
            public Geometry[] parts { get; set; }
            public float[] yaw { get; set; }
            public float[] pitch { get; set; }
            public float[][] muzzle { get; set; }
        }

        static T ReadGeometry<T>(string resource)
        {
            using (var stream = typeof(AnvilTwin57Plugin).Assembly.GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream))
                return JsonConvert.DeserializeObject<T>(reader.ReadToEnd());
        }

        static Material LoadAeroPaint(Material steel, Material hull, Geometry[] parts, Vector3 pitch)
        {
            var generator = new AeroSentryPaint(steel, hull);
            foreach (var part in parts.Where(part => part.kind == "tower" || part.kind == "breech"))
                generator.Add(part.vertices, part.uv, part.triangles,
                    part.kind == "tower" ? Vector3.zero : pitch, part.painted);
            var paint = generator.Create(steel, out int pixels);
            instance.Logger.LogInfo($"AEROSENTRY_NATIVE_ATLAS {pixels} painted pixels");
            return paint;
        }

        static void LoadGeometry(Geometry[] parts, Transform yaw, Transform pitch, Transform[] barrels,
            Material material, Material paint)
        {
            foreach (var part in parts)
            {
                var shape = new Mesh { name = part.name };
                shape.vertices = Vectors(part.vertices);
                shape.normals = Vectors(part.normals);
                var uv = new Vector2[part.uv.Length / 2];
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(part.uv[2 * i], part.uv[2 * i + 1]);
                shape.uv = uv;
                shape.triangles = part.triangles;
                if (part.edit == "center") shape.RecalculateNormals();
                shape.RecalculateTangents();
                var art = new GameObject(part.name);
                var parent = part.kind == "tower" ? yaw : part.kind == "breech" ? pitch :
                    barrels[part.kind == "left" ? 0 : 1];
                art.transform.SetParent(parent, false);
                art.layer = yaw.gameObject.layer;
                art.AddComponent<MeshFilter>().sharedMesh = shape;
                art.AddComponent<MeshRenderer>().sharedMaterial = part.painted ? paint : material;
            }
        }

        static Vector3[] Vectors(float[] data)
        {
            var values = new Vector3[data.Length / 3];
            for (int i = 0; i < values.Length; i++)
                values[i] = new Vector3(data[3 * i], data[3 * i + 1], data[3 * i + 2]);
            return values;
        }
    }

    public sealed class AnvilBarrelCycle : MonoBehaviour
    {
        // Unity serializes the object references when the native spawner clones the prefab.
        [SerializeField] Transform[] barrels;
        [SerializeField] Transform[] muzzles;
        [SerializeField] ParticleSystem[] flashes;
        [SerializeField] int effectsPerBarrel;
        [SerializeField] float travel, kickTime, returnTime;
        readonly float[] shotTimes = { float.NegativeInfinity, float.NegativeInfinity };
        int nextSide;
        Transform[][] muzzleGroups;
        ParticleSystem[][] flashGroups;

        public Transform[] Barrels => barrels;
        public Transform[][] Muzzles => muzzleGroups ?? (muzzleGroups = muzzles.Select(m => new[] { m }).ToArray());
        public ParticleSystem[][] Flashes => flashGroups ?? (flashGroups = new[] {
            flashes.Take(effectsPerBarrel).ToArray(), flashes.Skip(effectsPerBarrel).ToArray()
        });

        public void Configure(Transform pitch, Transform muzzle, ParticleSystem[] effects, float distance, float speed,
            float returnSpeed, Vector3[] fittedMuzzles = null)
        {
            barrels = new Transform[2];
            muzzles = new Transform[2];
            effectsPerBarrel = effects.Length;
            flashes = new ParticleSystem[2 * effectsPerBarrel];
            travel = distance;
            kickTime = 1f / Mathf.Max(speed, 1f);
            returnTime = 1f / Mathf.Max(returnSpeed, 1f);
            Vector3 muzzlePosition = pitch.InverseTransformPoint(muzzle.position);
            Quaternion muzzleRotation = Quaternion.Inverse(pitch.rotation) * muzzle.rotation;
            for (int i = 0; i < barrels.Length; i++)
            {
                float x = i == 0 ? -.402f : .402f;
                var barrel = new GameObject(i == 0 ? "Anvil left barrel" : "Anvil right barrel").transform;
                barrel.SetParent(pitch, false);
                barrel.localPosition = new Vector3(x, 0f, 0f);
                barrels[i] = barrel;
                var tip = new GameObject(i == 0 ? "Anvil left muzzle" : "Anvil right muzzle").transform;
                tip.SetParent(barrel, false);
                tip.localPosition = fittedMuzzles == null ? muzzlePosition : fittedMuzzles[i];
                tip.localRotation = fittedMuzzles == null ? muzzleRotation : Quaternion.identity;
                muzzles[i] = tip;
                for (int effectIndex = 0; effectIndex < effectsPerBarrel; effectIndex++)
                {
                    var source = effects[effectIndex];
                    var flash = Instantiate(source, barrel, false);
                    flash.transform.localPosition = pitch.InverseTransformPoint(source.transform.position);
                    if (fittedMuzzles != null) flash.transform.localPosition += tip.localPosition - muzzlePosition;
                    flash.transform.localRotation = tip.localRotation * Quaternion.Inverse(muzzle.rotation) * source.transform.rotation;
                    flashes[i * effectsPerBarrel + effectIndex] = flash;
                }
            }
            enabled = false;
        }

        public int BeginShot()
        {
            int side = nextSide;
            nextSide = 1 - nextSide;
            shotTimes[side] = Time.time;
            enabled = true;
            return side;
        }

        void Update()
        {
            bool active = false;
            for (int i = 0; i < barrels.Length; i++)
            {
                float elapsed = Time.time - shotTimes[i];
                float recoil = Mathf.Clamp01(Mathf.Min(elapsed / kickTime, 1f - (elapsed - kickTime) / returnTime));
                Vector3 position = barrels[i].localPosition;
                position.z = -travel * recoil;
                barrels[i].localPosition = position;
                active |= elapsed < kickTime + returnTime;
            }
            enabled = active;
        }
    }
}
