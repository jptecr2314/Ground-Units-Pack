using System;using System.Runtime.CompilerServices;using HarmonyLib;using UnityEngine;using UnityEngine.Rendering;
namespace JpT.Mods.NuclearOption.StrategicLaser300M {
 // Only a real, direct OP beam contact may mark a part. Radial overload damage,
 // conducted heat and every other laser keep the native fragmentation path.
 public static class StrategicDisintegration {
  sealed class MarkInfo {public Renderer[] Renderers;public Collider[] Colliders;public GlobalPosition Point;public Vector3 Size,LocalCentre;public float Expires;public bool Done;}
  public sealed class FragmentState {internal GameObject[] Effects;internal bool Changed;}
  static readonly ConditionalWeakTable<UnitPart,MarkInfo> marks=new ConditionalWeakTable<UnitPart,MarkInfo>();
  static readonly System.Reflection.FieldInfo Effects=AccessTools.Field(typeof(UnitPart),"disintegrationEffects"),Fragmented=AccessTools.Field(typeof(UnitPart),"fragmented"),Integrity=AccessTools.Field(typeof(UnitPart),"integrityThreshold");
  static readonly GameObject[] NoEffects=new GameObject[0];
  public static int MarkedParts{get;private set;}public static int DisintegratedParts{get;private set;}public static int HiddenRenderers{get;private set;}public static int DisabledColliders{get;private set;}public static int SuppressedNativeEffects{get;private set;}
  public static void Install(Harmony harmony){harmony.Patch(AccessTools.Method(typeof(UnitPart),"SpawnFragments"),prefix:new HarmonyMethod(typeof(StrategicDisintegration),nameof(BeforeFragments)),postfix:new HarmonyMethod(typeof(StrategicDisintegration),nameof(AfterFragments)),finalizer:new HarmonyMethod(typeof(StrategicDisintegration),nameof(FinishFragments)));}
  public static void Mark(Laser laser,UnitPart part){
   if(!laser||!laser.attachedUnit||!part||!part.parentUnit||part.parentUnit!=laser.GetTarget())return;
   var c=laser.attachedUnit.GetComponent<StrategicLaserController>();if(!c||!c.IsOverpowered||!c.owner||!c.owner.IsServer||!c.Sequence||c.Sequence.Releases<=0)return;
   MarkInfo info;if(!marks.TryGetValue(part,out info)){
    var renderers=part.GetComponentsInChildren<Renderer>(true);var colliders=part.GetComponentsInChildren<Collider>(true);Bounds b=new Bounds(part.transform.position,Vector3.one);bool found=false;
    foreach(var collider in colliders){if(!collider||collider.GetComponentInParent<UnitPart>()!=part||!collider.enabled||collider.isTrigger)continue;if(!found){b=collider.bounds;found=true;}else b.Encapsulate(collider.bounds);}
    info=new MarkInfo{Renderers=renderers,Colliders=colliders,Point=b.center.ToGlobalPosition(),Size=b.size,LocalCentre=part.transform.InverseTransformPoint(b.center)};marks.Add(part,info);MarkedParts++;
   }info.Expires=Time.timeSinceLevelLoad+.5f;
   // A previously fragmented section can still retain solid geometry in a mod.
   // Clean only its own still-attached geometry; never search for old debris.
   if((bool)Fragmented.GetValue(part)&&Destroyed(part))Disappear(part,info);
  }
  static bool Destroyed(UnitPart part)=>part&&part.hitPoints<(float)Integrity.GetValue(part);
  public static void BeforeFragments(UnitPart __instance,out FragmentState __state){
   __state=null;MarkInfo info;if(!__instance||!Destroyed(__instance)||!marks.TryGetValue(__instance,out info)||info.Done||Time.timeSinceLevelLoad>info.Expires)return;
   var effects=Effects.GetValue(__instance) as GameObject[];__state=new FragmentState{Effects=effects,Changed=true};Effects.SetValue(__instance,NoEffects);SuppressedNativeEffects+=effects==null?0:effects.Length;
  }
  static void Restore(UnitPart part,FragmentState state){if(part&&state!=null&&state.Changed){Effects.SetValue(part,state.Effects);state.Changed=false;}}
  public static void AfterFragments(UnitPart __instance,FragmentState __state){Restore(__instance,__state);MarkInfo info;if(__state!=null&&__instance&&Destroyed(__instance)&&(bool)Fragmented.GetValue(__instance)&&marks.TryGetValue(__instance,out info))Disappear(__instance,info);}
  public static Exception FinishFragments(UnitPart __instance,FragmentState __state,Exception __exception){Restore(__instance,__state);return __exception;}
  static void Disappear(UnitPart part,MarkInfo info){
   if(info.Done)return;info.Done=true;
   // Keep the UnitPart, its damage registration, native critical list and ship
   // jobs alive. Hiding a renderer always accompanies disabling its own solid
   // collision. Nested UnitParts belong to other sections and are untouched.
   // Include native DamageParticles created earlier in ApplyDamage, after Mark.
   // This is one bounded-to-the-part scan on destruction, never every frame.
   foreach(var renderer in part.GetComponentsInChildren<Renderer>(true))if(renderer&&renderer.GetComponentInParent<UnitPart>()==part){renderer.enabled=false;HiddenRenderers++;}
   foreach(var collider in part.GetComponentsInChildren<Collider>(true))if(collider&&collider.GetComponentInParent<UnitPart>()==part){collider.enabled=false;DisabledColliders++;}
   foreach(var particles in part.GetComponentsInChildren<ParticleSystem>(true))if(particles&&particles.GetComponentInParent<UnitPart>()==part)particles.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
   foreach(var damage in part.GetComponentsInChildren<DamageParticles>(true))if(damage&&damage.GetComponentInParent<UnitPart>()==part)damage.enabled=false;
   info.Point=part.transform.TransformPoint(info.LocalCentre).ToGlobalPosition();DisintegratedParts++;StrategicDisintegrationVapour.Emit(info.Point,info.Size);
   StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER_OP disintegrated: part="+part.name+", renderers="+HiddenRenderers+", colliders="+DisabledColliders+", total_parts="+DisintegratedParts);
  }
 }
 // Direct-hit disappearance uses a small native steam burst, with a global cap.
 public sealed class StrategicDisintegrationVapour:MonoBehaviour {
  public const int MaximumBursts=12,ParticlesPerBurst=24;public static int LiveBursts{get;private set;}public static int TotalBursts{get;private set;}public static int DroppedCosmeticBursts{get;private set;}
  GlobalPosition anchor;StrategicNativeEffectInstance native;bool counted;
  public static void Emit(GlobalPosition point,Vector3 size){
   if(LiveBursts>=MaximumBursts){DroppedCosmeticBursts++;return;}var donor=StrategicNativeEffects.FindCooling();if(!donor)return;
   var go=new GameObject("SL300 OP native section steam");go.transform.position=point.ToLocalPosition();var fx=go.AddComponent<StrategicDisintegrationVapour>();fx.anchor=point;
   fx.native=StrategicNativeEffects.Create(donor,go.transform,Vector3.zero,Quaternion.identity,Mathf.Clamp(size.magnitude*.15f,2,10),ParticlesPerBurst,false,3);
   if(!fx.native){StrategicNativeEffects.Release(go);return;}fx.counted=true;LiveBursts++;TotalBursts++;fx.native.Play();if(Application.isPlaying)Destroy(go,4);
  }
  void Update(){transform.position=anchor.ToLocalPosition();}
  void OnDestroy(){if(counted){LiveBursts--;counted=false;}if(native)native.Dispose();}
 }
}