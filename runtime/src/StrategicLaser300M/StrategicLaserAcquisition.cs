using System;using System.Collections.Generic;using HarmonyLib;using UnityEngine;
namespace Japensou.NuclearOption.StrategicLaser300M {
 public partial class StrategicLaserController {
  readonly List<Unit> automaticContacts=new List<Unit>();
  static readonly FiringCone[] NoCones=new FiringCone[0];
  static readonly System.Reflection.MethodInfo QueryContacts=AccessTools.Method(typeof(FactionHQ),"GetTargetsWithinCone");
  bool automaticInitialized;float nextAutomaticSearch;
  string contactWaitStatus="NO CONTACT";float nextStatusRefresh;
  public string OperationalStatus{get;private set;}="NO CONTACT";
  public int AutomaticSelections{get;private set;}
  void Start(){var g=GetComponent<StrategicLaserGrounding>()??gameObject.AddComponent<StrategicLaserGrounding>();g.controller=this;g.Build();InitializeAutomaticStation();}
  void InitializeAutomaticStation(){
   if(!IsOwned||!owner||!turret||!laser)return;
   // Laser uses its capacitor; native station readiness still requires one
   // available logical round. Native Laser does not consume this sentinel.
   AccessTools.Field(typeof(Weapon),"ammo").SetValue(laser,1);
   AccessTools.Field(typeof(Turret),"maxRange").SetValue(turret,EffectiveRangeMetres);
   foreach(var ws in owner.weaponStations){ws.AssessAmmo();ws.AccountAmmo();}
   var stations=AccessTools.Field(typeof(Turret),"weaponStations").GetValue(turret) as WeaponStation[];
   if(stations!=null)foreach(var ws in stations){ws.AssessAmmo();ws.AccountAmmo();}
   automaticInitialized=true;
  }
  public void AutomaticTargetSearch(){
   if(!isActiveAndEnabled||!IsOwned||!owner||owner.disabled||!owner.IsServer||!owner.NetworkHQ||!turret||!laser)return;
   if(!automaticInitialized)InitializeAutomaticStation();
   nextAutomaticSearch=Time.timeSinceLevelLoad+1;
   AccessTools.Field(typeof(Turret),"maxRange").SetValue(turret,EffectiveRangeMetres);
   // Native faction contacts only: retains tracking precision/identification
   // rules. Native pivot LOS is replaced by the existing muzzle-based gate.
   var contacts=(List<Unit>)QueryContacts.Invoke(owner.NetworkHQ,new object[]{automaticContacts,muzzle,NoCones,false});
   var current=turret.GetTarget();Unit best=null;float score=float.NegativeInfinity,blockedScore=float.NegativeInfinity;
   contactWaitStatus="NO CONTACT";
   foreach(var candidate in contacts){
    if(!TargetCategoryAllowed(candidate)||!candidate.NetworkHQ||candidate.NetworkHQ==owner.NetworkHQ)continue;
    float priority=TargetPriority(candidate);
    string reason;
    if(!TargetEnvelope(candidate,TargetPoint(candidate,false),out reason)){
     if(priority>blockedScore){blockedScore=priority;contactWaitStatus=WaitStatus(reason);}continue;
    }
    if(candidate==current&&(Cycle.State==StrategicPulseState.Firing||(Sequence&&Sequence.IsCharging))){best=current;break;}
    // Keep a valid tracked target rather than switch halfway through a pulse.
    if(candidate==current)priority*=1.25f;
    if(priority>score){best=candidate;score=priority;}
   }
   if(best!=current){turret.SetTargetFromController(best);if(best){AutomaticSelections++;StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER AI acquired "+best.unitName+" at "+(Vector3.Distance(best.transform.position,muzzle.position)/1000).ToString("0.00")+" km from faction contact.");}}
   nextStatusRefresh=0;
  }
  // A bounded gameplay heuristic, not knowledge of enemy intent. Only contacts
  // returned by the native faction search reach this scoring stage.
  public static float PriorityScore(float distance,float length,float closingSpeed,float role,float power){
   if(float.IsNaN(distance)||float.IsInfinity(distance)||distance<0)return float.NegativeInfinity;
   if(float.IsNaN(length)||float.IsInfinity(length)||length<0)length=0;
   if(float.IsNaN(closingSpeed)||float.IsInfinity(closingSpeed))closingSpeed=0;
   float size=Mathf.Clamp01(length/80f),urgency=1f/(1f+distance/40000f);
   float approach=Mathf.Clamp01(closingSpeed/200f)*urgency;
   return (Mathf.Clamp(role,1,2.5f)+size+urgency+approach)/(1f+.35f*Mathf.Clamp01(power));
  }
  public float TargetPriority(Unit candidate){
   if(!candidate||!candidate.definition||!muzzle)return float.NegativeInfinity;
   Vector3 delta=candidate.transform.position-muzzle.position;
   float closing=candidate.rb?-Vector3.Dot(candidate.rb.velocity,delta.normalized):0;
   float role=candidate is Aircraft?1.7f:1;
   var ship=candidate.definition as ShipDefinition;
   if(ship){switch(ship.shipType){case ShipType.CV:case ShipType.LHA:role=2.2f;break;case ShipType.DDG:case ShipType.FFG:role=2.1f;break;case ShipType.FFL:role=1.7f;break;default:role=1;break;}}
   return PriorityScore(delta.magnitude,candidate.definition.length,closing,role,TargetPowerFraction(candidate));
  }
  public void TickAutomaticAcquisition(){if(Time.timeSinceLevelLoad>=nextAutomaticSearch)AutomaticTargetSearch();}
  static string WaitStatus(string reason){
   switch(reason){case "Range":return "OUT OF RANGE";case "Elevation":return "ELEVATION LIMIT";case "Obstruction":return "BLOCKED";case "Alignment":case "Physical beam alignment":return "ALIGNING";case "No damageable surface":return "NO FIRING SOLUTION";case "Unavailable":return "OFFLINE";default:return "NO CONTACT";}
  }
  void RefreshOperationalStatus(){
   float now=Time.timeSinceLevelLoad;if(now<nextStatusRefresh)return;nextStatusRefresh=now+.2f;
   if(!owner||owner.disabled||!enabled||!turret||!laser){OperationalStatus="OFFLINE";return;}
   if(FireState==StrategicPulseState.Firing){OperationalStatus="FIRING";return;}
   if(FireState==StrategicPulseState.Recharging){OperationalStatus="RECOVERY";return;}
   if(!NativePower||!NativePower.Supply||NativePower.Supply.GetChargeKJ()<=0||NativePower.Supply.GetPowerAvailable()<=0){OperationalStatus="NO CHARGE";return;}
   var target=turret.GetTarget();
   if(!target){OperationalStatus=contactWaitStatus;return;}
   string reason;
   if(!FireConditions(target,out reason)){OperationalStatus=WaitStatus(reason);return;}
   OperationalStatus=Sequence&&Sequence.IsCharging?"ARMING":"READY";
  }
 }
 public static class StrategicAutomaticPatches {
  public static bool DatalinkSearch(Turret __instance){var u=__instance.GetAttachedUnit();if(!StrategicLaserController.Owns(u))return true;var c=u.GetComponent<StrategicLaserController>();if(c&&c.turret==__instance)c.TickAutomaticAcquisition();return false;}
 }
}



