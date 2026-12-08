using System;using System.Collections.Generic;using System.Runtime.CompilerServices;using UnityEngine;using HarmonyLib;
namespace Japensou.NuclearOption.StrategicLaser300M {
 // One selected target per installation. Geometry scan is cached; surface queries
 // are bounded to 10 Hz and never raycast through terrain on the damage path.
 public sealed class StrategicBodyAim {
  public Vector3 GeometricCentreLocal{get;private set;}public int BodySections{get;private set;}
  static bool BodyName(string n)=>n.Contains("hull")||n.Contains("fuselage");
  static bool Accessory(string n)=>n.Contains("rotor")||n.Contains("wheel")||n.Contains("antenna")||n.Contains("radar")||n.Contains("turret")||n.Contains("propeller")||n.Contains("missile")||n.Contains("wing")||n.Contains("stabil")||n.Contains("bridge")||n.Contains("exhaust")||n.Contains("stack");
  Unit target;Collider[] colliders;Vector3 centreLocal,surfaceLocal;float nextGeometry,nextSurface;bool hasSurface;
  sealed class HullSnapshot {public Collider[] Colliders;public Vector3 Centre;public int Sections;}
  // Weak keys retain the original geometry across target switches without keeping
  // destroyed mission units alive. No per-ship names or definition IDs are used.
  static readonly ConditionalWeakTable<Unit,HullSnapshot> Hulls=new ConditionalWeakTable<Unit,HullSnapshot>();
  Unit lockedTarget;Vector3 lockedLocal;bool locked;
  public bool PulseLocked=>locked;
  public void LockPulse(Unit u,Vector3 observer){locked=false;lockedLocal=u.transform.InverseTransformPoint(Point(u,observer));lockedTarget=u;locked=true;}
  public void UnlockPulse(){locked=false;lockedTarget=null;nextSurface=0;}
  public static bool[] SelectHull(Bounds[] sections){
   var result=new bool[sections.Length];if(sections.Length==0)return result;
   int main=0;float best=-1;
   for(int i=0;i<sections.Length;i++){var s=sections[i].size;float horizontal=Mathf.Max(s.x,s.z);float score=s.x*s.y*s.z*Mathf.Clamp(horizontal/Mathf.Max(.01f,s.y),.1f,10);if(score>best){best=score;main=i;}}
   var seed=sections[main];var d=seed.size;float longSize=Mathf.Max(d.x,d.z),volume=d.x*d.y*d.z;
   // Include substantial low structural sections, including separately-owned
   // bow/stern parts. Reject thin masts, raised superstructures and small weapons
   // by dimensions and vertical overlap, not by author-specific object names.
   for(int i=0;i<sections.Length;i++){var b=sections[i];var s=b.size;float overlap=Mathf.Min(b.max.y,seed.max.y)-Mathf.Max(b.min.y,seed.min.y);
    result[i]=i==main||(s.x*s.y*s.z>=volume*.025f&&Mathf.Max(s.x,s.z)>=longSize*.08f&&Mathf.Min(s.x,s.z)>=Mathf.Min(d.x,d.z)*.12f&&overlap>=Mathf.Min(s.y,d.y)*.35f&&b.center.y<=seed.max.y&&s.y<=Mathf.Max(d.y*2,longSize*.35f));
   }return result;
  }
  static HullSnapshot Capture(Unit u,bool template){
   var candidates=new List<Collider>();var bounds=new List<Bounds>();
   foreach(var c in u.GetComponentsInChildren<Collider>(true)){if(template?(!c||!c.enabled||c.isTrigger||!Owns(c,u)):!Usable(c,u))continue;var b=LocalBounds(c,u.transform);if(b.size.sqrMagnitude<.001f)continue;candidates.Add(c);bounds.Add(b);}
   var selected=SelectHull(bounds.ToArray());var accepted=new List<Collider>();Bounds total=new Bounds();bool any=false;
   for(int i=0;i<selected.Length;i++)if(selected[i]){accepted.Add(candidates[i]);if(!any){total=bounds[i];any=true;}else total.Encapsulate(bounds[i]);}
   return new HullSnapshot{Colliders=accepted.ToArray(),Centre=any?total.center:Vector3.zero,Sections=accepted.Count};
  }
  static HullSnapshot Snapshot(Unit u){
   var live=Capture(u,false);
   // Recover intact geometry even when this installation first acquires a ship
   // that is already damaged. Each mod supplies its own ordinary native prefab.
   var prefab=u.definition?u.definition.unitPrefab:null;var original=prefab?prefab.GetComponent<Unit>():null;
   if(original&&original!=u){var intact=Capture(original,true);if(intact.Sections>0)live.Centre=intact.Centre;}
   return live;
  }
  static readonly System.Reflection.FieldInfo WaterPlane=AccessTools.Field(typeof(LevelInfo),"waterPlane");
  static readonly System.Reflection.FieldInfo Parent=AccessTools.Field(typeof(UnitPart),"parentUnit");
  static bool Owns(Collider c,Unit u){var p=c.GetComponentInParent<UnitPart>();var owner=p?Parent.GetValue(p) as Unit:null;return owner?owner==u:c.GetComponentInParent<Unit>()==u;}
  static bool Usable(Collider c,Unit u)=>c&&c.enabled&&c.gameObject.activeInHierarchy&&!c.isTrigger&&Owns(c,u);
  internal static Bounds LocalBounds(Collider c,Transform root){Bounds local;var mesh=c as MeshCollider;var box=c as BoxCollider;
   if(mesh&&mesh.sharedMesh)local=mesh.sharedMesh.bounds;else if(box)local=new Bounds(box.center,box.size);else {var world=c.bounds;local=new Bounds();var fallback=new Bounds(root.InverseTransformPoint(world.center),Vector3.zero);for(int j=0;j<8;j++)fallback.Encapsulate(root.InverseTransformPoint(world.center+Vector3.Scale(world.extents,new Vector3((j&1)==0?-1:1,(j&2)==0?-1:1,(j&4)==0?-1:1))));return fallback;}
   var resultLocal=new Bounds(root.InverseTransformPoint(c.transform.TransformPoint(local.center)),Vector3.zero);for(int j=0;j<8;j++)resultLocal.Encapsulate(root.InverseTransformPoint(c.transform.TransformPoint(local.center+Vector3.Scale(local.extents,new Vector3((j&1)==0?-1:1,(j&2)==0?-1:1,(j&4)==0?-1:1)))));return resultLocal;
  }
  public Vector3 Point(Unit u,Vector3 observer){
   if(locked&&lockedTarget==u)return u.transform.TransformPoint(lockedLocal);
   if(u is Ship){
    var snapshot=Hulls.GetValue(u,Snapshot);
    if(target!=u||colliders!=snapshot.Colliders){target=u;colliders=snapshot.Colliders;centreLocal=snapshot.Centre;BodySections=snapshot.Sections;GeometricCentreLocal=centreLocal;nextSurface=0;hasSurface=false;}
   }else if(target!=u||colliders==null||Time.timeSinceLevelLoad>=nextGeometry){target=u;nextGeometry=Time.timeSinceLevelLoad+2;nextSurface=0;hasSurface=false;colliders=u.GetComponentsInChildren<Collider>(true);Collider main=null;float best=-1;
    foreach(var c in colliders){if(!Usable(c,u))continue;var n=c.name.ToLowerInvariant();if(Accessory(n))continue;
     var b=LocalBounds(c,u.transform);var v=b.size;float volume=Mathf.Max(.001f,v.x*v.y*v.z);float score=v.z*Mathf.Sqrt(volume)*Mathf.Clamp(v.z/Mathf.Max(1,v.x),.25f,3);if(n.Contains("hull")||n.Contains("fuselage"))score*=2;if(score>best){best=score;main=c;}}
    BodySections=0;
    if(main){
     var body=main.GetComponentInParent<UnitPart>();var b=LocalBounds(main,u.transform);BodySections=1;
     // Naval hulls and aircraft bodies are damage-segmented. Group structural
     // sections across UnitParts, never just the one largest selected section.
     foreach(var c in colliders){if(c==main||!Usable(c,u))continue;var n=c.name.ToLowerInvariant();if(Accessory(n))continue;
      bool structural=BodyName(n);bool samePart=body&&c.GetComponentInParent<UnitPart>()==body;
      if(!structural&&!samePart)continue;
      var cb=LocalBounds(c,u.transform);if(!structural&&cb.size.x>b.size.z*1.2f)continue;b.Encapsulate(cb);BodySections++;
     }centreLocal=b.center;
    }else centreLocal=Vector3.zero;
    GeometricCentreLocal=centreLocal;
   }
   Vector3 centre=u.transform.TransformPoint(centreLocal);
   // Keep the hull reference on its visible, above-water portion rather than
   // following an underwater geometric centre. The native water plane follows Datum.
   if(u is Ship&&LevelInfo.i){var field=WaterPlane;var water=field!=null?field.GetValue(LevelInfo.i) as Transform:null;if(water)centre.y=Mathf.Max(centre.y,water.position.y+.6f);}

   if(Time.timeSinceLevelLoad>=nextSurface){nextSurface=Time.timeSinceLevelLoad+.1f;hasSurface=false;var delta=centre-observer;float length=delta.magnitude;
    if(length>1){var ray=new Ray(observer,delta/length);float nearest=float.PositiveInfinity;Vector3 hitPoint=centre;
     foreach(var c in colliders){if(!Usable(c,u))continue;RaycastHit hit;if(c.Raycast(ray,out hit,length+u.maxRadius+1)&&hit.distance<nearest){nearest=hit.distance;hitPoint=hit.point+ray.direction*.15f;hasSurface=true;}}
     if(hasSurface)surfaceLocal=u.transform.InverseTransformPoint(hitPoint);
    }
   }
   return hasSurface?u.transform.TransformPoint(surfaceLocal):centre;
  }
 }
}
