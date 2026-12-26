using System;using System.Linq;using UnityEngine;using HarmonyLib;
namespace JpT.Mods.NuclearOption.Dual30 {
 public sealed class Dual30Mount:WeaponMount{}
 [DefaultExecutionOrder(-1900)] public sealed class Dual30Assembly:MonoBehaviour {
  public Transform yaw,pitch,recoil;public Transform[] gunMuzzles,pods,launchMuzzles;public Mesh chassisMesh;public Material[] chassisMaterials;
  Turret turret;Quaternion[] rest;
  void Awake(){var u=GetComponentInParent<Unit>();if(!u)return;rest=pods.Select(p=>p.localRotation).ToArray();foreach(var p in GetComponentsInChildren<UnitPart>(true)){p.parentUnit=u;AccessTools.Field(typeof(UnitPart),"rb").SetValue(p,u.GetComponent<Rigidbody>());}foreach(var w in GetComponentsInChildren<Weapon>(true)){w.attachedUnit=u;if(w is Gun)AccessTools.Field(typeof(Gun),"velocityInherit").SetValue(w,u.GetComponent<Rigidbody>());}foreach(var t in GetComponentsInChildren<Turret>(true))AccessTools.Field(typeof(Turret),"attachedUnit").SetValue(t,u);foreach(var t in GetComponentsInChildren<TargetDetector>(true))AccessTools.Field(typeof(TargetDetector),"attachedUnit").SetValue(t,u);}
  void OnEnable(){var u=GetComponentInParent<Unit>();if(u&&yaw&&gunMuzzles.Length>0){turret=yaw.GetComponent<Turret>();Dual30FireSafety.Bind(turret,u,gunMuzzles[0]);}}
  void LateUpdate(){if(rest==null||!pitch)return;for(int i=0;i<pods.Length;i++)if(pods[i])pods[i].localRotation=Quaternion.AngleAxis(Mathf.DeltaAngle(0,pitch.localEulerAngles.x),Vector3.right)*rest[i];}
  void OnDisable(){Dual30FireSafety.Unbind(turret);turret=null;}
  void OnDestroy(){Dual30FireSafety.Unbind(turret);}
 }
 public sealed class Dual30DamageVisual:MonoBehaviour {
  public UnitPart part;public Renderer[] targets;MaterialPropertyBlock block;float last=float.NaN;
  void Awake(){block=new MaterialPropertyBlock();}
  void LateUpdate(){if(!part||last==part.hitPoints)return;last=part.hitPoints;Color c=Color.white*Mathf.Lerp(.25f,1,Mathf.Clamp01(last/100));c.a=1;foreach(var r in targets)if(r){r.GetPropertyBlock(block);block.SetColor("_BaseColor",c);r.SetPropertyBlock(block);}}
 }
}
