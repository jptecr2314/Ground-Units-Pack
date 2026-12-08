using System.Linq;
using UnityEngine;
using HarmonyLib;
namespace Japensou.NuclearOption.Mrls {
 [DefaultExecutionOrder(-2000)]
 public sealed class MrlsAssembly:MonoBehaviour {
  public Transform yaw,pitch,ramAxis,ramBase,ramTip,ramRod;
  public Transform[] hatches,launchPoints;
  public GameObject previewPrefab;
  public Mesh chassisMesh;
  public Material[] chassisMaterials;
  MrlsAiLauncher launcher;
  public int ticks;
  void LateUpdate(){ticks++;if(launcher)launcher.Tick();}
  public void Awake(){
   var owner=GetComponentInParent<Unit>();if(!owner)return;
   foreach(var p in GetComponentsInChildren<UnitPart>(true))p.parentUnit=owner;
   foreach(var w in GetComponentsInChildren<Weapon>(true))w.attachedUnit=owner;
   foreach(var t in GetComponentsInChildren<Turret>(true))AccessTools.Field(typeof(Turret),"attachedUnit").SetValue(t,owner);
   launcher=GetComponentInChildren<MrlsAiLauncher>(true);if(launcher)launcher.BindTurret();
  }
 }
}
