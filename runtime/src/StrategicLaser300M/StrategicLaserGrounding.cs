using System.Collections.Generic;using UnityEngine;using NuclearOption.Effects;
namespace Japensou.NuclearOption.StrategicLaser300M {
 public sealed class StrategicLaserGrounding:MonoBehaviour {
  public StrategicLaserController controller;GameObject proxy;
  public bool Applied{get;private set;}public bool NativeGrassBlocker=>proxy&&proxy.GetComponent<TerrainHeightMapBlocker>();public float LiftMetres=>0;public string Status{get;private set;}
  public static Quaternion LevelRotation(Quaternion rotation){var f=rotation*Vector3.forward;f.y=0;if(f.sqrMagnitude<1e-8f){var right=rotation*Vector3.right;right.y=0;f=Vector3.Cross(right,Vector3.up);}return Quaternion.Euler(0,Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg,0);}
  public void EnforceLevel(){if(!controller||!controller.IsOwned)return;var q=transform.rotation;if(q.x!=0||q.z!=0)transform.rotation=LevelRotation(q);}
  public void Build(){EnforceLevel();if(Applied||!controller||!controller.IsOwned)return;Transform slab=transform.Find("SL300 embedded facility footing");if(!slab||!slab.GetComponent<MeshFilter>()){Status="300m authored footing missing";return;}
   var b=slab.GetComponent<MeshFilter>().sharedMesh.bounds;proxy=GameObject.CreatePrimitive(PrimitiveType.Cube);proxy.name="SL300 native grass blocker";proxy.layer=18;proxy.transform.SetParent(slab,false);proxy.transform.localPosition=b.center;proxy.transform.localScale=b.size;var collider=proxy.GetComponent<Collider>();collider.enabled=false;Destroy(collider);var r=proxy.GetComponent<MeshRenderer>();r.enabled=false;r.sharedMaterials=new Material[0];var block=proxy.AddComponent<TerrainHeightMapBlocker>();block.Renderers=new List<TerrainHeightMap.RenderFilter>{new TerrainHeightMap.RenderFilter(r,TerrainHeightMap.SubmeshFilter.All,TerrainHeightMap.EntryType.Blocker)};Applied=true;Status="Embedded authored 300m foundation; world pitch and roll levelled";
  }
  void LateUpdate(){EnforceLevel();}
 }
}
