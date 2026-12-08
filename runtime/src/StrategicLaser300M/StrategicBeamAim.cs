using System.Reflection;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Japensou.NuclearOption.StrategicLaser300M {
 // A continuous ray has no ballistic flight time or gravity correction.
 // Use the same native selected part as Laser.FixedUpdate, not a different
 // point at the unit origin. All other weapons retain the native solver.
 public static class StrategicBeamAim {
  static readonly FieldInfo NativeTargetPoint=AccessTools.Field(typeof(Laser),"currentTargetTransform"),NativeTarget=AccessTools.Field(typeof(Laser),"currentTarget");
  public static Vector3 NativeImpactAim(Transform original,Laser laser){
   var owner=laser.attachedUnit;
   if(StrategicLaserController.Owns(owner)){var c=owner.GetComponent<StrategicLaserController>();var target=NativeTarget.GetValue(laser) as Unit;if(c&&target&&c.laser==laser)return c.BeamAimPoint(target);}
   return original.position;
  }
  // Replace only the native random-part position lookup. Its physical linecast,
  // tracking rules, power draw and damage handling remain the native code.
  public static IEnumerable<CodeInstruction> NativeImpactPoint(IEnumerable<CodeInstruction> source){
   var list=new List<CodeInstruction>(source);int replaced=0;
   for(int i=0;i<list.Count;i++){
    var instruction=list[i];
    if(i>0&&list[i-1].LoadsField(NativeTargetPoint)&&instruction.Calls(AccessTools.PropertyGetter(typeof(Transform),"position"))){
     var load=new CodeInstruction(OpCodes.Ldarg_0);load.labels.AddRange(instruction.labels);instruction.labels.Clear();load.blocks.AddRange(instruction.blocks);instruction.blocks.Clear();yield return load;
     yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(StrategicBeamAim),nameof(NativeImpactAim)));replaced++;
    }else yield return instruction;
   }
   if(replaced!=1)throw new System.InvalidOperationException("Native laser target position signature changed: "+replaced);
  }
  static readonly FieldInfo Owner=AccessTools.Field(typeof(AimSolver),"attachedUnit");
  static readonly FieldInfo Target=AccessTools.Field(typeof(AimSolver),"currentTarget");
  static readonly FieldInfo Origin=AccessTools.Field(typeof(AimSolver),"firingTransform");
  public static bool Solve(AimSolver __instance,ref float __0,ref Vector3 __result){
   var owner=Owner.GetValue(__instance) as Unit;
   if(!StrategicLaserController.Owns(owner))return true;
   var control=owner.GetComponent<StrategicLaserController>();var target=Target.GetValue(__instance) as Unit;var origin=Origin.GetValue(__instance) as Transform;
   if(!control||!control.laser||!target||!origin||origin!=control.laser.transform)return true;
   __result=control.BeamAimPoint(target)-origin.position;__0=__result.magnitude;return false;
  }
  static readonly FieldInfo Traverse=AccessTools.Field(typeof(Turret),"traverseAngle"),Elevation=AccessTools.Field(typeof(Turret),"elevationAngle");
  static void Set(Turret turret,string field,object value)=>AccessTools.Field(typeof(Turret),field).SetValue(turret,value);
  static float Read(Turret turret,string field)=>(float)AccessTools.Field(typeof(Turret),field).GetValue(turret);
  static float Signed(float side,float forward)=>(float)(System.Math.Atan2(side,forward)*180/System.Math.PI);
  // Native Vector3.Angle loses small errors to its dot/acos precision floor.
  // At 65 km that can leave a ray many metres off a small ship indefinitely.
  public static bool AimStation(Turret __instance,WeaponStation __0,ref bool __result){
   var owner=__instance.GetAttachedUnit();if(!StrategicLaserController.Owns(owner))return true;
   var c=owner.GetComponent<StrategicLaserController>();var target=__instance.GetTarget();
   if(!c||c.turret!=__instance||!target||!c.muzzle||!c.elevation||__0.Ammo<=0){__result=false;return false;}
   Vector3 aim=c.BeamAimPoint(target)-c.muzzle.position;Set(__instance,"aimVector",aim);Set(__instance,"targetRange",aim.magnitude);
   float yawError=Signed(Vector3.Dot(aim,c.yaw.right),Vector3.Dot(aim,c.yaw.forward));
   float yaw=(float)Traverse.GetValue(__instance)+Mathf.Clamp(yawError,-Read(__instance,"traverseRate")*Time.fixedDeltaTime,Read(__instance,"traverseRate")*Time.fixedDeltaTime);
   float yawLimit=Read(__instance,"traverseRange");if(yawLimit<360)yaw=Mathf.Clamp(yaw,-yawLimit,yawLimit);
   Traverse.SetValue(__instance,yaw);c.yaw.localEulerAngles=new Vector3(0,yaw,0);
   // Recompute after traversal, preserving native angular speeds and stops.
   aim=c.BeamAimPoint(target)-c.muzzle.position;
   float pitchError=Signed(-Vector3.Dot(aim,c.elevation.up),Vector3.Dot(aim,c.elevation.forward));
   float pitch=(float)Elevation.GetValue(__instance)+Mathf.Clamp(pitchError,-Read(__instance,"elevationRate")*Time.fixedDeltaTime,Read(__instance,"elevationRate")*Time.fixedDeltaTime);
   pitch=Mathf.Clamp(pitch,-Read(__instance,"maxElevation"),-Read(__instance,"minElevation"));Elevation.SetValue(__instance,pitch);c.elevation.localEulerAngles=new Vector3(pitch,0,0);
   Set(__instance,"traverseError",yawError);Set(__instance,"elevationError",pitchError);
   __result=Mathf.Abs(yawError)+Mathf.Abs(pitchError)<.001f;Set(__instance,"onTarget",__result);c.laser.Safety=!__result;return false;
  }
 }
}
