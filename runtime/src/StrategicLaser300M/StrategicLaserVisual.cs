using System;using System.Reflection;using UnityEngine;using HarmonyLib;using UnityEngine.Rendering;
namespace Japensou.NuclearOption.StrategicLaser300M {
 public sealed class StrategicLaserVisual:MonoBehaviour {
  public StrategicLaserController controller;
  public Light Emitter{get;private set;}public Light Beam{get;private set;}public Light Impact{get;private set;}
  public MeshRenderer BeamRenderer{get;private set;}
  MeshRenderer haloRenderer;Mesh coreMesh,haloMesh;Vector3[] templateVertices,coreVertices,haloVertices;Bounds templateBounds;Transform emitterGlow,impactGlow;Material material,haloMaterial;Vector3 endpoint,beamStart;bool registered,firing,nativeSegment;float ended=-100;
  static readonly FieldInfo NativeRenderer=AccessTools.Field(typeof(Laser),"beamRenderer"),NativeHit=AccessTools.Field(typeof(Laser),"hitTransform"),NativeOffset=AccessTools.Field(typeof(Laser),"hitOffset"),NativeDirection=AccessTools.Field(typeof(Laser),"directionTransform");
  static readonly MethodInfo RegisterLight=AccessTools.Method(typeof(ExposureController),"RegisterBrightLight");
  static readonly FieldInfo BrightLights=AccessTools.Field(typeof(ExposureController),"brightLights");
  StrategicBeamLayers layers;Light spill;
  LineRenderer pilot,corona;Material pilotMaterial;float began;
  Camera sampleCamera;Vector3 sampleView,sampleForward,sampleFrom,sampleTo,exposurePoint;float nextExposureSample;bool exposureSampled;
  Renderer nativeVisual;bool nativePreviouslyForcedOff;
  public bool NativeDrawingSuppressed=>nativeVisual&&nativeVisual.forceRenderingOff;
  public int Pulses{get;private set;}
  public bool VisibleNow=>Emitter&&Emitter.intensity>0;
  public Vector3 Endpoint=>endpoint;
  public Vector3 BeamStart=>beamStart;
  public int NativeBeamSamples{get;private set;}public int ExposureSamples{get;private set;}
  void Start(){if(!controller)controller=GetComponent<StrategicLaserController>();Ensure();}
  void Ensure(){if(Emitter||!controller||!controller.IsOwned)return;
   var nativeRenderer=controller.laser?NativeRenderer.GetValue(controller.laser) as Renderer:null;
   if(!nativeRenderer||!nativeRenderer.sharedMaterial)return;
   material=new Material(nativeRenderer.sharedMaterial){name="SL3TJ warm white core"};
   haloMaterial=new Material(nativeRenderer.sharedMaterial){name="SL3TJ amber halo"};
   Tint(material,new Color(2600,2200,1100,1));Tint(haloMaterial,new Color(900,230,15,1));
   pilotMaterial=new Material(nativeRenderer.sharedMaterial){name="SL300 non-damaging pilot"};Tint(pilotMaterial,new Color(70,40,8,1));
   pilot=Line("Pilot beam",pilotMaterial);corona=Line("Muzzle corona",material);layers=new StrategicBeamLayers(transform);
   var spillObject=new GameObject("SL300 local optical spill");spillObject.transform.SetParent(transform,false);spill=spillObject.AddComponent<Light>();spill.type=LightType.Point;spill.range=180;spill.color=new Color(1,.65f,.2f);spill.intensity=0;spill.shadows=LightShadows.None;
   AccessTools.Field(typeof(Laser),"color").SetValue(controller.laser,new Color(1800,1500,700,1));
   Emitter=Proxy("Emitter exposure");Beam=Proxy("Beam exposure");Impact=Proxy("Impact exposure");
   emitterGlow=Glow("Emitter glow",8);impactGlow=Glow("Impact glow",10);
   coreMesh=VolumeMesh();haloMesh=VolumeMesh();templateVertices=coreMesh.vertices;templateBounds=coreMesh.bounds;
   coreVertices=new Vector3[templateVertices.Length];haloVertices=new Vector3[templateVertices.Length];coreMesh.MarkDynamic();haloMesh.MarkDynamic();
   BeamRenderer=MeshBeam("SL3TJ warm core",coreMesh,material);haloRenderer=MeshBeam("SL3TJ amber halo",haloMesh,haloMaterial);
   // Hide only drawing. Native enabled/hitTransform/hitOffset remain intact for
   // capture, obstruction checks and physical damage. The authored layers own VFX.
   nativeVisual=nativeRenderer;nativePreviouslyForcedOff=nativeVisual.forceRenderingOff;nativeVisual.forceRenderingOff=true;
  }
  LineRenderer Line(string name,Material m){var g=new GameObject("SL300 "+name);g.transform.SetParent(transform,false);var r=g.AddComponent<LineRenderer>();r.sharedMaterial=m;r.useWorldSpace=true;r.positionCount=2;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;return r;}
  void Pilot(Camera observer){if(!pilot)return;pilot.enabled=false;if(!controller.Sequence||!controller.Sequence.IsCharging||!controller.Sequence.PendingTarget||!observer||!StrategicLaserPlugin.VisualEnabled)return;
   var from=controller.muzzle.position;var aim=controller.BeamAimPoint(controller.Sequence.PendingTarget);float length=Vector3.Distance(from,aim);RaycastHit hit;var to=from+controller.muzzle.forward*length;if(Physics.Raycast(from,controller.muzzle.forward,out hit,length,(int)PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))to=hit.point;
   pilot.SetPosition(0,from);pilot.SetPosition(1,to);pilot.startWidth=.18f;pilot.endWidth=.35f;pilot.enabled=true;
  }
  static void Tint(Material m,Color color){if(m.HasProperty("_Color"))m.SetColor("_Color",color);if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",color);if(m.HasProperty("_EmissionColor"))m.SetColor("_EmissionColor",color);}
  static Mesh VolumeMesh(){const int n=32;var verts=new Vector3[n*2];var uv=new Vector2[n*2];var triangles=new int[n*6+(n-2)*6];for(int i=0;i<n;i++){float a=i*Mathf.PI*2/n;verts[i]=new Vector3(Mathf.Cos(a)*.5f,Mathf.Sin(a)*.5f,0);verts[i+n]=verts[i]+Vector3.forward;uv[i]=new Vector2((float)i/n,0);uv[i+n]=new Vector2((float)i/n,1);int j=(i+1)%n;int k=i*6;triangles[k]=i;triangles[k+1]=j;triangles[k+2]=i+n;triangles[k+3]=j;triangles[k+4]=j+n;triangles[k+5]=i+n;}for(int i=1;i<n-1;i++){int k=n*6+(i-1)*6;triangles[k]=0;triangles[k+1]=i+1;triangles[k+2]=i;triangles[k+3]=n;triangles[k+4]=n+i;triangles[k+5]=n+i+1;}var mesh=new Mesh{name="SL3TJ writable beam volume"};mesh.vertices=verts;mesh.uv=uv;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;}
  MeshRenderer MeshBeam(string name,Mesh mesh,Material mat){var g=new GameObject(name);g.transform.SetParent(transform,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;return r;}
  void Shape(Mesh mesh,Renderer r,Vector3[] vertices,Vector3 from,Vector3 to,float fraction){var length=(to-from).magnitude;float end=6+12*Mathf.Clamp01(length/120000);for(int i=0;i<vertices.Length;i++){var v=templateVertices[i];float z=(v.z-templateBounds.min.z)/Mathf.Max(.001f,templateBounds.size.z);float ripple=fraction>1?1+.06f*Mathf.Sin(Time.time*17+i*.8f):1;float diameter=Mathf.Lerp(6,end,z)*fraction*ripple;vertices[i]=new Vector3((v.x-templateBounds.center.x)/Mathf.Max(.001f,templateBounds.size.x)*diameter,(v.y-templateBounds.center.y)/Mathf.Max(.001f,templateBounds.size.y)*diameter,z*length);}mesh.vertices=vertices;mesh.bounds=new Bounds(Vector3.forward*(length*.5f),new Vector3(end*fraction*1.08f,end*fraction*1.08f,length));r.transform.SetPositionAndRotation(from,Quaternion.LookRotation(to-from));r.enabled=true;}
  Light Proxy(string name){var go=new GameObject("SL3TJ "+name);go.transform.SetParent(transform,false);var l=go.AddComponent<Light>();l.type=LightType.Point;l.range=250;l.intensity=0;l.cullingMask=0;l.shadows=LightShadows.None;
   // The native exposure model reads intensity/distance and performs its own
   // view/StaticsMask LOS test; these proxies do not flood scene lighting.
   return l;
  }
  Transform Glow(string name,float scale){var g=new GameObject();g.name="SL3TJ "+name;g.transform.SetParent(transform,false);g.transform.localScale=Vector3.one*scale;g.SetActive(false);return g.transform;}
  void RegisterExposure(){if(registered||!Emitter)return;foreach(var l in new[]{Emitter,Beam,Impact})RegisterLight.Invoke(null,new object[]{l});registered=true;}
  void UnregisterExposure(){if(!registered)return;var lights=BrightLights.GetValue(null) as System.Collections.Generic.List<Light>;if(lights!=null){lights.Remove(Emitter);lights.Remove(Beam);lights.Remove(Impact);}registered=false;}
  Vector3 BestVisibleBeam(Camera camera,Vector3 from,Vector3 to){var ray=to-from;var view=camera.transform.position;float t=ray.sqrMagnitude>1?Mathf.Clamp01(Vector3.Dot(view-from,ray)/ray.sqrMagnitude):0;Vector3 best=from+ray*t;float score=-1;for(int i=-1;i<=16;i++){var p=i<0?best:from+ray*((float)i/16);var delta=p-view;float distance2=delta.sqrMagnitude;if(distance2<1)continue;float facing=Vector3.Dot(camera.transform.forward,delta.normalized)*2-1;if(facing<=0||Physics.Linecast(view,p,(int)PhysicsLayers.StaticsMask))continue;float value=facing/distance2;if(value>score){score=value;best=p;}}return best;}
  Vector3 ExposurePoint(Camera observer,Vector3 from,Vector3 to){
   var view=observer.transform.position;var forward=observer.transform.forward;
   if(!exposureSampled||sampleCamera!=observer||Time.unscaledTime>=nextExposureSample||(sampleView-view).sqrMagnitude>10000||Vector3.Dot(sampleForward,forward)<.985f||(sampleFrom-from).sqrMagnitude>10000||(sampleTo-to).sqrMagnitude>62500){
    exposurePoint=BestVisibleBeam(observer,from,to);ExposureSamples++;exposureSampled=true;sampleCamera=observer;sampleView=view;sampleForward=forward;sampleFrom=from;sampleTo=to;nextExposureSample=Time.unscaledTime+.1f;
   }
   return exposurePoint;
  }
  // Read the actual native impact after Laser.FixedUpdate. This is the same
  // attached collider/offset used by native damage and the native beam, not a
  // second ray aimed at the unit origin or an independently steered effect.
  public static void CaptureNativeBeam(Laser __instance){
   var u=__instance.attachedUnit;if(!StrategicLaserController.Owns(u))return;
   var c=u.GetComponent<StrategicLaserController>();if(!c||!c.Visual||!c.Visual.firing)return;
   c.Visual.Capture(__instance);
  }
  void Capture(Laser source){
   var renderer=NativeRenderer.GetValue(source) as Renderer;var hit=NativeHit.GetValue(source) as Transform;var direction=NativeDirection.GetValue(source) as Transform;
   nativeSegment=renderer&&renderer.enabled&&hit&&direction;
   if(!nativeSegment)return;
   beamStart=direction.position;endpoint=hit.TransformPoint((Vector3)NativeOffset.GetValue(source));
   nativeSegment=(endpoint-beamStart).sqrMagnitude>1;
   if(nativeSegment)NativeBeamSamples++;
  }
  public void PulseStart(Unit hit){Ensure();if(!Emitter||!controller||!hit)return;nativeSegment=false;exposureSampled=false;firing=true;began=Time.unscaledTime;ended=-100;Pulses++;}
  public void PulseEnd(){if(!firing)return;firing=false;ended=Time.unscaledTime;}
  public void UpdateVisual(Camera observer){
   Ensure();if(!Emitter)return;
   bool valid=controller&&controller.owner&&!controller.owner.disabled&&enabled&&gameObject.activeInHierarchy;
   float residual=controller.Sequence?controller.Sequence.ResidualDuration:1.8f;
   float fade=firing?1:Mathf.Pow(Mathf.Clamp01(1-(Time.unscaledTime-ended)/residual),.6f);
   if(!valid||!observer||!StrategicLaserPlugin.VisualEnabled){Clear();return;}
   if(fade<=0){Clear();Pilot(observer);return;}
   if(!nativeSegment){Clear();return;}
   var from=beamStart;
   var view=observer.transform.position;
   float strength=StrategicLaserPlugin.VisualLevel*fade;
   var sample=controller.ReadWeatherSample();float scatter=sample.Available?Mathf.Lerp(1,5,Mathf.Clamp01(sample.Coverage)):1;
   RegisterExposure();
   Emitter.transform.position=from+controller.muzzle.forward*3;Emitter.intensity=(firing&&Time.unscaledTime-began<.19f?3e9f:1e9f)*strength;
   Beam.transform.position=ExposurePoint(observer,from,endpoint);Beam.intensity=2e7f*scatter*strength;
   Impact.transform.position=endpoint+(view-endpoint).normalized*2;Impact.intensity=4e9f*strength;
   if(controller.IsOverpowered){
    // OP-only optical adaptation: short dazzling onset, then reveal the target
    // and expanding vapour. Leave normal variant and global exposure untouched.
    float age=Time.unscaledTime-began;
    Emitter.intensity=OpExposure(Emitter.intensity,(Emitter.transform.position-view).sqrMagnitude,age);
    Beam.intensity=OpExposure(Beam.intensity,(Beam.transform.position-view).sqrMagnitude,age);
    Impact.intensity=OpExposure(Impact.intensity,(Impact.transform.position-view).sqrMagnitude,age);
   }
   emitterGlow.position=from;impactGlow.position=endpoint;emitterGlow.gameObject.SetActive(true);impactGlow.gameObject.SetActive(true);
   Tint(material,new Color(2600,2200,1100,1)*(firing?1:fade*.4f));Tint(haloMaterial,new Color(900,230,15,1)*fade);
   Shape(coreMesh,BeamRenderer,coreVertices,from,endpoint,firing?.48f:.22f);Shape(haloMesh,haloRenderer,haloVertices,from,endpoint,1.65f);
   if(pilot)pilot.enabled=false;
   corona.SetPosition(0,from-observer.transform.right*.5f);corona.SetPosition(1,from+observer.transform.right*.5f);corona.startWidth=corona.endWidth=(firing?22:12)*fade;corona.enabled=true;
   if(layers!=null&&layers.Ready){BeamRenderer.enabled=false;haloRenderer.enabled=false;corona.enabled=false;layers.Draw(observer,from,endpoint,firing,fade,Time.unscaledTime-began);}
   spill.transform.position=from+controller.muzzle.forward*4;spill.intensity=120000*strength*(firing?1:.2f);
  }
  public static float OpExposure(float intensity,float distanceSquared,float age)=>Mathf.Min(intensity,Mathf.Max(1,distanceSquared)*(age<.16f?120:8));
  void LateUpdate(){var m=CameraStateManager.i;UpdateVisual(m?m.mainCamera:null);}
  void Clear(){if(layers!=null)layers.Clear();if(spill)spill.intensity=0;UnregisterExposure();if(Emitter)Emitter.intensity=0;if(Beam)Beam.intensity=0;if(Impact)Impact.intensity=0;if(BeamRenderer)BeamRenderer.enabled=false;if(haloRenderer)haloRenderer.enabled=false;if(pilot)pilot.enabled=false;if(corona)corona.enabled=false;if(emitterGlow)emitterGlow.gameObject.SetActive(false);if(impactGlow)impactGlow.gameObject.SetActive(false);}
  void OnEnable(){if(nativeVisual)nativeVisual.forceRenderingOff=true;}
  void RestoreNativeDrawing(){if(nativeVisual)nativeVisual.forceRenderingOff=nativePreviouslyForcedOff;}
  void OnDisable(){firing=false;nativeSegment=false;exposureSampled=false;ended=-100;Clear();RestoreNativeDrawing();}
  void OnDestroy(){Clear();RestoreNativeDrawing();if(layers!=null)layers.Dispose();if(pilotMaterial)Destroy(pilotMaterial);if(material)Destroy(material);if(haloMaterial)Destroy(haloMaterial);if(coreMesh)Destroy(coreMesh);if(haloMesh)Destroy(haloMesh);}
 }
}






