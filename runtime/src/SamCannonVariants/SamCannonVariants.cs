using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Mirage;
using Newtonsoft.Json;
using UnityEngine;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    [BepInPlugin(Id, "Ground Units SAM cannon variants", "0.1.2")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class SamCannonVariants : BaseUnityPlugin
    {
        public const string Id = "br.jpt.mods.nuclearoption.groundunits.samcannons";
        public const string AfvKey = "jp_afv8_madgms";
        public const string LinebreakerKey = "jp_linebreaker_sam_t";
        static SamCannonVariants instance;
        Harmony harmony;

        sealed class Model
        {
            public float[] mount, pitch, muzzle;
            public float[][] panelCut;
            public Part[] parts;
            public Link[] links;
        }

        sealed class Part
        {
            public string name, kind, material;
            public float[] vertices, normals, uv;
            public int[] triangles;
        }

        sealed class Link
        {
            public float[] start, end;
            public Part cylinder, rod;
        }

        void Awake()
        {
            instance = this;
            harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix: new HarmonyMethod(typeof(SamCannonVariants), nameof(Loaded)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(Turret), "AimTurret", new[] { typeof(WeaponStation) }),
                prefix: new HarmonyMethod(typeof(SamCannonVariants), nameof(AllowSamAim)));
        }

        void OnDestroy() => harmony?.UnpatchSelf();

        void Start() => PlayableVehiclesAim.Install(harmony, Logger);

        static bool AllowSamAim(Turret __instance, ref bool __result)
        {
            if (__instance.GetAttachedUnit()?.definition?.jsonKey != LinebreakerKey ||
                !__instance.TryGetComponent<SamTraverseInterlock>(out var interlock) || interlock.Ready)
                return true;
            __result = false;
            return false;
        }

        static T Read<T>(object target, string field) => (T)AccessTools.Field(target.GetType(), field).GetValue(target);
        static void Set(object target, string field, object value) => AccessTools.Field(target.GetType(), field).SetValue(target, value);

        static void Loaded(Encyclopedia __0)
        {
            if (Encyclopedia.Lookup == null || Encyclopedia.Lookup.ContainsKey(AfvKey) && Encyclopedia.Lookup.ContainsKey(LinebreakerKey))
                return;
            using var resource = typeof(SamCannonVariants).Assembly.GetManifestResourceStream("SamCannons.geometry");
            using var reader = new StreamReader(resource);
            var models = JsonConvert.DeserializeObject<Model[]>(reader.ReadToEnd());
            Register(__0, "AFV8_SAM", AfvKey, "AFV8 MADGMS", "AFV8_sam_turret", models[0], 0x6A082361, false);
            Register(__0, "Linebreaker_SAM", LinebreakerKey, "Linebreaker SAM-T", "IFV1_SAMTurret", models[1], 0x6A082362, true);
        }

        static void Register(Encyclopedia encyclopedia, string donorKey, string key, string label,
            string hullMesh, Model model, int hash, bool linebreaker)
        {
            if (Encyclopedia.Lookup.ContainsKey(key)) return;
            var holder = new GameObject(label + " template container");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);
            try
            {
                var donor = (VehicleDefinition)Encyclopedia.Lookup[donorKey];
                var aircraft = (AircraftDefinition)Encyclopedia.Lookup["CAS1"];
                var source = aircraft.unitPrefab.GetComponentsInChildren<Gun>(true)
                    .First(w => w.info && w.info.name == "Gun35mm_Autocannon");
                var prefab = Instantiate(donor.unitPrefab, holder.transform, false);
                prefab.name = key;
                var unit = prefab.GetComponent<GroundVehicle>();
                var sam = prefab.GetComponentsInChildren<Turret>(true).Single();
                var samPitch = Read<Transform>(sam, "elevationTransform");
                if (!samPitch) samPitch = Read<WeaponStation[]>(sam, "weaponStations")[0].Weapons[0].transform;
                var oldArt = sam.GetComponentsInChildren<MeshFilter>(true)
                    .First(m => m.sharedMesh && m.sharedMesh.name == hullMesh);
                var renderer = oldArt.GetComponent<MeshRenderer>();
                var materials = MakeMaterials(renderer.sharedMaterial);
                if (NativeSamSkin.Apply(oldArt, linebreaker, model.panelCut))
                    instance.Logger.LogInfo($"SAM_NATIVE_SKIN {key} {oldArt.sharedMesh.GetIndexCount(0) / 3} triangles");
                var mount = Child("35mm turret traverse", sam.transform, Vector(model.mount));
                var gun = Instantiate(source, mount, false);
                gun.name = "35mm cannon elevation";
                gun.transform.localPosition = Vector(model.pitch);
                gun.transform.localRotation = Quaternion.identity;
                gun.transform.localScale = Vector3.one;
                gun.attachedUnit = unit;
                Set(gun, "velocityInherit", unit.GetComponent<Rigidbody>());
                Set(gun, "startLoaded", true);
                gun.ammo = Read<int>(gun, "magazineCapacity");

                var muzzle = Child("35mm muzzle", gun.transform, Vector(model.muzzle));
                var effects = Read<ParticleSystem[]>(gun, "muzzleParticles").Where(p => p).Select(p =>
                {
                    var effect = Instantiate(p, muzzle, false);
                    effect.transform.localPosition = Vector3.zero;
                    return effect;
                }).ToArray();
                foreach (var sourceRenderer in gun.GetComponentsInChildren<MeshRenderer>(true))
                    sourceRenderer.forceRenderingOff = true;
                Set(gun, "muzzles", new[] { muzzle });
                Set(gun, "muzzleParticles", effects);

                var cannon = mount.gameObject.AddComponent<Turret>();
                Set(cannon, "attachedUnit", unit);
                Set(cannon, "targetDetectors", new List<TargetDetector>(Read<List<TargetDetector>>(sam, "targetDetectors")));
                Set(cannon, "criticalParts", Read<UnitPart[]>(sam, "criticalParts").Where(p => p).ToArray());
                Set(cannon, "firingCones", Array.Empty<FiringCone>());
                Set(cannon, "aimSolver", new AimSolver());
                Set(cannon, "traverseRate", 80f);
                Set(cannon, "traverseRange", linebreaker ? 360f : .01f);
                Set(cannon, "elevationRate", 64f);
                Set(cannon, "minElevation", linebreaker ? 0f : -5f);
                Set(cannon, "maxElevation", linebreaker ? 75f : 80f);
                Set(cannon, "elevationTransform", gun.transform);
                Set(cannon, "aimSafetyWeapon", gun);
                Set(cannon, "weaponStations", new[] { new WeaponStation(unit, false, false, false, false)
                {
                    Weapons = new List<Weapon> { gun }, WeaponInfo = gun.info
                }});

                foreach (Part part in model.parts)
                {
                    if (part.kind == "stock")
                        throw new InvalidDataException("The SAM geometry contains an embedded native panel");
                    AddMesh(part, part.kind == "tower" ? mount : part.kind == "pitch" ? gun.transform : sam.transform, materials);
                }
                foreach (Link link in model.links)
                {
                    var anchor = Child("Link anchor", sam.transform, Vector(link.start));
                    var end = Child("Breech hinge", gun.transform, Vector(link.end));
                    var tube = AddMesh(link.cylinder, anchor, materials);
                    var rod = AddMesh(link.rod, tube, materials);
                    anchor.gameObject.AddComponent<SamBreechLink>().Configure(tube, rod, end);
                }
                if (linebreaker)
                    sam.gameObject.AddComponent<SamTraverseInterlock>().Configure(sam, samPitch, cannon);

                var definition = Instantiate(donor);
                definition.name = definition.jsonKey = key;
                definition.unitName = unit.unitName = definition.code = label;
                definition.description = "Native IRM-S2 battery with an additional 35 mm autocannon.";
                definition.unitPrefab = prefab;
                unit.definition = definition;
                prefab.GetComponent<NetworkIdentity>().PrefabHash = hash;
                ((INetworkDefinition)definition).LookupIndex = encyclopedia.IndexLookup.Count;
                encyclopedia.IndexLookup.Add(definition);
                encyclopedia.vehicles.Add(definition);
                Encyclopedia.Lookup.Add(key, definition);
                prefab.SetActive(true);
                instance.Logger.LogInfo("SAM_CANNON_REGISTERED " + key);
            }
            catch (Exception error)
            {
                DestroyImmediate(holder);
                instance.Logger.LogError($"SAM_CANNON_REGISTRATION_FAILED {key} {error}");
            }
        }

        static Dictionary<string, Material> MakeMaterials(Material native)
        {
            var steel = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var dark = new Material(steel);
            var optic = new Material(steel);
            var liner = new Material(native);
            steel.color = new Color(.25f, .27f, .26f);
            dark.color = new Color(.12f, .11f, .09f);
            optic.color = new Color(.17f, .37f, .40f);
            if (liner.HasProperty("_BaseColor")) liner.color *= new Color(.72f,.69f,.65f,1);
            return new Dictionary<string, Material>
            { ["native"] = native, ["liner"] = liner, ["steel"] = steel, ["dark"] = dark, ["optic"] = optic };
        }

        static Transform Child(string name, Transform parent, Vector3 position)
        {
            var obj = new GameObject(name) { layer = parent.gameObject.layer };
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            return obj.transform;
        }

        static Transform AddMesh(Part source, Transform parent, Dictionary<string, Material> materials)
        {
            var art = Child(source.name, parent, Vector3.zero);
            art.gameObject.AddComponent<MeshFilter>().sharedMesh = Mesh(source);
            art.gameObject.AddComponent<MeshRenderer>().sharedMaterial = materials[source.material];
            return art;
        }

        static Mesh Mesh(Part part)
        {
            var mesh = new Mesh { name = part.name, vertices = Vectors(part.vertices), normals = Vectors(part.normals) };
            var uv = new Vector2[part.uv.Length/2];
            for (int i=0; i<uv.Length; i++) uv[i] = new Vector2(part.uv[i*2], part.uv[i*2+1]);
            mesh.uv = uv;
            mesh.triangles = part.triangles;
            mesh.RecalculateTangents();
            return mesh;
        }

        static Vector3 Vector(float[] data, int i = 0) => new Vector3(data[i], data[i+1], data[i+2]);
        static Vector3[] Vectors(float[] data)
        {
            var vertices = new Vector3[data.Length/3];
            for (int i=0; i<vertices.Length; i++) vertices[i] = Vector(data,i*3);
            return vertices;
        }
    }

    public sealed class SamBreechLink : MonoBehaviour
    {
        [SerializeField] Transform cylinder, rod, hinge;
        public void Configure(Transform sleeve, Transform slidingRod, Transform end)
        {
            cylinder = sleeve; rod = slidingRod; hinge = end;
        }
        void LateUpdate()
        {
            var offset = hinge.position - transform.position;
            cylinder.rotation = Quaternion.LookRotation(-offset, transform.up);
            rod.localPosition = new Vector3(0,0,-.086f);
            rod.localScale = new Vector3(1,1,Mathf.Max(.001f, offset.magnitude-.086f));
        }
    }

    public sealed class SamTraverseInterlock : MonoBehaviour
    {
        const float LaunchSector = 25f;
        const float ClearAt = 10f;
        static readonly AccessTools.FieldRef<Turret,float> Range = AccessTools.FieldRefAccess<Turret,float>("traverseRange");
        static readonly AccessTools.FieldRef<Turret,float> Azimuth = AccessTools.FieldRefAccess<Turret,float>("traverseAngle");
        static readonly AccessTools.FieldRef<Turret,float> Elevation = AccessTools.FieldRefAccess<Turret,float>("elevationAngle");
        [SerializeField] Turret sam, cannon;
        [SerializeField] Transform launcher;

        bool WantsLaunch
        {
            get
            {
                var target = sam.GetTarget();
                return target && !target.disabled && sam.GetWeapon().GetAmmoTotal() > 0;
            }
        }
        float CannonAngle => Mathf.DeltaAngle(0f, cannon.transform.localEulerAngles.y);
        public bool Ready => !WantsLaunch || Mathf.Abs(CannonAngle) <= LaunchSector;

        public void Configure(Turret stock, Transform pitch, Turret upper)
        {
            sam = stock; launcher = pitch; cannon = upper;
        }

        void FixedUpdate()
        {
            var owner = sam.GetAttachedUnit();
            if (!owner || owner.disabled) return;
            bool engaged = WantsLaunch;
            float pitch = Mathf.DeltaAngle(0f, launcher.localEulerAngles.x);
            if (!engaged && Mathf.Abs(pitch) > .1f)
            {
                pitch = Mathf.MoveTowards(pitch, 0f, 40f * Time.fixedDeltaTime);
                launcher.localRotation = Quaternion.Euler(pitch,0,0);
                Elevation(sam) = pitch;
            }
            bool restricted = engaged || Mathf.Abs(pitch) > ClearAt;
            float angle = CannonAngle;
            if (restricted && Mathf.Abs(angle) > LaunchSector)
            {
                // Park independently of the cannon's target and keep the native angle in sync.
                cannon.transform.localRotation = Quaternion.Euler(0, Mathf.MoveTowards(angle, 0f, 80f*Time.fixedDeltaTime), 0);
                Azimuth(cannon) = CannonAngle;
            }
            Range(cannon) = restricted ? LaunchSector : 360f;
        }
    }
}
