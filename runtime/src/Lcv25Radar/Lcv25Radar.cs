using System;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace JpT.Mods.NuclearOption.Lcv25RadarMod
{
    [BepInPlugin(Id, "LCV-25 Radar", Version)]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class Lcv25Radar : BaseUnityPlugin
    {
        public const string Id = "br.jpt.mods.nuclearoption.lcv25radar";
        public const string Key = "jp_lcv25_radar";
        public const string Version = "0.1.1";
        static Lcv25Radar instance;
        Harmony harmony;
        public static string RegistrationError { get; private set; }

        void Awake()
        {
            instance = this;
            harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix: new HarmonyMethod(typeof(Lcv25Radar), nameof(Register)) { priority = Priority.Last });
        }

        void OnDestroy() => harmony?.UnpatchSelf();

        internal static void Set(object target,string field,object value)
            => AccessTools.Field(target.GetType(),field).SetValue(target,value);

        internal static T Get<T>(object target,string field)
            => (T)AccessTools.Field(target.GetType(),field).GetValue(target);

        static void Register(Encyclopedia __0)
        {
            if(Encyclopedia.Lookup == null || Encyclopedia.Lookup.ContainsKey(Key))return;
            GameObject holder = null;
            try
            {
                var truck = __0.vehicles.Single(d=>d.jsonKey=="LightTruck1_AA");
                var donor = __0.vehicles.Single(d=>d.jsonKey=="RadarContainer1");
                holder = new GameObject("LCV-25 Radar templates");
                holder.SetActive(false);
                DontDestroyOnLoad(holder);
                var definition = Build(truck,donor,holder.transform);
                ((INetworkDefinition)definition).LookupIndex = __0.IndexLookup.Count;
                __0.IndexLookup.Add(definition);
                Encyclopedia.Lookup.Add(Key,definition);
                __0.vehicles.Add(definition);
                RegistrationError = null;
                instance.Logger.LogInfo("Registered LCV-25 Radar");
            }
            catch(Exception error)
            {
                if(holder)DestroyImmediate(holder);
                RegistrationError = error.ToString();
                instance.Logger.LogError(error);
            }
        }

        static VehicleDefinition Build(VehicleDefinition truck,VehicleDefinition donor,Transform holder)
        {
            var prefab = Instantiate(truck.unitPrefab,holder,false);
            prefab.name = Key;
            var unit = prefab.GetComponent<GroundVehicle>();
            var stockTurret = prefab.GetComponentInChildren<Turret>(true);
            var holderRoot = new GameObject("Rear radar installation");
            holderRoot.transform.SetParent(prefab.transform,false);
            var donorRoot = donor.unitPrefab;
            var donorRadar = donorRoot.GetComponent<Radar>();
            var donorRotor = donorRoot.transform.Find("rotator");

            // Keep the stock atlas and relief on the shortened electronics case.
            var caseObject = new GameObject("Electronics case");
            caseObject.transform.SetParent(holderRoot.transform,false);
            caseObject.transform.localPosition = new Vector3(0f,.37f,-2.04f);
            caseObject.transform.localScale = new Vector3(.87f,.50f,.34f);
            caseObject.AddComponent<MeshFilter>().sharedMesh = donorRoot.GetComponent<MeshFilter>().sharedMesh;
            caseObject.AddComponent<MeshRenderer>().sharedMaterials = donorRoot.GetComponent<MeshRenderer>().sharedMaterials;

            var rotor = Instantiate(donorRotor,holderRoot.transform,false);
            rotor.name = "Radar azimuth";
            const float rotorScale = .66f;
            const float socketFloor = .391f; // Recessed support seat in the stock case mesh.
            const float seatingDepth = .012f;
            rotor.localScale = Vector3.one*rotorScale;
            var sourceSocket = new Vector3(donorRotor.localPosition.x,socketFloor,donorRotor.localPosition.z);
            var socket = holderRoot.transform.InverseTransformPoint(caseObject.transform.TransformPoint(sourceSocket));
            var foot = donorRotor.GetComponent<MeshFilter>().sharedMesh.bounds.min.y*rotorScale;
            rotor.localPosition = socket-Vector3.up*(foot+seatingDepth);
            var antenna = rotor.Find("antenna");
            var part = antenna.GetComponent<UnitPart>();
            part.parentUnit = unit;
            part.mass = 95f;
            part.gameObject.layer = prefab.layer;
            Set(part,"rb",unit.rb);
            var collider = antenna.GetComponent<Collider>();
            collider.enabled = false;
            antenna.localEulerAngles = Vector3.zero;
            var radar = holderRoot.AddComponent<Radar>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(donorRadar),radar);
            radar.SetAttachedUnit(unit);
            radar.RadarParameters = donorRadar.RadarParameters;
            Set(radar,"scanner",antenna);
            Set(radar,"part",part);
            var rotatorField = AccessTools.Field(typeof(TargetDetector),"rotators");
            var rotatorType = rotatorField.FieldType.GetElementType();
            var azimuth = Activator.CreateInstance(rotatorType,true);
            Set(azimuth,"transform",rotor);
            Set(azimuth,"axis",Vector3.up*90f);
            var rotators = Array.CreateInstance(rotatorType,1);
            rotators.SetValue(azimuth,0);
            rotatorField.SetValue(radar,rotators);
            unit.radar = radar;

            var deployField = AccessTools.Field(typeof(GroundVehicle),"deployableParts");
            var deployType = deployField.FieldType.GetElementType();
            var parts = Array.CreateInstance(deployType,1);
            var deploy = Activator.CreateInstance(deployType,true);
            Set(deploy,"transform",antenna);
            Set(deploy,"deployRate",.5f);
            Set(deploy,"angleStowed",Vector3.zero);
            Set(deploy,"angleDeployed",new Vector3(0f,0f,-80f));
            Set(deploy,"positionStowed",antenna.localPosition);
            Set(deploy,"positionDeployed",antenna.localPosition);
            Set(deploy,"radar",radar);
            Set(deploy,"collider",collider);
            parts.SetValue(deploy,0);
            deployField.SetValue(unit,parts);

            var gate = holderRoot.AddComponent<ParkedRadar>();
            gate.Unit = unit;
            gate.Sensor = radar;
            gate.Antenna = antenna;
            Set(unit,"navigateToObjectives",false);
            Set(unit,"holdAtPlayerCommandedDestination",true);
            DestroyImmediate(stockTurret.gameObject);
            foreach(var setter in prefab.GetComponentsInChildren<SetGlobalParticles>(true))
                Set(setter,"systems",Get<System.Collections.Generic.List<ParticleSystem>>(setter,"systems").Where(p=>p).ToList());

            var def = Instantiate(truck);
            def.name = def.jsonKey = Key;
            def.unitName = unit.unitName = "LCV-25 Radar";
            def.code = "LCV-25 R";
            def.description = "Mobile air surveillance. The rear radar unfolds and shares tracks while parked.";
            def.vehicleType = donor.vehicleType;
            def.roleIdentity = donor.roleIdentity;
            def.unitPrefab = prefab;
            unit.definition = def;
            prefab.GetComponent<NetworkIdentity>().PrefabHash = 0x6A250052;
            prefab.SetActive(true);
            return def;
        }
    }

    public sealed class ParkedRadar : MonoBehaviour
    {
        public GroundVehicle Unit;
        public Radar Sensor;
        public Transform Antenna;

        // TargetDetector is destroyed independently of its holder on unit loss.
        // Only accept a replacement installed on this holder by the native unit.
        float nextLookup;
        void Start()
        {
            if (!Sensor) return;
            Sensor.enabled = false;
            Sensor.activated = false;
        }

        void OnDisable()
        {
            if (Sensor) Sensor.activated = false;
        }

        void Update()
        {
            var unit = Unit;
            if (!unit || unit.disabled || !unit.isActiveAndEnabled)
            {
                if (Sensor) Sensor.activated = false;
                return;
            }

            if (!Sensor || !Antenna)
            {
                if (Sensor) Sensor.activated = false;
                if (Time.time < nextLookup) return;
                nextLookup = Time.time + .5f;
                var replacement = unit.radar as Radar;
                if (!replacement || replacement.gameObject != gameObject) return;
                Sensor = replacement;
                Sensor.activated = false;
                Antenna = (Transform)AccessTools.Field(typeof(TargetDetector), "scanner").GetValue(replacement);
                if (!Antenna) return;
            }

            // Deployment owns enabled. Only gate scanning once fully extended.
            bool scanning = false;
            if (unit.NetworknetworkStationary && Sensor.isActiveAndEnabled &&
                Sensor.IsOperational() && Antenna.gameObject.activeInHierarchy)
            {
                float angle = Antenna.localEulerAngles.z;
                scanning = angle > 275f && angle < 285f;
            }
            if (Sensor.activated != scanning) Sensor.activated = scanning;
        }
    }
}
