using System;using System.Linq;using UnityEngine;
namespace JpT.Mods.NuclearOption.StrategicLaser300M {
 // OP-only cooling reuses the native naval barrel-steam donor. The four outlets
 // follow the moving emitter. No changes to donor materials or normal vents.
 public sealed class StrategicNativeCooling:IDisposable {
  StrategicNativeEffectInstance[] vents;public bool Ready=>vents!=null&&vents.All(v=>v);
  public int LiveParticles=>vents==null?0:vents.Where(v=>v).Sum(v=>v.Systems.Sum(p=>p?p.particleCount:0));
  public bool MaterialSupported=>Ready&&vents.SelectMany(v=>v.Systems).All(p=>{var r=p.GetComponent<ParticleSystemRenderer>();return r&&r.sharedMaterial&&r.sharedMaterial.shader&&r.sharedMaterial.shader.isSupported;});
  public string SourceName=>Ready?vents[0].SourceName:"unavailable";
  public void Prepare(Transform emitter){if(Ready||!emitter)return;var donor=StrategicNativeEffects.FindCooling();if(!donor)return;
   var positions=new[]{new Vector3(-13.35f,-4,16),new Vector3(13.35f,-4,16),new Vector3(-13.35f,-4,-16),new Vector3(13.35f,-4,-16)};
   vents=positions.Select(p=>StrategicNativeEffects.Create(donor,emitter,p,Quaternion.identity,8,80,true,5)).ToArray();
   StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER_OP native cooling: source="+SourceName+", outlets=4, particle_budget=320");
  }
  public void Play(){if(vents!=null)foreach(var v in vents)if(v)v.Play();}
  public void Stop(bool clear=false){if(vents!=null)foreach(var v in vents)if(v)v.Stop(clear);}
  public void Dispose(){if(vents!=null)foreach(var v in vents)if(v)v.Dispose();vents=null;}
 }
}
