using System;using System.Collections.Generic;using UnityEngine;using UnityEngine.SceneManagement;
namespace JpT.Mods.NuclearOption.StrategicLaser300M {
 // Resolve native assets once, never select a live unit or one of our clones.
 // The actual native textures, materials, shapes and particle curves are reused.
 public static class StrategicNativeEffects {
  static GameObject cooling,impact;static int scene=int.MinValue;static float retryAfter;
  public static int AssetScans{get;private set;}
  public static GameObject FindCooling(){Resolve();return cooling;}
  public static GameObject FindImpact(){Resolve();return impact;}
  static void Resolve(){
   int current=SceneManager.GetActiveScene().handle;bool changed=scene!=current;
   if(!changed&&((cooling&&impact)||Time.realtimeSinceStartup<retryAfter))return;
   scene=current;retryAfter=Time.realtimeSinceStartup+5;AssetScans++;
   GameObject barrel=null,interior=null,large=null,medium=null,explosion=null;
   foreach(var go in Resources.FindObjectsOfTypeAll<GameObject>()){
    if(!go||go.scene.IsValid())continue;string n=go.name;
    if(n=="barrelSteam"&&HasParticles(go)){if(!barrel||NativeTurret(go))barrel=go;}
    else if((n=="InteriorSteam"||n=="interiorSteam")&&HasParticles(go))interior=go;
    else if(n=="explosion_1000kg"&&HasParticles(go))explosion=go;
    else if(n=="fireball_large"&&HasParticles(go))large=go;
    else if(n=="fireball_medium"&&HasParticles(go))medium=go;
   }
   cooling=barrel?barrel:interior;impact=explosion?explosion:large?large:medium;
   if(!cooling){var assets=GameAssets.i;if(assets&&assets.contactSmoke&&HasParticles(assets.contactSmoke))cooling=assets.contactSmoke;}
  }
  static bool NativeTurret(GameObject go){for(var t=go.transform.parent;t;t=t.parent){var n=t.name.ToLowerInvariant();if(n.Contains("turret_57mm")||n.Contains("turret_76mm"))return true;}return false;}
  static bool HasParticles(GameObject go)=>go.GetComponentInChildren<ParticleSystem>(true);
  public static StrategicNativeEffectInstance Create(GameObject donor,Transform parent,Vector3 localPosition,Quaternion localRotation,float scale,int particleBudget,bool loop,float maxLife){
   if(!donor||!HasParticles(donor)||particleBudget<=0)return null;
   var container=new GameObject("SL300 isolated native effect");container.SetActive(false);
   container.transform.SetParent(parent,false);container.transform.localPosition=localPosition;container.transform.localRotation=localRotation;container.transform.localScale=Vector3.one*Mathf.Clamp(scale,.01f,30);
   var instance=container.AddComponent<StrategicNativeEffectInstance>();
   try{
    // Inactive parent prevents Awake/OnEnable on the donor's Shockwave,
    // DamageParticles and other scripts. Strip them before activation.
    var clone=UnityEngine.Object.Instantiate(donor,container.transform,false);clone.name=donor.name+" [OP native visual]";clone.transform.localPosition=Vector3.zero;clone.transform.localRotation=Quaternion.identity;clone.SetActive(true);
    int removed=0;
    foreach(var component in clone.GetComponentsInChildren<Component>(true)){
     if(!component||component is Transform||component is ParticleSystem||component is ParticleSystemRenderer)continue;
     if(component is Light light){light.enabled=false;light.shadows=LightShadows.None;continue;}
     if(component is Behaviour behaviour)behaviour.enabled=false;
     if(component is Collider collider)collider.enabled=false;
     if(component is MonoBehaviour)removed++;
     // Only the private clone is modified. DestroyImmediate is deliberate:
     // Destroy would let destructive Awake callbacks run on activation.
     UnityEngine.Object.DestroyImmediate(component);
    }
    var systems=clone.GetComponentsInChildren<ParticleSystem>(true);int total=0;foreach(var ps in systems)total+=Mathf.Max(0,ps.main.maxParticles);
    int remaining=particleBudget,remainingWeight=total;var triggered=new HashSet<ParticleSystem>();int actualBudget=0;
    foreach(var ps in systems){
     ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);var main=ps.main;int weight=Mathf.Max(0,main.maxParticles);
     int cap=remainingWeight>0?Mathf.Min(weight,(int)((long)remaining*weight/remainingWeight)):0;remainingWeight-=weight;remaining-=cap;
     main.playOnAwake=false;main.stopAction=ParticleSystemStopAction.None;main.loop=loop;main.scalingMode=ParticleSystemScalingMode.Hierarchy;main.maxParticles=cap;main.startLifetime=Limit(main.startLifetime,Mathf.Max(.1f,maxLife));actualBudget+=cap;
     var emission=ps.emission;emission.enabled=cap>0;
     if(loop)emission.rateOverTime=Limit(emission.rateOverTime,Mathf.Max(1,cap/Mathf.Max(.25f,Mathf.Min(maxLife,5))));
     var bursts=new ParticleSystem.Burst[emission.burstCount];emission.GetBursts(bursts);for(int i=0;i<bursts.Length;i++){var burst=bursts[i];burst.count=Limit(burst.count,cap);bursts[i]=burst;}emission.SetBursts(bursts);
     // Anchor particles to native Datum across floating-origin shifts.
     if(Datum.origin){main.simulationSpace=ParticleSystemSimulationSpace.Custom;main.customSimulationSpace=Datum.origin;}else main.simulationSpace=ParticleSystemSimulationSpace.Local;
     var collision=ps.collision;collision.enabled=false;
     var lights=ps.lights;lights.enabled=false;
     var sub=ps.subEmitters;var localTriggers=new List<ParticleSystem>();bool valid=true;
     try{for(int i=sub.subEmittersCount-1;i>=0;i--){var child=sub.GetSubEmitterSystem(i);if(!child||!child.transform.IsChildOf(clone.transform))sub.RemoveSubEmitter(i);else localTriggers.Add(child);}}
     catch(IndexOutOfRangeException){sub.enabled=false;valid=false;}
     catch(ArgumentOutOfRangeException){sub.enabled=false;valid=false;}
     if(valid)foreach(var child in localTriggers)triggered.Add(child);
    }
    instance.Configure(donor.name,systems,triggered,actualBudget,removed);container.SetActive(true);return instance;
   }catch(Exception e){var warning="Native OP effect clone failed: "+donor.name+": "+e;if(StrategicLaserPlugin.Log!=null)StrategicLaserPlugin.Log.LogWarning(warning);else Debug.LogWarning(warning);Release(container);return null;}
  }
  static ParticleSystem.MinMaxCurve Limit(ParticleSystem.MinMaxCurve curve,float maximum){
   maximum=Mathf.Max(0,maximum);
   if(curve.mode==ParticleSystemCurveMode.Constant)return new ParticleSystem.MinMaxCurve(Mathf.Min(curve.constant,maximum));
   if(curve.mode==ParticleSystemCurveMode.TwoConstants)return new ParticleSystem.MinMaxCurve(Mathf.Min(curve.constantMin,maximum),Mathf.Min(curve.constantMax,maximum));
   float peak=0;for(int i=0;i<=32;i++)peak=Mathf.Max(peak,curve.Evaluate(i/32f));if(peak>maximum&&peak>0)curve.curveMultiplier*=maximum/peak;return curve;
  }
  internal static void Release(UnityEngine.Object value){if(!value)return;if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
 }
 public sealed class StrategicNativeEffectInstance:MonoBehaviour,IDisposable {
  public string SourceName{get;private set;}public ParticleSystem[] Systems{get;private set;}=new ParticleSystem[0];public int ParticleBudget{get;private set;}public int RemovedBehaviours{get;private set;}
  public bool HasPhysics=>GetComponentInChildren<Collider>(true)||GetComponentInChildren<Rigidbody>(true);
  HashSet<ParticleSystem> triggered;bool disposed;
  internal void Configure(string source,ParticleSystem[] systems,HashSet<ParticleSystem> subEmitters,int budget,int removed){SourceName=source;Systems=systems;triggered=subEmitters;ParticleBudget=budget;RemovedBehaviours=removed;}
  public void Play(){if(disposed)return;foreach(var ps in Systems)if(ps&&ps.gameObject.activeInHierarchy&&ps.main.maxParticles>0&&!triggered.Contains(ps))ps.Play(false);}
  public void Stop(bool clear=false){if(disposed)return;foreach(var ps in Systems)if(ps)ps.Stop(false,clear?ParticleSystemStopBehavior.StopEmittingAndClear:ParticleSystemStopBehavior.StopEmitting);}
  public void Dispose(){if(disposed)return;Stop(true);disposed=true;StrategicNativeEffects.Release(gameObject);}
 }
}
