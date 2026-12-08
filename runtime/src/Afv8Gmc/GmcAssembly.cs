using System.Linq;using UnityEngine;using HarmonyLib;
namespace Japensou.NuclearOption.Gmc {
 public sealed class GmcMount:WeaponMount{}
 [DefaultExecutionOrder(-2000)] public sealed class GmcAssembly:MonoBehaviour {
  public Transform yaw,pitch,recoil,muzzle;public Mesh chassisMesh;public Material[] chassisMaterials;
  Turret boundTurret;
  void OnEnable(){var owner=GetComponentInParent<Unit>();if(owner&&yaw&&muzzle){boundTurret=yaw.GetComponent<Turret>();GmcFireSafety.Bind(boundTurret,owner,muzzle);}}
  void OnDisable(){GmcFireSafety.Unbind(boundTurret);boundTurret=null;}
  void OnDestroy(){GmcFireSafety.Unbind(boundTurret);}
  void Awake(){var u=GetComponentInParent<Unit>();if(!u)return;foreach(var p in GetComponentsInChildren<UnitPart>(true))p.parentUnit=u;foreach(var w in GetComponentsInChildren<Weapon>(true)){w.attachedUnit=u;if(w is Gun)AccessTools.Field(typeof(Gun),"velocityInherit").SetValue(w,u.GetComponent<Rigidbody>());}foreach(var detector in GetComponentsInChildren<TargetDetector>(true))AccessTools.Field(typeof(TargetDetector),"attachedUnit").SetValue(detector,u);foreach(var t in GetComponentsInChildren<Turret>(true))AccessTools.Field(typeof(Turret),"attachedUnit").SetValue(t,u);}
 }
 public sealed class GmcDamageVisual:MonoBehaviour {
  public UnitPart part;public Renderer[] targets;MaterialPropertyBlock block;float seen=float.NaN;
  void Awake(){block=new MaterialPropertyBlock();}
  void LateUpdate(){if(!part||seen==part.hitPoints)return;seen=part.hitPoints;var c=Color.white*Mathf.Lerp(.24f,1,Mathf.Clamp01(seen/100));c.a=1;foreach(var r in targets)if(r){r.GetPropertyBlock(block);block.SetColor("_BaseColor",c);r.SetPropertyBlock(block);}}
 }
}

