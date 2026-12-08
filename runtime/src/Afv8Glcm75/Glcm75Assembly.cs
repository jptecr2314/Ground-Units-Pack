using System.Linq;
using UnityEngine;
using HarmonyLib;
namespace Japensou.NuclearOption.Glcm75 {
 [DefaultExecutionOrder(-2000)]
 public sealed class Glcm75Assembly:MonoBehaviour {
  public Transform yaw,pitch,ramAxis,ramBase,ramTip,ramRod;
  public Transform[] hatches,launchPoints;
  public GameObject previewPrefab;
  public Mesh chassisMesh;
  public Material[] chassisMaterials;
  public void Awake(){
   var owner=GetComponentInParent<Unit>();if(!owner)return;
   foreach(var p in GetComponentsInChildren<UnitPart>(true))p.parentUnit=owner;
   foreach(var w in GetComponentsInChildren<Weapon>(true))w.attachedUnit=owner;
   foreach(var t in GetComponentsInChildren<Turret>(true))AccessTools.Field(typeof(Turret),"attachedUnit").SetValue(t,owner);
  }
 }
 internal static class GlcmPose {
  internal static bool Same(Quaternion a,Quaternion b){float x=a.x-b.x,y=a.y-b.y,z=a.z-b.z,w=a.w-b.w;float d=x*x+y*y+z*z+w*w;x=a.x+b.x;y=a.y+b.y;z=a.z+b.z;w=a.w+b.w;return Mathf.Min(d,x*x+y*y+z*z+w*w)<1e-12f;}
  internal static void Local(Transform t,Quaternion q){if(!Same(t.localRotation,q))t.localRotation=q;}
 }
}
