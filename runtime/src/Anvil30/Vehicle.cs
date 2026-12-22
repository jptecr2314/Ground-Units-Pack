using BepInEx;
using HarmonyLib;
using Mirage;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Japensou.NuclearOption.Assets;
using Object=UnityEngine.Object;

namespace Jpt.GroundUnits.Anvil30
{
 [BepInPlugin("jpt.groundunits.anvil30","FGA-30 Anvil","0.1.7")]
 [BepInDependency("com.nikkorap.blueprinter")]
 [BepInDependency("jpt.groundunits.support")]
 public sealed partial class Vehicle:BaseUnityPlugin
 {
    public const string Key="jp_anvil_30";
    static Vehicle self;
    Harmony hook;
    void Awake(){
        self=this;
        hook=new Harmony("jpt.groundunits.anvil30");
        hook.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
            postfix:new HarmonyMethod(typeof(Vehicle),nameof(Register)){priority=Priority.VeryLow});
    }
    void OnDestroy()=>hook?.UnpatchSelf();
    static T Read<T>(object obj,string field)=>(T)AccessTools.Field(obj.GetType(),field).GetValue(obj);
    static void Set(object obj,string field,object value)=>AccessTools.Field(obj.GetType(),field).SetValue(obj,value);
    static Transform Node(Transform parent,string name,Vector3 offset=default){
        var t=new GameObject(name).transform;
        t.SetParent(parent,false); t.gameObject.layer=parent.gameObject.layer;
        t.localPosition=offset;return t;
    }
    static void Register(Encyclopedia __0){
        if(Encyclopedia.Lookup.ContainsKey(Key))return;
        var holder=new GameObject("FGA30 inactive template");
        holder.SetActive(false); DontDestroyOnLoad(holder);
        try{Build(__0,holder.transform);}
        catch(Exception ex){DestroyImmediate(holder);self.Logger.LogError("Anvil30 registration failed "+ex);}
    }
    static void Build(Encyclopedia e,Transform holder){
        VehicleDefinition Stock(string id)=>e.vehicles.Single(v=>v.jsonKey==id);
        var donor=Stock("SPAAG2");
        var root=Instantiate(donor.unitPrefab,holder,false);
        root.name=Key;
        var unit=root.GetComponent<GroundVehicle>();
        var turret=root.GetComponentsInChildren<Turret>(true).Single();
        var yaw=turret.transform;
        var old=yaw.GetComponentInChildren<Gun>(true);
        var pitch=old.transform;
        var sourceGun=Stock("SPAAG1").unitPrefab.GetComponentInChildren<Gun>(true);
        var atSource=Stock("AFV8_IFV").unitPrefab.GetComponentInChildren<MissileLauncher>(true);
        var irSource=Stock("LightTruck1_AA").unitPrefab.GetComponentInChildren<MissileLauncher>(true);
        var agr=e.missiles.Single(d=>d.jsonKey=="Rocket1");
        var recipe=Load();
        var rig=root.AddComponent<Optics>();
        rig.unit=unit;rig.turret=turret;
        rig.sensor=turret.GetComponent<TargetDetector>();
        rig.part=turret.GetComponent<UnitPart>();
        foreach(var p in Read<ParticleSystem[]>(old,"muzzleParticles"))if(p&&p.transform.IsChildOf(pitch))p.gameObject.SetActive(false);
        DestroyImmediate(old);
        foreach(var child in pitch.GetComponentsInChildren<MeshRenderer>(true))if(child.transform!=pitch)child.enabled=false;
        var gun=Instantiate(sourceGun.gameObject,pitch,false).GetComponent<Gun>();
        gun.name="Anvil 30 mm";gun.transform.localPosition=Vector3.zero;gun.transform.localRotation=Quaternion.identity;
        gun.attachedUnit=unit;
        Set(gun,"velocityInherit",root.GetComponent<Rigidbody>());
        var slide=Node(pitch,"Recoil");
        var muzzle=Node(slide,"30 mm exit",new Vector3(0,.19f,3.731f));
        Set(gun,"recoilTransform",slide);Set(gun,"recoilTravel",.07f);
        Set(gun,"muzzles",new[]{muzzle});
        var flashes=Read<ParticleSystem[]>(gun,"muzzleParticles");
        foreach(var flash in flashes.Where(x=>x)){
            if(!flash.transform.IsChildOf(gun.transform))throw new InvalidOperationException("Flash outside native gun");
            flash.transform.SetParent(muzzle,false);flash.transform.localPosition=Vector3.zero;
        }
        foreach(var r in gun.GetComponentsInChildren<MeshRenderer>(true))r.enabled=false;
        rig.pitch=pitch;
        rig.arms=new[]{Node(yaw,"E",new Vector3(-1.771f,.248f,-.53f)),Node(yaw,"D",new Vector3(1.771f,.248f,-.53f))};
        var maps=new Dictionary<string,Transform>{{"hull",root.transform},{"yaw",yaw},{"pitch",pitch},{"E",rig.arms[0]},{"D",rig.arms[1]}};
        maps["base"]=Node(yaw,"Optics base",new Vector3(-.022f,.345f,-1.016f));
        rig.stages=new Transform[3];
        for(int i=0;i<3;i++)rig.stages[i]=maps["lift"+(i+1)]=Node(maps["base"],"Sleeve "+(i+1));
        rig.lift=maps["lift"]=Node(maps["base"],"Lift");
        rig.pan=maps["pan"]=Node(rig.lift,"Pan",Vector3.up*.231f);
        rig.tilt=maps["tilt"]=Node(rig.pan,"Tilt",new Vector3(0,.412f,.012f));
        rig.eye=Node(rig.tilt,"Anvil sight",new Vector3(-.113f,0,.269f));
        Set(rig.sensor,"scanner",rig.eye);
        var ats=new List<Transform>();var irs=new List<Transform>();var rockets=new List<Transform>();
        for(int row=0;row<2;row++)foreach(var arm in rig.arms)foreach(float x in new[]{-.16f,.16f})
            ats.Add(Node(arm,"AT exit",new Vector3(x,.453f*row,1.218f)));
        foreach(var arm in rig.arms)foreach(float x in new[]{.133f,-.132f})
            irs.Add(Node(arm,"IRM exit",new Vector3(x,-.418f,1.124f)));
        for(int cell=0;cell<21;cell++)foreach(string side in new[]{"E","D"}){
            var p=recipe.cells.Where(c=>c.side==side).ElementAt(cell).p;
            rockets.Add(Node(maps[side],"AGR exit",new Vector3(p[0],p[1],p[2])));
        }
        MissileLauncher Launcher(MissileLauncher donorLauncher,List<Transform> exits,string label){
            var w=Instantiate(donorLauncher.gameObject,pitch,false).GetComponent<MissileLauncher>();
            w.name=label;w.attachedUnit=unit;w.ammo=exits.Count;
            w.transform.localPosition=Vector3.zero;w.transform.localRotation=Quaternion.identity;
            foreach(var r in w.GetComponentsInChildren<MeshRenderer>(true))r.enabled=false;
            Set(w,"launchTransforms",exits.ToArray());Set(w,"maxAmmo",exits.Count);
            var smoke=Read<ParticleSystem>(w,"launchParticles");
            if(smoke&&!smoke.transform.IsChildOf(w.transform)){
                smoke=Instantiate(smoke.gameObject,w.transform,false).GetComponent<ParticleSystem>();
                Set(w,"launchParticles",smoke);
            }
            var sound=Read<AudioSource>(w,"launchSound");
            if(sound&&!sound.transform.IsChildOf(w.transform))Set(w,"launchSound",Instantiate(sound,w.transform));
            return w;
        }
        var at=Launcher(atSource,ats,"AT-145");var ir=Launcher(irSource,irs,"IRM-S1");
        var rocket=Launcher(atSource,rockets,"AGR-18");
        // The rocket carries its own motor FX. Avoid the additional AT launch cloud at every cell.
        Set(rocket,"launchParticles",null);
        rocket.Safety=true;
        Set(rocket,"missile",agr);rocket.info=Instantiate(agr.unitPrefab.GetComponent<Missile>().GetWeaponInfo());
        rocket.info.useWeaponDoors=false;rocket.info.fireInterval=.25f;
        Set(rocket,"fireInterval",.25f);
        rig.rocket=rocket;rig.ir=ir;
        WeaponStation Station(Weapon w)=>new WeaponStation(unit,false,false,false,false){
            Weapons=new List<Weapon>{w},Turrets=new List<Turret>(),WeaponInfo=w.info};
        Set(turret,"weaponStations",new[]{Station(gun),Station(at),Station(ir),Station(rocket)});
        Set(turret,"elevationTransform",pitch);
        Set(turret,"attachedUnit",unit);
        Set(turret,"aimSafetyWeapon",gun);
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assemble(e,recipe,maps,slide,rig,sourceGun);
        foreach(var arm in rig.arms){
            var box=arm.gameObject.AddComponent<BoxCollider>();box.center=new Vector3(0,.335f,.35f);box.size=new Vector3(.79f,1.8f,1.73f);
        }
        var def=Instantiate(donor);
        def.name=def.jsonKey=Key;def.unitName=unit.unitName="FGA-30 Anvil";def.code="FGA-30";
        def.description="Tracked Anvil variant with a 30 mm gun, AT-145, IRM-S1 and AGR-18 pods. Its sight extends while parked.";
        def.width=Mathf.Max(def.width,4.35f);def.height=Mathf.Max(def.height,4.47f);
        def.unitPrefab=root;unit.definition=def;
        root.GetComponent<NetworkIdentity>().PrefabHash=0x6A300175;
        ((INetworkDefinition)def).LookupIndex=e.IndexLookup.Count;
        e.IndexLookup.Add(def);e.vehicles.Add(def);Encyclopedia.Lookup.Add(Key,def);root.SetActive(true);
        self.Logger.LogInfo("FGA30 registered "+Key);
    }
 }
}

