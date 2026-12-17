using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
namespace Japensou.NuclearOption.Afv8Pack {
 // Feed nearby stationary ground hulls to the native obstacle job. No custom
 // steering, forced positions, world-wide unit scans or per-frame physics casts.
 public static class ParkedVehicleAvoidance {
  static readonly System.Reflection.FieldInfo Obstacles=AccessTools.Field(typeof(GroundVehicle),"obstacles");
  static readonly System.Reflection.MethodInfo Refresh=AccessTools.Method(typeof(GroundVehicle),"UpdateObstacles");
  static readonly Dictionary<GroundVehicle,float> next=new Dictionary<GroundVehicle,float>();
  static readonly List<GridSquare> squares=new List<GridSquare>(9);
  static readonly Dictionary<Transform,int> seen=new Dictionary<Transform,int>();
  public static bool Own(Unit u){if(!u||!u.definition)return false;switch(u.definition.jsonKey){case "JP_AFV8_NL98":case "JP_AFV8_SPG127":case "afv8_glcm75":case "jp_afv8_mrls60":case "jp_afv8_mlrs_lr":case "jp_afv8_gmc":case "jp_afv8_dual30":
   case "jp_afv8_rgm98":
   case "jp_lcv45_mmr_s3":
   case "jp_lcv45_anvil57":
   case "jp_lcv25_aa23":
   case "jp_lcv25_radar":
   case "jp_anvil_twin57":
   case "jp_aerosentry_57_2":
   case "jp_afv8_madgms":
   case "jp_linebreaker_sam_t":
    return true;default:return false;}}
  internal static bool installed;
  public static void Install(Harmony h){
   // Avoid detouring methods with GroundVehicleFields/Ptr<T> locals: their
   // generated Harmony wrapper can fail in Mono before the loader completes.
   foreach(var method in AccessTools.GetDeclaredMethods(typeof(Spawner)))if(method.Name=="SpawnVehicle"&&method.ReturnType==typeof(GroundVehicle))h.Patch(method,postfix:new HarmonyMethod(typeof(ParkedVehicleAvoidance),nameof(Created)));
   h.Patch(Refresh,postfix:new HarmonyMethod(typeof(ParkedVehicleAvoidance),nameof(Append)));
   installed=true;
  }
  public static void Created(GroundVehicle __result){if(!Own(__result)||__result.GetComponent<ParkedVehicleTicker>())return;__result.gameObject.AddComponent<ParkedVehicleTicker>().vehicle=__result;}
  public static void BeforeCopy(GroundVehicle __instance){
   if(!Own(__instance)||!__instance.LocalSim||__instance.disabled||!__instance.rb||__instance.rb.velocity.sqrMagnitude<.01f)return;
   float time=Time.time;if(next.TryGetValue(__instance,out var due)&&time<due&&due-time<1)return;
   next[__instance]=time+.5f;Refresh.Invoke(__instance,null);
  }
  public static void Append(GroundVehicle __instance){
   if(!Own(__instance)||!__instance.LocalSim)return;
   var obstacles=Obstacles.GetValue(__instance)as List<Obstacle>;if(obstacles==null)return;
   seen.Clear();for(int i=0;i<obstacles.Count;i++)if(obstacles[i].Transform)seen[obstacles[i].Transform]=i;
   squares.Clear();BattlefieldGrid.GetGridSquaresInRangeNonAlloc(__instance.GlobalPosition(),120,squares);
   foreach(var square in squares)foreach(var unit in square.units){
    var parked=unit as GroundVehicle;
    if(!parked||parked==__instance||parked.disabled||!parked.rb||parked.rb.velocity.sqrMagnitude>1)continue;
    var d=parked.transform.position-__instance.transform.position;if(d.sqrMagnitude>14400)continue;
    float radius=parked.definition?Mathf.Sqrt(parked.definition.width*parked.definition.width+parked.definition.length*parked.definition.length)*.5f+1f:5f;
    // In 0.34.6, smaller obstacles only repel along the line of centres.
    // Select the native lateral bypass branch even for a parked light vehicle.
    radius=Mathf.Clamp(radius,8.1f,12);
    var tr=parked.transform;
    var entry=new Obstacle(tr,radius,Mathf.Max(parked.obstacleTop,3f),0,parked);
    if(seen.TryGetValue(tr,out int index)){
     if(obstacles[index].Radius<radius)obstacles[index]=entry;
    }else{
     seen[tr]=obstacles.Count;
     obstacles.Add(entry);
    }
   }
  }
  public static void Removed(GroundVehicle __instance){if(!ReferenceEquals(__instance,null))next.Remove(__instance);}
  public static void Shutdown(){installed=false;next.Clear();squares.Clear();seen.Clear();}
 }
 public sealed class ParkedVehicleTicker:MonoBehaviour {
  public GroundVehicle vehicle;
  void FixedUpdate(){if(ParkedVehicleAvoidance.installed&&vehicle)ParkedVehicleAvoidance.BeforeCopy(vehicle);}
  void OnDisable(){if(!ReferenceEquals(vehicle,null))ParkedVehicleAvoidance.Removed(vehicle);}
  void OnDestroy(){if(!ReferenceEquals(vehicle,null))ParkedVehicleAvoidance.Removed(vehicle);}
 }

}
