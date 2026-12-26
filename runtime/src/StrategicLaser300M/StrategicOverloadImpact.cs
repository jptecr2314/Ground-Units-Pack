using System;using System.Collections.Generic;using HarmonyLib;using UnityEngine;using UnityEngine.Rendering;
namespace JpT.Mods.NuclearOption.StrategicLaser300M {
 // Fictional OP-only impact profile. Not a conversion from joules to TNT.
 public sealed class StrategicOverloadImpact:MonoBehaviour {
  StrategicLaserController controller;int lastRelease=-1;bool pending;GlobalPosition point;float fraction;
  static readonly System.Reflection.FieldInfo Hit=AccessTools.Field(typeof(Laser),"hitTransform"),Offset=AccessTools.Field(typeof(Laser),"hitOffset");
  public static int TotalBursts{get;private set;}
  public int Bursts{get;private set;}public int LastDamagedParts{get;private set;}public Vector3 LastPoint{get;private set;}
  public static void Queue(Laser laser){
   if(!laser||!laser.attachedUnit)return;var c=laser.attachedUnit.GetComponent<StrategicLaserController>();
   if(!c||!c.IsOverpowered||!c.owner.IsServer||!c.Sequence||c.Sequence.Releases<=0)return;
   var hit=Hit.GetValue(laser) as Transform;if(!hit)return;
   var impact=c.GetComponent<StrategicOverloadImpact>()??c.gameObject.AddComponent<StrategicOverloadImpact>();
   if(impact.lastRelease==c.Sequence.Releases)return;impact.controller=c;impact.lastRelease=c.Sequence.Releases;
   impact.point=hit.TransformPoint((Vector3)Offset.GetValue(laser)).ToGlobalPosition();impact.fraction=c.Cycle.ShotPowerFraction;impact.pending=true;
  }
  void LateUpdate(){if(!pending)return;pending=false;if(!controller||!controller.IsOverpowered)return;Burst();}
  void Burst(){
   Vector3 p=point.ToLocalPosition();float scale=Mathf.Pow(Mathf.Clamp(fraction,.05f,1),1f/3f),radius=300*scale;LastPoint=p;
   // Exactly one bounded area query per real impact; no fragmentation ray storm.
   var buffer=new Collider[512];int count=Physics.OverlapSphereNonAlloc(p,radius,buffer,~PhysicsLayers.ExclusionZonesMask.value,QueryTriggerInteraction.Ignore);
   var used=new HashSet<object>();int affected=0;
   for(int i=0;i<count;i++){var collider=buffer[i];if(!collider)continue;var damageable=collider.GetComponent<IDamageable>();if(damageable==null)continue;var part=collider.GetComponentInParent<UnitPart>();object key=part?(object)part:damageable;if(!used.Add(key))continue;
    float distance=Vector3.Distance(p,collider.bounds.ClosestPoint(p)),falloff=Mathf.Pow(Mathf.Clamp01(1-distance/radius),2);
    if(falloff<=0)continue;damageable.TakeDamage(0,12000*fraction*falloff,1,60000*fraction*falloff,0,controller.owner.persistentID);affected++;
   }
   LastDamagedParts=affected;Bursts++;TotalBursts++;
   var go=new GameObject("SL300 OP impact plasma and ejecta");var visual=go.AddComponent<StrategicOverloadVisual>();visual.Initialize(point,scale);
   StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER_OP impact: point="+p.ToString("F2")+", radius_m="+radius.ToString("F1")+", affected_parts="+affected+", pulse="+lastRelease+", query_saturated="+(count==buffer.Length));
  }
 }
 public sealed class StrategicOverloadVisual:MonoBehaviour {
  GlobalPosition point;StrategicNativeEffectInstance native;
  public int ParticleBudget=>native?native.ParticleBudget:0;
  public string NativeSource=>native?native.SourceName:"unavailable";
  public bool HasCondensationWave=>false;
  public bool MaterialSupported=>native&&System.Array.TrueForAll(native.Systems,p=>{var r=p?p.GetComponent<ParticleSystemRenderer>():null;return r&&r.sharedMaterial&&r.sharedMaterial.shader&&r.sharedMaterial.shader.isSupported;});
  public const float FlashSeconds=.28f,EffectLifetime=10f;
  public void Initialize(GlobalPosition p,float size,GameObject donor=null){point=p;transform.position=p.ToLocalPosition();donor=donor?donor:StrategicNativeEffects.FindImpact();
   native=StrategicNativeEffects.Create(donor,transform,Vector3.zero,Quaternion.identity,3*Mathf.Clamp(size,.2f,1),384,false,8);
   if(native){native.Play();StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER_OP native impact: source="+NativeSource+", particle_budget="+ParticleBudget);}
   else StrategicLaserPlugin.Log?.LogWarning("STRATEGIC_LASER_OP native impact asset unavailable; no procedural replacement spawned");
   PlayNativeImpactAudio(p);if(Application.isPlaying)Destroy(gameObject,EffectLifetime);
  }
  void PlayNativeImpactAudio(GlobalPosition p){try{var clips=StrategicLaserSound.Clips;if(clips==null||clips.Length==0)return;var go=new GameObject("OP impact native delayed audio");go.transform.position=p.ToLocalPosition();var source=go.AddComponent<AudioSource>();source.playOnAwake=false;source.volume=StrategicLaserPlugin.AudioLevel;source.maxDistance=120000;source.minDistance=120;source.pitch=.75f;
   var audio=go.AddComponent<ExplosionAudio>();var field=AccessTools.Field(typeof(ExplosionAudio),"explosionSounds");var item=Activator.CreateInstance(field.FieldType.GetElementType());AccessTools.Field(item.GetType(),"source").SetValue(item,source);AccessTools.Field(item.GetType(),"clips").SetValue(item,new[]{clips[clips.Length-1]});AccessTools.Field(item.GetType(),"yield").SetValue(item,20000f);var array=Array.CreateInstance(item.GetType(),1);array.SetValue(item,0);field.SetValue(audio,array);go.AddComponent<StrategicImpactAudioAnchor>().point=p;Destroy(go,420);
   }catch(Exception e){StrategicLaserPlugin.Log?.LogWarning("OP impact audio: "+e.Message);}}
  void Update(){transform.position=point.ToLocalPosition();}
  void OnDestroy(){if(native)native.Dispose();}
 }
 public sealed class StrategicImpactAudioAnchor:MonoBehaviour {public GlobalPosition point;void Update(){transform.position=point.ToLocalPosition();}}
}