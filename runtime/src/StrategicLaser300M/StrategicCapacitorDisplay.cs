using System;
using System.Reflection;
using System.Globalization;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace Japensou.NuclearOption.StrategicLaser300M {
 public static class StrategicCapacitorDisplay {
  sealed class Binding {public StrategicLaserController controller;public float nextRead;public string label,status;public StrategicPulseState state;public bool arming,offline;}
  static readonly ConditionalWeakTable<UnitDebug.WeaponStationDebug,Binding> Bindings=new ConditionalWeakTable<UnitDebug.WeaponStationDebug,Binding>();
  static readonly FieldInfo Text=AccessTools.Field(typeof(UnitDebug.WeaponStationDebug),"text");
    sealed class Selection {public UnitDebug.WeaponStationDebug[] rows;public float nextRefresh;}
  static readonly ConditionalWeakTable<UnitDebug,Selection> Selections=new ConditionalWeakTable<UnitDebug,Selection>();
  static readonly FieldInfo TargetPanel=AccessTools.Field(typeof(UnitDebug),"targetPanel"),TurretField=AccessTools.Field(typeof(UnitDebug),"turret");
  static readonly FieldInfo Displays=AccessTools.Field(typeof(UnitDebug),"weaponStationDisplays");
  public static void Install(Harmony h){
   h.Patch(AccessTools.Method(typeof(UnitDebug.WeaponStationDebug),"Show"),prefix:new HarmonyMethod(typeof(StrategicCapacitorDisplay),nameof(Bind)));
   h.Patch(AccessTools.Method(typeof(UnitDebug.WeaponStationDebug),"Hide"),postfix:new HarmonyMethod(typeof(StrategicCapacitorDisplay),nameof(Unbind)));
   h.Patch(AccessTools.Method(typeof(UnitDebug.WeaponStationDebug),"UpdateText"),prefix:new HarmonyMethod(typeof(StrategicCapacitorDisplay),nameof(Write)));
   h.Patch(AccessTools.Method(typeof(UnitDebug),"UnitDebug_OnFollowingUnitSet"),postfix:new HarmonyMethod(typeof(StrategicCapacitorDisplay),nameof(Select)));
   h.Patch(AccessTools.Method(typeof(UnitDebug),"Update"),postfix:new HarmonyMethod(typeof(StrategicCapacitorDisplay),nameof(Refresh)));
   h.Patch(AccessTools.Method(typeof(UnitDebug),"Update"),prefix:new HarmonyMethod(typeof(StrategicSelectionDiagnostics),nameof(StrategicSelectionDiagnostics.Before)),postfix:new HarmonyMethod(typeof(StrategicSelectionDiagnostics),nameof(StrategicSelectionDiagnostics.After)));
  }
  public static void Bind(UnitDebug.WeaponStationDebug __instance,Unit __0){
   Bindings.Remove(__instance);
   if(!StrategicLaserController.Owns(__0))return;
   var c=__0.GetComponent<StrategicLaserController>();if(c)Bindings.Add(__instance,new Binding{controller=c});
  }
  public static void Unbind(UnitDebug.WeaponStationDebug __instance)=>Bindings.Remove(__instance);
  public static string Label(StrategicLaserController c){
   if(!c||!c.owner||c.owner.disabled)return "Capacitor: -- | OFFLINE";
   if(!c.NativePower||!c.NativePower.Supply)return "Capacitor: --";
   float charge=Mathf.Clamp01(c.NativePower.Supply.GetCharge());
   string state=c.FireState==StrategicPulseState.Firing?"FIRING":charge<=0?"NO CHARGE":c.OperationalStatus;
   // Native field is 268.9 units at the user's layout. Keep the actual charge
   // precision; concise English states fit without resizing the native HUD.
   if(state=="OUT OF RANGE")state="RANGE LIMIT";
   else if(state=="ELEVATION LIMIT")state="ELEV LIMIT";
   else if(state=="NO FIRING SOLUTION")state="NO SOLUTION";
   if(c.FireState==StrategicPulseState.Recharging){int remaining=Mathf.CeilToInt(c.SecondsUntilReady);state="REC "+(remaining/60).ToString("00")+":"+(remaining%60).ToString("00");}
   if(c.Sequence&&c.Sequence.IsCharging)state="ARMING";
   return "Capacitor: "+(charge*100).ToString("F2",CultureInfo.InvariantCulture)+"% | "+state;
  }
  public static bool Write(UnitDebug.WeaponStationDebug __instance){
   Binding b;if(!Bindings.TryGetValue(__instance,out b))return true;
   var c=b.controller;bool arming=c&&c.Sequence&&c.Sequence.IsCharging,offline=!c||!c.owner||c.owner.disabled;var state=c?c.FireState:StrategicPulseState.Ready;
   string status=c?c.OperationalStatus:"OFFLINE";
   if(b.label==null||Time.unscaledTime>=b.nextRead||b.state!=state||b.arming!=arming||b.offline!=offline||b.status!=status){b.label=Label(c);b.nextRead=Time.unscaledTime+.2f;b.state=state;b.arming=arming;b.offline=offline;b.status=status;}
   var text=Text.GetValue(__instance) as TMP_Text;if(text&&text.text!=b.label)text.text=b.label;return false;
  }
  public static void Select(UnitDebug __instance,Unit __0){
   Selections.Remove(__instance);
   StrategicSelectionDiagnostics.Select(__instance,null);
   if(!StrategicLaserController.Owns(__0))return;
   var c=__0.GetComponent<StrategicLaserController>();if(!c)return;
   StrategicSelectionDiagnostics.Select(__instance,c);
   // Bind once. The native spectator owns target updates, including clearing it.
   TurretField.SetValue(__instance,c.turret);
   var panel=TargetPanel.GetValue(__instance) as GameObject;if(panel&&!panel.activeSelf)panel.SetActive(true);
   var rows=Displays.GetValue(__instance) as UnitDebug.WeaponStationDebug[];
   if(rows!=null)Selections.Add(__instance,new Selection{rows=rows});
  }
  public static void Refresh(UnitDebug __instance){
   Selection selection;if(!Selections.TryGetValue(__instance,out selection)||Time.unscaledTime<selection.nextRefresh)return;
   selection.nextRefresh=Time.unscaledTime+.2f;
   foreach(var row in selection.rows){Binding b;if(row!=null&&Bindings.TryGetValue(row,out b))row.UpdateText();}
  }
 }
}
