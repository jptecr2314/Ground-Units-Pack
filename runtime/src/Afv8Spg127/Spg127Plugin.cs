using System;using System.Collections.Generic;using System.Reflection;using System.Reflection.Emit;using BepInEx;using HarmonyLib;using UnityEngine;
namespace JpT.Mods.NuclearOption.Spg127 {
 [BepInPlugin("br.jpt.mods.nuclearoption.afv8spg127","AFV8 SPG 127","0.4.10")]
 [BepInDependency("com.nikkorap.blueprinter")]
 [BepInDependency("com.minec.bote",BepInDependency.DependencyFlags.SoftDependency)]
 public sealed class Spg127Plugin:BaseUnityPlugin {
  Harmony harmony;
  internal static BepInEx.Logging.ManualLogSource Log;
  void Awake(){Log=Logger;harmony=new Harmony("br.jpt.mods.nuclearoption.afv8spg127");try{Spg127ShotGate.Install(harmony);Spg127Deployment.Install(harmony);harmony.Patch(AccessTools.Method(typeof(Turret),"AimTurret",new[]{typeof(WeaponStation)}),prefix:new HarmonyMethod(typeof(Spg127Plugin),nameof(Prepare)),postfix:new HarmonyMethod(typeof(Spg127Plugin),nameof(ReadyAfterAim)),transpiler:new HarmonyMethod(typeof(Spg127PreciseAngles),nameof(Spg127PreciseAngles.Transpile)));harmony.Patch(AccessTools.Method(typeof(Turret),"FixedUpdate"),transpiler:new HarmonyMethod(typeof(Spg127FireSafety),nameof(Spg127FireSafety.Transpile)));harmony.Patch(AccessTools.Method(typeof(AimSolver),"GetAimVector"),prefix:new HarmonyMethod(typeof(Spg127Ballistics),nameof(Spg127Ballistics.BindMuzzle)),postfix:new HarmonyMethod(typeof(Spg127Ballistics),nameof(Spg127Ballistics.Aim)));harmony.Patch(AccessTools.Method(typeof(Spawner),"SpawnMissile",new[]{typeof(MissileDefinition),typeof(Vector3),typeof(Quaternion),typeof(Vector3),typeof(Unit),typeof(Unit)}),postfix:new HarmonyMethod(typeof(Spg127Ballistics),nameof(Spg127Ballistics.Spawned)));harmony.Patch(AccessTools.Method(typeof(OpticalSeekerShell),"SendTargetInfo"),prefix:new HarmonyMethod(typeof(Spg127Ballistics),nameof(Spg127Ballistics.RefreshTerminalTime)));harmony.Patch(AccessTools.Method(typeof(Missile),"Detonate",new[]{typeof(Vector3),typeof(bool),typeof(bool)}),prefix:new HarmonyMethod(typeof(Spg127Ballistics),nameof(Spg127Ballistics.BeforeDetonate)));harmony.Patch(AccessTools.Method(typeof(AimSolver),"ObserveBullet"),prefix:new HarmonyMethod(typeof(Spg127Ballistics),nameof(Spg127Ballistics.BeforeObservation)),postfix:new HarmonyMethod(typeof(Spg127Ballistics),nameof(Spg127Ballistics.AfterObservation)));Spg127BoteCompatibility.Install(harmony);Logger.LogInfo("AFV8 SPG 127 0.4.10: native weapon pipeline; lightweight land artillery adapter; no trajectory jobs, wind proof or global solver queue.");}catch(Exception e){harmony.UnpatchSelf();Spg127TriggerIntent.Shutdown();Spg127Deployment.Shutdown();Logger.LogError("SPG127 adapter unavailable: "+e);enabled=false;throw;}}
  static Spg127Mechanisms Mechanism(WeaponStation station){if(station==null||station.Weapons==null||station.Weapons.Count!=1)return null;var gun=station.Weapons[0]as Gun;if(!gun||!Spg127Ballistics.Own(gun.attachedUnit)||!gun.attachedUnit.LocalSim)return null;var mechanism=gun.attachedUnit.GetComponent<Spg127Mechanisms>();return mechanism&&mechanism.gun==gun?mechanism:null;}
  static bool Prepare(Turret __instance,WeaponStation __0){var mech=Mechanism(__0);if(mech){var target=__instance.GetTarget();mech.PrepareBallistics(__instance,__0,target);}return true;}
  static void ReadyAfterAim(WeaponStation __0,ref bool __result){var mech=Mechanism(__0);if(mech&&!PlayerFire.Control(mech.gun.attachedUnit,__0)&&!mech.IsSolutionReady(__0))mech.gun.Safety=true;}
  void OnDestroy(){harmony?.UnpatchSelf();Spg127TriggerIntent.Shutdown();Spg127Deployment.Shutdown();}
 }
 // BOTE 1.5.5 stores AircraftDefinition ships in a set which can contain null.
 // A failed cast must not turn every ground vehicle into a ship. Valid ship
 // candidates still execute BOTE's original membership test and all its checks.
 public static class Spg127BoteCompatibility {
  public static void Install(Harmony harmony){
   var type=AccessTools.TypeByName("BoscaliOceanTrainingExercise.UnitDefinitionExtensions");
   if(type==null)return;
   var method=AccessTools.DeclaredMethod(type,"IsShipDefinition",new[]{typeof(UnitDefinition)});
   if(method==null||!method.IsStatic||method.ReturnType!=typeof(bool)){Spg127Plugin.Log?.LogWarning("BOTE definition guard skipped: unsupported method signature.");return;}
   harmony.Patch(method,prefix:new HarmonyMethod(typeof(Spg127BoteCompatibility),nameof(GuardDefinition)));
   Spg127Plugin.Log?.LogInfo("BOTE compatibility: null/non-aircraft definitions rejected; original ship membership and naval safety patches retained.");
  }
  public static bool GuardDefinition(UnitDefinition __0,ref bool __result){if(__0 is AircraftDefinition candidate&&candidate)return true;__result=false;return false;}
 }
 // The stock turret casts from its elevation pivot, which is inside this gun's
 // damage geometry. Keep its firing veto but trace from the actual muzzle and
 // ignore only this vehicle's own colliders. All other turrets use stock physics.
 public static class Spg127FireSafety {
  static readonly MethodInfo NativeLinecast=AccessTools.Method(typeof(Physics),"Linecast",new[]{typeof(Vector3),typeof(Vector3),typeof(RaycastHit).MakeByRefType(),typeof(int)});
  static readonly FieldInfo Muzzles=AccessTools.Field(typeof(Gun),"muzzles"),Owner=AccessTools.Field(typeof(Turret),"attachedUnit");
  [ThreadStatic]static RaycastHit[] hits;
  public static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> source){
   var codes=new List<CodeInstruction>(source);int count=0;
   foreach(var c in codes)if(c.Calls(NativeLinecast))count++;
   if(count!=1)throw new InvalidOperationException("SPG127: unsupported Turret.FixedUpdate obstruction check; expected one Linecast, found "+count);
   foreach(var c in codes){if(c.Calls(NativeLinecast)){var owner=new CodeInstruction(OpCodes.Ldarg_0);owner.labels.AddRange(c.labels);owner.blocks.AddRange(c.blocks);c.labels.Clear();c.blocks.Clear();yield return owner;yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Spg127FireSafety),nameof(Trace)));}else yield return c;}
  }
  public static bool Trace(Vector3 start,Vector3 end,out RaycastHit hit,int mask,Turret turret){
   var owner=turret?Owner.GetValue(turret) as Unit:null;
   if(!owner||!owner.definition||owner.definition.jsonKey!="JP_AFV8_SPG127")return Physics.Linecast(start,end,out hit,mask);
   var mechanism=owner.GetComponent<Spg127Mechanisms>();var gun=mechanism?mechanism.gun:null;
   if(!gun||!mechanism.yaw||mechanism.yaw.GetComponent<Turret>()!=turret)return Physics.Linecast(start,end,out hit,mask);
   var muzzles=gun?Muzzles.GetValue(gun) as Transform[]:null;
   if(muzzles==null||muzzles.Length==0||!muzzles[0])return Physics.Linecast(start,end,out hit,mask);
   float length=(end-start).magnitude;start=muzzles[0].position;var direction=muzzles[0].forward;
   if(hits==null)hits=new RaycastHit[64];int count=Physics.RaycastNonAlloc(start,direction,hits,length,mask,QueryTriggerInteraction.UseGlobal);
   var candidates=hits;if(count==hits.Length){candidates=Physics.RaycastAll(start,direction,length,mask,QueryTriggerInteraction.UseGlobal);count=candidates.Length;}
   hit=default(RaycastHit);float nearest=float.PositiveInfinity;
   for(int i=0;i<count;i++){var candidate=candidates[i];if(!candidate.collider||candidate.collider.transform.IsChildOf(owner.transform)||candidate.distance>=nearest)continue;hit=candidate;nearest=candidate.distance;}
   bool blocked=nearest<float.PositiveInfinity;if(mechanism)mechanism.ReportFireSafety(blocked,hit);return blocked;
  }

 }
 // Vector3.SignedAngle uses acos of a float dot product. Near alignment it
 // rounds small residuals to zero, leaving a metre-scale error at long range.
 public static class Spg127PreciseAngles {
  public static float Angle(Vector3 self,Vector3 other,Vector3 axis,Turret turret){
   var owner=turret?Owner.GetValue(turret)as Unit:null;
   if(!Spg127Ballistics.Own(owner))return TargetCalc.GetAngleOnAxis(self,other,axis);
   return StableAngle(self,other,axis);
  }
  static readonly FieldInfo Owner=AccessTools.Field(typeof(Turret),"attachedUnit");
  public static float StableAngle(Vector3 self,Vector3 other,Vector3 axis){
   double ax=axis.x,ay=axis.y,az=axis.z,n=Math.Sqrt(ax*ax+ay*ay+az*az);if(n<1e-12)return 0;ax/=n;ay/=n;az/=n;
   double fx=ay*self.z-az*self.y,fy=az*self.x-ax*self.z,fz=ax*self.y-ay*self.x;
   double tx=ay*other.z-az*other.y,ty=az*other.x-ax*other.z,tz=ax*other.y-ay*other.x;
   double dot=fx*tx+fy*ty+fz*tz,sine=ax*(fy*tz-fz*ty)+ay*(fz*tx-fx*tz)+az*(fx*ty-fy*tx);
   return (float)(Math.Atan2(sine,dot)*180.0/Math.PI);
  }
  public static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> source){
   var native=AccessTools.Method(typeof(TargetCalc),"GetAngleOnAxis");var codes=new List<CodeInstruction>(source);int count=0;foreach(var c in codes)if(c.Calls(native))count++;
   if(count!=4)throw new InvalidOperationException("SPG127 precise angles: expected four native axis-angle calls, found "+count);
   foreach(var c in codes){if(!c.Calls(native)){yield return c;continue;}var load=new CodeInstruction(OpCodes.Ldarg_0);load.labels.AddRange(c.labels);load.blocks.AddRange(c.blocks);yield return load;yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Spg127PreciseAngles),nameof(Angle)));}
  }
 }
 public sealed partial class Spg127Mechanisms:MonoBehaviour {
  public Transform yaw,magazine;public Gun gun;public Transform[] axes,bases,tips,rods,eyes;public float rodOffset=.825f;int ammo=-1,index;WeaponInfo privateInfo;
  static readonly System.Reflection.FieldInfo MuzzleVelocity=AccessTools.Field(typeof(Gun),"muzzleVelocity"),Solver=AccessTools.Field(typeof(Turret),"aimSolver"),SolverInfo=AccessTools.Field(typeof(AimSolver),"weaponInfo");
  float nextFireDiagnostic;
  public Spg127Ballistics.Solution ballisticSolution;
  public void ReportFireSafety(bool blocked,RaycastHit hit){if(Time.unscaledTime<nextFireDiagnostic)return;nextFireDiagnostic=Time.unscaledTime+10;Spg127Plugin.Log?.LogInfo("SPG127 firing gate: ammo="+(gun?gun.GetAmmoTotal():0)+" muzzle="+(blocked?"blocked by "+hit.collider.name+" at "+hit.distance.ToString("F1")+"m":"clear")+"; native target/alignment/lock checks passed.");}
  void OnDestroy(){DisposeFireControl();if(privateInfo){if(Application.isPlaying)Destroy(privateInfo);else DestroyImmediate(privateInfo);}}
  void LateUpdate(){UpdateMechanisms();}
  public void UpdateMechanisms(){
   if(!yaw||axes==null||bases==null||tips==null||rods==null||eyes==null)return;
   int count=Math.Min(axes.Length,Math.Min(bases.Length,Math.Min(tips.Length,Math.Min(rods.Length,eyes.Length))));
   for(int i=0;i<count;i++){
    if(!axes[i]||!bases[i]||!tips[i])continue;var d=tips[i].position-bases[i].position;float distance=d.magnitude;if(distance<.001f)continue;
    axes[i].position=bases[i].position;var direction=d/distance;var forward=Vector3.Cross(yaw.right,direction).normalized;if(forward.sqrMagnitude>.5f)axes[i].rotation=Quaternion.LookRotation(forward,direction);
    if(rods[i])rods[i].localPosition=new Vector3(0,distance-rodOffset,0);if(eyes[i])eyes[i].localPosition=new Vector3(0,distance,0);
   }
   if(gun&&magazine){int now=gun.GetAmmoTotal();if(ammo>=0&&now<ammo)index=(index+ammo-now)%10;ammo=now;magazine.localRotation=Quaternion.AngleAxis(-36f*index,Vector3.forward);}
  }
 }
 // Owned URP materials do not implement the native _HitPoints shader property.
 // Tint per renderer instance without touching health or shared material assets.
 public sealed class Spg127DamageAppearance:MonoBehaviour {
  public UnitPart part;public Renderer[] visuals;public float fullHitPoints=100f;
  MaterialPropertyBlock block;Color[] original;float last=-1,next;
  static readonly int BaseColor=Shader.PropertyToID("_BaseColor"),LegacyColor=Shader.PropertyToID("_Color");
  public void RefreshAppearance(){
   if(!part||visuals==null)return;
   if(block==null){block=new MaterialPropertyBlock();original=new Color[visuals.Length];for(int i=0;i<visuals.Length;i++){var r=visuals[i];var m=r?r.sharedMaterial:null;original[i]=m&&m.HasProperty(BaseColor)?m.GetColor(BaseColor):Color.white;}}
   float amount=Mathf.Clamp01(1f-part.hitPoints/Mathf.Max(1,fullHitPoints));if(Mathf.Abs(amount-last)<.001f)return;last=amount;
   for(int i=0;i<visuals.Length;i++){var r=visuals[i];if(!r)continue;r.GetPropertyBlock(block);var color=Color.Lerp(original[i],new Color(.16f,.14f,.12f,original[i].a),amount*.85f);block.SetColor(BaseColor,color);block.SetColor(LegacyColor,color);r.SetPropertyBlock(block);}
  }
  void LateUpdate(){if(Time.unscaledTime<next)return;next=Time.unscaledTime+.25f;RefreshAppearance();}
 }
 // Native projectile collision looks for IDamageable on the hit collider's
 // GameObject. Forward child hitboxes to the existing registered turret part.
 public sealed class Spg127DamageHitbox:MonoBehaviour,IDamageable {
  public UnitPart part;
  public void TakeDamage(float a,float b,float c,float d,float e,PersistentID source){if(part)((IDamageable)part).TakeDamage(a,b,c,d,e,source);}
  public void ApplyDamage(float a,float b,float c,float d){if(part)((IDamageable)part).ApplyDamage(a,b,c,d);}
  public void TakeShockwave(Vector3 a,float b,float c){if(part)((IDamageable)part).TakeShockwave(a,b,c);}
  public void Break(Vector3 a,Vector3 b){if(part)((IDamageable)part).Break(a,b);}
  public ArmorProperties GetArmorProperties(){return part?((IDamageable)part).GetArmorProperties():default(ArmorProperties);}
  public Unit GetUnit(){return part?((IDamageable)part).GetUnit():null;}
  public float GetMass(){return part?((IDamageable)part).GetMass():0;}
  public Transform GetTransform(){return part?((IDamageable)part).GetTransform():transform;}
 }
}
