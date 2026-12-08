using BepInEx;
using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;
namespace Japensou.NuclearOption.Nl98 {
    [BepInPlugin("br.japensou.nuclearoption.afv8nl98","AFV8 MLRADS","0.2.5")]
    [BepInDependency("com.nikkorap.blueprinter",BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Afv8Nl98Plugin:BaseUnityPlugin {
        Harmony harmony;
        static readonly Dictionary<Turret,Nl98Launcher> main=new Dictionary<Turret,Nl98Launcher>();
        static readonly Dictionary<Turret,IrmSelfDefenseLauncher> defenses=new Dictionary<Turret,IrmSelfDefenseLauncher>();
        static readonly System.Reflection.FieldInfo OnTarget=AccessTools.Field(typeof(Turret),"onTarget");
        internal static void Bind(Turret turret,Nl98Launcher launcher){if(turret)main[turret]=launcher;}
        internal static void Bind(Turret turret,IrmSelfDefenseLauncher launcher){if(turret)defenses[turret]=launcher;}
        internal static void Unbind(Turret turret,Nl98Launcher launcher){if(!ReferenceEquals(turret,null)&&main.TryGetValue(turret,out var old)&&ReferenceEquals(old,launcher))main.Remove(turret);}
        internal static void Unbind(Turret turret,IrmSelfDefenseLauncher launcher){if(!ReferenceEquals(turret,null)&&defenses.TryGetValue(turret,out var old)&&ReferenceEquals(old,launcher))defenses.Remove(turret);}
        void Awake(){
            harmony=new Harmony("br.japensou.nuclearoption.afv8nl98");
            harmony.Patch(AccessTools.Method(typeof(Turret),"AimTurret",new[]{typeof(WeaponStation)}),prefix:new HarmonyMethod(typeof(Afv8Nl98Plugin),nameof(AimPrefix)));
            Logger.LogInfo("AFV8 NL98 automatic launch attitude ready; content supplied by Blueprinter.");
        }
        static bool AimPrefix(Turret __instance,ref bool __result){
            defenses.TryGetValue(__instance,out var defense);
            if(defense && defense.defenseTurret==__instance){
                __result=defense.PreparedFor(__instance.GetTarget());OnTarget.SetValue(__instance,__result);return false;
            }
            if(!main.TryGetValue(__instance,out var launcher)||!launcher||!launcher.gameObject.activeInHierarchy)return true;
            __result=launcher.PreparedFor(__instance.GetTarget());OnTarget.SetValue(__instance,__result);return false;
        }
        void OnDestroy(){if(harmony!=null)harmony.UnpatchSelf();main.Clear();defenses.Clear();}
    }
    internal static class Nl98Pose {
        internal static bool Same(Quaternion a,Quaternion b){float x=a.x-b.x,y=a.y-b.y,z=a.z-b.z,w=a.w-b.w;float d=x*x+y*y+z*z+w*w;x=a.x+b.x;y=a.y+b.y;z=a.z+b.z;w=a.w+b.w;return Mathf.Min(d,x*x+y*y+z*z+w*w)<1e-12f;}
        internal static void Local(Transform t,Quaternion q){if(!Same(t.localRotation,q))t.localRotation=q;}
        internal static void World(Transform t,Quaternion q){if(!Same(t.rotation,q))t.rotation=q;}
    }
}
