using System;using System.Linq;using System.Collections.Generic;using BepInEx;using HarmonyLib;using Mirage;using UnityEngine;using Object=UnityEngine.Object;
namespace Japensou.NuclearOption.Dual30 {
 [BepInPlugin("br.japensou.nuclearoption.afv8dual30","AFV8-30 Terminator","0.1.1")]
 [BepInDependency("com.nikkorap.blueprinter")]
 public sealed class Dual30Plugin:BaseUnityPlugin {
  public const string Key="jp_afv8_dual30",MountKey="jp_afv8_dual30_mount";static Dual30Plugin instance;Harmony harmony;public static string RegistrationError{get;private set;}
  void Awake(){instance=this;harmony=new Harmony("br.japensou.nuclearoption.afv8dual30");harmony.Patch(AccessTools.Method(typeof(Turret),"FixedUpdate"),transpiler:new HarmonyMethod(typeof(Dual30FireSafety),nameof(Dual30FireSafety.Transpile)){after=new[]{"br.japensou.nuclearoption.afv8gmc","br.japensou.nuclearoption.afv8spg127"}});harmony.Patch(AccessTools.Method(AccessTools.TypeByName("Blueprinter.Ops.EncyclopediaLoader"),"Load"),postfix:new HarmonyMethod(typeof(Dual30Plugin),nameof(Loaded)){priority=Priority.Last});}
  static void Loaded(Encyclopedia __0){if(__0.weaponMounts==null||!__0.weaponMounts.Any(m=>m&&m.jsonKey==MountKey))return;try{Register(__0);RegistrationError=null;}catch(Exception e){RegistrationError=e.ToString();instance.Logger.LogError("DUAL30_REGISTRATION_FAILED "+e);}}
  static object Get(object o,string f)=>AccessTools.Field(o.GetType(),f).GetValue(o);static void Set(object o,string f,object v)=>AccessTools.Field(o.GetType(),f).SetValue(o,v);
  public static VehicleDefinition Register(Encyclopedia e){
   if(Encyclopedia.Lookup.TryGetValue(Key,out var existing))return(VehicleDefinition)existing;
   var donor=e.vehicles.Single(d=>d.jsonKey=="AFV8_APC");var ifv=e.vehicles.Single(d=>d.jsonKey=="AFV8_IFV");var spaag=e.vehicles.Single(d=>d.jsonKey=="SPAAG1");var mount=e.weaponMounts.Single(m=>m.jsonKey==MountKey);
   var holder=new GameObject("Dual30 inactive templates");holder.SetActive(false);DontDestroyOnLoad(holder);
   var prefab=Instantiate(donor.unitPrefab,holder.transform,false);prefab.name=Key;var ground=prefab.GetComponent<GroundVehicle>();
   foreach(var t in prefab.GetComponentsInChildren<Turret>(true))DestroyImmediate(t.gameObject);
   foreach(var w in (GameObject[])Get(ground,"wheels"))w.transform.SetParent(prefab.transform,true);var upfit=prefab.transform.Find("AFV8_APCUpfit");if(upfit)DestroyImmediate(upfit.gameObject);
   var module=Instantiate(mount.prefab,prefab.transform,false);module.name="Dual30 art and armament";var a=module.GetComponent<Dual30Assembly>();
   prefab.GetComponent<MeshFilter>().sharedMesh=a.chassisMesh;prefab.GetComponent<MeshRenderer>().sharedMaterials=a.chassisMaterials;
   var native=spaag.unitPrefab.GetComponentInChildren<Turret>(true);var turretGO=Instantiate(native.gameObject,module.transform,false);turretGO.name="Dual30 native SPAAG1 turret";var tform=turretGO.transform;tform.localPosition=a.yaw.localPosition;tform.localRotation=a.yaw.localRotation;
   foreach(var r in turretGO.GetComponentsInChildren<MeshRenderer>(true))DestroyImmediate(r);foreach(var f in turretGO.GetComponentsInChildren<MeshFilter>(true))DestroyImmediate(f);foreach(var c in turretGO.GetComponentsInChildren<Collider>(true))DestroyImmediate(c);
   var oldYaw=a.yaw;foreach(Transform child in oldYaw.Cast<Transform>().ToArray())child.SetParent(tform,true);DestroyImmediate(oldYaw.gameObject);a.yaw=tform;
   var turret=turretGO.GetComponent<Turret>();var gun=turretGO.GetComponentInChildren<Gun>(true);gun.transform.SetParent(a.pitch,false);gun.transform.localPosition=Vector3.zero;gun.transform.localRotation=Quaternion.identity;
   var oldMuzzles=(Transform[])Get(gun,"muzzles");var particles=(ParticleSystem[])Get(gun,"muzzleParticles");
   for(int i=0;i<particles.Length;i++)if(particles[i]){var ps=particles[i];int closest=Enumerable.Range(0,oldMuzzles.Length).OrderBy(k=>(ps.transform.position-oldMuzzles[k].position).sqrMagnitude).First();var delta=oldMuzzles[closest].InverseTransformPoint(ps.transform.position);ps.transform.SetParent(a.gunMuzzles[closest%2],false);ps.transform.localPosition=delta;}
   Set(gun,"muzzles",a.gunMuzzles);Set(gun,"recoilTransform",a.recoil);Set(gun,"recoilTravel",.07f);Set(gun,"recoilRate",30f);Set(gun,"recoilReturnRate",10f);Set(gun,"velocityInherit",prefab.GetComponent<Rigidbody>());gun.attachedUnit=ground;
   var missiles=new List<Weapon>();var nativeMissile=ifv.unitPrefab.GetComponentInChildren<MissileLauncher>(true);
   for(int side=0;side<2;side++){
    var w=Instantiate(nativeMissile.gameObject,a.pods[side],false).GetComponent<MissileLauncher>();w.name="Native AT-145 launcher "+side;w.transform.localPosition=Vector3.zero;w.transform.localRotation=Quaternion.identity;w.attachedUnit=ground;w.ammo=2;
    var muzzlePair=a.launchMuzzles.Skip(side*2).Take(2).ToArray();Set(w,"launchTransforms",muzzlePair);w.transform.position=muzzlePair[0].position;w.transform.rotation=muzzlePair[0].rotation;
    foreach(var r in w.GetComponentsInChildren<MeshRenderer>(true))DestroyImmediate(r);foreach(var f in w.GetComponentsInChildren<MeshFilter>(true))DestroyImmediate(f);foreach(var c in w.GetComponentsInChildren<Collider>(true))DestroyImmediate(c);
    var ps=(ParticleSystem)Get(w,"launchParticles");if(ps){ps.transform.SetParent(muzzlePair[0],false);ps.transform.localPosition=Vector3.zero;}
    missiles.Add(w);
   }
   var stations=new List<WeaponStation>{new WeaponStation(ground,false,false,false,false){Weapons=new List<Weapon>{gun},Turrets=new List<Turret>(),WeaponInfo=gun.info},new WeaponStation(ground,false,false,false,false){Weapons=missiles,Turrets=new List<Turret>(),WeaponInfo=missiles[0].info}};
   Set(turret,"weaponStations",stations.ToArray());Set(turret,"attachedUnit",ground);Set(turret,"elevationTransform",a.pitch);Set(turret,"traverseRange",10000f);Set(turret,"minElevation",-5f);Set(turret,"maxElevation",70f);
   var armor=ifv.unitPrefab.GetComponentInChildren<Turret>(true).GetComponent<UnitPart>();var turretPart=turretGO.GetComponent<UnitPart>();Set(turretPart,"armorProperties",Get(armor,"armorProperties"));turretPart.mass=1600;turretPart.parentUnit=ground;
   AddDamageBox(tform,new[]{Find(a,"Original FGA57 SPAAG2_turret")},turretPart);
   var gunPart=AddPart(a.pitch,armor,ground);AddDamageBox(a.pitch,a.pitch.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.transform),gunPart);Set(turret,"criticalParts",new[]{turretPart,gunPart});
   for(int i=0;i<2;i++){var part=AddPart(a.pods[i],armor,ground);AddDamageBox(a.pods[i],a.pods[i].GetComponentsInChildren<MeshFilter>(true).Select(f=>f.transform),part);module.AddComponent<Dual30LauncherDamage>().Setup(part,missiles[i]);}
   foreach(var p in prefab.GetComponentsInChildren<UnitPart>(true)){p.parentUnit=ground;Set(p,"rb",prefab.GetComponent<Rigidbody>());}
   foreach(var c in module.GetComponentsInChildren<Collider>(true))c.gameObject.layer=prefab.layer;
   foreach(var setter in prefab.GetComponentsInChildren<SetGlobalParticles>(true)){var f=AccessTools.Field(typeof(SetGlobalParticles),"systems");f.SetValue(setter,((List<ParticleSystem>)f.GetValue(setter)).Where(p=>p).ToList());}
   foreach(var p in prefab.GetComponentsInChildren<UnitPart>(true)){var visual=p.gameObject.AddComponent<Dual30DamageVisual>();visual.part=p;visual.targets=p.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.GetComponentInParent<UnitPart>()==p&&r.sharedMaterial&&r.sharedMaterial.shader.name.Contains("Universal Render Pipeline")).Cast<Renderer>().ToArray();}
   BuildWreck(ground,holder.transform);
   var def=Instantiate(donor);def.name=def.jsonKey=Key;def.unitName=ground.unitName="AFV8-30 Terminator";def.code="AFV8-30";def.description="AFV8 AI ground support vehicle with native twin 30 mm cannon and four AT-145 missiles.";def.roleIdentity=ifv.roleIdentity;def.vehicleType=ifv.vehicleType;def.value=ifv.value+2;def.unitPrefab=prefab;ground.definition=def;prefab.GetComponent<NetworkIdentity>().PrefabHash=0x6A083045;
   Encyclopedia.Lookup.Add(Key,def);((INetworkDefinition)def).LookupIndex=e.IndexLookup.Count;e.IndexLookup.Add(def);e.vehicles.Add(def);prefab.SetActive(true);instance.Logger.LogInfo("DUAL30_REGISTERED "+gun.info.weaponName+" + "+missiles[0].info.weaponName);return def;
  }
  static Transform Find(Dual30Assembly a,string name)=>a.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name);
  static UnitPart AddPart(Transform t,UnitPart armor,Unit owner){var p=t.gameObject.AddComponent<UnitPart>();JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(armor),p);p.mass=0;p.parentUnit=owner;Set(p,"criticalPart",false);return p;}
  static void AddDamageBox(Transform reference,System.Collections.Generic.IEnumerable<Transform> nodes,UnitPart receiver){var bounds=new Bounds();bool first=true;foreach(var t in nodes){var f=t.GetComponent<MeshFilter>();if(!f)continue;foreach(var v in f.sharedMesh.vertices){var p=reference.InverseTransformPoint(t.TransformPoint(v));if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);}}if(first)throw new Exception("Empty damage collider");var c=receiver.gameObject.AddComponent<BoxCollider>();c.center=bounds.center;c.size=bounds.size;}
  static void BuildWreck(GroundVehicle ground,Transform holder){var f=AccessTools.Field(typeof(GroundVehicle),"wreckage");var wreck=Instantiate((GameObject)f.GetValue(ground),holder,false);wreck.name="AFV8-30 Terminator wreck";foreach(var r in wreck.GetComponentsInChildren<Renderer>(true).Where(r=>!(r is ParticleSystemRenderer)))DestroyImmediate(r);foreach(var mf in wreck.GetComponentsInChildren<MeshFilter>(true))DestroyImmediate(mf);var mats=new Dictionary<Material,Material>();foreach(var r in ground.GetComponentsInChildren<MeshRenderer>(true)){var mf=r.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh)continue;var n=new GameObject(r.name+" wreck");n.transform.SetParent(wreck.transform,false);n.transform.localPosition=ground.transform.InverseTransformPoint(r.transform.position);n.transform.localRotation=Quaternion.Inverse(ground.transform.rotation)*r.transform.rotation;n.transform.localScale=r.transform.lossyScale;n.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;n.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials.Select(m=>{if(!mats.TryGetValue(m,out var burned)){burned=new Material(m);if(burned.HasProperty("_BaseColor"))burned.SetColor("_BaseColor",new Color(.18f,.16f,.14f,1));mats[m]=burned;}return burned;}).ToArray();}f.SetValue(ground,wreck);wreck.SetActive(true);}
  void OnDestroy(){harmony?.UnpatchSelf();}
 }
 public sealed class Dual30LauncherDamage:MonoBehaviour {public UnitPart part;public Weapon weapon;public void Setup(UnitPart p,Weapon w){part=p;weapon=w;}void LateUpdate(){if(part&&weapon&&part.hitPoints<=0)weapon.Safety=true;}}
}
