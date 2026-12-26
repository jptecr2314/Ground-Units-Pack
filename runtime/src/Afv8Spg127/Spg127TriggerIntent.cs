using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace JpT.Mods.NuclearOption.Spg127 {
 // Gun's native trigger expires after two rendered Updates, not two physics
 // opportunities. Hold only an already accepted, exact AI trigger until the
 // first native Gun.FixedUpdate can consume it. This never fires a weapon.
 public static class Spg127TriggerIntent {
  const float MaximumRealSeconds=.1f;
  static readonly Dictionary<Gun,Intent> intents=new Dictionary<Gun,Intent>();
  static readonly FieldInfo Station=RequireField(typeof(Weapon),"weaponStation",typeof(WeaponStation));
  static readonly FieldInfo Ticks=RequireField(typeof(Gun),"ticksSinceTriggerPull",typeof(int));
  static readonly FieldInfo Reload=RequireField(typeof(Gun),"timeUntilReload",typeof(float));
  static readonly FieldInfo Ammo=RequireField(typeof(Weapon),"ammo",typeof(int));
  static readonly FieldInfo Loaded=RequireField(typeof(Gun),"bulletsLoaded",typeof(int));
  static readonly FieldInfo HardpointField=RequireField(typeof(Weapon),"hardpoint",typeof(Hardpoint));
  static readonly FieldInfo Target=RequireField(typeof(Weapon),"currentTarget",typeof(Unit));
  static readonly FieldInfo LastFired=RequireField(typeof(Weapon),"lastFired",typeof(float));
  static readonly FieldInfo Interval=RequireField(typeof(Gun),"fireInterval",typeof(float));
  static readonly FieldInfo Queued=RequireField(typeof(Gun),"queuedBullets",typeof(float));
  static long nextLease;
  public static long Armed,UpdatesBridged,PhysicsArrivals,ExpiredWithoutBridge,Released;
  sealed class Intent {
   public long Id,Solution;public Gun Gun;public Unit Owner,Target;public Spg127Mechanisms Mechanism;public WeaponStation Station;public WeaponInfo Info;
   public float ArmFixedTime,ArmRealTime;public int UpdatesSinceArm;public bool PhysicsEntered;
  }
  public sealed class PhysicsScope {internal Gun Gun;internal long Lease;}
  public sealed class IntentEvidence {
   public bool present,contextReferencesMatch,solutionMatches,physicsEntered,dueNow;public long lease,solutionId;
   public string validation="References and captured time only; snapshot does not revalidate policy or call native firing checks.";
   public float armFixedTime,realAge;public int updatesSinceArm;
   public long armedTotal,updatesBridgedTotal,physicsArrivalsTotal,expiredWithoutBridgeTotal,releasedTotal;
  }
  static FieldInfo RequireField(Type owner,string name,Type type){var field=AccessTools.Field(owner,name);if(field==null||field.IsStatic||field.FieldType!=type)throw new InvalidOperationException("SPG127 trigger intent: unsupported field "+owner.Name+"."+name);return field;}
  static MethodInfo RequireMethod(Type type,string name,params Type[] args){var method=AccessTools.DeclaredMethod(type,name,args);if(method==null||method.IsStatic||method.ReturnType!=typeof(void))throw new InvalidOperationException("SPG127 trigger intent: unsupported method "+type.Name+"."+name);return method;}
  public static void Install(Harmony harmony){
   if(harmony==null)throw new ArgumentNullException(nameof(harmony));
   var fire=RequireMethod(typeof(Gun),"Fire",typeof(Unit),typeof(Unit),typeof(Vector3),typeof(WeaponStation),typeof(GlobalPosition));
   var update=RequireMethod(typeof(Gun),"Update");var physics=RequireMethod(typeof(Gun),"FixedUpdate");
   var installed=new List<KeyValuePair<MethodBase,MethodInfo>>();
   try{
    Patch(harmony,fire,nameof(BeforeFire),false,installed);Patch(harmony,fire,nameof(AfterFire),true,installed);
    Patch(harmony,update,nameof(AfterUpdate),true,installed);Patch(harmony,physics,nameof(BeforePhysics),false,installed);Patch(harmony,physics,nameof(AfterPhysics),true,installed);
   }catch{foreach(var pair in installed)harmony.Unpatch(pair.Key,pair.Value);Shutdown();throw;}
   Spg127Plugin.Log?.LogInfo("SPG127 trigger intent: exact local AI pulse retained for one native physics opportunity; Safety, cooldown, reload, remote and manual control preserved.");
  }
  static void Patch(Harmony harmony,MethodBase native,string name,bool postfix,List<KeyValuePair<MethodBase,MethodInfo>> installed){var patch=AccessTools.Method(typeof(Spg127TriggerIntent),name);if(postfix)harmony.Patch(native,postfix:new HarmonyMethod(patch));else harmony.Patch(native,prefix:new HarmonyMethod(patch));installed.Add(new KeyValuePair<MethodBase,MethodInfo>(native,patch));}
  static Spg127Mechanisms MainAI(Gun gun){
   if(!gun||!gun.attachedUnit||!Spg127Deployment.RequiresDeployment(gun.attachedUnit))return null;
   var mechanism=gun.attachedUnit.GetComponent<Spg127Mechanisms>();return mechanism&&mechanism.gun==gun?mechanism:null;
  }
  static bool NativeAdmits(Gun gun,WeaponStation station){
   if(!gun||station==null||gun.Safety||!((float)Reload.GetValue(gun)<=0)||(int)Ammo.GetValue(gun)<=0||(int)Loaded.GetValue(gun)<=0||!gun.IsAttached())return false;
   var hardpoint=HardpointField.GetValue(gun)as Hardpoint;return hardpoint==null||(hardpoint.part!=null&&!hardpoint.part.IsDetached());
  }
  public static bool RoundDueSoon(Gun gun,float leadSeconds){
   if(!gun||float.IsNaN(leadSeconds)||float.IsInfinity(leadSeconds))return false;
   if((int)Ammo.GetValue(gun)<=0||(float)Reload.GetValue(gun)>Math.Max(0,leadSeconds))return false;
   float queued=(float)Queued.GetValue(gun),last=(float)LastFired.GetValue(gun),interval=(float)Interval.GetValue(gun),now=Time.timeSinceLevelLoad;
   if(float.IsNaN(queued)||float.IsInfinity(queued)||float.IsNaN(last)||float.IsInfinity(last)||float.IsNaN(interval)||float.IsInfinity(interval)||float.IsNaN(now)||float.IsInfinity(now))return false;
   return queued>=1||last+interval<=now+Math.Max(0,leadSeconds);
  }
  static bool Current(Intent intent){
   float age=Time.realtimeSinceStartup-intent.ArmRealTime;
   return age>=0&&age<=MaximumRealSeconds&&intent.Gun&&intent.Gun.enabled&&intent.Owner&&intent.Target&&intent.Mechanism&&
    ReferenceEquals(intent.Gun.attachedUnit,intent.Owner)&&ReferenceEquals(intent.Mechanism.gun,intent.Gun)&&
    ReferenceEquals(Station.GetValue(intent.Gun),intent.Station)&&ReferenceEquals(intent.Gun.info,intent.Info)&&ReferenceEquals(intent.Station.WeaponInfo,intent.Info)&&
    Spg127Deployment.RequiresDeployment(intent.Owner)&&Spg127Deployment.AllowsShot(intent.Owner)&&NativeAdmits(intent.Gun,intent.Station)&&
    intent.Mechanism.CanKeepTriggerIntent(intent.Station,intent.Target,intent.Solution);
  }
  public static void BeforeFire(Gun __instance,WeaponStation __3,out bool __state){__state=MainAI(__instance)&&NativeAdmits(__instance,__3);}
  public static void AfterFire(Gun __instance,WeaponStation __3,bool __runOriginal,bool __state){
   var mechanism=MainAI(__instance);var target=__instance?Target.GetValue(__instance)as Unit:null;
   // Native Gun.Fire ignores its Unit arguments. Bind the actual weapon target
   // and only lease work when a round can become due in the next fixed step.
   if(!__runOriginal||!__state||!mechanism||!NativeAdmits(__instance,__3)||!RoundDueSoon(__instance,Time.fixedDeltaTime)||!__instance.enabled||(int)Ticks.GetValue(__instance)!=0||!ReferenceEquals(Station.GetValue(__instance),__3)||!target||!mechanism.CanKeepTriggerIntent(__3,target,mechanism.LastSolutionId)){Cancel(__instance);return;}
   // Repeated Fire calls do not extend a pulse or monopolize a cooldown.
   if(intents.TryGetValue(__instance,out var previous)){
    if(Current(previous)&&ReferenceEquals(previous.Target,target)&&ReferenceEquals(previous.Station,__3)&&previous.Solution==mechanism.LastSolutionId)return;
    Cancel(__instance);
   }
   intents.Add(__instance,new Intent{Id=++nextLease,Solution=mechanism.LastSolutionId,Gun=__instance,Owner=__instance.attachedUnit,Target=target,Mechanism=mechanism,Station=__3,Info=__instance.info,ArmFixedTime=Time.fixedTime,ArmRealTime=Time.realtimeSinceStartup});Armed++;
  }
  public static void AfterUpdate(Gun __instance){
   if(ReferenceEquals(__instance,null)||!intents.TryGetValue(__instance,out var intent))return;
   intent.UpdatesSinceArm++;
   if(intent.PhysicsEntered||Time.fixedTime!=intent.ArmFixedTime||!Current(intent)){Cancel(__instance);return;}
   // Preserve this one native trigger only; do not change queue, safety,
   // enabled, lastFired, pose, velocity, ammo or firing cadence.
   Ticks.SetValue(__instance,0);UpdatesBridged++;
  }
  public static void BeforePhysics(Gun __instance,out PhysicsScope __state){
   __state=null;if(ReferenceEquals(__instance,null)||!intents.TryGetValue(__instance,out var intent))return;
   __state=new PhysicsScope{Gun=__instance,Lease=intent.Id};PhysicsArrivals++;if(intent.UpdatesSinceArm>=2)ExpiredWithoutBridge++;
   if(intent.PhysicsEntered||Time.fixedTime<intent.ArmFixedTime||!Current(intent)){Cancel(__instance);return;}
   intent.PhysicsEntered=true;
  }
  public static void AfterPhysics(PhysicsScope __state){if(__state==null)return;if(intents.TryGetValue(__state.Gun,out var intent)&&intent.Id==__state.Lease)Cancel(__state.Gun);}
  public static void Cancel(Gun gun){if(!ReferenceEquals(gun,null)&&intents.Remove(gun))Released++;}
  public static bool IsPinned(Spg127Mechanisms mechanism,long solutionId){
   if(!mechanism||!mechanism.gun||!intents.TryGetValue(mechanism.gun,out var intent))return false;
   return ReferenceEquals(intent.Mechanism,mechanism)&&intent.Solution==solutionId&&!intent.PhysicsEntered&&Current(intent);
  }
  public static IntentEvidence Evidence(Gun gun){
   // Read-only: snapshots neither refresh nor release a pulse, and never call
   // a solver, Ready(), Observe(), or any firing method.
   var result=new IntentEvidence{dueNow=RoundDueSoon(gun,0),armedTotal=Armed,updatesBridgedTotal=UpdatesBridged,physicsArrivalsTotal=PhysicsArrivals,expiredWithoutBridgeTotal=ExpiredWithoutBridge,releasedTotal=Released};
   if(ReferenceEquals(gun,null)||!intents.TryGetValue(gun,out var intent))return result;
   result.present=true;result.contextReferencesMatch=intent.Gun&&intent.Owner&&intent.Mechanism&&ReferenceEquals(intent.Gun.attachedUnit,intent.Owner)&&ReferenceEquals(intent.Mechanism.gun,intent.Gun)&&ReferenceEquals(Station.GetValue(intent.Gun),intent.Station)&&ReferenceEquals(intent.Gun.info,intent.Info)&&ReferenceEquals(intent.Station.WeaponInfo,intent.Info);result.solutionMatches=intent.Mechanism&&intent.Mechanism.LastSolutionId==intent.Solution;result.physicsEntered=intent.PhysicsEntered;result.lease=intent.Id;result.solutionId=intent.Solution;result.armFixedTime=intent.ArmFixedTime;result.realAge=Time.realtimeSinceStartup-intent.ArmRealTime;result.updatesSinceArm=intent.UpdatesSinceArm;return result;
  }
  public static void Shutdown(){intents.Clear();}
 }
 public sealed partial class Spg127Mechanisms {
  void OnDisable(){Spg127TriggerIntent.Cancel(gun);DisposeFireControl();ballisticSolution=default(Spg127Ballistics.Solution);}
 }
}
