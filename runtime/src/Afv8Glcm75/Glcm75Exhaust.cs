using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
namespace Japensou.NuclearOption.Glcm75 {
 // Visual-only emitters; actual motor timing and IR sources remain native.
 public static class Glcm75Exhaust {
  static Material ejectionMaterial;
  static Texture2D fireMask;
  static TrailEmitter NativeSmoke(){
   var donor=((MissileDefinition)Encyclopedia.Lookup["ARH1"]).unitPrefab.GetComponent<Missile>();
   var motors=(Array)AccessTools.Field(typeof(Missile),"motors").GetValue(donor);
   return ((TrailEmitter[])AccessTools.Field(motors.GetValue(0).GetType(),"trailEmitters").GetValue(motors.GetValue(0))).Single();
  }
  // A short cosmetic pressure discharge attached to the fired cell, never to
  // the moving round. It does not add force, damage, IR sources or colliders.
  public static ParticleSystem Eject(Glcm75Assembly assembly,int cell){
   var anchor=assembly.launchPoints[cell];
   // The hatch hinge remains at the cell lip while its door rotates. Use
   // that actual opening; discharge outside it instead of behind the canister.
   var mouth=assembly.hatches[cell].position+anchor.right*.249f;
   var go=new GameObject("GLCM75 cell pressure discharge");go.transform.SetParent(assembly.pitch,false);
   go.transform.position=mouth+anchor.forward*.12f;
   go.transform.rotation=Quaternion.LookRotation(anchor.forward+anchor.up*.35f,anchor.right);
   var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var main=ps.main;main.loop=false;main.playOnAwake=false;main.duration=.32f;main.startLifetime=new ParticleSystem.MinMaxCurve(1.3f,2.2f);main.startSpeed=new ParticleSystem.MinMaxCurve(6,12);main.startSize=new ParticleSystem.MinMaxCurve(.5f,1.1f);main.startColor=Color.white;main.maxParticles=320;main.simulationSpace=ParticleSystemSimulationSpace.World;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
   var emission=ps.emission;emission.rateOverTime=0;emission.SetBursts(new[]{new ParticleSystem.Burst(0,96),new ParticleSystem.Burst(.06f,80),new ParticleSystem.Burst(.14f,64),new ParticleSystem.Burst(.24f,48)});
   var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=22;shape.radius=.21f;
   var drag=ps.limitVelocityOverLifetime;drag.enabled=true;drag.limit=1000;drag.dampen=0;drag.drag=1.5f;drag.multiplyDragByParticleSize=false;drag.multiplyDragByParticleVelocity=false;
   var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.y=.8f;
   var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.8f),new Keyframe(.4f,2.4f),new Keyframe(1,3.5f)));
   var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.85f,0),new GradientAlphaKey(.65f,.35f),new GradientAlphaKey(0,1)});color.color=gradient;
   var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=ejectionMaterial;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
   ps.Play();UnityEngine.Object.Destroy(go,3.2f);return ps;
  }
  public static Vector3 NozzlePosition(Missile m,Glcm75Visual visual){
   var shell=visual.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="Own-static-shell");
   var vertices=shell.sharedMesh.vertices;float rear=vertices.Min(v=>v.z);
   var lip=vertices.Where(v=>Mathf.Abs(v.z-rear)<.0001f).ToArray();
   if(lip.Length<12)throw new InvalidOperationException("GLCM75 exhaust lip geometry changed");
   var center=new Vector3((lip.Min(v=>v.x)+lip.Max(v=>v.x))*.5f,(lip.Min(v=>v.y)+lip.Max(v=>v.y))*.5f,rear+.008f);
   return m.transform.InverseTransformPoint(shell.transform.TransformPoint(center));
  }
  static ParticleSystem Emitter(Transform root,string name,Material material,float life,float speed,float size,float rate,bool world){
   if(!material)throw new InvalidOperationException("GLCM75 native exhaust material unresolved: "+name);
   var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.localRotation=Quaternion.Euler(0,180,0);
   var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var main=ps.main;main.playOnAwake=false;main.loop=true;main.duration=1;main.startLifetime=life;main.startSpeed=speed;main.startSize=size;main.startColor=Color.white;main.maxParticles=128;main.simulationSpace=world?ParticleSystemSimulationSpace.World:ParticleSystemSimulationSpace.Local;
   // Looping systems otherwise pause while culled, leaving a short-lived
   // plume empty when the missile first enters or returns to the camera.
   main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
   var emission=ps.emission;emission.enabled=true;emission.rateOverTime=rate;
   var shape=ps.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=5;shape.radius=.055f;
   var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.65f,0),new GradientAlphaKey(0,1)});color.color=gradient;
   var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
   return ps;
  }
  static ParticleSystem LaunchFire(Transform exit,string name,bool core,Material prototype){
   var source=((MissileDefinition)Encyclopedia.Lookup["ARH1"]).unitPrefab.GetComponentsInChildren<ParticleSystem>(true).Single(p=>p.name=="FireParticlesBooster");
   var go=UnityEngine.Object.Instantiate(source.gameObject,exit,false);go.name=name;
   // Keep the native fire sprite/stretch renderer, excluding its child smoke
   // and any other effects. The approved smoke has its own unchanged lifecycle.
   foreach(Transform child in go.transform.Cast<Transform>().ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
   go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.Euler(0,180,0);go.transform.localScale=Vector3.one;
   var ps=go.GetComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var main=ps.main;main.playOnAwake=false;main.loop=true;main.duration=1;main.simulationSpace=ParticleSystemSimulationSpace.Local;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;main.maxParticles=core?32:64;
   main.startLifetime=core?new ParticleSystem.MinMaxCurve(.035f,.055f):new ParticleSystem.MinMaxCurve(.075f,.12f);main.startSpeed=core?20:18;main.startSize=core?new ParticleSystem.MinMaxCurve(.11f,.15f):new ParticleSystem.MinMaxCurve(.22f,.32f);main.startColor=Color.white;
   var emission=ps.emission;emission.rateOverTime=core?240:180;
   var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=core?1:3;shape.radius=core?.025f:.045f;
   var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.75f),new Keyframe(.2f,1.05f),new Keyframe(1,.15f)));
   var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(core?new Color(1,.8f,.4f):new Color(1,.32f,.06f),1)},new[]{new GradientAlphaKey(core?.9f:.7f,0),new GradientAlphaKey(core?.7f:.5f,.4f),new GradientAlphaKey(0,1)});color.color=gradient;
   var renderer=ps.GetComponent<ParticleSystemRenderer>();
   if(!fireMask){
    var texture=renderer.sharedMaterial.GetTexture("_BaseMap");var rt=RenderTexture.GetTemporary(texture.width,texture.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);var previous=RenderTexture.active;
    try{Graphics.Blit(texture,rt);RenderTexture.active=rt;fireMask=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false,true){name="GLCM75 private native fire mask",wrapMode=TextureWrapMode.Clamp};fireMask.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);var pixels=fireMask.GetPixels();bool alphaMask=pixels.Max(x=>x.a)-pixels.Min(x=>x.a)>.05f;for(int i=0;i<pixels.Length;i++){float opacity=alphaMask?pixels[i].a:Mathf.Max(pixels[i].r,Mathf.Max(pixels[i].g,pixels[i].b));pixels[i]=new Color(1,1,1,opacity);}fireMask.SetPixels(pixels);fireMask.Apply(false,true);}finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);}
   }
   // Use the approved content's shader variant and the native fire silhouette.
   // Encode intensity in alpha so the fire color is not baked into the sprite.
   var material=new Material(prototype){name=name+" private native rocket fire"};material.SetTexture("_BaseMap",fireMask);material.SetColor("_BaseColor",core?new Color(3,1.8f,.45f,1):new Color(2,.45f,.015f,1));material.SetColor("_EmissionColor",Color.black);material.DisableKeyword("_EMISSION");material.DisableKeyword("_FADING_ON");material.DisableKeyword("_SOFTPARTICLES_ON");material.SetFloat("_CameraFadingEnabled",0);material.SetFloat("_SoftParticlesEnabled",0);material.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
   renderer.sharedMaterial=material;renderer.SetPropertyBlock(null);renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.lengthScale=core?1.3f:1.6f;renderer.velocityScale=.015f;renderer.cameraVelocityScale=0;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
   return ps;
  }
  public static void Install(Missile m,Glcm75Visual visual,Array motors){
   var exit=new GameObject("GLCM75 staged exhaust").transform;exit.SetParent(m.transform,false);exit.localPosition=NozzlePosition(m,visual);exit.localRotation=Quaternion.Inverse(m.transform.rotation)*visual.transform.rotation;
   var heatMaterial=new Material(visual.cruiseHeatMaterial){name="GLCM75 cruise native heat"};heatMaterial.EnableKeyword("_DISTORTION_ON");heatMaterial.EnableKeyword("_NORMALMAP");heatMaterial.SetFloat("_DistortionEnabled",1);heatMaterial.SetFloat("_DistortionStrength",1.2f);heatMaterial.SetFloat("_DistortionStrengthScaled",.12f);
   var native=NativeSmoke();var smokeObject=UnityEngine.Object.Instantiate(native.gameObject,exit,false);smokeObject.name="GLCM75 launch smoke";smokeObject.transform.localPosition=Vector3.zero;smokeObject.transform.localRotation=Quaternion.identity;
   var trail=smokeObject.GetComponent<TrailEmitter>();var smoke=smokeObject.GetComponent<ParticleSystem>();smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);trail.StopTrail();trail.rb=m.GetComponent<Rigidbody>();AccessTools.Field(typeof(TrailEmitter),"emitTransform").SetValue(trail,exit);
   // Preserve the actual NL-98 booster atlas, shader, particle curves and
   // distance-spaced TrailEmitter. The source prefab is never modified.
   var smokeMain=smoke.main;smokeMain.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
   ejectionMaterial=new Material(smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial){name="GLCM75 private white pressure smoke"};ejectionMaterial.SetColor("_BaseColor",Color.white);ejectionMaterial.DisableKeyword("_EMISSION");
   var flame=LaunchFire(exit,"GLCM75 launch flame",false,visual.launchFlameMaterial);
   var core=LaunchFire(exit,"GLCM75 launch flame core",true,visual.launchFlameMaterial);
   var heat=Emitter(exit,"GLCM75 cruise heat",heatMaterial,.36f,9,.46f,85,false);
   var heatMain=heat.main;heatMain.startColor=new Color(1,1,1,.65f);heatMain.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
   var heatSize=heat.sizeOverLifetime;heatSize.enabled=true;heatSize.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.6f),new Keyframe(1,1.8f)));
   var launch=motors.GetValue(0);var cruise=motors.GetValue(1);var type=launch.GetType();
   AccessTools.Field(type,"particleSystems").SetValue(launch,new[]{flame,core,smoke});AccessTools.Field(type,"particleSystems").SetValue(cruise,new[]{heat});
   // Do not share source light, trail or audio instances between stages.
   foreach(var stage in new[]{launch,cruise}){
    AccessTools.Field(type,"trailEmitters").SetValue(stage,stage==launch?new[]{trail}:new TrailEmitter[0]);AccessTools.Field(type,"lights").SetValue(stage,new Light[0]);
   }
  }
 }
}
