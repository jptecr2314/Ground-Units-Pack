using System.Collections.Generic;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine;
namespace Japensou.NuclearOption.Afv8Pack {
 [BepInPlugin("br.japensou.nuclearoption.afv8","AFV8","0.1.2")]
 [BepInDependency("com.nikkorap.blueprinter")]
 public sealed class PackPlugin:BaseUnityPlugin {
  Harmony patch;
  void Awake(){patch=new Harmony("br.japensou.nuclearoption.afv8");ParkedVehicleAvoidance.Install(patch);patch.Patch(AccessTools.Method(typeof(SetGlobalParticles),"Start"),prefix:new HarmonyMethod(typeof(PackPlugin),nameof(PrepareParticles)));}
  static void PrepareParticles(SetGlobalParticles __instance){
   var owner=__instance.GetComponentInParent<Unit>();if(!owner || !owner.definition || !new[]{"JP_AFV8_NL98","JP_AFV8_SPG127","afv8_glcm75"}.Contains(owner.definition.jsonKey))return;
   var field=AccessTools.Field(typeof(SetGlobalParticles),"systems");var list=(List<ParticleSystem>)field.GetValue(__instance);if(list!=null && list.Any(x=>!x))field.SetValue(__instance,list.Where(x=>x).ToList());
  }
  void OnDestroy(){patch?.UnpatchSelf();ParkedVehicleAvoidance.Shutdown();}
 }
}
