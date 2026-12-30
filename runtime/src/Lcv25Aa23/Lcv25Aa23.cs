using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Mirage;
using UnityEngine;
using UnityEngine.Rendering;

namespace JpT.Mods.NuclearOption.Lcv25Aa23
{
    [BepInPlugin(Id, "LCV-25 AA 23 mm", Version)]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class Lcv25Aa23 : BaseUnityPlugin
    {
        public const string Id = "br.jpt.mods.nuclearoption.lcv25aa23";
        public const string Version = "0.1.3";
        public const string Key = "jp_lcv25_aa23";
        public static string RegistrationError { get; private set; }
        static Lcv25Aa23 instance;
        Harmony harmony;

        void Awake()
        {
            instance = this;
            harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix: new HarmonyMethod(typeof(Lcv25Aa23), nameof(Register)) { priority = Priority.Last });
        }

        void OnDestroy() => harmony?.UnpatchSelf();

        static T Read<T>(object target, string field)
            => (T)AccessTools.Field(target.GetType(), field).GetValue(target);

        static void Set(object target, string field, object value)
            => AccessTools.Field(target.GetType(), field).SetValue(target, value);

        static void Register(Encyclopedia __0)
        {
            if (Encyclopedia.Lookup == null || Encyclopedia.Lookup.ContainsKey(Key)) return;
            GameObject holder = null;
            try
            {
                var chassis = __0.vehicles.Single(d => d.jsonKey == "LightTruck1_AA");
                var site = __0.buildings.Single(d => d.jsonKey == "Emplacement1_23mm");
                holder = new GameObject("LCV-25 AA 23 mm templates");
                holder.SetActive(false);
                DontDestroyOnLoad(holder);
                var definition = Build(chassis, site.unitPrefab.GetComponentInChildren<Turret>(true), holder.transform);
                ((INetworkDefinition)definition).LookupIndex = __0.IndexLookup.Count;
                __0.IndexLookup.Add(definition);
                Encyclopedia.Lookup.Add(Key, definition);
                __0.vehicles.Add(definition);
                RegistrationError = null;
                instance.Logger.LogInfo("Registered " + definition.unitName);
            }
            catch (Exception error)
            {
                if (holder) DestroyImmediate(holder);
                RegistrationError = error.ToString();
                instance.Logger.LogError(error);
            }
        }

