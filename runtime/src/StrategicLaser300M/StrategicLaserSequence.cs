using System;using System.Linq;using UnityEngine;using UnityEngine.Rendering;
namespace Japensou.NuclearOption.StrategicLaser300M {
 public sealed class StrategicLaserSequence:MonoBehaviour {
  public StrategicLaserController controller;public bool IsCharging{get;private set;}public Unit PendingTarget{get;private set;}
  public int Preparations{get;private set;}public int AbortedPreparations{get;private set;}public int Releases{get;private set;}public int VentBursts{get;private set;}
  public float LastPreparationStarted{get;private set;}public float LastReleased{get;private set;}=-1;
  public float ChargeProgress=>IsCharging?Mathf.Clamp01((Time.timeSinceLevelLoad-LastPreparationStarted)/Duration):0;
  public float Duration{get;private set;}=11;
  public float ResidualDuration=>StrategicCinematicTiming.Residual(controller!=null?controller.Cycle.ShotPowerFraction:1);
  float ventAt=-1;
  public bool CoolingActive=>Time.timeSinceLevelLoad<coolUntil;
  public int LiveSteamParticles=>controller&&controller.IsOverpowered?nativeCooling?.LiveParticles??0:vents==null?0:vents.Sum(p=>p?p.particleCount:0);
  public bool VentMaterialSupported=>controller&&controller.IsOverpowered?nativeCooling!=null&&nativeCooling.MaterialSupported:steamMaterial&&steamMaterial.shader&&steamMaterial.shader.isSupported;
  StrategicNativeCooling nativeCooling;
  float restartAfter,misalignedAt=-1,coolUntil=-100;bool released;ParticleSystem[] vents;Material steamMaterial;Texture2D cloud;
  public bool CoolingPrepared=>controller&&controller.IsOverpowered?nativeCooling!=null&&nativeCooling.Ready:vents!=null&&steamMaterial&&cloud;
  // Build on spawn, spread one frame after controller setup. The first actual
  // shot only enables these existing emitters; no texture/material search then.
  System.Collections.IEnumerator Start(){yield return null;if(controller&&controller.IsOwned)EnsureSteam();}
  StrategicLaserSound Sound=>controller?controller.GetComponent<StrategicLaserSound>():null;
  public bool Authorize(Unit target,float now){
   if(now<restartAfter)return false;
   if(!IsCharging||PendingTarget!=target){Cancel("target changed");IsCharging=true;PendingTarget=target;Duration=StrategicCinematicTiming.Preparation(controller.TargetPowerFraction(target),StrategicLaserPlugin.Value(StrategicLaserPlugin.WindupSeconds,11));LastPreparationStarted=now;misalignedAt=-1;Preparations++;Sound?.BeginWindup(Duration);StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER sequence CHARGING "+target.unitName+", windup_s="+Duration.ToString("F1"));return false;}
   return now-LastPreparationStarted>=Duration;
  }
  public void Release(){if(!IsCharging)return;IsCharging=false;PendingTarget=null;released=true;LastReleased=Time.timeSinceLevelLoad;Releases++;}
  public void Cancel(string why){if(!IsCharging)return;IsCharging=false;PendingTarget=null;AbortedPreparations++;restartAfter=Time.timeSinceLevelLoad+.75f;Sound?.EndWindup();StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER preparation cancelled: "+why);}
  void Update(){
   if(!controller||!controller.owner||controller.owner.disabled||!controller.enabled){Cancel("installation unavailable");ventAt=-1;StopSteam();return;}
   if(IsCharging){if(Time.timeSinceLevelLoad-LastPreparationStarted>Duration+3){Cancel("release window missed");return;}if(!PendingTarget||controller.turret.GetTarget()!=PendingTarget||!controller.CandidateAllowed(PendingTarget)){Cancel("target/line of sight lost");return;}
    float angle=Vector3.Angle(controller.muzzle.forward,controller.BeamAimPoint(PendingTarget)-controller.muzzle.position);
    if(angle>.25f){if(misalignedAt<0)misalignedAt=Time.timeSinceLevelLoad;if(Time.timeSinceLevelLoad-misalignedAt>1)Cancel("alignment lost");}else misalignedAt=-1;
   }
   if(ventAt>=0&&Time.timeSinceLevelLoad>=ventAt){ventAt=-1;StartVapour();}
   if(!CoolingActive)StopSteam();
  }
  public void AfterPulse(){if(!released)return;released=false;if(!controller||!controller.owner||controller.owner.disabled)return;ventAt=Time.timeSinceLevelLoad+ResidualDuration;}
  void StartVapour(){if(!controller||!controller.owner||controller.owner.disabled)return;EnsureSteam();coolUntil=Time.timeSinceLevelLoad+StrategicLaserPlugin.Value(StrategicLaserPlugin.VentSeconds,8);VentBursts++;if(controller.IsOverpowered){nativeCooling?.Play();}else foreach(var p in vents){var e=p.emission;e.enabled=true;p.Play();}Sound?.PlayVents();}
  void EnsureSteam(){if(vents!=null)return;
   if(controller&&controller.IsOverpowered){if(nativeCooling==null)nativeCooling=new StrategicNativeCooling();nativeCooling.Prepare(controller.elevation);return;}
   var native=Resources.FindObjectsOfTypeAll<ParticleSystemRenderer>().Select(p=>p.sharedMaterial).FirstOrDefault(m=>m&&m.shader&&m.shader.isSupported&&(m.name.ToLowerInvariant().Contains("smoke")||m.name.ToLowerInvariant().Contains("steam")));
   var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");if(!shader||!shader.isSupported)shader=native?native.shader:null;if(!shader)throw new InvalidOperationException("Native smoke particle shader missing");steamMaterial=new Material(shader){name="SL300 white cooling steam"};
   if(steamMaterial.HasProperty("_Surface"))steamMaterial.SetFloat("_Surface",1);steamMaterial.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);steamMaterial.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);steamMaterial.SetInt("_ZWrite",0);steamMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");steamMaterial.renderQueue=3000;
   cloud=new Texture2D(64,64,TextureFormat.RGBA32,false,true){name="SL300 soft vapour",wrapMode=TextureWrapMode.Clamp};var pixels=new Color[64*64];for(int y=0;y<64;y++)for(int x=0;x<64;x++){float a=(x-31.5f)/31.5f,b=(y-31.5f)/31.5f;float alpha=Mathf.Pow(Mathf.Clamp01(1-a*a-b*b),2)*(.6f+.4f*Mathf.PerlinNoise(x*.12f,y*.12f));pixels[y*64+x]=new Color(1,1,1,alpha);}cloud.SetPixels(pixels);cloud.Apply();if(steamMaterial.HasProperty("_BaseMap"))steamMaterial.SetTexture("_BaseMap",cloud);if(steamMaterial.HasProperty("_MainTex"))steamMaterial.SetTexture("_MainTex",cloud);
   if(steamMaterial.HasProperty("_BaseColor"))steamMaterial.SetColor("_BaseColor",Color.white);if(steamMaterial.HasProperty("_Color"))steamMaterial.SetColor("_Color",Color.white);
   // Four existing thermal slots on the moving source housing. No outlets remain
   // at the erased side buildings; all points follow both traverse and elevation.
   vents=new[]{Vent(controller.elevation,new Vector3(-13.35f,-4,16)),Vent(controller.elevation,new Vector3(13.35f,-4,16)),Vent(controller.elevation,new Vector3(-13.35f,-4,-16)),Vent(controller.elevation,new Vector3(13.35f,-4,-16))};
  }
  ParticleSystem Vent(Transform parent,Vector3 position){var go=new GameObject("SL300 cooling outlet");go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localRotation=Quaternion.FromToRotation(Vector3.forward,Vector3.up);var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var m=ps.main;m.playOnAwake=false;m.loop=true;m.duration=8;m.startLifetime=new ParticleSystem.MinMaxCurve(3,5);m.startSpeed=new ParticleSystem.MinMaxCurve(13,22);m.startSize=new ParticleSystem.MinMaxCurve(6,10);m.startColor=new Color(.9f,.94f,.97f,.78f);m.gravityModifier=-.07f;m.maxParticles=120;m.simulationSpace=ParticleSystemSimulationSpace.World;var e=ps.emission;e.enabled=false;e.rateOverTime=22;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=18;shape.radius=1.5f;var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.45f),new Keyframe(1,2.5f)));var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.1f),new GradientAlphaKey(.45f,.65f),new GradientAlphaKey(0,1)});color.color=gradient;var noise=ps.noise;noise.enabled=true;noise.strength=1.8f;noise.frequency=.15f;noise.scrollSpeed=.2f;var r=go.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=steamMaterial;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return ps;}
  void StopSteam(){nativeCooling?.Stop();if(vents!=null)foreach(var p in vents)if(p){var e=p.emission;e.enabled=false;if(p.isPlaying)p.Stop(false,ParticleSystemStopBehavior.StopEmitting);}}
  void OnDisable(){Cancel("disabled");released=false;ventAt=-1;coolUntil=-100;StopSteam();if(vents!=null)foreach(var p in vents)if(p)p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
  void OnDestroy(){nativeCooling?.Dispose();if(steamMaterial)Destroy(steamMaterial);if(cloud)Destroy(cloud);}
 }
}
