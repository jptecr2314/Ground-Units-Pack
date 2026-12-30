using System;
using System.Linq;
using BepInEx;
using HarmonyLib;
using JpT.Mods.NuclearOption.Nl98;
using JpT.Mods.NuclearOption.Rgm98;
using Mirage;
using UnityEngine;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    [BepInPlugin(Id, "Ground Units Pack integration", "0.1.0")]
    [BepInDependency("com.nikkorap.blueprinter")]
    [BepInDependency("br.jpt.mods.nuclearoption.afv8nl98")]
    [BepInDependency(Rgm98Plugin.PluginId)]
    public sealed class Afv8Rgm98 : BaseUnityPlugin
    {
        public const string Id = "br.jpt.mods.nuclearoption.groundunits.rgm98";
        public const string VehicleKey = "jp_afv8_rgm98";
        const string DonorKey = "JP_AFV8_NL98";
        static Afv8Rgm98 instance;
        Harmony harmony;
        public static string RegistrationError { get; private set; }

        void Awake()
        {
            instance = this;
            harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix: new HarmonyMethod(typeof(Afv8Rgm98),nameof(Loaded)) {
                    priority = Priority.Last, after = new[]{Rgm98Plugin.PluginId}
                });
        }

        void OnDestroy() => harmony?.UnpatchSelf();

        static void Loaded(Encyclopedia __0)
        {
            if(Encyclopedia.Lookup==null || Encyclopedia.Lookup.ContainsKey(VehicleKey))return;
            GameObject templates=null;
            try
            {
                var donor=(VehicleDefinition)Encyclopedia.Lookup[DonorKey];
                var missile=(MissileDefinition)Encyclopedia.Lookup[Rgm98Plugin.MissileKey];
                templates=new GameObject("AFV8 RGM-98 templates");
                templates.SetActive(false);
                DontDestroyOnLoad(templates);
                var prefab=Instantiate(donor.unitPrefab,templates.transform,false);
                prefab.name=VehicleKey;
                var unit=prefab.GetComponent<GroundVehicle>();
                var launcher=prefab.GetComponentInChildren<Nl98Launcher>(true);
                var sourceFins=launcher.missile.unitPrefab.GetComponent<Nl98FinDeploy>();
                if(launcher.hatches.Length!=8 || launcher.storedPositions.Length!=8 ||
                    launcher.selfDefense.Length!=2 || !sourceFins || sourceFins.hinges.Length!=4)
                    throw new InvalidOperationException("The installed MLRADS does not have the expected launcher and fin rig.");
                var info=missile.unitPrefab.GetComponent<Missile>().GetWeaponInfo();
                launcher.missile=missile;
                launcher.info=info;
                var turret=launcher.GetComponentInParent<Turret>(true);
                var stations=(WeaponStation[])AccessTools.Field(typeof(Turret),"weaponStations").GetValue(turret);
                stations.Single(s=>s.Weapons.Contains(launcher)).WeaponInfo=info;
                foreach(var station in unit.weaponStations.Where(s=>s.Weapons.Contains(launcher)))
                    station.WeaponInfo=info;
                var definition=Instantiate(donor);
                definition.name=definition.jsonKey=VehicleKey;
                definition.code="AFV8 RGM-98";
                definition.unitName=unit.unitName="AFV8 RGM-98";
                definition.description="AFV8 surface-attack variant with eight RGM-98 missiles and native MLRADS launcher hardware.";
                definition.roleIdentity=missile.roleIdentity;
                definition.unitPrefab=prefab;
                unit.definition=definition;
                prefab.GetComponent<NetworkIdentity>().PrefabHash=0x6A089841;
                launcher.previewPrefab=AdaptFoldedVisual(missile,sourceFins,templates.transform);

                ((INetworkDefinition)definition).LookupIndex=__0.IndexLookup.Count;
                __0.IndexLookup.Add(definition);
                __0.vehicles.Add(definition);
                Encyclopedia.Lookup.Add(VehicleKey,definition);
                prefab.SetActive(true);
                RegistrationError=null;
                instance.Logger.LogInfo("Registered AFV8 RGM-98 alongside the original MLRADS.");
            }
            catch(Exception error)
            {
                if(templates)DestroyImmediate(templates);
                RegistrationError=error.ToString();
                instance.Logger.LogError(error);
            }
        }

        static GameObject AdaptFoldedVisual(MissileDefinition missile,Nl98FinDeploy source,Transform templates)
        {
            var root=missile.unitPrefab.transform;
            var oldBody=root.GetComponent<MeshRenderer>();
            var optic=root.Find("RGM-98 optic");
            var preview=new GameObject("RGM-98 folded preview");
            preview.transform.SetParent(templates,false);
            var roll=Instantiate(source.axialRoll,preview.transform,false);
            // Keep the launcher preview and fin hierarchy on both peers. Only the client has an optic.
            bool render=SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
            if(render)
            {
                var body=roll.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name.Contains("body and fixed strakes"));
                body.sharedMesh=Rgm98Visual.ShapeNose(body.sharedMesh);
                foreach(var renderer in roll.GetComponentsInChildren<MeshRenderer>(true))
                    renderer.sharedMaterial=oldBody.sharedMaterial;
                Instantiate(optic,roll,false);
            }
            var activeRoll=Instantiate(roll,root,false);
            var activeHinges=source.hinges.Select(hinge=>activeRoll.GetComponentsInChildren<Transform>(true)
                .Single(t=>t.name==hinge.name)).ToArray();
            // The missile template is active below an inactive holder, so OnEnable runs only on spawn.
            var deployed=root.gameObject.AddComponent<Nl98FinDeploy>();
            deployed.hinges=activeHinges;
            deployed.axialRoll=activeRoll;
            deployed.clearDistance=source.clearDistance;
            deployed.openingDistance=source.openingDistance;
            oldBody.enabled=false;
            if(render)optic.gameObject.SetActive(false);
            return preview;
        }
    }
}
