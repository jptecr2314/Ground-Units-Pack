using System;using System.Reflection;using HarmonyLib;using UnityEngine;
namespace Japensou.NuclearOption.StrategicLaser300M {
 // Stationary host for the real game capacitor. Its charge/DrawPower/recharge
 // arithmetic stays in PowerSupply; only the aircraft initialization is adapted.
 public sealed class StrategicStationPower:MonoBehaviour,IEngine {
  float fullPowerKW;
  public void ConfigureShot(float fraction){AccessTools.Field(typeof(Laser),"power").SetValue(controller.laser,fullPowerKW*fraction);AccessTools.Field(typeof(Laser),"fireDamage").SetValue(controller.laser,StrategicThermalBudget.Rate(controller.Cycle.PulseSeconds)*fraction);}
  public StrategicLaserController controller;public PowerSupply Supply{get;private set;}
  public event Action OnEngineDisable {add{} remove{}} public event Action OnEngineDamage {add{} remove{}}
  public float GetThrust()=>0;public float GetMaxThrust()=>0;
  public float GetRPM()=>controller&&controller.owner&&!controller.owner.disabled&&controller.FireState!=StrategicPulseState.Firing?1:0;
  public float GetRPMRatio()=>GetRPM();public void SetInteriorSounds(bool interior){}
  static FieldInfo F(string name)=>AccessTools.Field(typeof(PowerSupply),name);
  public static void Install(Harmony h){h.Patch(AccessTools.Method(typeof(PowerSupply),"Awake"),prefix:new HarmonyMethod(typeof(StrategicStationPower),nameof(NativeAwake)));h.Patch(AccessTools.Method(typeof(Unit),"GetPowerSupply"),prefix:new HarmonyMethod(typeof(StrategicStationPower),nameof(BuildingSupply)));h.Patch(AccessTools.Method(typeof(Laser),"FixedUpdate"),prefix:new HarmonyMethod(typeof(StrategicStationPower),nameof(NativeLaserPhase)));}
  public static bool NativeAwake(PowerSupply __instance)=>!__instance.GetComponent<StrategicStationPower>();
  public static bool BuildingSupply(Unit __instance,ref PowerSupply __result){if(!StrategicLaserController.Owns(__instance))return true;var c=__instance.GetComponent<StrategicLaserController>();if(!c)return true;__result=Attach(c).Supply;return false;}
  public static StrategicStationPower Attach(StrategicLaserController c){
   var existing=c.GetComponentInChildren<StrategicStationPower>(true);if(existing)return existing;
   var g=new GameObject("SL300_NATIVE_CAPACITOR");g.SetActive(false);g.transform.SetParent(c.transform,false);var host=g.AddComponent<StrategicStationPower>();host.controller=c;
   var ps=g.AddComponent<PowerSupply>();host.Supply=ps;
   PowerSupply donor=null;foreach(var def in Encyclopedia.Lookup.Values){if(!def||!def.unitPrefab)continue;var a=def.unitPrefab.GetComponent<Aircraft>();if(a){var p=a.GetPowerSupply();if(p){donor=p;break;}}}
   if(!donor)throw new InvalidOperationException("No native aircraft capacitor donor");
   foreach(var field in new[]{"pitchMin","pitchMax","supplyAtCharge"})F(field).SetValue(ps,F(field).GetValue(donor));
   float capacityKJ=(float)(StrategicPulseCycle.CapacityJ/1000);float ramp=Mathf.Min(.2f,c.Cycle.PulseSeconds);float fullEquivalent=.1f*ramp+Mathf.Max(0,c.Cycle.PulseSeconds-ramp);float powerKW=capacityKJ/fullEquivalent;host.fullPowerKW=powerKW;
   F("powerSources").SetValue(ps,new GameObject[]{g});F("engineInterfaces").SetValue(ps,new IEngine[]{host});F("maxCharge").SetValue(ps,capacityKJ);F("maxPower").SetValue(ps,powerKW);F("chargePerRPM").SetValue(ps,capacityKJ/c.Cycle.RechargeSeconds);F("volumeMultiplier").SetValue(ps,0f);
   var source=g.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=true;source.spatialBlend=1;source.volume=0;if(StrategicLaserSound.Clips!=null)source.clip=StrategicLaserSound.Clips[3];F("source").SetValue(ps,source);ps.SetFullyCharged();
   var bound=AccessTools.Field(typeof(Laser),"powerSupply");var old=bound.GetValue(c.laser) as PowerSupply;if(old&&old!=ps)old.RemoveUser();bound.SetValue(c.laser,ps);ps.AddUser();AccessTools.Field(typeof(Laser),"vehicularPowerSupply").SetValue(c.laser,false);AccessTools.Field(typeof(Laser),"power").SetValue(c.laser,powerKW);
   g.SetActive(true);StrategicLaserPlugin.Log?.LogInfo("STRATEGIC_LASER native capacitor connected: "+capacityKJ.ToString("F0")+" kJ, native power ramp and supply curve; stationary generator "+(capacityKJ/c.Cycle.RechargeSeconds).ToString("F0")+" kW.");return host;
  }
  // Native LaserSound normally advances fireTime. Our authored SFX replaces
  // that method, so restore only its power-ramp clock for this owned laser.
  public static void NativeLaserPhase(Laser __instance){var u=__instance.attachedUnit;if(!StrategicLaserController.Owns(u))return;var c=u.GetComponent<StrategicLaserController>();if(c)AccessTools.Field(typeof(Laser),"fireTime").SetValue(__instance,c.FireState==StrategicPulseState.Firing?c.Cycle.PulseElapsedSeconds:0f);}
 }
}
