using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Japensou.NuclearOption.Glcm75 {
 // Fictional game tuning using native cruise/terrain and terminal-boost behavior.
 // No custom trajectory, terrain predictor, or physical weapon model.
 public static class Glcm75FlightProfile {
  public const float TerrainHeight=20f,TerminalDistance=3000f,CruiseSpeedLimit=280f,TerminalSpeedLimit=410f;
  public const float SeaHeight=8f;
  public const float PopupHeight=240f;
  static readonly System.Reflection.FieldInfo AltitudeTarget=AccessTools.Field(typeof(OpticalSeekerCruiseMissile),"altitudeTarget");
  static readonly System.Reflection.FieldInfo Motors=AccessTools.Field(typeof(Missile),"motors");
  static readonly AccessTools.FieldRef<MissileSeeker,Missile> NativeMissile=AccessTools.FieldRefAccess<MissileSeeker,Missile>("missile");
  static bool Own(OpticalSeekerCruiseMissile seeker){var m=NativeMissile(seeker);return m.definition && m.definition.jsonKey==Glcm75Plugin.MissileKey;}
  public static void RefreshTerrain(OpticalSeekerCruiseMissile __instance){
   if(!Own(__instance))return;
   var m=NativeMissile(__instance);m.UpdateRadarAlt();
   // Native radar altitude is clamped to sea altitude. Equality identifies open
   // water (or submerged terrain); land, decks and structures retain land clearance.
   float aboveSea=m.transform.position.y-Datum.LocalSeaY;
   float height=aboveSea>0f && Math.Abs(aboveSea-m.radarAlt)<.05f?SeaHeight:TerrainHeight;
   if((float)AltitudeTarget.GetValue(__instance)!=height)AltitudeTarget.SetValue(__instance,height);
  }
  public static float ObstacleBlend(OpticalSeekerCruiseMissile seeker){return Own(seeker) ? .45f : .1f;}
  public static float ClearanceProbe(OpticalSeekerCruiseMissile seeker){return Own(seeker) ? Mathf.Clamp(NativeMissile(seeker).radarAlt*.75f,.5f,TerrainHeight) : 2f;}
  // Preserve native waypoints, masks, dynamics and terminal mode. Select only
  // the native clearance probe and response blend per missile; donors retain
  // the original 2 m probe and .1 blend.
  public static IEnumerable<CodeInstruction> TerrainInstructions(IEnumerable<CodeInstruction> instructions){
   int changed=0,clearance=0;CodeInstruction previous=null;foreach(var code in instructions){
    if(code.opcode==OpCodes.Ldc_R4 && code.operand is float f && Math.Abs(f-.1f)<1e-7f){
     var load=new CodeInstruction(OpCodes.Ldarg_0);load.labels.AddRange(code.labels);load.blocks.AddRange(code.blocks);yield return load;yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Glcm75FlightProfile),nameof(ObstacleBlend)));changed++;
    }else if(code.opcode==OpCodes.Ldc_R4 && code.operand is float margin && Math.Abs(margin-2f)<1e-7f && previous!=null && Equals(previous.operand,AccessTools.PropertyGetter(typeof(Vector3),"up"))){
     var load=new CodeInstruction(OpCodes.Ldarg_0);load.labels.AddRange(code.labels);load.blocks.AddRange(code.blocks);yield return load;yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Glcm75FlightProfile),nameof(ClearanceProbe)));clearance++;
    }else yield return code;
    previous=code;
   }if(changed!=1 || clearance!=1)throw new InvalidOperationException("Native cruise obstacle contract changed: "+changed+"/"+clearance);
  }
  // Native Initialize suppresses top attack for small targets. Restore the explicitly
  // requested mode on our own seeker; retain all native contact and LOS checks.
  public static void Initialized(OpticalSeekerCruiseMissile __instance){
   var m=__instance.GetComponent<Missile>();if(!m.definition || m.definition.jsonKey!=Glcm75Plugin.MissileKey)return;
   var popup=(TopAttack)AccessTools.Field(__instance.GetType(),"topAttack").GetValue(__instance);popup.Amount=PopupHeight;
  }
  public static Array ReadMotors(Missile m){return (Array)Motors.GetValue(m);}
  public static float MotorNumber(object m,string field){return (float)AccessTools.Field(m.GetType(),field).GetValue(m);}
  public static void MotorNumber(object m,string field,float value){AccessTools.Field(m.GetType(),field).SetValue(m,value);}
  public static void Apply(Missile m){
   var s=m.GetComponent<OpticalSeekerCruiseMissile>();
   if(!s)throw new InvalidOperationException("GLCM75 native cruise seeker missing");
   AccessTools.Field(s.GetType(),"altitudeTarget").SetValue(s,TerrainHeight);
   AccessTools.Field(s.GetType(),"terminalRange").SetValue(s,TerminalDistance);
   // Native terminal loft, explicitly enabled for this game variant only.
   var popup=new TopAttack{Amount=PopupHeight,TooCloseRange=0f,probability=1f};
   AccessTools.Field(typeof(TopAttack),"minRange").SetValue(popup,500f);
   AccessTools.Field(typeof(TopAttack),"maxRange").SetValue(popup,TerminalDistance);
   AccessTools.Field(s.GetType(),"topAttack").SetValue(s,popup);
   AccessTools.Field(s.GetType(),"jinkEvasion").SetValue(s,new JinkEvasion());
   var motors=ReadMotors(m);if(motors==null || motors.Length==0)throw new InvalidOperationException("GLCM75 motors missing");
   foreach(var motor in motors)MotorNumber(motor,"topSpeed",CruiseSpeedLimit);
   var boost=new TerminalBoost{Amount=MotorNumber(motors.GetValue(motors.Length-1),"thrust")*2.25f,Active=false};
   AccessTools.Field(typeof(TerminalBoost),"minRange").SetValue(boost,0f);
   AccessTools.Field(typeof(TerminalBoost),"maxRange").SetValue(boost,TerminalDistance);
   AccessTools.Field(s.GetType(),"terminalBoost").SetValue(s,boost);
   m.gameObject.AddComponent<Glcm75FlightEnvelope>();
  }
 }
 public sealed class Glcm75FlightEnvelope:MonoBehaviour {
  Missile missile;OpticalSeekerCruiseMissile seeker;
  object[] motors;System.Reflection.FieldInfo topSpeed;float lastCap=float.NaN;
  static readonly System.Reflection.FieldInfo Boost=AccessTools.Field(typeof(OpticalSeekerCruiseMissile),"terminalBoost");
  static readonly AccessTools.FieldRef<Missile,int> Stage=AccessTools.FieldRefAccess<Missile,int>("motorStage");
  void OnEnable(){motors=null;topSpeed=null;lastCap=float.NaN;}
  void Awake(){missile=GetComponent<Missile>();seeker=GetComponent<OpticalSeekerCruiseMissile>();}
  void FixedUpdate(){
   if(!missile || !seeker || !missile.definition || missile.definition.jsonKey!=Glcm75Plugin.MissileKey)return;
   var boost=(TerminalBoost)Boost.GetValue(seeker);
   if(motors==null){var array=Glcm75FlightProfile.ReadMotors(missile);motors=new object[array.Length];for(int i=0;i<motors.Length;i++)motors[i]=array.GetValue(i);topSpeed=AccessTools.Field(motors[0].GetType(),"topSpeed");}
   // Native motor cutoff, not a forced velocity or kinematic movement.
   float cap=boost!=null && boost.Active?Glcm75FlightProfile.TerminalSpeedLimit:Glcm75FlightProfile.CruiseSpeedLimit;
   if(cap!=lastCap){foreach(var motor in motors)topSpeed.SetValue(motor,cap);lastCap=cap;}
   var source=missile.GetIRSource();if(source!=null){
    int stage=Stage(missile);
    float intensity=boost!=null && boost.Active?Glcm75GameplayProfile.TerminalIR:stage==0?Glcm75GameplayProfile.LaunchIR:Glcm75GameplayProfile.CruiseIR;if(source.intensity!=intensity)source.intensity=intensity;
   }
  }
 }
}
