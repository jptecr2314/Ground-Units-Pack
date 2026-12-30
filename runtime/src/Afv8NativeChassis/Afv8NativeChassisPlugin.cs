using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace JpT.Mods.NuclearOption.Assets
{
    [BepInPlugin(Id, "Ground Units Pack native AFV8 chassis", "0.1.0")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class Afv8NativeChassisPlugin : BaseUnityPlugin
    {
        public const string Id = "br.jpt.mods.nuclearoption.groundunits.nativechassis";
        const string Marker = "JP_GROUND_UNITS_AFV8_DECK_BINDING";
        static readonly string[] assemblyTypes = {
            "JpT.Mods.NuclearOption.Glcm75.Glcm75Assembly",
            "JpT.Mods.NuclearOption.Mrls.MrlsAssembly",
            "JpT.Mods.NuclearOption.MrlsLr.LrAssembly"
        };
        static Afv8NativeChassisPlugin instance;
        static Mesh deck;
        Harmony harmony;

        void Awake()
        {
            instance = this;
            harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix: new HarmonyMethod(typeof(Afv8NativeChassisPlugin), nameof(InstallDeck)) { priority = Priority.First });
        }

        void OnDestroy()
        {
            harmony?.UnpatchSelf();
            if (instance == this) instance = null;
        }

        static bool IsMarker(Mesh mesh) => mesh && mesh.name == Marker && mesh.vertexCount == 0;

        static void InstallDeck()
        {
            var filters = Resources.FindObjectsOfTypeAll<MeshFilter>().Where(r => IsMarker(r.sharedMesh)).ToArray();
            var mountFields = new List<(UnityEngine.Object Assembly, FieldInfo Field)>();
            foreach (var name in assemblyTypes)
            {
                var type = AccessTools.TypeByName(name);
                if (type == null) continue;
                var field = AccessTools.Field(type, "chassisMesh");
                foreach (var prefab in Resources.FindObjectsOfTypeAll(type))
                    if (IsMarker((Mesh)field.GetValue(prefab))) mountFields.Add((prefab, field));
            }
            if (filters.Length == 0 && mountFields.Count == 0) return;

            // Dedicated builds strip render meshes. Only a rendering client needs
            // a specific vertex layout for the deck edits. Colliders are separate.
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                var apc = Encyclopedia.Lookup["AFV8_APC"].unitPrefab;
                var shell = apc.GetComponent<MeshFilter>();
                if (shell && shell.sharedMesh)
                {
                    foreach (var filter in filters) filter.sharedMesh = shell.sharedMesh;
                    foreach (var (assembly, field) in mountFields) field.SetValue(assembly, shell.sharedMesh);
                }
                instance.Logger.LogInfo("AFV8 headless registration using native collision geometry.");
                return;
            }

            var donor = Resources.FindObjectsOfTypeAll<Mesh>()
                .SingleOrDefault(mesh => mesh.name == "AFV8_chassis" && mesh.vertexCount == 2356);
            if (!donor) throw new InvalidOperationException("The installed AFV8 chassis could not be resolved");
            if (!deck) deck = NativeAfv8Deck.Create(donor);
            foreach (var filter in filters) filter.sharedMesh = deck;
            foreach (var (assembly, field) in mountFields) field.SetValue(assembly, deck);
            instance.Logger.LogInfo($"AFV8_NATIVE_DECK_BOUND filters={filters.Length} mounts={mountFields.Count} donor={donor.name} " +
                                    $"triangles={deck.GetIndexCount(0)/3} headless=False");
        }
    }
}
