using System;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace Jpt.GroundUnits.Warlord
{
    [BepInPlugin("jpt.groundunits.warlord","VXT-42 Warlord Phalanx Mk.III","0.1.12")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class Warlord : BaseUnityPlugin
    {
        const string Key="jp_vxt42_warlord";
        const string Display="VXT-42 Warlord Phalanx Mk.III";
        static Warlord self;
        Harmony patches;
        void Awake(){
            self=this;
            patches=new Harmony("jpt.groundunits.warlord");
            patches.Patch(AccessTools.Method(typeof(Missile),"TargetIDChanged"),
                postfix:new HarmonyMethod(typeof(Phalanx),nameof(Phalanx.OnTarget)));
            patches.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix:new HarmonyMethod(typeof(Warlord),nameof(Register)){priority=Priority.VeryLow});
            patches.Patch(AccessTools.Method(typeof(CarriedUnit),nameof(CarriedUnit.Initialize)),
                postfix:new HarmonyMethod(typeof(Warlord),nameof(Stow)));
        }
        void OnDestroy()=>patches?.UnpatchSelf();
        static Stream Data(string id)=>typeof(Warlord).Assembly.GetManifestResourceStream(id)??throw new FileNotFoundException(id);
        static Mesh Surface(BinaryReader br,string label,out Mesh low){
            int count=br.ReadInt32(),nt=br.ReadInt32(),nf=br.ReadInt32();
            var pos=new Vector3[count];var uv=new Vector2[count];
            for(int i=0;i<count;i++){
                pos[i]=new Vector3(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());
                uv[i]=new Vector2(br.ReadSingle(),br.ReadSingle());
            }
            Mesh Make(int size,string suffix){
                var idx=new int[size];for(int i=0;i<size;i++)idx[i]=br.ReadUInt16();
                var map=new int[count];
                var points=new System.Collections.Generic.List<Vector3>();
                var coords=new System.Collections.Generic.List<Vector2>();
                for(int i=0;i<size;i++){
                    int j=idx[i];
                    if(map[j]==0){points.Add(pos[j]);coords.Add(uv[j]);map[j]=points.Count;}
                    idx[i]=map[j]-1;
                }
                var mesh=new Mesh{name=label+suffix};
                mesh.SetVertices(points);mesh.SetUVs(0,coords);mesh.triangles=idx;
                mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
                if(size!=nt)mesh.Optimize();
                return mesh;
            }
            var result=Make(nt," near");
            low=nt==nf?result:Make(nf," far");
            if(nt==nf)br.BaseStream.Position+=nf*2;
            return result;
        }
        // Tint the installed albedo once per template. Keep the native detail, glass and metal maps.
        static Material ForestStation(Material stock){
            var slot=stock.HasTexture("_BaseMap")?"_BaseMap":"_BaseColor";
            if(!stock.HasTexture(slot)||!stock.GetTexture(slot))return stock;
            var source=stock.GetTexture(slot);
            int w=Math.Min(1024,source.width),h=Math.Min(1024,source.height);
            var previous=RenderTexture.active;
            var temp=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var atlas=new Texture2D(w,h,TextureFormat.RGBA32,true){name="VXT42 station forest",anisoLevel=4};
            try{
                Graphics.Blit(source,temp);
                RenderTexture.active=temp;
                atlas.ReadPixels(new Rect(0,0,w,h),0,0,false);
                var pixels=atlas.GetPixels32();
                // Same four paint swatches as atlas.py, scaled down for the
                // station's small panels. Preserve factory shading and chips.
                var dark=new Color32(40,46,41,255);
                var moss=new Color32(54,64,51,255);
                var olive=new Color32(72,80,60,255);
                var sage=new Color32(93,96,73,255);
                static int Block(int x,int y){
                    unchecked{
                        uint v=(uint)(x*73856093 ^ y*19349663 ^ 420);
                        v^=v>>16;v*=0x7feb352d;v^=v>>15;
                        return (int)(v&255)-128;
                    }
                }
                for(int i=0;i<pixels.Length;i++){
                    var c=pixels[i];
                    if(c.b>c.r+5 || c.g<42 || c.r>c.g+46)continue;
                    int x=i%w,y=i/w;
                    int field=Block(x/24,y/24)+Block(x/12,y/12)/2+Block(x/5,y/5)/4;
                    var tint=field < -114?dark:field < -40?moss:field > 84?sage:olive;
                    float t=Mathf.InverseLerp(42,82,c.g);
                    float light=(c.r+2*c.g+c.b)*.25f;
                    float gain=Mathf.Clamp(light/146f,.47f,1.4f);
                    pixels[i]=new Color32((byte)Mathf.Lerp(c.r,tint.r*gain,t),
                        (byte)Mathf.Lerp(c.g,tint.g*gain,t),(byte)Mathf.Lerp(c.b,tint.b*gain,t),c.a);
                }
                atlas.SetPixels32(pixels);atlas.Apply(true,true);
                var paint=new Material(stock){name="MBT2 | Warlord Forest"};
                paint.SetTexture(slot,atlas);
                return paint;
            }catch{Destroy(atlas);throw;}
            finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(temp);}
        }

        static void Appearance(Transform[] nodes,Transform auxiliary){
            using var stream=Data("Forest.png");
            byte[] bytes;using(var reader=new BinaryReader(stream))bytes=reader.ReadBytes((int)stream.Length);
            var atlas=new Texture2D(2,2,TextureFormat.RGBA32,true){name="VXCOM Forest",anisoLevel=4};
            if(!atlas.LoadImage(bytes,true))throw new InvalidDataException("Forest");
            var paint=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Warlord Forest"};
            paint.SetTexture("_BaseMap",atlas);paint.SetColor("_BaseColor",Color.white);
            paint.SetFloat("_Metallic",.10f);paint.SetFloat("_Smoothness",.31f);
            using var br=new BinaryReader(Data("warlord.bin"));
            var near=new Renderer[nodes.Length+5];var far=new Renderer[nodes.Length+5];
            for(int i=0;i<nodes.Length;i++){
                var node=nodes[i];
                node.GetComponent<MeshFilter>().sharedMesh=Surface(br,"VX42 "+i,out var low);
                near[i]=node.GetComponent<MeshRenderer>();near[i].sharedMaterial=paint;
                if(i<2){
                    var other=node.Find(i==0?"MBT_chassis_LOD1":"MBT_turret_LOD1");
                    other.localPosition=Vector3.zero;other.localRotation=Quaternion.identity;
                    other.GetComponent<MeshFilter>().sharedMesh=low;
                    far[i]=other.GetComponent<MeshRenderer>();far[i].sharedMaterial=paint;
                }else far[i]=near[i];
            }
            near[nodes.Length]=far[nodes.Length]=nodes[0].Find("MBT_tread").GetComponent<MeshRenderer>();
            near[nodes.Length+1]=far[nodes.Length+1]=nodes[4].Find("Rotary 20mm").GetComponent<MeshRenderer>();
            // These renderers retain the stock meshes and material in both LODs.
            near[nodes.Length+2]=far[nodes.Length+2]=auxiliary.parent.GetComponent<MeshRenderer>();
            near[nodes.Length+3]=far[nodes.Length+3]=auxiliary.GetComponent<MeshRenderer>();
            near[nodes.Length+4]=far[nodes.Length+4]=nodes[5].Find("MBT1 barrel").GetComponent<MeshRenderer>();
            var stationPaint=ForestStation(near[nodes.Length+2].sharedMaterial);
            near[nodes.Length+2].sharedMaterial=near[nodes.Length+3].sharedMaterial=stationPaint;
            var group=nodes[0].GetComponent<LODGroup>();
            group.SetLODs(new[]{new LOD(.085f,near),new LOD(.001f,far)});
            group.RecalculateBounds();
        }
        static void Exit(Gun gun,Vector3 at){
            foreach(var muzzle in Traverse.Create(gun).Field("muzzles").GetValue<Transform[]>()){
                if(muzzle && muzzle!=gun.transform && muzzle.IsChildOf(gun.transform))muzzle.position=gun.transform.TransformPoint(at);
            }
            foreach(var fx in gun.GetComponentsInChildren<ParticleSystem>(true))
                if(fx.transform!=gun.transform && fx.transform.parent==gun.transform)fx.transform.localPosition=at;
        }
        static WeaponStation[] Stations(Transform pivot)=>
            Traverse.Create(pivot.GetComponent<Turret>()).Field("weaponStations").GetValue<WeaponStation[]>();

        // The trailer asset combines the radar, housing and barrels in a single mesh.
        // Select the forward rings once on the template. Keep stock UVs and material.
        const float RotaryExit=1.37f;
        static Mesh StockSection(Mesh stock,string label,Func<Vector3,bool> include,Func<Bounds,Vector3> placement){
            var mesh=Japensou.NuclearOption.Assets.NativeMeshCopy.Read(stock);
            try{
                var points=mesh.vertices;
                var indices=mesh.triangles;
                var selected=new System.Collections.Generic.List<int>();
                for(int i=0;i<indices.Length;i+=3){
                    if(!include(points[indices[i]])||!include(points[indices[i+1]])||!include(points[indices[i+2]]))continue;
                    selected.Add(indices[i]);selected.Add(indices[i+1]);selected.Add(indices[i+2]);
                }
                if(selected.Count==0)throw new InvalidDataException("Missing "+label+" on "+stock.name);
                var ids=selected.Distinct().ToArray();
                var bounds=new Bounds(points[ids[0]],Vector3.zero);
                foreach(var id in ids)bounds.Encapsulate(points[id]);
                var offset=placement(bounds);
                var uv=mesh.uv;var normals=mesh.normals;var tangents=mesh.tangents;
                var remap=new int[points.Length];
                for(int i=0;i<ids.Length;i++)remap[ids[i]]=i;
                mesh.Clear(false);
                mesh.name=label;
                mesh.vertices=ids.Select(i=>points[i]+offset).ToArray();
                mesh.uv=ids.Select(i=>uv[i]).ToArray();
                if(normals.Length==points.Length)mesh.normals=ids.Select(i=>normals[i]).ToArray();
                if(tangents.Length==points.Length)mesh.tangents=ids.Select(i=>tangents[i]).ToArray();
                mesh.triangles=selected.Select(i=>remap[i]).ToArray();
                if(normals.Length!=points.Length)mesh.RecalculateNormals();
                if(tangents.Length!=points.Length)mesh.RecalculateTangents();
                self.Logger.LogInfo(label+" from "+stock.name+" tris="+selected.Count/3+" "+mesh.bounds.ToString("F4"));
                return mesh;
            }catch{Destroy(mesh);throw;}
        }
        static void InstallCluster(Gun donor,Gun gun){
            var mesh=StockSection(donor.GetComponent<MeshFilter>().sharedMesh,"VXT42 native rotary",p=>p.z>=1.48f,b=>{
                if(b.size.x>.31f||b.size.y>.31f||b.size.z<1f)
                    throw new InvalidDataException("Unexpected C-RAM section "+b);
                return new Vector3(-b.center.x,-b.center.y,RotaryExit-b.max.z);
            });
            var rotor=new GameObject("Rotary 20mm",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            rotor.SetParent(gun.transform,false);
            rotor.GetComponent<MeshFilter>().sharedMesh=mesh;
            rotor.GetComponent<MeshRenderer>().sharedMaterial=donor.GetComponent<MeshRenderer>().sharedMaterial;
            var settings=Traverse.Create(gun);
            settings.Field("spinTransform").SetValue(rotor);
            settings.Field("spinRate").SetValue(Traverse.Create(donor).Field("fireRate").GetValue<float>());
        }

        static Gun InstallCoax(Encyclopedia catalog,GroundVehicle unit,Transform main,out Transform cradle){
            // MBT1 uses the gun object itself as the muzzle. Its visual barrel lives on the turret mesh.
            var turret=catalog.vehicles.Single(d=>d.jsonKey=="MBT1").unitPrefab.transform.Find("MBT_turret");
            var source=turret.Find("MBT_gun/coaxGun").GetComponent<Gun>();
            cradle=new GameObject("Coax cradle",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            cradle.SetParent(main,false);
            cradle.localPosition=new Vector3(.22f,.0249f,0);
            var coax=Instantiate(source,cradle,false);
            coax.name="VXT42 coax 12.7";
            coax.attachedUnit=unit;
            coax.transform.localPosition=Vector3.forward*1.23f;
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return coax;

            // Preserve the stock offset between the end of the tube and the flash.
            var origin=turret.InverseTransformPoint(source.transform.position);
            bool OnBarrel(Vector3 vertex){
                var p=vertex-origin;
                return p.z>=-.61f && p.z<=0 && p.x*p.x+p.y*p.y<.075f*.075f;
            }
            var mesh=StockSection(turret.GetComponent<MeshFilter>().sharedMesh,"VXT42 MBT1 coax",OnBarrel,b=>{
                if(b.size.x>.14f||b.size.y>.14f||b.size.z<.50f||b.max.z<origin.z-.04f)
                    throw new InvalidDataException("Unexpected MBT1 coax section "+b);
                return -origin;
            });
            var barrel=new GameObject("MBT1 barrel",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            barrel.SetParent(cradle,false);
            barrel.localPosition=coax.transform.localPosition;
            barrel.GetComponent<MeshFilter>().sharedMesh=mesh;
            barrel.GetComponent<MeshRenderer>().sharedMaterial=turret.GetComponent<MeshRenderer>().sharedMaterial;
            return coax;
        }

        static Transform Armament(Encyclopedia catalog,GroundVehicle unit,Transform yaw,Transform main,Transform ring,Transform pivot,out Transform coaxTransform){
            var roof=pivot.GetComponent<Gun>();
            var coax=InstallCoax(catalog,unit,main,out coaxTransform);
            // Clone the complete native turret before converting the original to 20 mm.
            // Unity remaps the station, pivots and muzzle to the new subtree.
            var mount=Instantiate(ring,yaw,false);
            mount.name="VXT42 Type-12 station";
            mount.localRotation=Quaternion.identity;
            mount.localScale=Vector3.one*.78f;
            // Stock pivot is above the underside. Seat the foot on the aft pad (406 cm).
            float foot=ring.GetComponent<MeshFilter>().sharedMesh.bounds.min.y*mount.localScale.y;
            mount.localPosition=new Vector3(-.66f,.9605f-foot,-2.25f);
            var auxiliary=mount.Find("mgGun").GetComponent<Gun>();
            if(!Stations(mount).Single().Weapons.SequenceEqual(new Weapon[]{auxiliary}))
                throw new InvalidDataException("VXT42 roof station binding");
            auxiliary.name="VXT42 roof 12.7";
            auxiliary.attachedUnit=unit;
            var settings=Traverse.Create(auxiliary);
            settings.Field("magazineCapacity").SetValue(250);
            settings.Field("magazines").SetValue(5);
            var rc=ring.GetComponent<BoxCollider>();rc.center=new Vector3(-.015f,.34f,0);rc.size=new Vector3(.93f,.69f,.58f);
            pivot.localPosition=new Vector3(0,.54f,0);
            var coaxStation=new WeaponStation(unit,false,false,false,false){
                Weapons=new System.Collections.Generic.List<Weapon>{coax},
                Turrets=new System.Collections.Generic.List<Turret>(),WeaponInfo=coax.info
            };
            Traverse.Create(yaw.GetComponent<Turret>()).Field("weaponStations").SetValue(Stations(yaw).Concat(new[]{coaxStation}).ToArray());

            // The remote turret retains its own elevation and safety references.
            // Copy only weapon settings and shared assets, never scene transforms.
            var rotary=catalog.vehicles.Single(v=>v.jsonKey=="CRAMTrailer1").unitPrefab
                .GetComponentsInChildren<Gun>(true).Single(g=>g.info && g.info.name=="Gun20mm_CIWS");
            foreach(var name in new[]{"tracerColor","tracerRatio","tracerSize","bulletSelfDestruct","bulletSpread",
                "fireRate","reloadTime","magazineCapacity","magazines","fireSounds","fireStart","fireSustained","fireEnd",
                "volume","pitch","pitchVariation","modifyPitch","startPitchMultiplier","pitchClimbRate","reloadSound",
                "impactEffectGround","impactEffectConcrete","impactEffectArmor","impactEffectWater","selfDestructEffect"}){
                var field=AccessTools.Field(typeof(Gun),name);
                field.SetValue(roof,field.GetValue(rotary));
            }
            Stations(ring).Single(s=>s.Weapons.Contains(roof)).WeaponInfo=roof.info=rotary.info;
            Exit(roof,Vector3.forward*RotaryExit);
            if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                InstallCluster(rotary,roof);
            return auxiliary.transform;
        }
        // Keep the native UnitPart and collider objects for damage. Replace only
        // the two convex envelopes whose profiles differ from the stock vehicle.
        static void Envelope(Transform node,params Vector4[] sections){
            var m=new Mesh{name="VX42 collision "+node.name};
            var pts=new Vector3[sections.Length*4];
            var idx=new System.Collections.Generic.List<int>();
            void Quad(int a,int b,int c,int d){idx.AddRange(new[]{a,b,c,a,c,d});}
            for(int j=0;j<sections.Length;j++){
                var r=sections[j];int i=j*4;
                pts[i]=new Vector3(-r.y,r.z,r.x);pts[i+1]=new Vector3(r.y,r.z,r.x);
                pts[i+2]=new Vector3(r.y,r.w,r.x);pts[i+3]=new Vector3(-r.y,r.w,r.x);
                if(j>0)for(int k=0;k<4;k++){
                    int a=i+k,b=i+(k+1)%4;
                    Quad(a-4,b-4,b,a);
                }
            }
            Quad(3,2,1,0);int last=pts.Length-4;Quad(last,last+1,last+2,last+3);
            m.vertices=pts;m.triangles=idx.ToArray();m.RecalculateBounds();
            var col=node.GetComponent<MeshCollider>();col.sharedMesh=null;col.convex=true;col.sharedMesh=m;
        }
        static Mesh hullMesh,turretMesh,travelMesh;
        static void Stow(CarriedUnit __instance,UnitDefinition __0){
            if(!__0 || __0.jsonKey!=Key || !turretMesh)return;
            // Only the two flexible aerials extend above the 1.20 m sockets.
            // Keep a single travel mesh for the menu and all carried copies.
            if(!travelMesh){
                travelMesh=Instantiate(turretMesh);
                var points=travelMesh.vertices;
                for(int i=0;i<points.Length;i++)
                    if(points[i].y>1.20f)points[i].y=1.20f+(points[i].y-1.20f)*.18f;
                travelMesh.vertices=points;
                travelMesh.RecalculateBounds();
            }
            // CarriedUnit flattens the renderers. Center the asymmetric
            // footprint (-4.015 to +6.28 m) inside the booked rectangle.
            var filters=__instance.GetComponentsInChildren<MeshFilter>(true);
            // UnitCargo copies enabled renderers without the source LODGroup.
            // Keep only one level of each part when both made it into the bay.
            bool hasHull=filters.Any(f=>f.sharedMesh==hullMesh);
            bool hasTurret=filters.Any(f=>f.sharedMesh==turretMesh);
            foreach(var filter in filters){
                if(filter.transform.parent!=__instance.transform)continue;
                if((hasHull && filter.name=="MBT_chassis_LOD1") ||
                   (hasTurret && filter.name=="MBT_turret_LOD1")){
                    filter.sharedMesh=null;
                    filter.gameObject.SetActive(false);
                    continue;
                }
                if(filter.sharedMesh==turretMesh || filter.name=="MBT_turret_LOD1")
                    filter.sharedMesh=travelMesh;
                filter.transform.localPosition-=new Vector3(.004f,0,1.13f);
            }
        }
        // UnitCargo owns the vehicle. Courier selects the delivery mode per
        // carried item and suppresses the canopies only for retro deployments.
        static void ConfigureDrop(Encyclopedia catalog, GroundVehicle vehicle, Transform holder){
            var donor=catalog.vehicles.Single(v=>v && v.jsonKey=="6x6_1_APC");
            var rig=Traverse.Create(donor.unitPrefab.GetComponent<GroundVehicle>())
                .Field("parachuteSystem").GetValue<GameObject>();
            var copy=Instantiate(rig,holder,false);
            copy.name="VXT42 airborne rig";
            var system=copy.GetComponent<CargoDeploymentSystem>();
            if(!system)throw new InvalidDataException("Missing VXT42 deployment system");
            var chutes=Traverse.Create(system).Field("listParachutes")
                .GetValue<System.Collections.Generic.List<Parachute>>();
            if(chutes==null || chutes.Count!=6 ||
                chutes.Any(c=>!c || !c.transform.IsChildOf(copy.transform)))
                throw new InvalidDataException("Invalid VXT42 parachute assembly");
            // Native Initialize scales drag with mass. Match canopy inertia
            // and suspension on our private copy, once, before any releases.
            float scale=vehicle.definition.mass/10000f;
            foreach(var canopy in chutes){
                var t=Traverse.Create(canopy);
                foreach(string key in new[]{"canopyMass","lineSpring"}){
                    var field=t.Field(key);
                    field.SetValue(field.GetValue<float>()*scale);
                }
            }
            copy.SetActive(true);
            Traverse.Create(vehicle).Field("parachuteSystem").SetValue(copy);
        }
        // Gameplay profile. Keep the native damage model and hit zones.
        // UnitDefinition.CacheMass reads the UnitParts again, including the
        // turret. Assign the difference once, before cloning into a mission.
        const float CombatMass=64000f;
        static void Balance(GroundVehicle vehicle,Transform yaw){
            var hull=vehicle.GetComponent<UnitPart>();
            var turret=yaw.GetComponent<UnitPart>();
            var parts=vehicle.GetComponentsInChildren<UnitPart>(true);
            float delta=CombatMass-parts.Sum(p=>p.mass);
            void Protect(UnitPart part,float extra,float threshold,float tolerance){
                part.mass+=extra;
                var a=part.GetArmorProperties();
                a.pierceArmor=threshold;
                a.pierceTolerance=tolerance;
            }
            Protect(hull,delta*.6f,750f,4f);
            Protect(turret,delta*.4f,1000f,3.8f);
            var def=vehicle.definition;
            // The template is inactive here. Include child modules even
            // before the game calls CacheMass on the active prefab.
            def.mass=parts.Sum(p=>p.mass);
            if(Mathf.Abs(def.mass-CombatMass)>1f)throw new InvalidDataException("VXT42 part mass");
            def.value=14.5f;
            var drive=Traverse.Create(vehicle);
            drive.Field("topSpeedOnroad").SetValue(72f);
            drive.Field("topSpeedOffroad").SetValue(60f);
        }
        static void Register(Encyclopedia __0){
            if(Encyclopedia.Lookup.ContainsKey(Key))return;
            var holder=new GameObject("VX42 template");
            holder.SetActive(false); DontDestroyOnLoad(holder);
            try{
                var donor=__0.vehicles.Single(v=>v.jsonKey=="MBT");
                var root=Instantiate(donor.unitPrefab,holder.transform,false);
                var unit=root.GetComponent<GroundVehicle>();root.name=Key;
                var hull=root.transform;var yaw=hull.Find("MBT_turret");
                var main=yaw.Find("MBT_gun");var tube=main.Find("barrel");
                var ring=yaw.Find("mgTurret");var gun=ring.Find("mgGun");
                yaw.localPosition=new Vector3(0,.23f,.16f);
                main.localPosition=new Vector3(0,.4546f,.80f);
                tube.localPosition=Vector3.zero;
                ring.localPosition=new Vector3(.58f,.94f,-.58f);
                yaw.Find("scanner").localPosition=new Vector3(0,1.04f,-.25f);
                Exit(main.GetComponent<Gun>(),new Vector3(0,0,5.32f));
                tube.Find("muzzleSmoke").localPosition=new Vector3(0,0,5.32f);
                var rack=yaw.Find("mbt_turretAmmo");rack.localPosition=new Vector3(0,.55f,-2.10f);
                var rackBox=rack.GetComponent<BoxCollider>();rackBox.center=Vector3.zero;rackBox.size=new Vector3(2.23f,.58f,1.5f);
                var engine=hull.Find("MBT_engine");engine.localPosition=new Vector3(0,-.28f,-2.88f);
                engine.GetComponent<BoxCollider>().size=new Vector3(3.35f,.93f,1.35f);
                Envelope(hull,new Vector4(-3.56f,1.77f,-.37f,.26f),new Vector4(-2.39f,1.91f,-1.13f,.29f),
                    new Vector4(2.03f,1.94f,-1.13f,.01f),new Vector4(3.65f,1.82f,-.41f,-.18f));
                Envelope(yaw,new Vector4(-3.02f,1.14f,.47f,.83f),new Vector4(-1.42f,1.81f,.11f,.87f),
                    new Vector4(.45f,1.79f,.08f,.82f),new Vector4(1.67f,.98f,.22f,.46f));
                // WeaponStation.Ready has its own cadence gate, independent of Gun.
                var cannon=main.GetComponent<Gun>();
                var privateInfo=Instantiate(cannon.info);
                privateInfo.name="VXT42 autoloader";
                privateInfo.fireInterval=2f;
                cannon.info=privateInfo;
                foreach(var station in Traverse.Create(yaw.GetComponent<Turret>()).Field("weaponStations").GetValue<WeaponStation[]>())
                    if(station.Weapons.Contains(cannon))station.WeaponInfo=privateInfo;
                var loader=Traverse.Create(cannon);
                loader.Field("startLoaded").SetValue(true);
                loader.Field("magazineCapacity").SetValue(3);
                loader.Field("magazines").SetValue(13);
                loader.Field("reloadTime").SetValue(11f);
                loader.Field("fireRate").SetValue(30f);
                var auxiliary=Armament(__0,unit,yaw,main,ring,gun,out var coax);
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null){
                    Appearance(new[]{hull,yaw,tube,ring,gun,coax},auxiliary);
                    // RetroKit scores meshes by name. Match the visible hull before MBT_chassis_LOD1.
                    hullMesh=hull.GetComponent<MeshFilter>().sharedMesh;
                    hullMesh.name="VXT42 hull";
                    turretMesh=yaw.GetComponent<MeshFilter>().sharedMesh;
                }
                root.AddComponent<Phalanx>().Configure(unit,yaw,main);
                var def=Instantiate(donor);
                def.name=def.jsonKey=Key;def.unitName=unit.unitName=Display;def.code="VXT-42";
                def.description="64 t assault tank with reinforced turret. Three-round 130 mm autoloader, 11 s magazine change and coaxial 12.7 mm gun. Independent 20 mm and 12.7 mm roof turrets. Two Phalanx charges per side. Vulnerable from the rear and above. One per C-75 Mercator.";
                def.height=3.5f;def.width=4.16f;def.length=10.4f;def.unitPrefab=root;unit.definition=def;
                Balance(unit,yaw);
                ConfigureDrop(__0,unit,holder.transform);
                root.GetComponent<NetworkIdentity>().PrefabHash=0x56A42001;
                ((INetworkDefinition)def).LookupIndex=__0.IndexLookup.Count;
                __0.IndexLookup.Add(def);__0.vehicles.Add(def);Encyclopedia.Lookup.Add(Key,def);root.SetActive(true);
                self.Logger.LogInfo("Registered "+Key);
            }catch(Exception ex){DestroyImmediate(holder);self.Logger.LogError(ex);}
        }
    }

}
