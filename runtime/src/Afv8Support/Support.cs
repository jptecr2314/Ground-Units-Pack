using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace Jpt.GroundUnits.Support
{
    [BepInPlugin("jpt.groundunits.support", "Jp.T Ground Units Support", "0.1.8.2")]
    [BepInDependency("com.nikkorap.blueprinter")]
    [BepInDependency("br.jpt.mods.nuclearoption.groundunits.nativechassis")]
    public class Support : BaseUnityPlugin
    {
        Harmony patches;
        void Awake()
        {
            patches = new Harmony("jpt.groundunits.support");
            patches.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix: new HarmonyMethod(typeof(Support),nameof(Register)) { priority=Priority.Low });
        }
        // Resolve after BepInEx has loaded all optional plugins.
        void Start()
        {
            var driver=AccessTools.TypeByName("PlayableVehicles.VehicleDriver");
            if(driver==null || !typeof(MonoBehaviour).IsAssignableFrom(driver))return;
            OpticalMast.DriverType=driver;
            RegisterWheelProfiles(driver);
            var deploy=AccessTools.TypeByName("PlayableVehicles.VehicleDeploy");
            var toggle=deploy==null?null:AccessTools.Method(deploy,"Toggle",new[]{typeof(GroundVehicle),driver});
            if(toggle==null){Logger.LogWarning("Recon: Playable Vehicles deploy action unavailable");return;}
            patches.Patch(toggle,prefix:new HarmonyMethod(typeof(Support),nameof(DeployRecon)));
        }
        // Several pack prefabs share the name "Vehicle". Match by definition,
        // never by GameObject name. Let PV own the pivots and the driving model.
        static readonly Dictionary<string,object> wheelProfiles=new Dictionary<string,object>();
        static System.Reflection.FieldInfo automatic;
        void RegisterWheelProfiles(Type driver)
        {
            try
            {
                var spec=driver.Assembly.GetType("PlayableVehicles.DriveSpec");
                var lookup=spec==null?null:AccessTools.Method(spec,"For",new[]{typeof(Unit)});
                var manual=spec==null?null:AccessTools.Method(spec,"Manual",new[]{typeof(string)});
                if(lookup==null || manual==null || lookup.ReturnType!=spec || !manual.IsStatic)
                {
                    Logger.LogWarning("Playable Vehicles wheel profiles unavailable");
                    return;
                }
                var pv=driver.Assembly.GetType("PlayableVehicles.PvVehicle");
                if(pv!=null)automatic=AccessTools.Field(pv,"AutomaticDrive");
                void Borrow(string donor,params string[] names)
                {
                    var profile=manual.Invoke(null,new object[]{donor});
                    if(profile==null){Logger.LogWarning("Missing wheel profile: "+donor);return;}
                    foreach(var name in names)wheelProfiles[name]=profile;
                }
                Borrow("AFV8_APC","jp_afv8_lsv","jp_afv8_recon","jp_afv8_ew","jp_afv8_dual30",
                    "afv8_glcm75","jp_afv8_gmc","jp_afv8_mrls60","jp_afv8_mlrs_lr","JP_AFV8_SPG127");
                Borrow("AFV8_SAM","jp_afv8_madgms","JP_AFV8_NL98","jp_afv8_rgm98");
                Borrow("LightTruck1_AA","jp_lcv25_aa23","jp_lcv25_radar");
                Borrow("LCV45","jp_lcv45_mmr_s3","jp_lcv45_anvil57");
                patches.Patch(lookup,postfix:new HarmonyMethod(typeof(Support),nameof(WheelProfile)));
                var animator=driver.Assembly.GetType("PlayableVehicles.WheelAnimator");
                var steer=driver.Assembly.GetType("PlayableVehicles.IWheelSteer");
                var attach=animator==null || steer==null?null:AccessTools.Method(animator,"Attach",new[]{typeof(GroundVehicle),steer,typeof(bool)});
                if(attach!=null && axles?.FieldType==typeof(GameObject[]))
                    patches.Patch(attach,prefix:new HarmonyMethod(typeof(Support),nameof(UseWheelMeshes)),
                        finalizer:new HarmonyMethod(typeof(Support),nameof(RestoreAxles)));
            }
            catch(Exception ex){Logger.LogWarning("Optional wheel profile integration failed: "+ex);}
        }
        static void WheelProfile(Unit __0,ref object __result)
        {
            if(!__0 || !__0.definition || !__0.definition.unitPrefab ||
                string.IsNullOrEmpty(__0.definition.jsonKey) ||
                !wheelProfiles.TryGetValue(__0.definition.jsonKey,out var donor))return;
            if(__result!=null)
            {
                if(automatic==null)return;
                var pv=__0.definition.unitPrefab.GetComponent(automatic.DeclaringType);
                if(!pv || !ReferenceEquals(__result,automatic.GetValue(pv)))return;
            }
            __result=donor;
        }
        // SAM variants keep the visible axle one level below its rotation root.
        // Supply those meshes only for Attach, including cleanup on exceptions.
        static readonly System.Reflection.FieldInfo axles=AccessTools.Field(typeof(GroundVehicle),"wheels");
        static void UseWheelMeshes(GroundVehicle __0,out GameObject[] __state)
        {
            __state=null;
            if(!__0 || !__0.definition)return;
            var key=__0.definition.jsonKey;
            if(key!="JP_AFV8_NL98" && key!="jp_afv8_rgm98")return;
            var roots=axles.GetValue(__0) as GameObject[];
            if(roots==null || roots.Length!=4)return;
            var meshes=new GameObject[roots.Length];
            for(int i=0;i<roots.Length;i++)
            {
                var root=roots[i];
                if(!root || root.GetComponent<MeshFilter>())return;
                var filter=root.GetComponentInChildren<MeshFilter>();
                if(!filter || !filter.sharedMesh || filter.sharedMesh.name!="AFV8_axle" ||
                    !filter.GetComponent<MeshRenderer>())return;
                meshes[i]=filter.gameObject;
            }
            __state=roots;
            axles.SetValue(__0,meshes);
        }
        static void RestoreAxles(GroundVehicle __0,GameObject[] __state)
        {
            if(__state!=null && __0)axles.SetValue(__0,__state);
        }
        static bool DeployRecon(GroundVehicle __0,MonoBehaviour __1)
        {
            if(!__0 || !__1 || !__0.TryGetComponent<OpticalMast>(out var mast) || __1.gameObject!=__0.gameObject)return true;
            mast.ToggleMast();
            return false;
        }
        void OnDestroy()
        {
            patches?.UnpatchSelf();
            wheelProfiles.Clear();
            automatic=null;
        }
        static void Set(object obj,string name,object value) => AccessTools.Field(obj.GetType(),name).SetValue(obj,value);
        // Keep the complete APC sides, rear door, native paint and tangents. Remove
        // only the external bins, whip and bracket under the conformal cabinets.
        static Mesh ClosedHull(Mesh stock)
        {
            var hull=JpT.Mods.NuclearOption.Assets.NativeMeshCopy.Read(stock);
            var points=hull.vertices;
            int Fitting(Vector3 p){
                if(p.z < -3.60f || p.z > -2.12f || p.y < .24f)return 0;
                if(p.x>1.24f && p.y<=.812f && p.z< -2.15f)return 1;
                if(p.x< -1.31f && p.z>=-2.90f && p.y>=.41f && p.y<.63f)return 2;
                if(p.x< -1.25f && p.z< -3.16f && p.z> -3.49f && p.y>=.249f)return 3;
                return 0;
            }
            var ids=points.Select(Fitting).ToArray();
            for(int k=0;k<points.Length;k++)
                if(ids[k]==3 && points[k].y>1f)points[k].y=.596f;
            hull.vertices=points;
            for(int m=0;m<hull.subMeshCount;m++){
                var t=hull.GetTriangles(m);
                var keep=new List<int>(t.Length);
                for(int k=0;k<t.Length;k+=3){
                    var id=ids[t[k]];
                    if(id!=0 && ids[t[k+1]]==id && ids[t[k+2]]==id)continue;
                    keep.Add(t[k]);keep.Add(t[k+1]);keep.Add(t[k+2]);
                }
                hull.SetTriangles(keep,m,false);
            }
            hull.name="AFV8 support hull";
            hull.RecalculateBounds();
            return hull;
        }
        static void Register(Encyclopedia __0)
        {
            var apc=__0.vehicles.Single(v=>v.jsonKey=="AFV8_APC");
            var holder=new GameObject("AFV8 support templates");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);
            Mesh hull=null;
            foreach(string key in new[]{"jp_afv8_lsv","jp_afv8_recon","jp_afv8_ew"})
            {
                bool cargo=key=="jp_afv8_lsv", ew=key=="jp_afv8_ew";
                if(Encyclopedia.Lookup.ContainsKey(key))continue;
                var root=Instantiate(apc.unitPrefab,holder.transform,false);
                root.name=key;
                var unit=root.GetComponent<GroundVehicle>();
                var wheels=(GameObject[])AccessTools.Field(typeof(GroundVehicle),"wheels").GetValue(unit);
                foreach(var axle in wheels)axle.transform.SetParent(root.transform,true);
                foreach(var t in root.GetComponentsInChildren<Turret>(true))DestroyImmediate(t.gameObject);
                var old=root.transform.Find("AFV8_APCUpfit");
                if(old)DestroyImmediate(old.gameObject);
                foreach(var setter in root.GetComponentsInChildren<SetGlobalParticles>(true))
                {
                    var f=AccessTools.Field(typeof(SetGlobalParticles),"systems");
                    f.SetValue(setter,((List<ParticleSystem>)f.GetValue(setter)).Where(p=>p).ToList());
                }
                // The closed deck is visual only. Keep the APC mesh on a null graphics device.
                // All three variants still need their colliders, sensors and network registration.
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    var filter=root.GetComponent<MeshFilter>();
                    if(!hull)hull=ClosedHull(filter.sharedMesh);
                    filter.sharedMesh=hull;
                }
                var def=Instantiate(apc);
                def.name=def.jsonKey=key;
                def.code=cargo?"LSV":ew?"EW":"REC";
                def.unitName=unit.unitName=cargo?"AFV8 LSV":ew?"AFV8 EW":"AFV8 Recon";
                def.description=cargo?"Unarmed mobile resupply vehicle carrying 4,000 kg of ammunition.":
                    ew?"Deploys while parked to disrupt one tracked hostile radar within line of sight. Requires friendly spotting.":
                    "Unarmed scout. A telescopic optical mast shares visual contacts while parked.";
                def.unitPrefab=root;
                unit.definition=def;
                Set(unit,"navigateToObjectives",false);
                Set(unit,"holdAtPlayerCommandedDestination",true);
                if(cargo)Logistics(unit,def,__0);
                else if(ew)ElectronicSupport(unit,def,__0);
                else Recon(unit,def);
                root.GetComponent<NetworkIdentity>().PrefabHash=cargo?0x6A086201:ew?0x6A086203:0x6A086202;
                Encyclopedia.Lookup.Add(key,def);
                ((INetworkDefinition)def).LookupIndex=__0.IndexLookup.Count;
                __0.IndexLookup.Add(def);
                __0.vehicles.Add(def);
                root.SetActive(true);
            }
        }
        static void Logistics(GroundVehicle unit,VehicleDefinition def,Encyclopedia e)
        {
            var truck=e.vehicles.Single(v=>v.jsonKey=="HLT-M");
            def.roleIdentity=truck.roleIdentity;
            def.vehicleType=truck.vehicleType;
            def.friendlyIcon=truck.friendlyIcon;
            def.hostileIcon=truck.hostileIcon;
            def.mapIcon=truck.mapIcon;
            def.mass=34000; def.height=3.35f;
            var load=Body.Pallets(unit);
            var re=unit.gameObject.AddComponent<Rearmer>();
            re.attachedUnit=unit;
            re.Range=truck.unitPrefab.GetComponent<Rearmer>().Range;
            re.Capacity=4000;
            Set(re,"accessTransform",load);
            var ai=unit.gameObject.AddComponent<RearmVehicleAI>();
            Set(ai,"vehicle",unit);
            Set(ai,"rearmer",re);
        }
        static void ElectronicSupport(GroundVehicle unit,VehicleDefinition def,Encyclopedia e)
        {
            def.mass=32000;def.height=3.4f;
            def.roleIdentity=Encyclopedia.Lookup["HLT-M"].roleIdentity;
            var station=unit.gameObject.AddComponent<EwStation>();
            station.unit=unit;
            Body.Array(station);
            var pod=e.weaponMounts.FirstOrDefault(x=>x && x.jsonKey=="JammingPod1")?.prefab?.GetComponentInChildren<JammingPod>(true);
            if(pod)station.strength=(AnimationCurve)AccessTools.Field(typeof(JammingPod),"rangeFalloff").GetValue(pod);
            if(station.strength==null)Debug.LogWarning("AFV8 EW: JammingPod1 unavailable, using reserve curve");
        }
        static void Recon(GroundVehicle unit,VehicleDefinition def)
        {
            def.mass=30000;def.height=3.55f;
            def.roleIdentity=Encyclopedia.Lookup["HLT-M"].roleIdentity;
            var mast=unit.gameObject.AddComponent<OpticalMast>();
            mast.unit=unit;
            Body.Scout(mast);
            var sensor=mast.sensor=mast.head.gameObject.AddComponent<TargetDetector>();
            sensor.SetAttachedUnit(unit);
            Set(sensor,"part",mast.head.GetComponent<UnitPart>());
            Set(sensor,"scanner",mast.scanner);
            Set(sensor,"visualRange",6000f);
            Set(sensor,"maxSpeed",250f);
            Set(sensor,"magnification",3f);
            Set(sensor,"checkInterval",2f);
            Set(sensor,"alertCheckInterval",2f);
            Set(sensor,"shared",true);
            var field=AccessTools.Field(typeof(TargetDetector),"rotators");
            field.SetValue(sensor,Array.CreateInstance(field.FieldType.GetElementType(),0));
            sensor.activated=false;
        }
    }
    public sealed class OpticalMast : MonoBehaviour
    {
        internal static Type DriverType;
        bool driving,handedBack,stowed;
        float stillTime;
        bool AtRest()=>unit.rb && unit.rb.linearVelocity.sqrMagnitude<.25f && !unit.IsSlung();
        internal void ToggleMast(){
            if(!unit || unit.disabled || !AtRest())return;
            stowed=!stowed && (extension>0 || stillTime>=1f);
            stillTime=1f;
        }
        bool Parked(){
            // PV suspends GroundVehicle and clears its job flag even at rest.
            // Never write that network flag or take over the AI's job.
            bool player=DriverType!=null && !unit.enabled &&
                GetComponent(DriverType) is Behaviour driver && driver.isActiveAndEnabled;
            if(driving && !player){
                stowed=false;
                handedBack=true;
            }
            driving=player;
            if(!player && unit.NetworknetworkStationary)handedBack=false;
            if(!player && !handedBack){
                stillTime=0;
                return unit.NetworknetworkStationary && unit.speed<.5f;
            }
            if(!AtRest() || unit.disabled){
                stillTime=0;
                stowed=handedBack=false;
                return false;
            }
            stillTime+=Time.deltaTime;
            return !stowed && stillTime>=1f;
        }
        public GroundVehicle unit;
        public TargetDetector sensor;
        public Transform outer,inner,head,pitch,scanner;
        const float Depression=-27f,Elevation=60f;
        float extension,angle,phase,attentionUntil,resumeAt;
        Unit contact;
        void Start(){
            if(!sensor)return;
            sensor.activated=false;
            sensor.onDetectTarget+=Observe;
        }
        void OnDestroy(){if(sensor)sensor.onDetectTarget-=Observe;}
        void Observe(Unit detected){
            if(!isActiveAndEnabled||!sensor||!sensor.activated||!detected||detected.disabled||Time.time<resumeAt)return;
            // Briefly follow a fresh visual contact, then continue the panoramic search.
            contact=detected;
            attentionUntil=Time.time+3.5f;
            resumeAt=attentionUntil+4f;
        }
        void Aim(float dt){
            float desired;
            if(contact&&!contact.disabled&&Time.time<attentionUntil){
                var dir=transform.InverseTransformDirection(contact.transform.position-pitch.position);
                float horizontal=Mathf.Sqrt(dir.x*dir.x+dir.z*dir.z);
                desired=Mathf.Clamp(Mathf.Atan2(dir.y,horizontal)*Mathf.Rad2Deg,Depression,Elevation);
                if(horizontal>.01f){
                    float bearing=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
                    head.localRotation=Quaternion.RotateTowards(head.localRotation,Quaternion.Euler(0,bearing,0),90f*dt);
                }
            }else{
                contact=null;
                head.Rotate(0,18f*dt,0,Space.Self);
                phase=Mathf.Repeat(phase+dt*.08f,1f);
                desired=Mathf.Lerp(Depression,Elevation,.5f+.5f*Mathf.Sin(phase*(2*Mathf.PI)-.389f));
            }
            angle=Mathf.MoveTowards(angle,desired,45f*dt);
            pitch.localRotation=Quaternion.AngleAxis(-angle,Vector3.right);
        }
        void Update()
        {
            if(!unit||!head||!outer||!inner||!sensor||!pitch||!scanner){
                if(sensor)sensor.activated=false;
                return;
            }
            bool up=Parked() && !unit.disabled && sensor.IsOperational();
            float target=up?1:0;
            if(extension!=target){
                extension=Mathf.MoveTowards(extension,target,Time.deltaTime*.42f);
                float t=Mathf.SmoothStep(0,1,extension);
                outer.localPosition=new Vector3(0,1.29f+t*.91f,-2.04f);
                inner.localPosition=new Vector3(0,1.36f+t*1.82f,-2.04f);
                head.localPosition=inner.localPosition;
            }
            sensor.activated=up && extension>=1;
            if(sensor.activated)Aim(Time.deltaTime);
            else{
                contact=null;
                phase=resumeAt=0;
                if(angle!=0){
                    angle=Mathf.MoveTowards(angle,0,70f*Time.deltaTime);
                    pitch.localRotation=Quaternion.AngleAxis(-angle,Vector3.right);
                }
                if(head.localRotation!=Quaternion.identity)head.localRotation=Quaternion.RotateTowards(head.localRotation,Quaternion.identity,100f*Time.deltaTime);
            }
        }
        void OnDisable(){
            driving=handedBack=stowed=false;
            stillTime=0;
            if(sensor)sensor.activated=false;
            if(pitch)pitch.localRotation=Quaternion.identity;
            angle=phase=resumeAt=0;
            contact=null;
        }
    }
    // The server sends the same Jam event that the stock pod sends. No patch on radars.
    public sealed class EwStation : MonoBehaviour
    {
        public GroundVehicle unit;
        public Transform crown, elements, rear, tips, blades;
        public UnitPart equipment;
        public AnimationCurve strength;
        readonly List<TrackingInfo> contacts=new List<TrackingInfo>();
        Unit contact;
        float nextScan, nextPulse, heading, extension;
        const float Range=6000;
        bool Visible(Unit other,FactionHQ hq)
        {
            if(!other || other.disabled || !other.NetworkHQ || other.NetworkHQ==hq ||
               !other.HasRadarEmission() || !other.radar || !other.radar.IsOperational() ||
               !hq.IsTargetBeingTracked(other))return false;
            var antenna=other.radar.GetScanPoint();
            if(!antenna)return false;
            var source=crown.position;
            return (antenna.position-source).sqrMagnitude<=Range*Range &&
                !Physics.Linecast(source,antenna.position,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
        }
        void Update()
        {
            if(!unit)return;
            bool intact=crown && elements && equipment && !equipment.IsDetached();
            bool deployed=intact && !unit.disabled && unit.NetworknetworkStationary && unit.speed<.5f;
            float travel=Mathf.MoveTowards(extension,deployed?1:0,Time.deltaTime*.55f);
            // A last contact behind the vehicle can require a half turn. Pause
            // at the bottom of the mast stroke until all six sockets line up.
            if(intact && !deployed && extension>=.41f && crown.localRotation!=Quaternion.identity)
                travel=Mathf.Max(.41f,travel);
            if(extension!=travel){
                extension=travel;
                float first=Mathf.SmoothStep(0,1,travel*1.45f);
                float second=Mathf.SmoothStep(0,1,(travel-.38f)/.62f);
                if(rear)rear.localPosition=Vector3.up*(1.257f+.78f*first);
                if(tips)tips.localPosition=Vector3.up*(1.267f+.78f*first+.77f*second);
                if(blades)blades.localPosition=Vector3.up*(1.253f+.57f*Mathf.SmoothStep(0,1,travel));
                // Extend the six elements before lifting the carrier. On stow
                // the carrier seats first, then the elements slide into the roof.
                if(intact){
                    var local=crown.localPosition;
                    local.y=1.364f+.955f*Mathf.SmoothStep(0,1,(travel-.41f)/.59f);
                    crown.localPosition=local;
                    elements.localPosition=Vector3.up*(.13f+.58f*Mathf.SmoothStep(0,1,travel/.41f));
                }
            }
            if(!intact){contact=null;return;}
            if(!deployed){contact=null;heading=0;}
            var rotation=Quaternion.Euler(0,heading,0);
            if(crown.localRotation!=rotation)
                crown.localRotation=Quaternion.RotateTowards(crown.localRotation,rotation,110f*Time.deltaTime);
            if(!deployed || extension<1 || !unit.IsServer || !unit.NetworkHQ || Time.time<nextPulse)return;
            nextPulse=Time.time+.22f;
            var hq=unit.NetworkHQ;
            if(!Visible(contact,hq))contact=null;
            if(!contact && Time.time>=nextScan){
                nextScan=Time.time+1;
                float best=float.MaxValue;
                hq.GetTargetsWithinRange(contacts,crown,Range,false);
                foreach(var info in contacts){
                    if(!info.TryGetUnit(out Unit candidate) || !candidate)continue;
                    float dist=(candidate.transform.position-crown.position).sqrMagnitude;
                    if(dist<best && Visible(candidate,hq)){best=dist;contact=candidate;}
                }
                contacts.Clear();
            }
            if(!contact){heading=0;return;}
            var dir=unit.transform.InverseTransformDirection(contact.transform.position-crown.position);
            heading=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            if(Quaternion.Angle(crown.localRotation,Quaternion.Euler(0,heading,0))>6)return;
            float amount=strength!=null?strength.Evaluate(dir.magnitude):Mathf.Lerp(.4f,.08f,dir.magnitude/Range);
            if(amount>0)contact.Jam(new Unit.JamEventArgs{jammingUnit=unit,jamAmount=amount});
        }
        void OnDisable(){contact=null;heading=0;}
    }
}
