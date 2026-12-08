using System;
using System.Linq;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using Mirage;
using NuclearOption.SavedMission;
using UnityEngine;
namespace Japensou.NuclearOption.Glcm75 {
 [BepInPlugin("br.japensou.nuclearoption.afv8glcm75","AFV8 GLCM-225 Ground AI","0.3.7")]
 [BepInDependency("com.nikkorap.blueprinter")]
 public sealed class Glcm75Plugin:BaseUnityPlugin {
  public const string MissileDisplayName="GLCM-225";
  public const string Key="afv8_glcm75",MountKey="kar_afv8_glcm75_mount",MissileKey="kar_afv8_glcm75_missile";
  static Glcm75Plugin instance;Harmony harmony;
  static readonly Dictionary<Turret,Glcm75AiLauncher> bindings=new Dictionary<Turret,Glcm75AiLauncher>();
  static readonly Dictionary<Missile,Glcm75Ejection> guides=new Dictionary<Missile,Glcm75Ejection>();
  static readonly System.Reflection.FieldInfo OnTarget=AccessTools.Field(typeof(Turret),"onTarget");
  internal static void Bind(Turret turret,Glcm75AiLauncher launcher){if(turret)bindings[turret]=launcher;}
  internal static void Unbind(Turret turret,Glcm75AiLauncher launcher){if(!ReferenceEquals(turret,null)&&bindings.TryGetValue(turret,out var old)&&ReferenceEquals(old,launcher))bindings.Remove(turret);}
  internal static void AddGuide(Missile missile,Glcm75Ejection guide){if(missile)guides[missile]=guide;}
  internal static void RemoveGuide(Missile missile,Glcm75Ejection guide){if(!ReferenceEquals(missile,null)&&guides.TryGetValue(missile,out var old)&&ReferenceEquals(old,guide))guides.Remove(missile);}
  void Awake(){instance=this;harmony=new Harmony("br.japensou.nuclearoption.afv8glcm75");var loader=AccessTools.TypeByName("Blueprinter.Ops.EncyclopediaLoader");harmony.Patch(AccessTools.Method(loader,"Load"),postfix:new HarmonyMethod(typeof(Glcm75Plugin),nameof(Loaded)){priority=Priority.Last});harmony.Patch(AccessTools.Method(typeof(Missile),"FixedUpdate"),prefix:new HarmonyMethod(typeof(Glcm75Plugin),nameof(MissileStep)));harmony.Patch(AccessTools.Method(typeof(Spawner),"SpawnMissile",new[]{typeof(MissileDefinition),typeof(Vector3),typeof(Quaternion),typeof(Vector3),typeof(Unit),typeof(Unit)}),postfix:new HarmonyMethod(typeof(Glcm75Plugin),nameof(Spawned)));
   harmony.Patch(AccessTools.Method(typeof(OpticalSeekerCruiseMissile),"Initialize"),postfix:new HarmonyMethod(typeof(Glcm75FlightProfile),nameof(Glcm75FlightProfile.Initialized)));
   harmony.Patch(AccessTools.Method(typeof(OpticalSeekerCruiseMissile),"TerrainWaypoint"),prefix:new HarmonyMethod(typeof(Glcm75FlightProfile),nameof(Glcm75FlightProfile.RefreshTerrain)),transpiler:new HarmonyMethod(typeof(Glcm75FlightProfile),nameof(Glcm75FlightProfile.TerrainInstructions)));
   harmony.Patch(AccessTools.Method(typeof(Turret),"AimTurret",new[]{typeof(Vector3)}),prefix:new HarmonyMethod(typeof(Glcm75Plugin),nameof(AimVector)));
   harmony.Patch(AccessTools.Method(typeof(Turret),"AimTurret",new[]{typeof(WeaponStation)}),prefix:new HarmonyMethod(typeof(Glcm75Plugin),nameof(AimStation)));
  }
  static bool AimVector(Turret __instance){return !bindings.TryGetValue(__instance,out var l)||!l||!l.Busy;}
  static bool AimStation(Turret __instance,ref bool __result){if(!bindings.TryGetValue(__instance,out var l)||!l)return true;__result=l.PreparedFor(__instance.GetTarget());OnTarget.SetValue(__instance,__result);return false;}
  static bool MissileStep(Missile __instance){if(!__instance.definition || __instance.definition.jsonKey!=MissileKey)return true;return !guides.TryGetValue(__instance,out var guide)||!guide||!guide.Guide();}
  static void Spawned(Missile __result,Unit owner){if(!__result || !owner)return;var guide=__result.GetComponent<Glcm75Ejection>();var launcher=owner.GetComponentInChildren<Glcm75AiLauncher>();if(guide && launcher){guide.Configure(owner,launcher.assembly.launchPoints[launcher.CurrentShot]);launcher.ActiveEjection=guide;}}
  static void Loaded(Encyclopedia __0){try{Register(__0);}catch(Exception e){instance.Logger.LogError("GLCM75 registration failed: "+e);}}
  public static VehicleDefinition Register(Encyclopedia e){
   if(Encyclopedia.Lookup.TryGetValue(Key,out var existing))return (VehicleDefinition)existing;
   var donor=e.vehicles.Single(d=>d.jsonKey=="AFV8_APC");var mount=e.weaponMounts.Single(m=>m.jsonKey==MountKey);var glcm75=(MissileDefinition)Encyclopedia.Lookup["CruiseMissile1"];
   var holder=new GameObject("AFV8 GLCM-75 private templates");holder.SetActive(false);DontDestroyOnLoad(holder);
   var missile=Instantiate(glcm75);missile.name=missile.jsonKey=MissileKey;var missilePrefab=Instantiate(glcm75.unitPrefab,holder.transform,false);missilePrefab.name=MissileKey;var nativeMissile=missilePrefab.GetComponent<Missile>();var info=Instantiate(nativeMissile.GetWeaponInfo());info.name="GLCM75 private GLCM-75 info";info.weaponName=info.shortName=MissileDisplayName;missile.unitName=MissileDisplayName;info.useWeaponDoors=false;info.weaponPrefab=missilePrefab;
   AccessTools.Field(typeof(Missile),"info").SetValue(nativeMissile,info);((Unit)nativeMissile).definition=missile;missile.unitPrefab=missilePrefab;missilePrefab.AddComponent<Glcm75Ejection>();missilePrefab.GetComponent<NetworkIdentity>().PrefabHash=0x6A08C752;
   foreach(var renderer in missilePrefab.GetComponentsInChildren<MeshRenderer>(true))renderer.enabled=false;
   foreach(var filter in missilePrefab.GetComponentsInChildren<MeshFilter>(true))filter.sharedMesh=null;
   var visualTemplate=mount.prefab.GetComponent<Glcm75Assembly>().previewPrefab;
   if(!visualTemplate || !visualTemplate.GetComponent<Glcm75Visual>())throw new InvalidOperationException("Own GLCM75 visual content missing");
   Glcm75Visual.FinishExhaust(visualTemplate);
   Glcm75BodyPaint.Apply(visualTemplate);
   var ownVisual=Instantiate(visualTemplate,missilePrefab.transform,false);ownVisual.name="GLCM75 own visual";
   Glcm75GameplayProfile.Apply(nativeMissile,missile,info,ownVisual.GetComponent<Glcm75Visual>());
   Glcm75FlightProfile.Apply(nativeMissile);
   RegisterDefinition(e,missile);e.missiles.Add(missile);
   mount.mountName="AFV8 launcher - 8 GLCM-225";mount.info=info;mount.ammo=8;mount.mass=mount.emptyMass+8*info.massPerRound;mount.GearSafety=false;mount.GroundSafety=false;
   var assembly=mount.prefab.GetComponent<Glcm75Assembly>();var launcher=mount.prefab.GetComponentInChildren<Glcm75AiLauncher>(true);launcher.info=info;launcher.missile=missile;
   var ws=(WeaponStation[])AccessTools.Field(typeof(Turret),"weaponStations").GetValue(assembly.yaw.GetComponent<Turret>());ws[0].WeaponInfo=info;AccessTools.Field(typeof(Turret),"criticalParts").SetValue(assembly.yaw.GetComponent<Turret>(),new[]{launcher.structuralPart});
   var prefab=Instantiate(donor.unitPrefab,holder.transform,false);prefab.name=Key;var ground=prefab.GetComponent<GroundVehicle>();
   if(!ground || prefab.GetComponent<Aircraft>())throw new InvalidOperationException("Native ground donor invalid");
   foreach(var t in prefab.GetComponentsInChildren<Turret>(true))DestroyImmediate(t.gameObject);
   // Native axles are nested in the APC upfit. Preserve the actual objects and
   // serialized wheel references before removing only the obsolete cabin.
   var wheels=(GameObject[])AccessTools.Field(typeof(GroundVehicle),"wheels").GetValue(ground);
   if(wheels==null || wheels.Length!=4 || wheels.Any(w=>!w))throw new InvalidOperationException("Native AFV8 wheel contract changed");
   foreach(var wheel in wheels)wheel.transform.SetParent(prefab.transform,true);
   var upfit=prefab.transform.Find("AFV8_APCUpfit");if(upfit)DestroyImmediate(upfit.gameObject);
   if(wheels.Any(w=>!w || !w.GetComponentInChildren<MeshRenderer>(true)))throw new InvalidOperationException("Native wheels lost during cabin removal");
   // Removing the old cabin also removes some smoke emitters. Repair only this
   // clone's serialized particle list before its native Start callback runs.
   foreach(var setter in prefab.GetComponentsInChildren<SetGlobalParticles>(true)){
    var field=AccessTools.Field(typeof(SetGlobalParticles),"systems");var systems=(List<ParticleSystem>)field.GetValue(setter);field.SetValue(setter,systems.Where(ps=>ps).ToList());
   }
   prefab.GetComponent<MeshFilter>().sharedMesh=assembly.chassisMesh;prefab.GetComponent<MeshRenderer>().sharedMaterials=assembly.chassisMaterials;
   var module=Instantiate(mount.prefab,prefab.transform,false);module.name="GLCM75 native AI launcher";
   foreach(var part in module.GetComponentsInChildren<UnitPart>(true))part.parentUnit=ground;
   foreach(var w in module.GetComponentsInChildren<Weapon>(true))w.attachedUnit=ground;
   foreach(var t in module.GetComponentsInChildren<Turret>(true))AccessTools.Field(typeof(Turret),"attachedUnit").SetValue(t,ground);
   var def=Instantiate(donor);def.name=def.jsonKey=Key;def.unitName="AFV8 GLCM-225";def.code="GLCM225";def.description="AI-controlled ground vehicle. Eight GLCM-225 cruise missiles, native navigation and fire-support targeting.";def.roleIdentity=missile.roleIdentity;def.vehicleType=e.vehicles.Single(x=>x.jsonKey=="Truck2-MLRS").vehicleType;def.unitPrefab=prefab;ground.definition=def;ground.unitName=def.unitName;prefab.GetComponent<NetworkIdentity>().PrefabHash=0x6A08C753;
   RegisterDefinition(e,def);e.vehicles.Add(def);prefab.SetActive(true);
   instance.Logger.LogInfo("GLCM75_GROUND_AI_REGISTERED key="+Key+" donor=AFV8_APC rounds=8; native vehicle/pathfinding/turret; no KAR control");return def;
  }
  static void RegisterDefinition(Encyclopedia e,UnitDefinition d){Encyclopedia.Lookup.Add(d.jsonKey,d);((INetworkDefinition)d).LookupIndex=e.IndexLookup.Count;e.IndexLookup.Add(d);}
  void OnDestroy(){harmony?.UnpatchSelf();bindings.Clear();guides.Clear();}
 }
}

