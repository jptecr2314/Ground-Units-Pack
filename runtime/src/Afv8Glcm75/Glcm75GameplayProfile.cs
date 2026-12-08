using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
namespace Japensou.NuclearOption.Glcm75 {
 // Independent, fictional Nuclear Option game settings; native code supplies the simulation.
 public static class Glcm75GameplayProfile {
  public const float Blast=225,Penetration=450,Signature=.004f,Cost=.9f,RoundMass=400;
  public const float LaunchIR=.8f,CruiseIR=.6f,TerminalIR=1f;
  static void Set(object obj,string name,object value){AccessTools.Field(obj.GetType(),name).SetValue(obj,value);}
  public static bool SurfaceEligible(Unit u){return u && !u.disabled && u.definition && u.definition.typeIdentity.surface>=.5f && u.definition.typeIdentity.missile<.5f;}
  static object Motor(object fx,float thrust,float duration,float fuel){
   var t=fx.GetType();var o=Activator.CreateInstance(t,true);
   foreach(var key in new[]{"particleSystems","trailEmitters","audioSources","startupSource","lights","destructEffects"}){
    var f=AccessTools.Field(t,key);var value=f.GetValue(fx);f.SetValue(o,value is Array a?a.Clone():value);
   }
   Set(o,"thrust",thrust);Set(o,"burnTime",duration);Set(o,"fuelMass",fuel);
   Set(o,"topSpeed",Glcm75FlightProfile.CruiseSpeedLimit);Set(o,"IR_intensity",LaunchIR);return o;
  }
  public static void Apply(Missile m,MissileDefinition d,WeaponInfo info,Glcm75Visual visual){
   d.radarSize=Signature;m.RCS=Signature;d.mass=RoundMass;d.value=Cost;
   d.length=visual.foldedSize.z;d.width=visual.foldedSize.x;d.height=visual.foldedSize.y;
   Set(m,"mass",RoundMass);m.GetComponent<Rigidbody>().mass=RoundMass;
   Set(m,"blastYield",Blast);Set(m,"pierceDamage",Penetration);Set(m,"impactFuse",true);Set(m,"impactFuseDelay",0f);
   Set(m,"finArea",2f);Set(m,"torque",.8f);Set(m,"uprightPreference",.1f);Set(m,"supersonicDrag",.65f);Set(m,"gLimit",0f);Set(m,"maxTurnRate",0f);
   Set(m,"liftCurve",new AnimationCurve(new Keyframe(0,0),new Keyframe(.4f,1),new Keyframe(.9f,0)));
   Set(m,"dragCurve",new AnimationCurve(new Keyframe(0,.02f),new Keyframe(1,1)));
   var old=Glcm75FlightProfile.ReadMotors(m);var stages=Array.CreateInstance(old.GetType().GetElementType(),2);
   stages.SetValue(Motor(old.GetValue(0),8000,2,8),0);stages.SetValue(Motor(old.GetValue(old.Length-1),5000,180,92),1);Set(m,"motors",stages);
   var s=m.GetComponent<OpticalSeekerCruiseMissile>();
   Set(s,"booster",null);m.boosterIsAttached=false;
   Set(s,"armRange",600f);Set(s,"terminalSearchRadius",3000f);Set(s,"formationSpacing",80f);Set(s,"finDelay",.5f);Set(s,"guidanceDelay",1f);Set(s,"tangibleDelay",2f);Set(s,"maxTargetSpeed",60f);s.proximityFuse=false;
   info.massPerRound=RoundMass;info.costPerRound=Cost;info.blastDamage=Blast;info.pierceDamage=Penetration;info.nuclear=false;info.strategic=false;info.laserGuided=false;info.overHorizon=true;
   info.description="Conventional surface-attack cruise missile. Own grey airframe; low cruise and terminal acceleration. Eight single-round cells.";
   var req=info.targetRequirements;req.minRange=2000;req.maxRange=40000;req.maxSpeed=60;req.minAltitude=0;req.maxAltitude=10000;req.minOwnerSpeed=0;req.minAlignment=30;req.minValue=0;req.lineOfSight=false;info.targetRequirements=req;
   // Clone the identity containers as well, rather than sharing mutable donor classes.
   foreach(var item in new[]{new object[]{d,"roleIdentity"},new object[]{info,"effectiveness"}}){
    var owner=item[0];var f=AccessTools.Field(owner.GetType(),(string)item[1]);var v=Activator.CreateInstance(f.FieldType);AccessTools.Field(v.GetType(),"antiSurface").SetValue(v,1f);f.SetValue(owner,v);
   }
   d.description=info.description;visual.Bind(m);
   Glcm75Exhaust.Install(m,visual,stages);
   foreach(var booster in m.GetComponentsInChildren<VLSBooster>(true)){
    if(booster.gameObject==m.gameObject)UnityEngine.Object.DestroyImmediate(booster);else UnityEngine.Object.DestroyImmediate(booster.gameObject);
   }
   foreach(var c in m.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);
   var collider=m.gameObject.AddComponent<CapsuleCollider>();collider.direction=2;collider.height=visual.foldedSize.z;collider.radius=Mathf.Max(visual.foldedSize.x,visual.foldedSize.y)/2;collider.isTrigger=false;
   m.GetComponent<Rigidbody>().ResetInertiaTensor();
  }
 }
}
