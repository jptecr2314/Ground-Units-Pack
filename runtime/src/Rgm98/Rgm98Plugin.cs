using System;
using System.Collections.Generic;
using BepInEx;
using Blueprinter;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace JpT.Mods.NuclearOption.Rgm98
{
    [BepInPlugin(PluginId, "RGM-98", "0.3.0")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class Rgm98Plugin : BaseUnityPlugin
    {
        public const string PluginId = "br.jpt.mods.nuclearoption.rgm98";
        public const string MissileKey = "JP_RGM98";
        private const string DisplayName = "RGM-98";
        private const int PrefabHash = 0x49699841;
        private const float MinimumRange = 1500f;
        private const float MaximumRange = 30000f;
        private const float MotorSpeedLimit = 1100f;
        private const float BlastYield = 45f;
        private const float PierceDamage = 650f;
        private const float ArmorTierEffectiveness = 4.5f;

        private static Rgm98Plugin instance;
        private Harmony harmony;
        private GameObject templates;

        private void Awake()
        {
            instance = this;
            var loader = AccessTools.TypeByName("Blueprinter.Ops.EncyclopediaLoader");
            var load = AccessTools.Method(loader, "Load");
            harmony = new Harmony(PluginId);
            harmony.Patch(load, postfix: new HarmonyMethod(typeof(Rgm98Plugin), nameof(OnCatalogLoaded))
            {
                priority = Priority.Last
            });
        }

        private static void OnCatalogLoaded(Encyclopedia __0, IReadOnlyList<LoadedBundle> __1)
        {
            try
            {
                instance.Register(__0, __1);
            }
            catch (Exception error)
            {
                instance.Logger.LogError(error);
            }
        }

        private void Register(Encyclopedia catalog, IReadOnlyList<LoadedBundle> bundles)
        {
            if (Encyclopedia.Lookup.TryGetValue(MissileKey, out var registered) &&
                catalog.missiles.Contains(registered as MissileDefinition))
                return;

            var nl98 = (MissileDefinition)Encyclopedia.Lookup["ARH1"];
            var agm68 = (MissileDefinition)Encyclopedia.Lookup["AGM_heavy"];
            var opticalDonor = agm68.unitPrefab.GetComponent<OpticalSeeker>();
            if (!opticalDonor)
                throw new InvalidOperationException("The game catalog has no AGM-68 optical seeker.");

            if (!templates)
            {
                templates = new GameObject("RGM-98 templates");
                templates.SetActive(false);
                DontDestroyOnLoad(templates);
            }

            var prefab = Instantiate(nl98.unitPrefab, templates.transform, false);
            prefab.name = MissileKey;
            var missile = prefab.GetComponent<Missile>();
            var radar = prefab.GetComponent<ARHSeeker>();
            var identity = prefab.GetComponent<NetworkIdentity>();
            if (!missile || !radar || !identity)
            {
                Destroy(prefab);
                throw new InvalidOperationException("Unexpected NL-98 catalog prefab.");
            }

            // Awake resolves the only MissileSeeker on the cloned prefab.
            DestroyImmediate(radar);
            var optical = prefab.AddComponent<OpticalSeeker>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(opticalDonor), optical);
            AccessTools.Field(typeof(MissileSeeker), "missile").SetValue(optical, missile);

            var definition = Instantiate(nl98);
            definition.name = definition.jsonKey = MissileKey;
            definition.code = definition.unitName = DisplayName;
            definition.description = "Surface-attack variant of the NL-98 with optical guidance.";
            definition.unitPrefab = prefab;
            var info = Instantiate(missile.GetWeaponInfo());
            info.name = MissileKey + "_info";
            info.weaponName = info.shortName = DisplayName;
            info.description = definition.description;
            info.weaponPrefab = prefab;
            var groundInfo = agm68.unitPrefab.GetComponent<Missile>().GetWeaponInfo();

            var requirements = groundInfo.targetRequirements;
            requirements.minRange = MinimumRange;
            requirements.maxRange = MaximumRange;
            info.targetRequirements = requirements;
            info.maxSpeed = MotorSpeedLimit;
            info.blastDamage = BlastYield;
            info.pierceDamage = PierceDamage;
            info.armorTierEffectiveness = ArmorTierEffectiveness;
            AccessTools.Field(typeof(Missile), "blastYield").SetValue(missile, BlastYield);
            AccessTools.Field(typeof(Missile), "pierceDamage").SetValue(missile, PierceDamage);

            var stages = (Array)AccessTools.Field(typeof(Missile), "motors").GetValue(missile);
            var speed = AccessTools.Field(stages.GetType().GetElementType(), "topSpeed");
            foreach (var stage in stages)
                speed.SetValue(stage, MotorSpeedLimit);
            var role = groundInfo.effectiveness;
            role.antiAir = 0;
            role.antiMissile = 0;
            info.effectiveness = definition.roleIdentity = role;
            AccessTools.Field(typeof(Missile), "info").SetValue(missile, info);
            AccessTools.Field(typeof(Missile), "seekerMode").SetValue(
                missile, AccessTools.Field(typeof(Missile), "seekerMode")
                    .GetValue(agm68.unitPrefab.GetComponent<Missile>()));
            missile.definition = definition;
            missile.unitName = DisplayName;
            identity.PrefabHash = PrefabHash;
            // Only the client needs the reshaped nose, paint and optic mesh.
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                Rgm98Visual.Apply(prefab, bundles);
            prefab.SetActive(true);

            ((INetworkDefinition)definition).LookupIndex = catalog.IndexLookup.Count;
            catalog.IndexLookup.Add(definition);
            catalog.missiles.Add(definition);
            Encyclopedia.Lookup.Add(MissileKey, definition);
            Logger.LogInfo("Registered RGM-98 as a separate missile definition.");
        }

        private void OnDestroy() => harmony?.UnpatchSelf();
    }
}


