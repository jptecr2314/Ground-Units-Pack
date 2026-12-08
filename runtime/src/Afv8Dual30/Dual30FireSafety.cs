using System;using System.Collections.Generic;using System.Reflection;using System.Reflection.Emit;using HarmonyLib;using UnityEngine;
namespace Japensou.NuclearOption.Dual30 {
 public static class Dual30FireSafety {
  static readonly MethodInfo NativeLinecast=AccessTools.Method(typeof(Physics),"Linecast",new[]{typeof(Vector3),typeof(Vector3),typeof(RaycastHit).MakeByRefType(),typeof(int)});
  [ThreadStatic]static RaycastHit[] hits;
  delegate bool PriorTrace(Vector3 start,Vector3 end,out RaycastHit hit,int mask,Turret turret);
  static PriorTrace prior;
  sealed class Binding { public Unit owner; public Transform root,muzzle; }
  // Only live GMC turrets enter this map. Foreign turrets take the native/prior
  // path without reflection, hierarchy traversal, or a negative-result cache.
  static readonly Dictionary<Turret,Binding> bindings=new Dictionary<Turret,Binding>();
  public static void Bind(Turret turret,Unit owner,Transform muzzle){if(turret&&owner&&muzzle)bindings[turret]=new Binding{owner=owner,root=owner.transform,muzzle=muzzle};}
  public static void Unbind(Turret turret){if(!ReferenceEquals(turret,null))bindings.Remove(turret);}
  public static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> source){
   var codes=new List<CodeInstruction>(source);int count=0;prior=null;
   var compatible=codes.Find(c=>c.operand is MethodInfo m&&(m.DeclaringType?.FullName=="Japensou.NuclearOption.Spg127.Spg127FireSafety"||m.DeclaringType?.FullName=="Japensou.NuclearOption.Gmc.GmcFireSafety")&&m.Name=="Trace");
   if(compatible!=null){var method=(MethodInfo)compatible.operand;prior=(PriorTrace)Delegate.CreateDelegate(typeof(PriorTrace),method);compatible.operand=AccessTools.Method(typeof(Dual30FireSafety),nameof(Trace));return codes;}
   foreach(var c in codes)if(c.Calls(NativeLinecast))count++;
   if(count!=1)throw new InvalidOperationException("GMC: unsupported Turret.FixedUpdate obstruction check; expected one Linecast, found "+count);
   var result=new List<CodeInstruction>();foreach(var c in codes){if(c.Calls(NativeLinecast)){var owner=new CodeInstruction(OpCodes.Ldarg_0);owner.labels.AddRange(c.labels);owner.blocks.AddRange(c.blocks);c.labels.Clear();c.blocks.Clear();result.Add(owner);result.Add(new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Dual30FireSafety),nameof(Trace))));}else result.Add(c);}return result;
  }
  public static bool Trace(Vector3 start,Vector3 end,out RaycastHit hit,int mask,Turret turret){
   if(ReferenceEquals(turret,null)||!bindings.TryGetValue(turret,out var binding)||!binding.owner||!binding.muzzle)
    return prior!=null?prior(start,end,out hit,mask,turret):Physics.Linecast(start,end,out hit,mask);
   var root=binding.root;var muzzle=binding.muzzle;
   float length=(end-start).magnitude;start=muzzle.position;var direction=muzzle.forward;
   if(hits==null)hits=new RaycastHit[64];int count=Physics.RaycastNonAlloc(start,direction,hits,length,mask,QueryTriggerInteraction.UseGlobal);
   var candidates=hits;if(count==hits.Length){candidates=Physics.RaycastAll(start,direction,length,mask,QueryTriggerInteraction.UseGlobal);count=candidates.Length;}
   hit=default(RaycastHit);float nearest=float.PositiveInfinity;
   for(int i=0;i<count;i++){var candidate=candidates[i];if(!candidate.collider||candidate.collider.transform.IsChildOf(root)||candidate.distance>=nearest)continue;hit=candidate;nearest=candidate.distance;}
   bool blocked=nearest<float.PositiveInfinity;return blocked;
  }

 }
}
