using System.Collections.Generic;using UnityEngine;
namespace Japensou.NuclearOption.StrategicLaser300M {
 // A local fallback for missing native compartment links. Cached for one target,
 // bounded to four touching/nearby structural sections; never crosses unit ownership.
 public sealed class StrategicThermalNeighbours {
  Unit owner;float refresh;readonly Dictionary<ShipPart,Bounds> bounds=new Dictionary<ShipPart,Bounds>();
  readonly List<KeyValuePair<ShipPart,float>> nearby=new List<KeyValuePair<ShipPart,float>>();
  static bool Structural(ShipPart p,Unit u){if(!p||p.parentUnit!=u||!p.transform.IsChildOf(u.transform)||!p.gameObject.activeInHierarchy)return false;
   var n=p.name.ToLowerInvariant();return !n.Contains("turret")&&!n.Contains("radar")&&!n.Contains("launcher")&&!n.Contains("weaponstore")&&!n.Contains("weapon_store")&&!n.Contains("magazine")&&!n.Contains("missile")&&!n.Contains("antenna");}
  public void Add(Unit unit,ShipPart from,HashSet<UnitPart> visited,List<UnitPart> result){
   if(owner!=unit||Time.timeSinceLevelLoad>=refresh){owner=unit;refresh=Time.timeSinceLevelLoad+2;bounds.Clear();
    foreach(var c in unit.GetComponentsInChildren<Collider>(true)){if(!c||!c.enabled||c.isTrigger)continue;var p=c.GetComponentInParent<ShipPart>();if(!Structural(p,unit))continue;
     var b=StrategicBodyAim.LocalBounds(c,unit.transform);Bounds existing;if(bounds.TryGetValue(p,out existing)){existing.Encapsulate(b);bounds[p]=existing;}else if(bounds.Count<256)bounds.Add(p,b);}
   }
   Bounds start;if(!bounds.TryGetValue(from,out start))return;nearby.Clear();float limit=Mathf.Clamp(unit.definition?unit.definition.length*.015f:2,1.5f,6);
   foreach(var pair in bounds){var next=pair.Key;if(next==from||visited.Contains(next)||!Structural(next,unit))continue;var b=pair.Value;
    Vector3 gap=Vector3.Max(Vector3.zero,Vector3.Max(start.min-b.max,b.min-start.max));float distance=gap.magnitude;
    if(distance<=limit)nearby.Add(new KeyValuePair<ShipPart,float>(next,distance+(b.center-start.center).magnitude*.0001f));}
   nearby.Sort((a,b)=>a.Value.CompareTo(b.Value));for(int i=0;i<Mathf.Min(4,nearby.Count);i++)if(!result.Contains(nearby[i].Key))result.Add(nearby[i].Key);
  }
 }
}
