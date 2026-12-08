using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
#if MLRS_LR
namespace Japensou.NuclearOption.MrlsLr {
#else
namespace Japensou.NuclearOption.Mrls {
#endif
 // Compiled separately in each launcher DLL. Cache only these launchers;
 // native routing and physics remain responsible for braking and travel.
 internal sealed class GroundLaunchStop {
  const float MaxSpeed=.15f,MaxAngular=.1f,SettleTime=.35f;
  static readonly Dictionary<PathfindingAgent,GroundLaunchStop> agents=new Dictionary<PathfindingAgent,GroundLaunchStop>();
  static readonly Dictionary<GroundVehicle,GroundLaunchStop> vehicles=new Dictionary<GroundVehicle,GroundLaunchStop>();
  static readonly System.Reflection.FieldInfo Agent=AccessTools.Field(typeof(GroundVehicle),"pathfinder");
  GroundVehicle owner;PathfindingAgent agent;bool holding,manualMove;float commandAt,manualQuiet=-1,quietSince=-1;
  public static void Install(Harmony h){h.Patch(AccessTools.Method(typeof(PathfindingAgent),"GetSteerpoint",new[]{typeof(GlobalPosition),typeof(Vector3),typeof(float),typeof(bool)}),prefix:new HarmonyMethod(typeof(GroundLaunchStop),nameof(Steer)));h.Patch(AccessTools.Method(typeof(GroundVehicle),"UnitCommand_ProcessSetDestination",new[]{typeof(UnitCommand.Command).MakeByRefType()}),postfix:new HarmonyMethod(typeof(GroundLaunchStop),nameof(Command)));}
  static bool Steer(PathfindingAgent __instance,ref SteeringInfo? __result){if(!agents.TryGetValue(__instance,out var s)||!s.holding||!s.owner||s.owner.disabled||!s.owner.LocalSim)return true;__result=null;return false;}
  static void Command(GroundVehicle __instance,ref UnitCommand.Command __0){if(!__0.FromPlayer||!vehicles.TryGetValue(__instance,out var s))return;s.manualMove=true;s.commandAt=Time.time;s.manualQuiet=-1;s.holding=false;s.quietSince=-1;}
  bool Quiet(){if(!owner||!owner.rb)return false;float v=owner.rb.velocity.sqrMagnitude,a=owner.rb.angularVelocity.sqrMagnitude;return !float.IsNaN(v)&&!float.IsInfinity(v)&&!float.IsNaN(a)&&!float.IsInfinity(a)&&v<=MaxSpeed*MaxSpeed&&a<=MaxAngular*MaxAngular;}
  public void Tick(Weapon weapon,Turret turret,bool usable,bool busy){
   var v=weapon.attachedUnit as GroundVehicle;
   if(!usable||!v||!v.LocalSim){Release();return;}
   if(owner!=v){Release();owner=v;}
   if(agent==null){agent=Agent.GetValue(v)as PathfindingAgent;if(agent!=null){agents[agent]=this;vehicles[v]=this;}}
   if(manualMove){holding=false;quietSince=-1;if(!Quiet())manualQuiet=-1;else if(manualQuiet<0)manualQuiet=Time.time;if(Time.time-commandAt<1f||manualQuiet<0||Time.time-manualQuiet<SettleTime)return;manualMove=false;}
   var target=turret?turret.GetTarget():null;bool engaging=busy;
   if(!engaging&&target&&!target.disabled&&!weapon.Safety&&weapon.ammo>0){var d=target.GlobalPosition()-v.GlobalPosition();float r=d.magnitude;engaging=r>=weapon.info.targetRequirements.minRange&&r<=weapon.info.targetRequirements.maxRange;}
   holding=agent!=null&&engaging;
   if(!holding||!Quiet())quietSince=-1;else if(quietSince<0)quietSince=Time.time;
  }
  // Commit rechecks physical speed, including movement after a hatch began opening.
  public bool Ready()=>holding&&!manualMove&&quietSince>=0&&Time.time-quietSince>=SettleTime&&Quiet();
  public void Release(){holding=false;quietSince=-1;if(agent!=null&&agents.TryGetValue(agent,out var a)&&ReferenceEquals(a,this))agents.Remove(agent);if(!ReferenceEquals(owner,null)&&vehicles.TryGetValue(owner,out var v)&&ReferenceEquals(v,this))vehicles.Remove(owner);agent=null;owner=null;}
  public static void Shutdown(){foreach(var s in vehicles.Values){s.holding=false;s.quietSince=-1;s.agent=null;s.owner=null;}agents.Clear();vehicles.Clear();}
 }
}
