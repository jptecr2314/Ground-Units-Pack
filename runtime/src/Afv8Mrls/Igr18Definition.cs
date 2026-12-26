using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace JpT.Mods.NuclearOption.Mrls {
 // Private variant only. The original AGR-18 and artillery seeker stay intact.
 public static class Igr18Definition {
  public const string Key="jp_igr18";
  static void CopyContainer(object owner,string name){var field=AccessTools.Field(owner.GetType(),name);var original=field.GetValue(owner);var copy=Activator.CreateInstance(field.FieldType);foreach(var f in field.FieldType.GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic))f.SetValue(copy,f.GetValue(original));field.SetValue(owner,copy);}
  public static MissileDefinition Create(Encyclopedia encyclopedia,Transform inactiveTemplates){
   if(!inactiveTemplates || inactiveTemplates.gameObject.activeInHierarchy)throw new InvalidOperationException("Inactive template owner required");
   if(Encyclopedia.Lookup.ContainsKey(Key))throw new InvalidOperationException("IGR-18 already registered");
   var source=encyclopedia.missiles.Single(d=>d.jsonKey=="Rocket1");
   var artillery=encyclopedia.missiles.Single(d=>d.jsonKey=="Rocket_MLRS1");
   var original=source.unitPrefab.GetComponent<Missile>();
   var inertial=artillery.unitPrefab.GetComponent<InertialSeekerShell>();
   if(!original || !inertial || source.unitName!="AGR-18 Lynchpin")throw new InvalidOperationException("Native AGR-18/INS contract changed");
   var definition=UnityEngine.Object.Instantiate(source);definition.name=definition.jsonKey=Key;definition.unitName="IGR-18";
   CopyContainer(definition,"roleIdentity");var role=definition.roleIdentity;role.antiAir=0;role.antiMissile=0;definition.roleIdentity=role;
   definition.description="Inertial Ground Rocket. AGR-18 airframe with native inertial guidance to a launch-time coordinate; no laser or datalink updates.";
   var prefab=UnityEngine.Object.Instantiate(source.unitPrefab,inactiveTemplates,false);prefab.name=Key;
   var missile=prefab.GetComponent<Missile>();
   foreach(var old in prefab.GetComponents<MissileSeeker>())UnityEngine.Object.DestroyImmediate(old);
   var seeker=prefab.AddComponent<InertialSeekerShell>();JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(inertial),seeker);
   AccessTools.Field(typeof(MissileSeeker),"missile").SetValue(seeker,missile);
   AccessTools.Field(typeof(InertialSeekerShell),"useDatalink").SetValue(seeker,false);
   AccessTools.Field(typeof(InertialSeekerShell),"useLaser").SetValue(seeker,false);
   AccessTools.Field(typeof(Missile),"seeker").SetValue(missile,seeker);
   AccessTools.Field(typeof(Missile),"seekerMode").SetValue(missile,AccessTools.Field(typeof(Missile),"seekerMode").GetValue(artillery.unitPrefab.GetComponent<Missile>()));
   var info=UnityEngine.Object.Instantiate(original.GetWeaponInfo());info.name="IGR18 private info";info.weaponName=info.shortName="IGR-18";
   CopyContainer(info,"effectiveness");CopyContainer(info,"targetRequirements");var effectiveness=info.effectiveness;effectiveness.antiAir=0;effectiveness.antiMissile=0;info.effectiveness=effectiveness;info.description=definition.description;
   info.laserGuided=false;info.useWeaponDoors=false;info.weaponPrefab=prefab;
   AccessTools.Field(typeof(Missile),"info").SetValue(missile,info);missile.definition=definition;definition.unitPrefab=prefab;
   // Catalog and network registration belong to the vehicle bootstrap, after
   // its complete contract has passed. This helper never edits native entries.
   return definition;
  }
 }
}
