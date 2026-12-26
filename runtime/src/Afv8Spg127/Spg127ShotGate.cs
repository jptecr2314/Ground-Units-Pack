using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace JpT.Mods.NuclearOption.Spg127 {
 // Gun.Fire only arms a trigger. The final authority belongs at the emission
 // loop, before dequeue, effects, replication and the native ammo decrement.
 public static class Spg127ShotGate {
  static readonly FieldInfo Station=RequiredField(typeof(Weapon),"weaponStation",typeof(WeaponStation));
  static readonly FieldInfo Queued=RequiredField(typeof(Gun),"queuedBullets",typeof(float));
  static readonly FieldInfo TriggerTicks=RequiredField(typeof(Gun),"ticksSinceTriggerPull",typeof(int));
  static readonly FieldInfo Loaded=RequiredField(typeof(Gun),"bulletsLoaded",typeof(int));
  static readonly FieldInfo Ammo=RequiredField(typeof(Weapon),"ammo",typeof(int));
  static readonly FieldInfo Interval=RequiredField(typeof(Gun),"fireInterval",typeof(float));
  static readonly MethodInfo Spawn=AccessTools.DeclaredMethod(typeof(Gun),"SpawnBullet",new[]{typeof(float)});
  static readonly MethodInfo Updated=AccessTools.Method(typeof(WeaponStation),"Updated",Type.EmptyTypes);

  static FieldInfo RequiredField(Type type,string name,Type expected){
   var field=AccessTools.Field(type,name);
   if(field==null||field.IsStatic||field.FieldType!=expected)throw new InvalidOperationException("SPG127 shot gate: unsupported field "+type.Name+"."+name);
   return field;
  }
  static bool VoidInstance(MethodInfo method,params Type[] parameters){
   if(method==null||method.IsStatic||method.ReturnType!=typeof(void))return false;
   var actual=method.GetParameters();if(actual.Length!=parameters.Length)return false;
   for(int i=0;i<actual.Length;i++)if(actual[i].ParameterType!=parameters[i])return false;
   return true;
  }
  public static void Install(Harmony harmony){
   if(harmony==null)throw new ArgumentNullException(nameof(harmony));
   var fixedUpdate=AccessTools.DeclaredMethod(typeof(Gun),"FixedUpdate",Type.EmptyTypes);
   var fire=AccessTools.DeclaredMethod(typeof(Gun),"Fire",new[]{typeof(Unit),typeof(Unit),typeof(UnityEngine.Vector3),typeof(WeaponStation),typeof(GlobalPosition)});
   if(!VoidInstance(fixedUpdate)||!VoidInstance(Spawn,typeof(float))||!VoidInstance(Updated)||!VoidInstance(fire,typeof(Unit),typeof(Unit),typeof(UnityEngine.Vector3),typeof(WeaponStation),typeof(GlobalPosition)))
    throw new InvalidOperationException("SPG127 shot gate: unsupported Gun/WeaponStation signatures; no gate installed.");
   var transpiler=AccessTools.Method(typeof(Spg127ShotGate),nameof(Transpile));
   var prefix=AccessTools.Method(typeof(Spg127ShotGate),nameof(FirePrefix));
   try{
    harmony.Patch(fixedUpdate,transpiler:new HarmonyMethod(transpiler));
    harmony.Patch(fire,prefix:new HarmonyMethod(prefix));
    Spg127TriggerIntent.Install(harmony);
   }catch{
    // Remove only these two patches, preserving the owner's other patches.
    harmony.Unpatch(fixedUpdate,transpiler);harmony.Unpatch(fire,prefix);throw;
   }
   Spg127Plugin.Log?.LogInfo("SPG127 shot gate: local exact-gun trigger and per-emission guards installed; remote presentation and other guns retained.");
  }

  static Spg127Mechanisms ScopedLocal(Gun gun){
   if(!gun||!Spg127Ballistics.Own(gun.attachedUnit)||!gun.attachedUnit.LocalSim)return null;
   var mechanism=gun.attachedUnit.GetComponent<Spg127Mechanisms>();
   return mechanism&&mechanism.gun==gun?mechanism:null;
  }
  static void Cancel(Gun gun){
   Spg127TriggerIntent.Cancel(gun);
   Queued.SetValue(gun,0f);TriggerTicks.SetValue(gun,2);
   // CanCommitShot owns cancellation of the solution/intent on false. Never
   // clear Safety: native aiming and other mods may have raised that veto.
  }
  public static bool FirePrefix(Gun __instance,WeaponStation __3){
   var mechanism=ScopedLocal(__instance);if(!mechanism)return true;
   if(PlayerFire.Control(__instance.attachedUnit,__3))return true;
   if(mechanism.CanCommitShot(__3)&&__3!=null)return true;
   Cancel(__instance);return false;
  }
  static readonly FieldInfo Sources=AccessTools.Field(typeof(Gun),"sources");
  static readonly FieldInfo Samples=AccessTools.Field(typeof(Gun),"fireSounds");
  static readonly FieldInfo StartSample=AccessTools.Field(typeof(Gun),"fireStart");
  // A second AudioSource selects sustained fire in Gun.ShotSound. The
  // single-shot 127 has no loop. Keep its original report on the native
  // one-shot path rather than dereferencing the empty loop after spawning.
  static void EnsureSingleShotAudio(Gun gun){
   var channels=Sources?.GetValue(gun) as UnityEngine.AudioSource[];
   if(channels==null || channels.Length<2 || !channels[0] || (channels[1] && channels[1].clip))return;
   var clips=Samples?.GetValue(gun) as UnityEngine.AudioClip[];
   if(clips==null || clips.Length==0 || !clips[0]){
    var start=StartSample?.GetValue(gun) as UnityEngine.AudioClip;
    if(!start || Samples==null)return;
    Samples.SetValue(gun,new[]{start});
   }
   Sources.SetValue(gun,new[]{channels[0]});
  }
  public static bool BeforeEmission(Gun gun){
   var mechanism=ScopedLocal(gun);if(!mechanism)return true;
   EnsureSingleShotAudio(gun);
   var station=Station.GetValue(gun)as WeaponStation;
   // Gun.Fire already checked Safety. PV reasserts it after a single click before FixedUpdate.
   if(PlayerFire.Control(gun.attachedUnit,station))return gun.IsAttached() && gun.ammo>0;
   if(!mechanism.CanCommitShot(station)||station==null){Cancel(gun);return false;}
   Spg127TriggerIntent.Cancel(gun);mechanism.OnShotCommitted();return true;
  }

  static bool Field(CodeInstruction code,OpCode opcode,FieldInfo field)=>code.opcode==opcode&&Equals(code.operand,field);
  static bool Op(CodeInstruction code,OpCode opcode)=>code.opcode==opcode;
  static bool One(CodeInstruction code)=>code.opcode==OpCodes.Ldc_R4&&Equals(code.operand,1f);
  static bool Bge(CodeInstruction code)=>code.opcode==OpCodes.Bge||code.opcode==OpCodes.Bge_S;
  static CodeInstruction Copy(CodeInstruction code){var copy=new CodeInstruction(code.opcode,code.operand);copy.labels.AddRange(code.labels);copy.blocks.AddRange(code.blocks);return copy;}
  static InvalidOperationException Contract(string detail)=>new InvalidOperationException("SPG127 shot gate: unsupported Gun.FixedUpdate emission contract: "+detail);

  public static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions,ILGenerator generator){
   if(generator==null)throw new ArgumentNullException(nameof(generator));
   var codes=new List<CodeInstruction>();foreach(var code in instructions)codes.Add(Copy(code));
   int spawn=-1,count=0;
   for(int i=0;i<codes.Count;i++)if(codes[i].Calls(Spawn)){spawn=i;count++;}
   if(count!=1)throw Contract("expected one SpawnBullet call, found "+count);
   int start=spawn-12,end=spawn+24;
   if(start<0||end+2>=codes.Count)throw Contract("truncated loop");
   // Match the entire native loop including both ammo decrements. The exit
   // is before the native emitted-count/lastFired block, not before reload.
   bool match=Op(codes[start],OpCodes.Ldarg_0)&&Op(codes[start+1],OpCodes.Ldarg_0)&&Field(codes[start+2],OpCodes.Ldfld,Queued)&&One(codes[start+3])&&Op(codes[start+4],OpCodes.Sub)&&Field(codes[start+5],OpCodes.Stfld,Queued)
    &&Op(codes[start+6],OpCodes.Ldarg_0)&&Op(codes[start+7],OpCodes.Ldarg_0)&&Field(codes[start+8],OpCodes.Ldfld,Queued)&&Op(codes[start+9],OpCodes.Ldarg_0)&&Field(codes[start+10],OpCodes.Ldfld,Interval)&&Op(codes[start+11],OpCodes.Mul)
    &&Op(codes[spawn+1],OpCodes.Ldloc_0)&&Op(codes[spawn+2],OpCodes.Ldc_I4_1)&&Op(codes[spawn+3],OpCodes.Add)&&Op(codes[spawn+4],OpCodes.Stloc_0)
    &&Op(codes[spawn+5],OpCodes.Ldarg_0)&&Op(codes[spawn+6],OpCodes.Ldarg_0)&&Field(codes[spawn+7],OpCodes.Ldfld,Ammo)&&Op(codes[spawn+8],OpCodes.Ldc_I4_1)&&Op(codes[spawn+9],OpCodes.Sub)&&Field(codes[spawn+10],OpCodes.Stfld,Ammo)
    &&Op(codes[spawn+11],OpCodes.Ldarg_0)&&Op(codes[spawn+12],OpCodes.Ldarg_0)&&Field(codes[spawn+13],OpCodes.Ldfld,Loaded)&&Op(codes[spawn+14],OpCodes.Ldc_I4_1)&&Op(codes[spawn+15],OpCodes.Sub)&&Field(codes[spawn+16],OpCodes.Stfld,Loaded)
    &&Op(codes[spawn+17],OpCodes.Ldarg_0)&&Field(codes[spawn+18],OpCodes.Ldfld,Station)&&codes[spawn+19].Calls(Updated)
    &&Op(codes[spawn+20],OpCodes.Ldarg_0)&&Field(codes[spawn+21],OpCodes.Ldfld,Queued)&&One(codes[spawn+22])&&Bge(codes[spawn+23])
    &&Op(codes[end],OpCodes.Ldloc_0)&&Op(codes[end+1],OpCodes.Ldc_I4_0)&&(codes[end+2].opcode==OpCodes.Ble||codes[end+2].opcode==OpCodes.Ble_S);
   if(!match)throw Contract("dequeue/ammo/loop-tail shape changed");
   if(!(codes[spawn+23].operand is Label loop)||!codes[start].labels.Contains(loop))throw Contract("back edge does not enter before dequeue");
   for(int i=start;i<=end;i++)if(codes[i].blocks.Count!=0)throw Contract("exception boundary at emission loop; requires review");
   // A foreign branch into the body could bypass the gate. The only native
   // entries inside this range are the loop start and the condition head.
   var unsafeEntries=new HashSet<Label>();
   for(int i=start+1;i<end;i++)if(i!=spawn+20)foreach(var label in codes[i].labels)unsafeEntries.Add(label);
   foreach(var code in codes){
    if(code.operand is Label target&&unsafeEntries.Contains(target))throw Contract("branch enters emission body after guard");
    if(code.operand is Label[] targets)foreach(var targetLabel in targets)if(unsafeEntries.Contains(targetLabel))throw Contract("switch enters emission body after guard");
   }
   var exit=generator.DefineLabel();codes[end].labels.Add(exit);
   var guard=new CodeInstruction(OpCodes.Ldarg_0);guard.labels.AddRange(codes[start].labels);guard.blocks.AddRange(codes[start].blocks);codes[start].labels.Clear();codes[start].blocks.Clear();
   codes.InsertRange(start,new[]{guard,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Spg127ShotGate),nameof(BeforeEmission))),new CodeInstruction(OpCodes.Brfalse,exit)});
   Spg127Plugin.Log?.LogInfo("SPG127 shot gate contract: one native emission loop validated; guard precedes dequeue/effects/ammo, exit preserves emitted count and housekeeping.");
   return codes;
  }
 }
}
