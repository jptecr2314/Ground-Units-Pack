using System;
using System.Diagnostics;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Japensou.NuclearOption.StrategicLaser300M {
 // Bounded diagnostics only while this building is selected. No per-frame scans.
 public static class StrategicSelectionDiagnostics {
  static UnitDebug selectedUI;static StrategicLaserController selected;static double nextReport,totalMs,worstMs,uiMs;static int frames,slowFrames,gcStart;
  public static void Select(UnitDebug ui,StrategicLaserController controller){
   selectedUI=controller?ui:null;selected=controller;frames=slowFrames=0;totalMs=worstMs=uiMs=0;gcStart=GC.CollectionCount(0);nextReport=Time.realtimeSinceStartupAsDouble+5;
   if(controller)StrategicLaserPlugin.Log?.LogInfo("SL300 selected diagnostics started; native HUD, version 0.1.6.");
  }
  public static void Before(UnitDebug __instance,out long __state){__state=__instance==selectedUI&&selected?Stopwatch.GetTimestamp():0;}
  public static void After(UnitDebug __instance,long __state){
   if(__state==0||!selected||__instance!=selectedUI)return;
   uiMs+=(Stopwatch.GetTimestamp()-__state)*1000.0/Stopwatch.Frequency;
   double ms=Time.unscaledDeltaTime*1000;totalMs+=ms;worstMs=Math.Max(worstMs,ms);frames++;if(ms>=50)slowFrames++;
   if(Time.realtimeSinceStartupAsDouble<nextReport)return;
   if(slowFrames>0){var pipe=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;int particles=0;foreach(var p in selected.GetComponentsInChildren<ParticleSystem>(true))particles+=p.particleCount;
    StrategicLaserPlugin.Log?.LogWarning(string.Format(System.Globalization.CultureInfo.InvariantCulture,"SL300 selected performance: frames={0}, mean_ms={1:F2}, worst_ms={2:F2}, over50ms={3}, hud_mean_ms={4:F3}, gc0={5}, particles={6}, shadow_m={7:F0}, target={8}, state={9}. Frame time is whole-game, HUD time is UnitDebug.Update only.",frames,totalMs/frames,worstMs,slowFrames,uiMs/frames,GC.CollectionCount(0)-gcStart,particles,pipe?pipe.shadowDistance:0,selected.turret&&selected.turret.GetTarget()?selected.turret.GetTarget().unitName:"none",selected.FireState));
   }
   frames=slowFrames=0;totalMs=worstMs=uiMs=0;gcStart=GC.CollectionCount(0);nextReport=Time.realtimeSinceStartupAsDouble+5;
  }
 }
}
