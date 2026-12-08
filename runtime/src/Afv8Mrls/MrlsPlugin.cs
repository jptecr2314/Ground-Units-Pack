using System;using System.Linq;using BepInEx;using HarmonyLib;using Mirage;using UnityEngine;
namespace Japensou.NuclearOption.Mrls {
 [BepInPlugin("br.japensou.nuclearoption.afv8mrls","AFV8 MLRS","0.1.5")]
 [BepInDependency("com.nikkorap.blueprinter")]
 public sealed class MrlsPlugin:BaseUnityPlugin {
  public const string Key="jp_afv8_mrls60",MountKey="jp_afv8_mrls60_mount";
  static MrlsPlugin instance;Harmony harmony;
  public static string RegistrationError{get;private set;}
  static readonly System.Collections.Generic.Dictionary<Turret,MrlsAiLauncher> bindings=new System.Collections.Generic.Dictionary<Turret,MrlsAiLauncher>();
  static readonly System.Collections.Generic.Dictionary<Missile,MrlsEjection> guides=new System.Collections.Generic.Dictionary<Missile,MrlsEjection>();
  static readonly System.Reflection.FieldInfo OnTarget=AccessTools.Field(typeof(Turret),"onTarget");
  public static void Bind(Turret t,MrlsAiLauncher w){if(t&&w)bindings[t]=w;}
  public static void Unbind(Turret t,MrlsAiLauncher w){if(!ReferenceEquals(t,null)&&bindings.TryGetValue(t,out var current)&&ReferenceEquals(current,w))bindings.Remove(t);}
  public static void AddGuide(Missile m,MrlsEjection g){if(m&&g)guides[m]=g;}
  public static void RemoveGuide(Missile m,MrlsEjection g){if(!ReferenceEquals(m,null)&&guides.TryGetValue(m,out var current)&&ReferenceEquals(current,g))guides.Remove(m);}
  public static bool SurfaceEligible(Unit u){return MlrsFireSafety.LandTarget(u);}
  void Awake(){instance=this;harmony=new Harmony("br.japensou.nuclearoption.afv8mrls");GroundLaunchStop.Install(harmony);harmony.Patch(AccessTools.Method(typeof(Turret),"AssessTargetPriority"),prefix:new HarmonyMethod(typeof(MrlsPlugin),nameof(Assess)));
   harmony.Patch(AccessTools.Method(AccessTools.TypeByName("Blueprinter.Ops.EncyclopediaLoader"),"Load"),postfix:new HarmonyMethod(typeof(MrlsPlugin),nameof(Loaded)){priority=Priority.Last});
   harmony.Patch(AccessTools.Method(typeof(Turret),"AimTurret",new[]{typeof(Vector3)}),prefix:new HarmonyMethod(typeof(MrlsPlugin),nameof(AimVector)));
   harmony.Patch(AccessTools.Method(typeof(Turret),"AimTurret",new[]{typeof(WeaponStation)}),prefix:new HarmonyMethod(typeof(MrlsPlugin),nameof(AimStation)));
   harmony.Patch(AccessTools.Method(typeof(Missile),"FixedUpdate"),prefix:new HarmonyMethod(typeof(MrlsPlugin),nameof(MissileStep)));
   harmony.Patch(AccessTools.Method(typeof(Spawner),"SpawnMissile",new[]{typeof(MissileDefinition),typeof(Vector3),typeof(Quaternion),typeof(Vector3),typeof(Unit),typeof(Unit)}),postfix:new HarmonyMethod(typeof(MrlsPlugin),nameof(Spawned)));
  }
  static bool Assess(Turret __instance,Unit __0){return !bindings.TryGetValue(__instance,out var w)||!w||w.CanConsider(__0);}
  static bool AimVector(Turret __instance){return !bindings.TryGetValue(__instance,out var w)||!w||!w.Busy;}
  static bool AimStation(Turret __instance,ref bool __result){if(!bindings.TryGetValue(__instance,out var w)||!w)return true;__result=w.PreparedFor(__instance.GetTarget());OnTarget.SetValue(__instance,__result);return false;}
  static bool MissileStep(Missile __instance){if(!__instance.definition||__instance.definition.jsonKey!=Igr18Definition.Key)return true;return !guides.TryGetValue(__instance,out var g)||!g||!g.Guide();}
  static void Spawned(Missile __result,Unit owner){if(!__result||!owner||__result.definition.jsonKey!=Igr18Definition.Key)return;var w=owner.GetComponentInChildren<MrlsAiLauncher>();if(!w)return;var g=__result.GetComponent<MrlsEjection>();g.Configure(owner,w.assembly.launchPoints[w.CurrentShot],w.GuideTravel,w.CurrentShot,w.CurrentRound,w.ShotOrdinal);w.ActiveEjection=g;}
  static void Loaded(Encyclopedia __0){try{Register(__0);}catch(Exception e){RegistrationError=e.ToString();instance.Logger.LogError("MRLS_REGISTRATION_FAILED "+e);}}
  public static VehicleDefinition Register(Encyclopedia e){
   if(Encyclopedia.Lookup.TryGetValue(Key,out var found))return (VehicleDefinition)found;
   var donor=e.vehicles.Single(d=>d.jsonKey=="AFV8_APC");var mount=e.weaponMounts.Single(m=>m.jsonKey==MountKey);var assembly=mount.prefab.GetComponent<MrlsAssembly>();
   if(!assembly||assembly.hatches.Length!=60||assembly.launchPoints.Length!=60)throw new InvalidOperationException("60-cell content contract missing");
   var holder=new GameObject("MRLS private templates");holder.SetActive(false);DontDestroyOnLoad(holder);
   var rocket=Igr18Definition.Create(e,holder.transform);var missile=rocket.unitPrefab.GetComponent<Missile>();var info=missile.GetWeaponInfo();rocket.unitPrefab.AddComponent<MrlsEjection>();rocket.unitPrefab.GetComponent<NetworkIdentity>().PrefabHash=0x6A086018;
   info.overHorizon=true;var req=info.targetRequirements;req.lineOfSight=false;info.targetRequirements=req;
   Add(e,rocket);e.missiles.Add(rocket);
   var preview=new GameObject("IGR18 inert visual preview");preview.transform.SetParent(holder.transform,false);
   foreach(var renderer in rocket.unitPrefab.GetComponentsInChildren<MeshRenderer>(true)){
    var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;var v=new GameObject(renderer.name);v.transform.SetParent(preview.transform,false);v.transform.localPosition=rocket.unitPrefab.transform.InverseTransformPoint(renderer.transform.position);v.transform.localRotation=Quaternion.Inverse(rocket.unitPrefab.transform.rotation)*renderer.transform.rotation;v.transform.localScale=renderer.transform.lossyScale;v.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;v.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
   }
   assembly.previewPrefab=preview;mount.ammo=MrlsMagazine.Capacity;mount.mountName="AFV8 MLRS 120 IGR-18";
   var fixedPart=mount.prefab.AddComponent<UnitPart>();fixedPart.mass=500;Set(fixedPart,"hitPoints",100f);
   var part=assembly.pitch.gameObject.AddComponent<UnitPart>();part.mass=1500;Set(part,"hitPoints",100f);Set(part,"criticalPart",true);
   var nativeTurret=e.vehicles.Single(v=>v.jsonKey=="Truck2-MLRS").unitPrefab.GetComponentInChildren<Turret>(true);
   var createdTurret=assembly.yaw.gameObject.AddComponent<Turret>();JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(nativeTurret),createdTurret);
   Set(createdTurret,"targetDetectors",new System.Collections.Generic.List<TargetDetector>());Set(createdTurret,"aimSafetyWeapon",null);Set(createdTurret,"attachedUnit",null);Set(createdTurret,"elevationTransform",assembly.pitch);Set(createdTurret,"traverseRange",360f);Set(createdTurret,"minElevation",0f);Set(createdTurret,"maxElevation",75f);Set(createdTurret,"targetAssessmentInterval",1f);Set(createdTurret,"criticalParts",new[]{part});Set(createdTurret,"manual",false);Set(createdTurret,"onlyDefensive",false);Set(createdTurret,"firesWithoutAiming",true);
   var acquisition=AccessTools.Field(typeof(Turret),"targetAcquisitionMode");acquisition.SetValue(createdTurret,Enum.Parse(acquisition.FieldType,"fireSupport"));
   var w=assembly.pitch.gameObject.AddComponent<MrlsAiLauncher>();w.assembly=assembly;w.structuralPart=part;w.info=info;w.missile=rocket;w.ammo=MrlsMagazine.Capacity;var envelope=MrlsMagazine.VisualBounds(preview);w.visualCenter=envelope.center;
   if(envelope.size.x>.2f || envelope.size.y>.2f || envelope.size.z*2+4*MrlsMagazine.EndClearance>MrlsMagazine.TubeLength)throw new InvalidOperationException("Native IGR-18 geometry no longer fits tandem cells");
   float door=assembly.hatches[0].localPosition.z,origin=assembly.launchPoints[0].localPosition.z;
   w.frontOffset=door-envelope.extents.z-MrlsMagazine.EndClearance-origin;
   w.rearOffset=door-MrlsMagazine.TubeLength+envelope.extents.z+MrlsMagazine.EndClearance-origin;
   w.releaseOffset=door+envelope.extents.z+MrlsMagazine.ExitClearance-origin;
   Set(w,"fireInterval",1.2f);Set(w,"reloadTime",45f);Set(w,"ejectionVelocity",new Vector3(0,0,20));Set(w,"launchTransforms",assembly.launchPoints);Set(w,"maxAmmo",MrlsMagazine.Capacity);
   var weaponStation=JsonUtility.FromJson<WeaponStation>("{}");weaponStation.Weapons=new System.Collections.Generic.List<Weapon>{w};weaponStation.WeaponInfo=info;weaponStation.Ammo=weaponStation.FullAmmo=MrlsMagazine.Capacity;Set(createdTurret,"weaponStations",new[]{weaponStation});
   Set(createdTurret,"currentWeaponStation",weaponStation);
   var prefab=Instantiate(donor.unitPrefab,holder.transform,false);prefab.name=Key;var ground=prefab.GetComponent<GroundVehicle>();
   foreach(var t in prefab.GetComponentsInChildren<Turret>(true))DestroyImmediate(t.gameObject);
   var wheels=(GameObject[])AccessTools.Field(typeof(GroundVehicle),"wheels").GetValue(ground);if(wheels==null||wheels.Length!=4)throw new InvalidOperationException("Native wheel contract changed");
   foreach(var wheel in wheels)wheel.transform.SetParent(prefab.transform,true);var upfit=prefab.transform.Find("AFV8_APCUpfit");if(upfit)DestroyImmediate(upfit.gameObject);
   foreach(var setter in prefab.GetComponentsInChildren<SetGlobalParticles>(true)){var f=AccessTools.Field(typeof(SetGlobalParticles),"systems");f.SetValue(setter,((System.Collections.Generic.List<ParticleSystem>)f.GetValue(setter)).Where(p=>p).ToList());}
   prefab.GetComponent<MeshFilter>().sharedMesh=assembly.chassisMesh;prefab.GetComponent<MeshRenderer>().sharedMaterials=assembly.chassisMaterials;
   var module=Instantiate(mount.prefab,prefab.transform,false);module.name="MRLS 60-cell AI module";
   foreach(var modulePart in module.GetComponentsInChildren<UnitPart>(true))modulePart.parentUnit=ground;
   foreach(var weapon in module.GetComponentsInChildren<Weapon>(true))weapon.attachedUnit=ground;
   foreach(var t in module.GetComponentsInChildren<Turret>(true))AccessTools.Field(typeof(Turret),"attachedUnit").SetValue(t,ground);
   foreach(var col in module.GetComponentsInChildren<Collider>(true))col.gameObject.layer=prefab.layer;
   foreach(var p in prefab.GetComponentsInChildren<UnitPart>(true)){var visual=p.gameObject.AddComponent<MrlsDamageVisual>();visual.part=p;visual.targets=p.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.GetComponentInParent<UnitPart>()==p).Cast<Renderer>().ToArray();}
   BuildWreck(ground,holder.transform);
   var def=Instantiate(donor);def.name=def.jsonKey=Key;def.unitName=ground.unitName="AFV8 MLRS";def.code="MLRS";def.description="Sixty tandem IGR-18 cells, 120 rockets. Two alternating 60-cell firing rounds. Native ground AI and navigation; inertial guidance to launch coordinates, without laser or datalink updates.";def.roleIdentity=rocket.roleIdentity;def.vehicleType=e.vehicles.Single(v=>v.jsonKey=="Truck2-MLRS").vehicleType;def.unitPrefab=prefab;ground.definition=def;prefab.GetComponent<NetworkIdentity>().PrefabHash=0x6A086060;
   Add(e,def);e.vehicles.Add(def);prefab.SetActive(true);instance.Logger.LogInfo("MRLS120_REGISTERED: 120 IGR18 in 60 tandem cells, native ground AI, INS without laser/datalink");return def;
  }
  static void Add(Encyclopedia e,UnitDefinition d){Encyclopedia.Lookup.Add(d.jsonKey,d);((INetworkDefinition)d).LookupIndex=e.IndexLookup.Count;e.IndexLookup.Add(d);}
  static void Set(object obj,string field,object value){AccessTools.Field(obj.GetType(),field).SetValue(obj,value);}
  static void BuildWreck(GroundVehicle ground,Transform holder){
   var field=AccessTools.Field(typeof(Unit),"wreckage");if(field==null)field=AccessTools.Field(typeof(GroundVehicle),"wreckage");
   var source=(GameObject)field.GetValue(ground);if(!source)throw new InvalidOperationException("Native wreck missing");
   var wreck=Instantiate(source,holder,false);wreck.name="AFV8 MRLS wreck";
   foreach(var r in wreck.GetComponentsInChildren<Renderer>(true).Where(r=>!(r is ParticleSystemRenderer)))DestroyImmediate(r);
   foreach(var f in wreck.GetComponentsInChildren<MeshFilter>(true))DestroyImmediate(f);
   var materials=new System.Collections.Generic.Dictionary<Material,Material>();
   foreach(var r in ground.GetComponentsInChildren<MeshRenderer>(true)){
    var f=r.GetComponent<MeshFilter>();if(!f||!f.sharedMesh)continue;var node=new GameObject(r.name+" wreck visual");node.transform.SetParent(wreck.transform,false);node.transform.localPosition=ground.transform.InverseTransformPoint(r.transform.position);node.transform.localRotation=Quaternion.Inverse(ground.transform.rotation)*r.transform.rotation;node.transform.localScale=r.transform.lossyScale;node.AddComponent<MeshFilter>().sharedMesh=f.sharedMesh;
    node.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials.Select(m=>{if(!materials.TryGetValue(m,out var burned)){burned=new Material(m){name=m.name+" MRLS burned"};if(burned.HasProperty("_BaseColor"))burned.SetColor("_BaseColor",new Color(.19f,.17f,.15f,1));materials.Add(m,burned);}return burned;}).ToArray();
   }
   field.SetValue(ground,wreck);wreck.SetActive(true);
  }
  void OnDestroy(){GroundLaunchStop.Shutdown();harmony?.UnpatchSelf();bindings.Clear();guides.Clear();}
 }
}
