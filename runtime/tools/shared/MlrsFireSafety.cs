using System;
using System.Collections.Generic;
using UnityEngine;
#if MLRS_LR
namespace JpT.Mods.NuclearOption.MrlsLr {
#else
namespace JpT.Mods.NuclearOption.Mrls {
#endif
 // INS area artillery, not an anti-ship seeker. Keep this local to the two
 // launchers; no changes to native ships, target identities or other weapons.
 public sealed class MlrsFireSafety {
  readonly RaycastHit[] hits=new RaycastHit[64];
  readonly Dictionary<Unit,float> blocked=new Dictionary<Unit,float>(32);
  Unit previous;Vector3 previousOrigin,previousPoint;float until;bool clear;
  public string Reason{get;private set;}="Unprepared";
  public static bool LandTarget(Unit target)=>target && !target.disabled && target.definition && target.definition.typeIdentity.surface>=.5f && target.definition.typeIdentity.missile<.5f && !(target is Ship) && !(target.definition is ShipDefinition) && !(target is Aircraft);
  public bool Consider(Unit target){if(!LandTarget(target))return false;if(!blocked.TryGetValue(target,out var until))return true;if(Time.time<until)return false;blocked.Remove(target);return true;}
  bool Trace(Unit owner,Unit target,Vector3 from,Vector3 to,float radius){
   var d=to-from;float distance=d.magnitude;if(distance<.01f)return true;
   int count=radius>0?Physics.SphereCastNonAlloc(from,radius,d/distance,hits,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore):Physics.RaycastNonAlloc(from,d/distance,hits,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   // An overflowing query is not evidence of an unobstructed path.
   if(count>=hits.Length)return false;
   for(int i=0;i<count;i++){var c=hits[i].collider;if(!c||c.transform.IsChildOf(owner.transform)||c.transform.IsChildOf(target.transform))continue;return false;}
   return true;
  }
  public bool Ready(Unit owner,Unit target,Transform exit,bool fresh=false){
   if(!owner||!LandTarget(target)||!exit){Reason="NotLandTarget";return false;}
   GlobalPosition known;
   if(owner.NetworkHQ==null||!owner.NetworkHQ.TryGetKnownPosition(target,out known)){Reason="NoKnownContact";return false;}
   Vector3 from=exit.position,point=known.ToLocalPosition();point.y+=1f;
   if(!fresh&&previous==target&&Time.time<until&&(from-previousOrigin).sqrMagnitude<.0625f&&(point-previousPoint).sqrMagnitude<1f)return clear;
   previous=target;previousOrigin=from;previousPoint=point;until=Time.time+.25f;
   // Conservative LOS policy until an entire guided rocket arc is validated.
   // The first 12 m also needs bore clearance, independent of the target LOS.
   clear=Trace(owner,target,from,point,0)&&Trace(owner,target,from,from+exit.forward*12f,.25f);
   Reason=clear?"Clear":"Obstacle";
   if(clear)blocked.Remove(target);else{if(blocked.Count>=32)blocked.Clear();blocked[target]=Time.time+3f;}
   return clear;
  }
 }
}
