using System;using System.Reflection;using HarmonyLib;using UnityEngine;
namespace Japensou.NuclearOption.Spg127 {
 // Retain the native weapon, muzzle speed, shell physics and damage. Correct
 // the land mount origin, native observation bridge and terminal time scalar.
 public static class Spg127Ballistics {
  public struct Solution {public bool valid;public Vector3 direction;public float speed,time,error,angle;}
  static readonly FieldInfo SolverOwner=AccessTools.Field(typeof(AimSolver),"attachedUnit"),SolverTarget=AccessTools.Field(typeof(AimSolver),"currentTarget"),Muzzles=AccessTools.Field(typeof(Gun),"muzzles");
  static readonly FieldInfo Observed=AccessTools.Field(typeof(AimSolver),"observedBullet"),CorrectShots=AccessTools.Field(typeof(AimSolver),"correctShots"),SeekerMissile=AccessTools.Field(typeof(MissileSeeker),"missile"),KnownPosition=AccessTools.Field(typeof(OpticalSeekerShell),"knownPos"),KnownVelocity=AccessTools.Field(typeof(OpticalSeekerShell),"knownVel"),TimeRemaining=AccessTools.Field(typeof(OpticalSeekerShell),"timeToTarget");
  public static long Estimates,CoastCallbacks;
  public static void EnableObservation(AimSolver solver){if(solver!=null){CorrectShots.SetValue(solver,true);AccessTools.Field(typeof(AimSolver),"artillery").SetValue(solver,false);AccessTools.Field(typeof(AimSolver),"rakeAmount").SetValue(solver,0f);}}
  static readonly FieldInfo AimCorrection=AccessTools.Field(typeof(AimSolver),"aimCorrection");
  public static void BeforeObservation(AimSolver __instance,out Vector3 __state){__state=Own(SolverOwner.GetValue(__instance)as Unit)?(Vector3)AimCorrection.GetValue(__instance):Vector3.zero;}
  public static void AfterObservation(AimSolver __instance,Vector3 __state){if(!Own(SolverOwner.GetValue(__instance)as Unit))return;var correction=(Vector3)AimCorrection.GetValue(__instance);if(correction==Vector3.zero)return;AimCorrection.SetValue(__instance,correction+(correction-__state));}
  public static void Spawned(Missile __result,Unit __4,Unit __5){
   if(!__result||!__result.LocalSim||!Own(__5)||!__4||!__result.GetComponent<OpticalSeekerShell>())return;
   var mechanism=__5.GetComponent<Spg127Mechanisms>();if(!mechanism)return;
   var turret=mechanism.yaw?mechanism.yaw.GetComponent<Turret>():null;if(!turret||turret.GetTarget()!=__4)return;
   var solver=AccessTools.Field(typeof(Turret),"aimSolver").GetValue(turret)as AimSolver;
   if(solver==null||Observed.GetValue(solver)!=null)return;
   EnableObservation(solver);
   var observation=__result.gameObject.AddComponent<Spg127ShotObservation>();observation.Bind(__result,solver,__4);
  }
  public static void RefreshTerminalTime(OpticalSeekerShell __instance){
   var missile=SeekerMissile.GetValue(__instance)as Missile;
   if(!missile||!missile.LocalSim||!Own(missile.owner)||!missile.rb)return;
   // The native timer can start at zero and run negative between SlowChecks.
   // Its square then raises the aimpoint even though the target is approaching.
   // Refresh only this shell's scalar time from its measured closing velocity.
   var delta=(GlobalPosition)KnownPosition.GetValue(__instance)-missile.GlobalPosition();delta.y=0;
   var velocity=missile.rb.velocity-(Vector3)KnownVelocity.GetValue(__instance);velocity.y=0;
   float distance=delta.magnitude,closing=distance>.01f?Vector3.Dot(delta/distance,velocity):0;
   TimeRemaining.SetValue(__instance,closing>1f?Mathf.Min(distance/closing,120f):0f);
  }
  public static void BeforeDetonate(Missile __instance){if(!Own(__instance.owner))return;var observation=__instance.GetComponent<Spg127ShotObservation>();if(observation)observation.Complete();}
  // A passive native observation record, never inserted into BulletSim's physics
  // list. The native solver owns closest-approach detection and aimCorrection.
  public sealed class Spg127ShotObservation:MonoBehaviour {
   Missile missile;AimSolver solver;Unit target;BulletSim.Bullet record;
   public void Bind(Missile projectile,AimSolver aim,Unit unit){missile=projectile;solver=aim;target=unit;var randomState=UnityEngine.Random.state;record=new BulletSim.Bullet(projectile.rb.velocity,null,0,false,false,null,default(PersistentID)){position=projectile.GlobalPosition()};UnityEngine.Random.state=randomState;solver.SetObservedBullet(record);UpdateRecord(false);}
   void UpdateRecord(bool done){if(record==null||!missile)return;record.position=missile.GlobalPosition();record.velocity=missile.rb.velocity;record.active=!done&&!missile.disabled;record.impacted=done;}
   void FixedUpdate(){if(!missile||!target||target.disabled){Cancel();return;}UpdateRecord(missile.disabled);if(!ReferenceEquals(Observed.GetValue(solver),record))enabled=false;}
   public void Complete(){UpdateRecord(true);enabled=false;}
   void Cancel(){if(solver!=null&&ReferenceEquals(Observed.GetValue(solver),record))Observed.SetValue(solver,null);enabled=false;}
   void OnDestroy(){if(record!=null)record.active=false;}
  }
  public static bool Own(Unit unit)=>unit&&unit.definition&&unit.definition.jsonKey=="JP_AFV8_SPG127";
  public static Transform GetMuzzle(Gun gun){var muzzles=Muzzles.GetValue(gun)as Transform[];return muzzles!=null&&muzzles.Length>0&&muzzles[0]?muzzles[0]:gun.transform;}
  static readonly FieldInfo SolverFiring=AccessTools.Field(typeof(AimSolver),"firingTransform");
  public static void BindMuzzle(AimSolver __instance){var owner=SolverOwner.GetValue(__instance)as Unit;if(!Own(owner)||!owner.LocalSim)return;var mechanism=owner.GetComponent<Spg127Mechanisms>();if(!mechanism||!mechanism.gun)return;var muzzle=GetMuzzle(mechanism.gun);if(!ReferenceEquals(SolverFiring.GetValue(__instance),muzzle))SolverFiring.SetValue(__instance,muzzle);}
  public static void Aim(AimSolver __instance,Vector3 __result){var owner=SolverOwner.GetValue(__instance)as Unit;if(!Own(owner)||!owner.LocalSim)return;var mechanism=owner.GetComponent<Spg127Mechanisms>();if(mechanism)mechanism.RecordNativeAim(SolverTarget.GetValue(__instance)as Unit,__result);}

 }
 public sealed partial class Spg127Mechanisms {
  Unit nativeTarget;Turret nativeTurret;WeaponStation nativeStation;Vector3 nativeDirection;bool nativeReady;
  public long LastSolutionId{get;private set;}public long LastCommittedSolutionId{get;private set;}public int CommittedShots{get;private set;}
  public string FireControlStatus=>nativeReady?"NativeTracking":"NoTarget";
  public string LastFireVeto{get;private set;}="NoTarget";
  public void DisposeFireControl(){nativeReady=false;nativeTarget=null;nativeStation=null;nativeTurret=null;}
  bool Context(WeaponStation station)=>gun&&gun.IsAttached()&&gun.attachedUnit&&!gun.attachedUnit.disabled&&station!=null&&station==nativeStation&&station.Weapons!=null&&station.Weapons.Count==1&&station.Weapons[0]==gun&&nativeTarget&&!nativeTarget.disabled&&nativeTurret&&nativeTurret.GetTarget()==nativeTarget;
  public bool PrepareBallistics(Turret turret,WeaponStation station,Unit target){
   if(!gun||!target||target.disabled||!gun.IsAttached()||station==null||station.Weapons==null||station.Weapons.Count!=1||station.Weapons[0]!=gun){DisposeFireControl();return false;}
   bool changed=target!=nativeTarget||turret!=nativeTurret||station!=nativeStation;
   nativeTarget=target;nativeTurret=turret;nativeStation=station;
   if(changed){LastSolutionId++;Spg127TriggerIntent.Cancel(gun);AccessTools.Field(typeof(Turret),"minElevation").SetValue(turret,-5f);Spg127Ballistics.EnableObservation(Solver.GetValue(turret)as AimSolver);}
   var delta=target.GlobalPosition()-Spg127Ballistics.GetMuzzle(gun).GlobalPosition();float range=new Vector2(delta.x,delta.z).magnitude;
   nativeReady=range>=500&&range<=25000;return nativeReady;
  }
  public bool TryAim(Unit target,out Vector3 direction){direction=nativeDirection;return nativeReady&&target==nativeTarget;}
  public void RecordNativeAim(Unit target,Vector3 direction){if(target!=nativeTarget||direction.sqrMagnitude<.01f)return;nativeDirection=direction.normalized;ballisticSolution=new Spg127Ballistics.Solution{valid=true,direction=nativeDirection,speed=gun.info.muzzleVelocity,angle=Mathf.Asin(nativeDirection.y)*Mathf.Rad2Deg};Spg127Ballistics.Estimates++;}
  public bool BindingMatches(Turret turret,WeaponStation station)=>Context(station)&&turret==nativeTurret&&station.WeaponInfo==gun.info;
  public bool IsSolutionReady(WeaponStation station){bool ready=nativeReady&&Context(station)&&Spg127Deployment.AllowsShot(gun.attachedUnit);LastFireVeto=ready?"None":"DeploymentOrContext";return ready;}
  public bool CanCommitShot(WeaponStation station)=>IsSolutionReady(station)&&!gun.Safety;
  public bool CanKeepTriggerIntent(WeaponStation station,Unit target,long solution)=>IsSolutionReady(station)&&target==nativeTarget&&solution==LastSolutionId;
  public void OnShotCommitted(){CommittedShots++;LastCommittedSolutionId=LastSolutionId;}

 }
}