        static VehicleDefinition Build(VehicleDefinition chassis, Turret source, Transform holder)
        {
            var prefab = Instantiate(chassis.unitPrefab, holder, false);
            prefab.name = Key;
            var unit = prefab.GetComponent<GroundVehicle>();
            var body = prefab.GetComponent<Rigidbody>();
            var oldTurret = prefab.GetComponentInChildren<Turret>(true);
            var fixedBed = new GameObject("LCV-25 bed adapter");
            fixedBed.transform.SetParent(prefab.transform, false);
            var yawPosition = AddAdapter(fixedBed.transform, prefab.GetComponent<MeshRenderer>().sharedMaterial);
            var turret = Instantiate(source, fixedBed.transform, false);
            turret.name = "Native 23 mm traverse";
            turret.transform.localPosition = yawPosition;
            turret.gameObject.layer = prefab.layer;
            TrimStockMesh(turret.transform.Find("crew").GetComponent<MeshFilter>(), "23 mm gunner", 11313, 6509,
                point => point.x > 0f);
            TrimStockMesh(turret.GetComponent<MeshFilter>(), "23 mm traverse without held box", 1181, 860,
                point => point.x > .5304f && point.x < .752f &&
                    point.y > .525f && point.y < 1.079f && point.z > -.3255f && point.z < .067f);
            var gun = turret.GetComponentInChildren<Gun>(true);
            var oldPart = oldTurret.GetComponent<UnitPart>();
            var part = turret.gameObject.AddComponent<UnitPart>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(oldPart), part);
            part.parentUnit = unit;
            Set(part, "rb", body);
            var box = turret.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f,.23f,0f);
            box.size = new Vector3(.72f,.48f,.72f);

            // The emplacement's optical scanner is a sibling of its traverse.
            var detectorSource = Read<List<TargetDetector>>(source, "targetDetectors").Single();
            var detector = Instantiate(detectorSource, fixedBed.transform, false);
            detector.name = "Native 23 mm optics";
            detector.transform.localPosition = yawPosition + detectorSource.transform.localPosition - source.transform.localPosition;
            Set(detector, "attachedUnit", unit);
            Set(detector, "part", part);
            Set(turret, "targetDetectors", new List<TargetDetector>{detector});
            Set(turret, "attachedUnit", unit);
            Set(turret, "criticalParts", new[]{part});
            // The fixed emplacement clears the truck cab across the traverse from +5 degrees.
            Set(turret, "minElevation", 5f);
            gun.attachedUnit = unit;
            Set(gun, "velocityInherit", body);
            Set(turret, "weaponStations", new[] {
                new WeaponStation(unit,false,false,false,false) {
                    WeaponInfo=gun.info, Weapons=new List<Weapon>{gun}, Turrets=new List<Turret>(),
                }
            });
            var elevation = Read<Transform>(turret,"elevationTransform");
            // Start with both barrels above the cab.
            elevation.localRotation = Quaternion.Euler(-22f,0f,0f);
            DestroyImmediate(oldTurret.gameObject);
            foreach (var setter in prefab.GetComponentsInChildren<SetGlobalParticles>(true))
                Set(setter,"systems",Read<List<ParticleSystem>>(setter,"systems").Where(p=>p).ToList());
            if (prefab.GetComponentsInChildren<Weapon>(true).Single()!=gun ||
                prefab.GetComponentsInChildren<Turret>(true).Single()!=turret)
                throw new InvalidDataException("Expected a single 23 mm station");

            var def = Instantiate(chassis);
            def.name = def.jsonKey = Key;
            def.code = "LCV-25 AA 23";
            def.unitName = unit.unitName = "LCV-25 AA 23 mm";
            def.description = "LCV-25 with the native twin 23 mm emplacement on a rear bed platform.";
            def.unitPrefab = prefab;
            unit.definition = def;
            prefab.GetComponent<NetworkIdentity>().PrefabHash = 0x6A250023;
            prefab.SetActive(true);
            return def;
        }

        static Vector3 Vector(BinaryReader stream)
            => new Vector3(stream.ReadSingle(), stream.ReadSingle(), stream.ReadSingle());

        // Keep the game's vertex streams, shading and UVs. Change only the visible triangles on the clone.
        static void TrimStockMesh(MeshFilter target, string label, int vertexCount, int keptFaces,
            Func<Vector3, bool> remove)
        {
            // A dedicated server has no visible mesh to trim and no GPU buffers to read.
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            var stock = target.sharedMesh;
            if (!stock || stock.vertexCount != vertexCount || stock.subMeshCount != 1 ||
                stock.GetTopology(0) != MeshTopology.Triangles)
                throw new InvalidDataException("Incompatible stock mesh for " + label);

            var mesh = ReadableCopy(stock);
            var vertices = mesh.vertices;
            var indices = mesh.GetTriangles(0);
            var retained = new List<int>(keptFaces * 3);
            var bounds = new Bounds();
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = vertices[indices[i]];
                var b = vertices[indices[i+1]];
                var c = vertices[indices[i+2]];
                if (Vector3.Cross(b - a, c - a).sqrMagnitude == 0f || (remove(a) && remove(b) && remove(c)))
                    continue;
                if (retained.Count == 0) bounds = new Bounds(a, Vector3.zero);
                bounds.Encapsulate(a);
                bounds.Encapsulate(b);
                bounds.Encapsulate(c);
                retained.Add(indices[i]);
                retained.Add(indices[i+1]);
                retained.Add(indices[i+2]);
            }
            if (retained.Count != keptFaces * 3)
            {
                Destroy(mesh);
                throw new InvalidDataException($"Unexpected mesh cut for {label}: {retained.Count / 3} triangles");
            }

            mesh.name = label;
            mesh.SetTriangles(retained, 0, false);
            mesh.bounds = bounds;
            target.sharedMesh = mesh;
        }

        static Mesh ReadableCopy(Mesh stock)
        {
            if (stock.isReadable) return Instantiate(stock);
            if (!SystemInfo.supportsAsyncGPUReadback)
                throw new InvalidDataException("Graphics device cannot read the stock mesh: " + stock.name);

            var mesh = new Mesh { indexFormat = stock.indexFormat, bounds = stock.bounds };
            try
            {
                mesh.SetVertexBufferParams(stock.vertexCount, stock.GetVertexAttributes());
                for (int stream = 0; stream < stock.vertexBufferCount; stream++)
                {
                    using var buffer = stock.GetVertexBuffer(stream);
                    var data = ReadBuffer(buffer);
                    mesh.SetVertexBufferData(data, 0, 0, data.Length, stream);
                }
                using (var buffer = stock.GetIndexBuffer())
                {
                    var data = ReadBuffer(buffer);
                    int indexSize = stock.indexFormat == IndexFormat.UInt16 ? 2 : 4;
                    mesh.SetIndexBufferParams(data.Length / indexSize, stock.indexFormat);
                    mesh.SetIndexBufferData(data, 0, 0, data.Length);
                }
                mesh.subMeshCount = 1;
                mesh.SetSubMesh(0, stock.GetSubMesh(0), MeshUpdateFlags.DontRecalculateBounds);
                return mesh;
            }
            catch
            {
                Destroy(mesh);
                throw;
            }
        }

        static byte[] ReadBuffer(GraphicsBuffer buffer)
        {
            var request = AsyncGPUReadback.Request(buffer);
            request.WaitForCompletion();
            if (request.hasError) throw new IOException("Could not read the stock graphics buffer");
            return request.GetData<byte>().ToArray();
        }

        static Vector3 AddAdapter(Transform parent, Material source)
        {
            var paint = new Material(source) { name = "LCV-25 bed adapter olive" };
            foreach(var slot in new[]{"_BaseMap","_MainTex","_BumpMap","_MetallicGlossMap","_OcclusionMap"})
                paint.SetTexture(slot,null);
            foreach(var keyword in new[]{"_NORMALMAP","_METALLICSPECGLOSSMAP","_OCCLUSIONMAP"})
                paint.DisableKeyword(keyword);
            paint.SetColor("_BaseColor",new Color(.102f,.113f,.096f));
            paint.SetFloat("_Metallic",.22f);
            paint.SetFloat("_Smoothness",.38f);
            var steel = new Material(paint) { name="LCV-25 bed adapter steel" };
            steel.SetColor("_BaseColor",new Color(.073f,.075f,.067f));
            steel.SetFloat("_Metallic",.62f);
            steel.SetFloat("_Smoothness",.57f);
            using (var stream = new BinaryReader(typeof(Lcv25Aa23).Assembly.GetManifestResourceStream("BedAdapter")))
            {
                var yawPosition = Vector(stream);
                var pieces = stream.ReadInt32();
                for (int i=0;i<pieces;i++)
                {
                    bool hardware = stream.ReadInt32()!=0;
                    int count = stream.ReadInt32();
                    var verts = new Vector3[count];
                    var normals = new Vector3[count];
                    for (int j=0;j<count;j++)
                    {
                        verts[j]=Vector(stream);
                        normals[j]=Vector(stream);
                    }
                    var mesh = new Mesh { name="LCV-25 bed fitting "+i, vertices=verts, normals=normals,
                        triangles=Enumerable.Range(0,count).ToArray() };
                    var go = new GameObject(mesh.name);
                    go.transform.SetParent(parent,false);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial=hardware?steel:paint;
                }
                if(stream.BaseStream.Position!=stream.BaseStream.Length)
                    throw new InvalidDataException("Unexpected bed adapter data");
                return yawPosition;
            }
        }
    }
}
