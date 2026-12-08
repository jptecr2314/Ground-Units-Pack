using System;using System.Linq;using BepInEx;using HarmonyLib;using Mirage;using UnityEngine;
using Object=UnityEngine.Object;
namespace Japensou.NuclearOption.Gmc {
 [BepInPlugin("br.japensou.nuclearoption.afv8gmc","AFV8 GMC","0.1.1")]
 [BepInDependency("com.nikkorap.blueprinter")]
 public sealed class GmcPlugin:BaseUnityPlugin {
  public const string Key="jp_afv8_gmc",MountKey="jp_afv8_gmc_mount";static GmcPlugin instance;Harmony harmony;
  public static string RegistrationError{get;private set;}
  void Awake(){instance=this;harmony=new Harmony("br.japensou.nuclearoption.afv8gmc");harmony.Patch(AccessTools.Method(typeof(Turret),"FixedUpdate"),transpiler:new HarmonyMethod(typeof(GmcFireSafety),nameof(GmcFireSafety.Transpile)){after=new[]{"br.japensou.nuclearoption.afv8spg127"}});harmony.Patch(AccessTools.Method(AccessTools.TypeByName("Blueprinter.Ops.EncyclopediaLoader"),"Load"),postfix:new HarmonyMethod(typeof(GmcPlugin),nameof(Loaded)){priority=Priority.Last});}
  static void Loaded(Encyclopedia __0){try{Register(__0);}catch(Exception e){RegistrationError=e.ToString();instance.Logger.LogError("GMC_REGISTRATION_FAILED "+e);}}
  public static VehicleDefinition Register(Encyclopedia e){
   if(Encyclopedia.Lookup.TryGetValue(Key,out var found))return(VehicleDefinition)found;
   var donor=e.vehicles.Single(d=>d.jsonKey=="AFV8_APC");var mbt=e.vehicles.Single(d=>d.jsonKey=="MBT");var ifv=e.vehicles.Single(d=>d.jsonKey=="AFV8_IFV");
   var mount=e.weaponMounts.Single(m=>m.jsonKey==MountKey);if(!mount.prefab.GetComponent<GmcAssembly>())throw new InvalidOperationException("GMC assembly missing");
   var holder=new GameObject("GMC inactive templates");holder.SetActive(false);DontDestroyOnLoad(holder);
   var prefab=Instantiate(donor.unitPrefab,holder.transform,false);prefab.name=Key;var ground=prefab.GetComponent<GroundVehicle>();
   foreach(var t in prefab.GetComponentsInChildren<Turret>(true))DestroyImmediate(t.gameObject);
   var wheels=(GameObject[])AccessTools.Field(typeof(GroundVehicle),"wheels").GetValue(ground);if(wheels==null||wheels.Length!=4)throw new InvalidOperationException("AFV8 wheel contract changed");foreach(var w in wheels)w.transform.SetParent(prefab.transform,true);
   var upfit=prefab.transform.Find("AFV8_APCUpfit");if(upfit)DestroyImmediate(upfit.gameObject);
   var module=Instantiate(mount.prefab,prefab.transform,false);module.name="GMC native gun assembly";var a=module.GetComponent<GmcAssembly>();
   prefab.GetComponent<MeshFilter>().sharedMesh=a.chassisMesh;prefab.GetComponent<MeshRenderer>().sharedMaterials=a.chassisMaterials;
   var native=mbt.unitPrefab.transform.Find("MBT_turret");var turretRoot=Instantiate(native.gameObject,module.transform,false);turretRoot.name="GMC Type12 native turret";var tform=turretRoot.transform;tform.localPosition=a.yaw.localPosition;tform.localRotation=a.yaw.localRotation;
   var mg=tform.Find("mgTurret");if(mg)DestroyImmediate(mg.gameObject);var ammunition=tform.Find("mbt_turretAmmo");if(ammunition)DestroyImmediate(ammunition.gameObject);
   foreach(var r in turretRoot.GetComponentsInChildren<MeshRenderer>(true))DestroyImmediate(r);foreach(var f in turretRoot.GetComponentsInChildren<MeshFilter>(true))DestroyImmediate(f);foreach(var c in turretRoot.GetComponentsInChildren<Collider>(true))DestroyImmediate(c);
   var oldYaw=a.yaw;a.pitch.SetParent(tform,true);foreach(Transform child in oldYaw.Cast<Transform>().ToArray())child.SetParent(tform,true);DestroyImmediate(oldYaw.gameObject);a.yaw=tform;
   var turret=turretRoot.GetComponent<Turret>();var gun=turretRoot.GetComponentInChildren<Gun>(true);gun.transform.SetParent(a.pitch,false);gun.transform.localPosition=Vector3.zero;gun.transform.localRotation=Quaternion.identity;
   // Native muzzle systems keep their own local orientation, moved to the model muzzle.
   var nativeMuzzle=((Transform[])Get(gun,"muzzles"))[0];Vector3 oldMuzzle=gun.transform.InverseTransformPoint(nativeMuzzle.position);
   var effects=(ParticleSystem[])Get(gun,"muzzleParticles");foreach(var ps in effects)if(ps){var delta=gun.transform.InverseTransformPoint(ps.transform.position)-oldMuzzle;ps.transform.SetParent(a.muzzle,false);ps.transform.localPosition=delta;}
   Set(gun,"muzzles",new[]{a.muzzle});Set(gun,"recoilTransform",a.recoil);Set(gun,"recoilTravel",.25f);Set(gun,"velocityInherit",prefab.GetComponent<Rigidbody>());gun.attachedUnit=ground;
   Set(turret,"elevationTransform",a.pitch);Set(turret,"attachedUnit",ground);Set(turret,"traverseRange",10000f);Set(turret,"minElevation",-7f);Set(turret,"maxElevation",18f);Set(turret,"criticalParts",new[]{turretRoot.GetComponent<UnitPart>()});
   var part=turretRoot.GetComponent<UnitPart>();var armor=ifv.unitPrefab.GetComponentInChildren<Turret>(true).GetComponent<UnitPart>();Set(part,"armorProperties",Get(armor,"armorProperties"));part.mass=armor.mass;part.parentUnit=ground;
   var b=BoundsFor(tform,tform.GetComponentsInChildren<MeshFilter>(true).Where(f=>!f.transform.IsChildOf(a.pitch)).Select(f=>f.transform));var box=turretRoot.AddComponent<BoxCollider>();box.center=b.center;box.size=b.size;
   var gunPart=a.pitch.gameObject.AddComponent<UnitPart>();JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(armor),gunPart);gunPart.mass=0;gunPart.parentUnit=ground;Set(gunPart,"criticalPart",false);Set(turret,"criticalParts",new[]{part,gunPart});
   var movingBounds=BoundsFor(a.pitch,a.pitch.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.name!="TYPE12_NATIVE_130MM_BARREL").Select(f=>f.transform));var movingBox=a.pitch.gameObject.AddComponent<BoxCollider>();movingBox.center=movingBounds.center;movingBox.size=movingBounds.size;
   var barrelBounds=BoundsFor(a.pitch,new[]{a.recoil.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="TYPE12_NATIVE_130MM_BARREL").transform});var barrelBox=a.pitch.gameObject.AddComponent<BoxCollider>();barrelBox.center=barrelBounds.center;barrelBox.size=barrelBounds.size;
   foreach(var p in prefab.GetComponentsInChildren<UnitPart>(true)){p.parentUnit=ground;Set(p,"rb",prefab.GetComponent<Rigidbody>());}
   foreach(var c in module.GetComponentsInChildren<Collider>(true))c.gameObject.layer=prefab.layer;
   foreach(var setter in prefab.GetComponentsInChildren<SetGlobalParticles>(true)){var f=AccessTools.Field(typeof(SetGlobalParticles),"systems");f.SetValue(setter,((System.Collections.Generic.List<ParticleSystem>)f.GetValue(setter)).Where(p=>p).ToList());}
   foreach(var p in prefab.GetComponentsInChildren<UnitPart>(true)){var v=p.gameObject.AddComponent<GmcDamageVisual>();v.part=p;v.targets=p.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.GetComponentInParent<UnitPart>()==p&&r.sharedMaterial&&r.sharedMaterial.shader.name.Contains("Universal Render Pipeline")).Cast<Renderer>().ToArray();}
   BuildWreck(ground,holder.transform);
   var def=Instantiate(donor);def.name=def.jsonKey=Key;def.unitName=ground.unitName="AFV8 GMC";def.code="GMC";def.description="AI-controlled AFV8 gun carrier with the Type-12 130 mm cannon. Compact low-profile turret, native AFV8 mobility and damage.";def.vehicleType=ifv.vehicleType;def.roleIdentity=ifv.roleIdentity;def.unitPrefab=prefab;ground.definition=def;prefab.GetComponent<NetworkIdentity>().PrefabHash=0x6A08C130;
   Encyclopedia.Lookup.Add(Key,def);((INetworkDefinition)def).LookupIndex=e.IndexLookup.Count;e.IndexLookup.Add(def);e.vehicles.Add(def);prefab.SetActive(true);instance.Logger.LogInfo("GMC_REGISTERED native AFV8 ground AI + Type12 130mm gun");return def;
  }
  static Bounds BoundsFor(Transform reference,System.Collections.Generic.IEnumerable<Transform> nodes){var b=new Bounds();bool first=true;foreach(var t in nodes)foreach(var v in t.GetComponent<MeshFilter>().sharedMesh.vertices){var p=reference.InverseTransformPoint(t.TransformPoint(v));if(first){b=new Bounds(p,Vector3.zero);first=false;}else b.Encapsulate(p);}return b;}
  static object Get(object o,string f)=>AccessTools.Field(o.GetType(),f).GetValue(o);static void Set(object o,string f,object v)=>AccessTools.Field(o.GetType(),f).SetValue(o,v);
  static void BuildWreck(GroundVehicle ground,Transform holder){var f=AccessTools.Field(typeof(GroundVehicle),"wreckage");var source=(GameObject)f.GetValue(ground);if(!source)throw new InvalidOperationException("AFV8 wreck missing");var wreck=Instantiate(source,holder,false);wreck.name="AFV8 GMC wreck";foreach(var r in wreck.GetComponentsInChildren<Renderer>(true).Where(r=>!(r is ParticleSystemRenderer)))DestroyImmediate(r);foreach(var mf in wreck.GetComponentsInChildren<MeshFilter>(true))DestroyImmediate(mf);var mats=new System.Collections.Generic.Dictionary<Material,Material>();foreach(var r in ground.GetComponentsInChildren<MeshRenderer>(true)){var mf=r.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh)continue;var n=new GameObject(r.name+" wreck");n.transform.SetParent(wreck.transform,false);n.transform.localPosition=ground.transform.InverseTransformPoint(r.transform.position);n.transform.localRotation=Quaternion.Inverse(ground.transform.rotation)*r.transform.rotation;n.transform.localScale=r.transform.lossyScale;n.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;n.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials.Select(m=>{if(!mats.TryGetValue(m,out var burned)){burned=new Material(m);if(burned.HasProperty("_BaseColor"))burned.SetColor("_BaseColor",new Color(.18f,.16f,.14f,1));mats[m]=burned;}return burned;}).ToArray();}f.SetValue(ground,wreck);wreck.SetActive(true);}
  void OnDestroy(){harmony?.UnpatchSelf();}
 }
}



