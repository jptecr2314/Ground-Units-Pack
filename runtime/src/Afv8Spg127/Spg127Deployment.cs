using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace JpT.Mods.NuclearOption.Spg127 {
 // Pause native steering, not the Rigidbody. Returning None is the native
 // no-route input to GroundVehicle's job and lets its own physics brake.
 // Keeping the route intact also preserves commands received while paused.
 public static class Spg127Deployment {
  // Native parked vehicles and recoil retain small suspension motion.
  // Require braking to a practical stop, not laboratory stillness.
  const float SettleSeconds=.35f,LinearSettleSpeed=.25f,AngularSettleSpeed=.1f;
  const float FailureRetrySeconds=3,RetryTravelSeconds=3,MaximumNoProgressSeconds=18;
  static readonly Dictionary<GroundVehicle,State> states=new Dictionary<GroundVehicle,State>();
  static readonly FieldInfo AgentUnit=HarmonyLib.AccessTools.Field(typeof(PathfindingAgent),"unit");
  static readonly FieldInfo VehicleAgent=HarmonyLib.AccessTools.Field(typeof(GroundVehicle),"pathfinder");
  sealed class State {
   public Unit Target;public bool Holding,ManualMove;public GlobalPosition ManualGoal;
   public float QuietSince=-1,LastProgress,RetryUntil,FailureSince=-1,LastTime;
   public int Shots;public string Status="Approaching",Failure;
  }
  public static long NativeBrakeRequests,Released,Retries;
  static MethodInfo Require(Type type,string name,Type result,params Type[] parameters){
   var method=HarmonyLib.AccessTools.DeclaredMethod(type,name,parameters);
   if(method==null||method.IsStatic||method.ReturnType!=result)throw new InvalidOperationException("SPG127 deployment: unsupported native method "+type.Name+"."+name);
   return method;
  }
  public static void Install(Harmony harmony){
   if(harmony==null)throw new ArgumentNullException(nameof(harmony));
   if(AgentUnit==null||AgentUnit.FieldType!=typeof(Unit)||VehicleAgent==null||VehicleAgent.FieldType!=typeof(PathfindingAgent))throw new InvalidOperationException("SPG127 deployment: unsupported native pathfinder ownership fields");
   var jobs=Require(typeof(GroundVehicle),"UpdateJobFields_Pathfinder",typeof(void));
   var steer=Require(typeof(PathfindingAgent),"GetSteerpoint",typeof(SteeringInfo?),typeof(GlobalPosition),typeof(Vector3),typeof(float),typeof(bool));
   var command=Require(typeof(GroundVehicle),"UnitCommand_ProcessSetDestination",typeof(void),typeof(UnitCommand.Command).MakeByRefType());
   var destroy=Require(typeof(GroundVehicle),"OnDestroy",typeof(void));
   Require(typeof(GroundVehicle),"GetDestination",typeof(GlobalPosition));
   Require(typeof(GroundVehicle),"GetHoldPosition",typeof(bool));
   var installed=new List<KeyValuePair<MethodBase,MethodInfo>>();
   try {
    InstallOne(harmony,jobs,nameof(BeforePathfinder),false,installed);
    InstallOne(harmony,steer,nameof(SteeringPrefix),false,installed);
    InstallOne(harmony,command,nameof(AfterDestination),true,installed);
    InstallOne(harmony,destroy,nameof(BeforeDestroy),false,installed);
   } catch {foreach(var patch in installed)harmony.Unpatch(patch.Key,patch.Value);throw;}
   Spg127Plugin.Log?.LogInfo("SPG127 deployment: exact AI vehicle receives native no-steering brake input while engaging; route/waypoints, player commands, Rigidbody and other vehicles preserved.");
  }
  static void InstallOne(Harmony harmony,MethodBase target,string name,bool postfix,List<KeyValuePair<MethodBase,MethodInfo>> installed){
   var patch=HarmonyLib.AccessTools.Method(typeof(Spg127Deployment),name);
   if(postfix)harmony.Patch(target,postfix:new HarmonyMethod(patch));else harmony.Patch(target,prefix:new HarmonyMethod(patch));
   installed.Add(new KeyValuePair<MethodBase,MethodInfo>(target,patch));
  }

  static Spg127Mechanisms MainAI(GroundVehicle vehicle){
   if(!vehicle||!vehicle.LocalSim||vehicle.disabled||vehicle.Networkowner!=null||!Spg127Ballistics.Own(vehicle))return null;
   var mechanism=vehicle.GetComponent<Spg127Mechanisms>();
   if(!mechanism||!mechanism.gun||mechanism.gun.attachedUnit!=vehicle||!mechanism.yaw||!mechanism.yaw.IsChildOf(vehicle.transform)||!mechanism.gun.transform.IsChildOf(vehicle.transform))return null;
   return mechanism;
  }
  static Turret CurrentTurret(Spg127Mechanisms mechanism)=>mechanism.yaw.GetComponent<Turret>();
  static bool Engaging(GroundVehicle vehicle,Spg127Mechanisms mechanism,out Unit target){
   var turret=CurrentTurret(mechanism);target=turret?turret.GetTarget():null;
   if(!target||target.disabled||!mechanism.gun.IsAttached()||mechanism.gun.GetAmmoTotal()<=0)return false;
   var muzzle=Spg127Ballistics.GetMuzzle(mechanism.gun);if(!muzzle)return false;
   var delta=target.GlobalPosition()-muzzle.GlobalPosition();
   double range=Math.Sqrt((double)delta.x*delta.x+(double)delta.z*delta.z);
   return !double.IsNaN(range)&&!double.IsInfinity(range)&&range>=500&&range<=25000;
  }
  static bool Quiet(GroundVehicle vehicle){
   var body=vehicle.rb;if(!body)return false;
   float speed=body.velocity.sqrMagnitude,angular=body.angularVelocity.sqrMagnitude;
   return !float.IsNaN(speed)&&!float.IsInfinity(speed)&&!float.IsNaN(angular)&&!float.IsInfinity(angular)&&speed<=LinearSettleSpeed*LinearSettleSpeed&&angular<=AngularSettleSpeed*AngularSettleSpeed;
  }
  static void Release(State state,string reason){
   if(state.Holding)Released++;
   state.Holding=false;state.QuietSince=-1;state.FailureSince=-1;state.Failure=null;state.Status=reason;
   // No destination, node, waypoint, holdPosition, wheels, pose or velocity
   // was changed by this adapter. Native routing resumes without restoration.
  }
  static bool ArcFailure(string status){
   if(string.IsNullOrEmpty(status))return false;
   return status=="TrajectoryObstructed"||status=="ActualLaunchResidual"||
    status.IndexOf("bracket",StringComparison.OrdinalIgnoreCase)>=0||
    status.IndexOf("refinement",StringComparison.OrdinalIgnoreCase)>=0||
    status.IndexOf("trajectory evaluation limit",StringComparison.OrdinalIgnoreCase)>=0||
    status.IndexOf("integration step limit",StringComparison.OrdinalIgnoreCase)>=0||
    status.IndexOf("descending crossing",StringComparison.OrdinalIgnoreCase)>=0;
  }
  public static void BeforePathfinder(GroundVehicle __instance){
   var mechanism=MainAI(__instance);
   if(!mechanism){if(__instance&&states.TryGetValue(__instance,out var old)){Release(old,"NotAI");states.Remove(__instance);}return;}
   if(!Engaging(__instance,mechanism,out var target)){if(states.TryGetValue(__instance,out var old)){Release(old,"NoTargetOrAmmo");states.Remove(__instance);}return;}
   float now=Time.time;
   if(!states.TryGetValue(__instance,out var state)){state=new State{Target=target,LastProgress=now,LastTime=now,Shots=mechanism.CommittedShots};states.Add(__instance,state);}
   if(now<state.LastTime){Release(state,"ClockChanged");state.RetryUntil=0;state.LastProgress=now;}
   state.LastTime=now;
   if(state.ManualMove){
    var delta=__instance.GlobalPosition()-state.ManualGoal;
    if((double)delta.x*delta.x+(double)delta.z*delta.z>9){Release(state,"PlayerMove");return;}
    state.ManualMove=false;state.LastProgress=now;
   }
   if(state.Target!=target){state.Target=target;state.LastProgress=now;state.FailureSince=-1;state.Failure=null;state.RetryUntil=0;}
   if(now<state.RetryUntil){Release(state,"RepositionRetry");return;}
   if(!state.Holding){state.Holding=true;state.LastProgress=now;state.QuietSince=-1;state.Status="Braking";}
   if(Quiet(__instance)){if(state.QuietSince<0)state.QuietSince=now;state.Status=now-state.QuietSince>=SettleSeconds?"Deployed":"Settling";}
   else{state.QuietSince=-1;state.Status="Braking";}
   if(mechanism.CommittedShots!=state.Shots||mechanism.gun.GetReloadProgress()>0){state.Shots=mechanism.CommittedShots;state.LastProgress=now;state.FailureSince=-1;state.Failure=null;}
   string fireStatus=mechanism.FireControlStatus;
   if(state.Status=="Deployed"&&ArcFailure(fireStatus)){
    if(state.Failure!=fireStatus){state.Failure=fireStatus;state.FailureSince=now;}
   }else{state.Failure=null;state.FailureSince=-1;}
   if(now-state.LastProgress>=MaximumNoProgressSeconds||(state.FailureSince>=0&&now-state.FailureSince>=FailureRetrySeconds)){
    Release(state,"RepositionRetry");state.RetryUntil=now+RetryTravelSeconds;state.LastProgress=now;Retries++;
   }
  }
  public static bool SteeringPrefix(PathfindingAgent __instance,ref SteeringInfo? __result){
   if(__instance==null||AgentUnit==null)return true;
   var vehicle=AgentUnit.GetValue(__instance)as GroundVehicle;
   if(!vehicle||!states.TryGetValue(vehicle,out var state)||!state.Holding||!MainAI(vehicle)||!ReferenceEquals(VehicleAgent.GetValue(vehicle),__instance))return true;
   __result=null;NativeBrakeRequests++;return false;
  }
  public static void AfterDestination(GroundVehicle __instance,ref UnitCommand.Command __0){
   if(!__instance||!__0.FromPlayer||!states.TryGetValue(__instance,out var state))return;
   Release(state,"PlayerMove");state.ManualMove=true;state.ManualGoal=__instance.GetDestination();state.RetryUntil=0;
  }
  // KAR uses Aircraft and human-owned GroundVehicle instances also bypass
  // deployment. Keep that scope explicit at the fire-control call site.
  public static bool RequiresDeployment(Unit unit){var vehicle=unit as GroundVehicle;return vehicle&&MainAI(vehicle);}
  public static bool AllowsShot(Unit unit)=>!RequiresDeployment(unit)||IsSettled(unit);
  public static bool IsSettled(Unit unit){
   var vehicle=unit as GroundVehicle;
   if(!vehicle||!states.TryGetValue(vehicle,out var state)||!state.Holding||state.QuietSince<0||Time.time-state.QuietSince<SettleSeconds||!MainAI(vehicle)||!Quiet(vehicle))return false;
   return Engaging(vehicle,MainAI(vehicle),out var target)&&target==state.Target;
  }
  public static string GetStatus(Unit unit){var vehicle=unit as GroundVehicle;return vehicle&&states.TryGetValue(vehicle,out var state)?state.Status:"NotDeployed";}
  public static void BeforeDestroy(GroundVehicle __instance){if(!ReferenceEquals(__instance,null))states.Remove(__instance);}
  public static void Shutdown(){states.Clear();}
 }
}
