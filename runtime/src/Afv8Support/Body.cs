using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;

namespace Jpt.GroundUnits.Support
{
    // Cabin sides retain AFV8_b. Roof gear uses the dedicated support atlas.
    // Both maps are authored in 1024px image space, origin at top left.
    internal sealed class Body
    {
        static readonly Rect paint=new Rect(9,853,122,38), armor=new Rect(93,773,80,82), flank=new Rect(9,769,82,82), silver=new Rect(358,158,7,9), steel=new Rect(349,149,37,29),
            stripe=new Rect(357,559,33,10),
            lid=new Rect(99,683,70,70),
            grille=new Rect(151,492,23,67), glass=new Rect(62,37,9,12);
        readonly List<Vector3> v=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<int> tris=new List<int>();
        int equipmentStart=-1;
        bool Detail=>equipmentStart>=0;
        Body(bool equipment=false){if(equipment)equipmentStart=0;}
        Rect Surface(Rect r){
            if(!Detail)return r;
            if(r==paint||r==armor||r==flank||r==enamel)return Map.Green;
            if(r==metal||r==steel)return Map.Metal;
            if(r==black)return Map.Black;
            if(r==silver)return Map.Alloy;
            if(r==rubber)return Map.Seal;
            if(r==band)return Map.Amber;
            if(r==vent||r==grille)return Map.Vent;
            if(r==glass)return Map.Window;
            if(r==hatch||r==lid)return Map.Hatch;
            return r;
        }
        static Vector2 Pixel(float x,float y)=>new Vector2(x,1024-y)/1024;
        void Planar(int first,int count,Rect r,float x,float z,float width,float length,bool front=false){
            for(int k=first;k<first+count;k++){
                var pt=v[k];
                uv[k]=Pixel(r.center.x+(front?-1:1)*(pt.x-x)*r.width/width,
                            r.center.y+(front?1:-1)*(pt.z-z)*r.height/length);
            }
        }
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Rect r)
        {
            r=Surface(r);
            if(Detail && r==Map.Blade)
                r=new Rect(r.xMax,r.y,-r.width,r.height);
            int i=v.Count;
            v.AddRange(new[]{a,b,c,d});
            uv.AddRange(new[]{new Vector2(r.xMin,1024-r.yMax)/1024,new Vector2(r.xMax,1024-r.yMax)/1024,
                              new Vector2(r.xMax,1024-r.yMin)/1024,new Vector2(r.xMin,1024-r.yMin)/1024});
            tris.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
        }
        void Box(float x,float y,float z,float w,float h,float l,Rect side,Rect? top=null,float bevel=0)
        {
            Vector3 p=new Vector3(x,y,z),a=Vector3.right*w*.5f,b=Vector3.up*h*.5f,c=Vector3.forward*l*.5f;
            var d=Vector3.right*bevel;
            Face(p-a-b-c,p-a+b-c+d,p+a+b-c-d,p+a-b-c,side);
            Face(p+a-b+c,p+a+b+c-d,p-a+b+c+d,p-a-b+c,side);
            Face(p-a-b+c,p-a+b+c+d,p-a+b-c+d,p-a-b-c,side);
            Face(p+a-b-c,p+a+b-c-d,p+a+b+c-d,p+a-b+c,side);
            Face(p-a+b-c+d,p-a+b+c+d,p+a+b+c-d,p+a+b-c-d,top??side);
            Face(p-a-b+c,p-a-b-c,p+a-b-c,p+a-b+c,steel);
            if(Detail && top.HasValue && top!=Map.Rail)
                Planar(v.Count-8,4,Surface(top.Value),x,z,w-2*bevel,l);
            if(Detail && (side==glass || side==vent)){
                var r=Surface(side);
                for(int k=v.Count-20;k<v.Count-16;k++){
                    uv[k]=Pixel(r.center.x-(v[k].x-x)*r.width/w,r.center.y-(v[k].y-y)*r.height/h);
                }
            }
        }
        Transform Make(GroundVehicle u,string name,Vector3 position,Vector3 collider,Vector3 center,float mass)
        {
            var g=new GameObject(name){layer=u.gameObject.layer};
            g.transform.SetParent(u.transform,false);
            g.transform.localPosition=position;
            var mesh=new Mesh{name=name};
            mesh.SetVertices(v);mesh.SetUVs(0,uv);
            var native=u.GetComponent<MeshRenderer>().sharedMaterial;
            var renderer=g.AddComponent<MeshRenderer>();
            if(paneStart>=0){
                mesh.subMeshCount=2;
                mesh.SetTriangles(tris,0,paneStart,0);
                mesh.SetTriangles(tris,paneStart,tris.Count-paneStart,1);
                renderer.sharedMaterials=new[]{EquipmentFinish.Get(native),EquipmentFinish.OpticalCover()};
            }else if(equipmentStart>0){
                mesh.subMeshCount=2;
                mesh.SetTriangles(tris,0,equipmentStart,0);
                mesh.SetTriangles(tris,equipmentStart,tris.Count-equipmentStart,1);
                renderer.sharedMaterials=new[]{native,EquipmentFinish.Get(native)};
            }else{
                mesh.SetTriangles(tris,0);
                renderer.sharedMaterial=Detail?EquipmentFinish.Get(native):native;
            }
            mesh.RecalculateNormals();
            if(paneStart>=0){
                var normals=mesh.normals;
                for(int k=windowVertex;k<v.Count;k++){
                    float lateral=v[k].x/.322f,t=(v[k].y-.366f)/.092f;
                    normals[k]=new Vector3(.052f*lateral,.115f+.119f*t,1f).normalized;
                }
                mesh.normals=normals;
            }
            mesh.RecalculateTangents();
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            if(mass>0){
                var box=g.AddComponent<BoxCollider>();box.size=collider;box.center=center;
                var part=g.AddComponent<UnitPart>();part.parentUnit=u;part.mass=mass;
                AccessTools.Field(typeof(UnitPart),"hitPoints").SetValue(part,100f);
                AccessTools.Field(typeof(UnitPart),"rb").SetValue(part,u.rb);
            }
            return g.transform;
        }
        static readonly Rect rubber=new Rect(354,158,24,17), black=new Rect(214,381,16,16),
            label=new Rect(629,122,34,34), hatch=new Rect(685,789,33,38),
            vent=new Rect(85,93,37,12), 
            band=new Rect(363,514,16,6), enamel=new Rect(112,786,44,44), metal=new Rect(350,153,13,11);
        void Rotate(int start,Vector3 origin,float x,float y=0,float z=0){
            var rot=Quaternion.Euler(x,y,z);
            for(int i=start;i<v.Count;i++)v[i]=origin+rot*(v[i]-origin);
        }
        // A clipped rectangular cross-section, with a sloping waist and roof shoulders.
        void Case(float x,float y,float z,float width,float height,float length,float cut,float taper,Rect wall,Rect roof)
        {
            Vector3 P(float a,float b,float h)=>new Vector3(x+a,y+h,z+b);
            Vector3[] Ring(float w,float l,float h){
                w*=.5f;l*=.5f;
                return new[]{P(-w+cut,-l,h),P(-w,-l+cut,h),P(-w,l-cut,h),P(-w+cut,l,h),
                             P(w-cut,l,h),P(w,l-cut,h),P(w,-l+cut,h),P(w-cut,-l,h)};
            }
            var bot=Ring(width,length,0);
            var top=Ring(width-taper*2,length-taper,height);
            for(int i=0;i<8;i++){
                int j=(i+1)%8;
                var skin=i%2==1?wall:enamel;
                if(Detail && roof==Map.Roof && i%2==1)skin=Map.Skirt;
                if(Detail && wall==Map.Blade && (i==3||i==7))skin=enamel;
                Face(bot[i],bot[j],top[j],top[i],skin);
            }
            Face(top[0],top[3],top[4],top[7],roof);
            Face(top[0],top[1],top[2],top[3],wall);
            Face(top[4],top[5],top[6],top[7],wall);
            Face(bot[7],bot[4],bot[3],bot[0],steel);
            Face(bot[3],bot[2],bot[1],bot[0],steel);
            Face(bot[7],bot[6],bot[5],bot[4],steel);
        }
        // Profiles run from bottom to top. Only the last cap is visible on mounted equipment.
        void Drum(float x,float y,float z,float h,float a,float b,Rect r,int sides=10,bool cap=false)
        {
            Vector3 pt(float radius,int i,float offset){
                float t=(i+.5f)*2*Mathf.PI/sides;
                return new Vector3(x+radius*Mathf.Sin(t),y+offset,z+radius*Mathf.Cos(t));
            }
            var surface=Surface(r);
            Rect end=surface;
            if(Detail){
                if(surface==Map.Green)surface=h>.24f?Map.Pole:Map.Band;
                if(surface==Map.Metal)surface=h>.2f?Map.Shaft:Map.Clamp;
                if(r==Map.Bearing)surface=Map.Band;
                if(r==Map.Foot)end=Map.Green;
            }
            for(int i=0;i<sides;i++){
                Rect strip=surface;
                if(Detail){
                    strip.x=surface.xMax-surface.width*i/sides;
                    strip.width=-surface.width/sides;
                }
                Face(pt(a,i,0),pt(a,i+1,0),pt(b,i+1,h),pt(b,i,h),strip);
                if(cap && i>0 && i<sides-1){
                    int k=v.Count;v.Add(pt(b,0,h));v.Add(pt(b,i,h));v.Add(pt(b,i+1,h));
                    for(int q=k;q<k+3;q++)uv.Add(new Vector2(end.center.x+(v[q].x-x)*end.width/(2*b),1024-end.center.y+(v[q].z-z)*end.height/(2*b))/1024);
                    tris.Add(k);tris.Add(k+1);tris.Add(k+2);
                }
            }
        }
        // Front-facing clipped housing. Local +Z is the view axis.
        void Visor(float x,float y,float z,float w,float h,float depth,float cut,float slope,Rect skin,Rect face){
            int first=v.Count;
            Case(x,z,y,w,depth,h,cut,slope,skin,face);
            Planar(first+32,12,Surface(face),x,y,w-2*slope,h-slope,true);
            for(int k=first;k<v.Count;k++){
                var pt=v[k];
                v[k]=new Vector3(pt.x,2*y-pt.z,pt.y);
            }
        }
        // Crop painted bevels by length instead of squeezing a complete panel onto each edge.
        void Rim(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int index){
            Rect r=Map.Green;
            float w=Mathf.Clamp(Vector3.Distance(a,b)*255,5,r.width-16);
            float h=Mathf.Clamp(Vector3.Distance(b,c)*255,6,r.height-16);
            float offset=5+(index%3)*2;
            Face(a,b,c,d,new Rect(r.x+((index&1)==0?offset:r.width-w-offset),
                r.y+((index&2)==0?offset:r.height-h-offset),w,h));
        }
        void ScoutHousing(){
            // Contiguous octagonal shell. The last section meets OpticalBay at z=.193.
            Vector3[] Section(float z,float w,float bottom,float top,float c){
                return new[]{new Vector3(-w+c,bottom,z),new Vector3(w-c,bottom,z),
                    new Vector3(w,bottom+c,z),new Vector3(w,top-c,z),
                    new Vector3(w-c,top,z),new Vector3(-w+c,top,z),
                    new Vector3(-w,top-c,z),new Vector3(-w,bottom+c,z)};
            }
            void Span(Vector3[] a,Vector3[] b,bool roof=false){
                for(int i=0;i<8;i++){
                    int j=(i+1)%8;
                    if(roof && i==0){
                        var panel=Map.Saddle;
                        Face(a[i],a[j],b[j],b[i],new Rect(panel.x+2,panel.y+68,114,58));
                    }else if(roof && i==4){
                        int k=v.Count;
                        Face(a[i],a[j],b[j],b[i],Map.Hood);
                        Planar(k,4,Map.Hood,0,.024f,.693f,.338f);
                    }else Rim(a[i],a[j],b[j],b[i],i);
                }
            }
            var rear=Section(-.212f,.312f,.253f,.506f,.062f);
            var spine=Section(-.145f,.396f,.158f,.569f,.085f);
            var nose=Section(.193f,.389f,.204f,.528f,.047f);
            Span(rear,spine);
            Span(spine,nose,true);
            Face(rear[7],rear[2],rear[1],rear[0],enamel);
            Face(rear[6],rear[3],rear[2],rear[7],enamel);
            Face(rear[5],rear[4],rear[3],rear[6],enamel);
            // Back grille, rotated with its UVs so the louvers stay horizontal.
            int start=v.Count;
            Visor(0,.373f,.206f,.432f,.164f,.020f,.027f,.009f,metal,Map.Vent);
            Rotate(start,Vector3.zero,0,180);
            // The sunshade is a continuation of the sloping top, with a dark underside.
            var brow=Section(.303f,.343f,.490f,.517f,.012f);
            var root=Section(.190f,.367f,.470f,.527f,.025f);
            for(int i=0;i<8;i++){
                int j=(i+1)%8;
                if(i==0)Face(root[i],root[j],brow[j],brow[i],rubber);
                else Rim(root[i],root[j],brow[j],brow[i],i);
            }
            int rim=v.Count;
            Face(brow[0],brow[1],brow[2],brow[7],Map.Saddle);
            Face(brow[7],brow[2],brow[3],brow[6],Map.Saddle);
            Face(brow[6],brow[3],brow[4],brow[5],Map.Saddle);
            for(int k=rim;k<v.Count;k++)
                uv[k]=Pixel(Map.Saddle.center.x-(v[k].x/.686f)*Map.Saddle.width,
                            Map.Saddle.y+15-(v[k].y-.490f)*367);
        }
        const float AxleHeight=.412f,AxleZ=.012f;
        // One flared casting. Keep the 12 lower vertices coincident with the
        // rotating collar. The crown seats directly in the two tapered guards.
        void ScoutCradle(){
            Drum(0,.015f,0,.023f,.208f,.211f,rubber,12);
            Drum(0,.038f,0,.051f,.211f,.241f,Map.Collar,12);
            var neck=new Vector3[12];
            var waist=new Vector3[12];
            var seat=new Vector3[12];
            for(int i=0;i<12;i++){
                float t=(i+.5f)*2*Mathf.PI/12;
                neck[i]=new Vector3(.241f*Mathf.Sin(t),.089f,.241f*Mathf.Cos(t));
            }
            void Station(int i,Vector3 low,Vector3 high){
                waist[i]=low;seat[i]=high;
                low.x=-low.x;high.x=-high.x;
                waist[11-i]=low;seat[11-i]=high;
            }
            Station(0,new Vector3(.116f,.100f,.235f),new Vector3(.127f,.137f,.235f));
            Station(1,new Vector3(.289f,.100f,.171f),new Vector3(.325f,.137f,.184f));
            Station(2,new Vector3(.388f,.108f,.095f),new Vector3(.434f,.137f,.110f));
            Station(3,new Vector3(.388f,.108f,-.092f),new Vector3(.434f,.137f,-.109f));
            Station(4,new Vector3(.289f,.100f,-.171f),new Vector3(.325f,.137f,-.184f));
            Station(5,new Vector3(.116f,.100f,-.235f),new Vector3(.127f,.137f,-.235f));
            Rect panel=Map.Saddle;
            for(int i=0;i<12;i++){
                int j=(i+1)%12;
                Rim(neck[i],neck[j],waist[j],waist[i],i);
                Rect skin;
                if(i==11)skin=new Rect(panel.x+5,panel.y+40,108,19);
                else if(i==5)skin=new Rect(panel.x+6,panel.y+21,106,14);
                else if(i==0||i==10)skin=new Rect(panel.x+(i==0?3:61),panel.y+128,54,34);
                else {
                    Rim(waist[i],waist[j],seat[j],seat[i],i+3);
                    continue;
                }
                Face(waist[i],waist[j],seat[j],seat[i],skin);
            }
            // Recess below the moving sight. The cheeks stay on the yaw axis.
            int bed=v.Count;
            for(int i=0;i<5;i++)Face(seat[11-i],seat[i],seat[i+1],seat[10-i],rubber);
            Planar(bed,20,Map.Seal,0,0,.87f,.472f);
            for(int side=-1;side<=1;side+=2)Cheek(side);
        }
        // Tapered trunnion guards wrap under the sight and end short of the glass.
        void Cheek(int side){
            Vector3[] Profile(float x,float trim){
                Vector3 P(float z,float y)=>new Vector3(side*x,y,z);
                return new[]{P(-.107f+trim,.124f+trim),P(.108f,.124f+trim),
                    P(.195f-trim,.324f),P(.195f-trim,.463f-trim),
                    P(.113f,.555f-trim),P(-.087f+trim,.555f-trim),
                    P(-.166f+trim,.454f),P(-.166f+trim,.310f)};
            }
            var inner=Profile(.405f,0);
            var ridge=Profile(.429f,0);
            var outer=Profile(.448f,.018f);
            void Wall(Vector3[] a,Vector3[] b){
                for(int i=0;i<8;i++){
                    int j=(i+1)%8;
                    if(side<0)Rim(a[i],a[j],b[j],b[i],i);
                    else Rim(a[j],a[i],b[i],b[j],i);
                }
            }
            Wall(inner,ridge);Wall(ridge,outer);
            void Panel(Vector3[] ring,int sign,Rect skin){
                int first=v.Count;
                foreach(var p in ring){
                    v.Add(p);
                    uv.Add(Pixel(skin.center.x+side*(p.z-.0145f)*skin.width/.326f,
                        skin.center.y-(p.y-.3395f)*skin.height/.396f));
                }
                for(int i=1;i<7;i++){
                    tris.Add(first);tris.Add(first+i+(sign>0?1:0));tris.Add(first+i+(sign>0?0:1));
                }
            }
            Panel(outer,side,side>0?Map.RightGuard:Map.LeftGuard);
            Panel(inner,-side,new Rect(Map.Green.x+19,Map.Green.y+18,154,129));
            int start=v.Count;
            // Both rings share an axis. Drum advances along Y before the
            // whole pivot is rotated onto X. Only the outer end needs a cap.
            Drum(side*.388f,AxleHeight,AxleZ,.018f,.064f,.064f,metal,10);
            Drum(side*.388f,AxleHeight+.058f,AxleZ,.010f,.115f,.108f,rubber,12);
            Drum(side*.388f,AxleHeight+.068f,AxleZ,.013f,.108f,.096f,Map.Bearing,12,true);
            Rotate(start,new Vector3(side*.388f,AxleHeight,AxleZ),0,0,-90*side);
        }
        // Nested clipped profiles. The roof projects over the glass, with
        // the lower sill swept back into the housing. +Z faces the observer.
        int paneStart=-1,windowVertex;
        void OpticalBay(){
            const float y=.366f;
            Vector3[] Edge(float w,float h,float cut,float z,float pitch=0){
                Vector3 P(float a,float b)=>new Vector3(a,y+b,z+b*pitch);
                return new[]{P(-w+cut,-h),P(w-cut,-h),P(w,-h+cut),P(w,h-cut),
                    P(w-cut,h),P(-w+cut,h),P(-w,h-cut),P(-w,-h+cut)};
            }
            void Join(Vector3[] a,Vector3[] b,Rect skin){
                for(int i=0;i<8;i++){
                    int j=(i+1)%8;
                    if(skin==enamel)Rim(a[i],a[j],b[j],b[i],i);
                    else Face(a[i],a[j],b[j],b[i],skin);
                }
            }
            var shoulder=Edge(.389f,.162f,.047f,.193f);
            var lip=Edge(.359f,.128f,.040f,.282f,-.115f);
            var bevel=Edge(.342f,.111f,.034f,.284f,-.115f);
            var seal=Edge(.329f,.099f,.027f,.272f,-.115f);
            Join(shoulder,lip,enamel);
            int trim=v.Count;
            Join(lip,bevel,Map.Faceplate);
            Planar(trim,32,Map.Faceplate,0,y,.718f,.256f,true);
            Join(bevel,seal,black);
            Join(seal,Edge(.333f,.103f,.028f,.199f),rubber);

            // Flush internal optics. The wide channel sits further back than
            // the auxiliary prism, and neither projects through the seal.
            Visor(-.113f,y,.199f,.341f,.176f,.024f,.023f,.007f,black,Map.Lens);
            Visor(.184f,y,.199f,.196f,.130f,.035f,.017f,.007f,metal,Map.Aux);
            paneStart=tris.Count;
            var inset=Edge(.322f,.092f,.024f,.277f,-.115f);
            Join(seal,inset,black);
            windowVertex=v.Count;
            Face(inset[0],inset[1],inset[2],inset[7],black);
            Face(inset[7],inset[2],inset[3],inset[6],black);
            Face(inset[6],inset[3],inset[4],inset[5],black);
        }
        void Aerial(float x,float z,float y,float h){
            Drum(x,y,z,.08f,.086f,.069f,steel,8,true);
            Drum(x,y+.08f,z,.12f,.045f,.034f,rubber,8,true);
            Drum(x,y+.2f,z,h,.014f,.007f,steel,5,true);
        }
        // Project all three top faces of a clipped cover as ONE island. Sample
        // a long native skirt for the roof, separate islands for each service lid.
        void Cover(float x,float y,float z,float width,float height,float length,float cut,float taper,Rect island){
            int start=v.Count;
            Case(x,y,z,width,height,length,cut,taper,enamel,island);
            if(Detail){
                Planar(start+32,12,Surface(island),x,z,width-taper*2,length-taper);
                return;
            }
            for(int k=start;k<start+32;k+=4){
                // Stay on the horizontal strip of paint between the two rows of doors.
                float pixels=Mathf.Min(151,58f*Vector3.Distance(v[k],v[k+1]));
                for(int q=0;q<4;q++)
                    uv[k+q]=new Vector2(10+((q==1||q==2)?pixels:0),1024-854-(q<2?height*74:0))/1024;
            }
            for(int k=start+32;k<start+44;k++){
                Vector3 pt=v[k];
                uv[k]=new Vector2(island.center.x+(pt.x-x)*island.width/(width-2*taper),
                    1024-island.center.y+(pt.z-z)*island.height/(length-taper))/1024;
            }
        }
        void Banks(int side,float roof,bool supply,bool ew){
            int start=v.Count;
            // The edge strip bridges the hull break. Each access door is then
            // projected with its fittings onto the very same shoulder plane.
            Box(0,.615f,-1.69f,.05f,.842f,3.896f,enamel);
            Box(side*.028f,.228f,-1.69f,.036f,.067f,3.92f,metal,enamel);
            for(int j=0;j<4;j++){
                float z=-3.13f+.96f*j;
                bool cooling=j==3 || (!supply && j==1 && ew);
                Rect skin=side>0?new Rect(10+24*j,852,72,38):new Rect(739+12*j,892,74,70);
                Box(side*.024f,.651f,z,.023f,.768f,.943f,metal);
                Box(side*.038f,.651f,z,.021f,.741f,.922f,skin);
                if(cooling){
                    // Two narrow louver banks, continuous painted border.
                    for(int row=-1;row<=1;row+=2)
                        Box(side*.056f,.657f+.155f*row,z,.025f,.278f,.772f,grille);
                }else{
                    Box(side*.05f,.655f,z,.014f,.656f,.84f,j==0?flank:j==1?armor:lid);
                    Box(side*.061f,.859f,z,.014f,.072f,.22f,black);
                    Box(side*.075f,.866f,z,.024f,.024f,.169f,enamel);
                    Box(side*.061f,.766f,z,.01f,.029f,.113f,band);
                    for(int k=-1;k<=1;k+=2)
                        Box(side*.062f,.334f,z+k*.26f,.036f,.041f,.142f,metal);
                    if(supply && j==0)Box(side*.06f,.553f,z,.012f,.187f,.2f,label);
                    if(!supply && j==2)Box(side*.062f,.546f,z,.014f,.251f,.26f,hatch);
                }
            }
            for(int k=start;k<v.Count;k++){
                Vector3 pt=v[k];
                pt.x+=side*(1.50f-.3871f*(pt.y-.1626f));
                v[k]=pt;
            }
            Box(side*.995f,roof+.013f,-1.66f,.047f,.04f,3.23f,metal,enamel);
            for(int k=0;k<3;k++)
                Box(side*.995f,roof+.044f,-2.85f+k*1.19f,.065f,.034f,.15f,enamel);
        }
        static Body Shell(float roof,bool supply=false,bool ew=false){
            var b=new Body();
            for(int i=-1;i<=1;i+=2)b.Banks(i,roof,supply,ew);
            if(!supply)b.equipmentStart=b.tris.Count;
            b.Cover(0,.934f,-1.69f,2.455f,roof-.934f,4.25f,.17f,.079f,
                    supply?new Rect(751,896,115,105):Map.Roof);
            if(supply)return b;
            for(int i=-1;i<=1;i+=2){
                b.Cover(i*.454f,roof-.004f,-.188f,.861f,.028f,.867f,.056f,.012f,i==1?Map.Lid:Map.Hatch);
                b.Box(i*.508f,roof+.011f,-.967f,.704f,.027f,.41f,metal,Map.Shield);
                b.Box(i*.44f,roof+.036f,-1.151f,.409f,.031f,.047f,enamel);
                b.Box(i*.748f,roof-.049f,-3.792f,.301f,.064f,.024f,metal);
            }
            return b;
        }

        public static Transform Pallets(GroundVehicle u){
            const float roof=1.136f;
            var b=Shell(roof,true);
            // Four top loading doors and a pair of ventilation covers.
            for(int i=-1;i<=1;i+=2){
                for(int n=0;n<2;n++){
                    float z=-2.88f+1.522f*n;
                    b.Case(i*.483f,roof-.004f,z,.923f,.018f,1.486f,.058f,0,metal,metal);
                    Rect skin=i>0?(n==0?new Rect(12,764,77,99):new Rect(97,679,71,84)):
                                   (n==0?new Rect(96,767,74,94):new Rect(12,758,78,110));
                    b.Cover(i*.483f,roof+.01f,z,.899f,.031f,1.461f,.054f,.012f,skin);
                    // Tiedowns and small ID markers stay within the painted recess.
                    b.Box(i*.647f,roof+.042f,z+.343f,.205f,.008f,.118f,metal,metal);
                    b.Box(i*.647f,roof+.047f,z+.368f,.152f,.004f,.023f,band,band);
                    b.Box(i*.137f,roof+.042f,z,.082f,.009f,.262f,metal,metal);
                    b.Box(i*.137f,roof+.051f,z,.028f,.018f,.21f,enamel);
                    for(int k=-1;k<=1;k+=2)
                        b.Box(i*.935f,roof+.033f,z+k*.461f,.113f,.045f,.19f,metal,enamel);
                }
                b.Cover(i*.48f,roof-.004f,-.117f,.914f,.037f,.864f,.061f,.017f,i==1?armor:flank);
                for(int k=-1;k<=1;k+=2)
                    b.Box(i*.48f,roof+.042f,-.108f+k*.15f,.701f,.027f,.268f,metal,grille);
            }
            return b.Make(u,"LSV - integral lockers",Vector3.zero,new Vector3(2.38f,.93f,4.09f),new Vector3(0,.676f,-1.69f),4000);
        }
        public static void Scout(OpticalMast mast){
            var u=mast.unit;var b=Shell(1.10f);
            const float z=-2.04f;
            for(int i=-1;i<=1;i+=2){
                b.Aerial(i*.814f,-3.46f,1.1f,i==1?.58f:.83f);
                b.Box(i*.745f,1.113f,-2.08f,.212f,.045f,1.41f,steel,Map.Rail);
                b.Box(i*.745f,1.153f,-2.08f,.062f,.062f,1.21f,Map.Skirt);
                for(int k=-1;k<=1;k+=2)b.Box(i*.745f,1.151f,-2.08f+.507f*k,.195f,.045f,.088f,enamel);
                b.Box(i*.70f,1.129f,-1.028f,.24f,.099f,.258f,flank,hatch,.027f);
            }
            b.Box(0,1.116f,-3.276f,1.237f,.056f,.437f,steel,grille);
            b.Drum(0,1.098f,z,.037f,.562f,.547f,metal,12,true);
            b.Drum(0,1.133f,z,.111f,.508f,.316f,Map.Foot,12,true);
            b.Drum(0,1.243f,z,.029f,.301f,.30f,rubber,12,true);
            b.Make(u,"Recon - mission cabin",Vector3.zero,new Vector3(2.38f,.90f,4.09f),new Vector3(0,.65f,-1.69f),800);
            b=new Body(true);
            b.Drum(0,-1.01f,0,.96f,.174f,.167f,Map.RecTube);
            b.Drum(0,-.114f,0,.037f,.179f,.181f,metal);
            b.Drum(0,-.077f,0,.066f,.188f,.187f,enamel);
            b.Drum(0,-.011f,0,.021f,.187f,.158f,metal,10,true);
            b.Box(0,-.55f,-.16f,.056f,.862f,.04f,rubber);
            mast.outer=b.Make(u,"Recon - keyed outer tube",new Vector3(0,1.29f,z),Vector3.zero,Vector3.zero,0);
            b=new Body(true);
            b.Drum(0,-1.01f,0,.939f,.112f,.109f,Map.Piston);
            b.Drum(0,-.105f,0,.07f,.124f,.133f,metal);
            b.Drum(0,-.036f,0,.054f,.13f,.217f,enamel,10,true);
            mast.inner=b.Make(u,"Recon - inner tube",new Vector3(0,1.36f,z),Vector3.zero,Vector3.zero,0);
            b=new Body(true);
            b.ScoutCradle();
            mast.head=b.Make(u,"Recon - stabilized optics",new Vector3(0,1.36f,z),new Vector3(.94f,.605f,.59f),new Vector3(0,.318f,0),70);
            mast.pitch=new GameObject("EO elevation").transform;
            mast.pitch.SetParent(mast.head,false);
            mast.pitch.localPosition=new Vector3(0,AxleHeight,AxleZ);
            b=new Body(true);
            b.ScoutHousing();
            b.Visor(0,.366f,.187f,.716f,.267f,.013f,.037f,.012f,metal,Map.Faceplate);
            b.OpticalBay();
            var optic=b.Make(u,"Recon - pitch housing",Vector3.zero,Vector3.zero,Vector3.zero,0);
            optic.SetParent(mast.pitch,false);
            optic.localPosition=new Vector3(0,-.366f,-AxleZ);
            mast.scanner=new GameObject("EO aperture").transform;
            mast.scanner.SetParent(mast.pitch,false);
            mast.scanner.localPosition=new Vector3(0,0,.277f-AxleZ);
        }
        public static void Array(EwStation ew){
            var u=ew.unit;
            var b=Shell(1.17f,false,true);
            for(int i=-1;i<=1;i+=2){
                // Outboard sockets follow the hull edges, clear of the central mast.
                b.Drum(i*.835f,1.17f,-1.45f,.064f,.107f,.083f,enamel,8,true);
                b.Drum(i*.835f,1.231f,-1.45f,.022f,.078f,.072f,metal,8,true);
                b.Drum(i*.868f,1.17f,-3.382f,.066f,.124f,.094f,enamel,10,true);
                b.Drum(i*.868f,1.233f,-3.382f,.018f,.082f,.08f,rubber,10,true);
                b.Drum(i*.508f,1.171f,-3.54f,.052f,.124f,.104f,enamel,10,true);
                b.Drum(i*.508f,1.221f,-3.54f,.018f,.097f,.097f,metal,10,true);
                b.Case(i*.722f,1.191f,-.312f,.216f,.058f,.426f,.039f,.024f,enamel,metal);
                b.Cover(i*.49f,1.158f,-2.763f,.755f,.146f,.448f,.062f,.035f,Map.Vent);
                b.Box(i*.314f,1.194f,-3.437f,.186f,.059f,.316f,enamel,hatch);
            }
            const float center=-1.905f;
            b.Drum(0,1.168f,center,.046f,.375f,.352f,metal,12,true);
            b.Drum(0,1.213f,center,.073f,.34f,.223f,Map.Foot,12,true);
            b.Drum(0,1.283f,center,.023f,.211f,.202f,rubber,12,true);
            // The carrier returns to the keyed position before the rods stow.
            // The lip of each roof sleeve stays below the carrier throughout slew.
            for(int j=0;j<6;j++){
                int start=b.v.Count;
                b.Drum(0,1.168f,.491f,.092f,.092f,.072f,enamel,8);
                b.Drum(0,1.26f,.491f,.029f,.072f,.072f,metal,8);
                b.Drum(0,1.289f,.491f,0,.072f,.056f,metal,8);
                b.Drum(0,1.289f,.491f,-.065f,.056f,.056f,black,8,true);
                b.Rotate(start,Vector3.zero,0,j*60+30);
                for(int k=start;k<b.v.Count;k++)b.v[k]+=Vector3.forward*center;
            }
            b.Make(u,"EW - generator and equipment",Vector3.zero,new Vector3(2.38f,.97f,4.09f),new Vector3(0,.685f,-1.69f),1400);

            // Six telescoping elements on an open star. Their stowed ends pass
            // through matching sockets into the cabin, separate from the outer banks.
            var crown=new Body(true);
            var rods=new Body(true);
            crown.Drum(0,-1.024f,0,1.042f,.141f,.121f,Map.EwTube,10);
            crown.Drum(0,-.082f,0,.054f,.151f,.151f,metal,10);
            crown.Drum(0,-.032f,0,.125f,.213f,.199f,enamel,12,true);
            crown.Drum(0,.093f,0,.024f,.143f,.134f,Map.Bearing,12,true);
            var serials=new[]{Map.Rod0,Map.Rod1,Map.Rod2,Map.Rod3,Map.Rod4,Map.Rod5};
            for(int j=0;j<6;j++){
                int start=crown.v.Count;
                crown.Box(0,.03f,.306f,.098f,.084f,.341f,enamel,paint,.012f);
                crown.Box(0,.038f,.31f,.121f,.026f,.237f,metal);
                crown.Drum(0,-.046f,.491f,.143f,.085f,.081f,enamel,8,true);
                crown.Drum(0,.095f,.491f,.022f,.068f,.066f,metal,8,true);
                crown.Rotate(start,Vector3.zero,0,j*60+30);
                start=rods.v.Count;
                rods.Drum(0,-.722f,.491f,.392f,.036f,.033f,metal,7);
                rods.Drum(0,-.363f,.491f,.042f,.049f,.049f,rubber,8);
                rods.Drum(0,-.321f,.491f,.299f,.049f,.046f,serials[j],8);
                rods.Drum(0,-.022f,.491f,.024f,.046f,.035f,metal,8,true);
                rods.Rotate(start,Vector3.zero,0,j*60+30);
            }
            ew.crown=crown.Make(u,"EW - six-way carrier",new Vector3(0,1.364f,center),
                new Vector3(1.017f,.185f,1.03f),new Vector3(0,.033f,0),190);
            ew.equipment=ew.crown.GetComponent<UnitPart>();
            ew.elements=rods.Make(u,"EW - six retractable elements",Vector3.zero,Vector3.zero,Vector3.zero,0);
            ew.elements.SetParent(ew.crown,false);
            ew.elements.localPosition=Vector3.up*.13f;
            var primary=new Body(true);var telescopes=new Body(true);var blades=new Body(true);
            for(int i=-1;i<=1;i+=2){
                primary.Drum(i*.835f,-.892f,-1.45f,.84f,.046f,.039f,enamel,8);
                primary.Drum(i*.835f,-.061f,-1.45f,.056f,.046f,.046f,metal,8,true);
                telescopes.Drum(i*.835f,-.861f,-1.45f,.82f,.022f,.011f,metal,6);
                telescopes.Drum(i*.835f,-.041f,-1.45f,.042f,.017f,.014f,enamel,6,true);
                float x=i*.868f, z=-3.382f;
                primary.Drum(x,-.872f,z,.804f,.058f,.048f,enamel,8);
                primary.Drum(x,-.096f,z,.089f,.059f,.058f,metal,8,true);
                primary.Drum(x,-.082f,z,.022f,.06f,.06f,band,8);
                telescopes.Drum(x,-.89f,z,.759f,.027f,.016f,metal,7);
                telescopes.Drum(x,-.131f,z,.131f,.024f,.024f,rubber,7,true);
                // Second pair have cylindrical radomes, the forward pair are flat blades.
                x=i*.508f;z=-3.54f;
                primary.Drum(x,-.902f,z,.356f,.054f,.049f,metal,8);
                primary.Drum(x,-.547f,z,.043f,.05f,.082f,rubber,8,true);
                primary.Drum(x,-.504f,z,.448f,.082f,.08f,enamel,10);
                primary.Drum(x,-.056f,z,.047f,.08f,.058f,metal,10,true);
                blades.Case(i*.722f,-.68f,-.312f,.114f,.62f,.339f,.029f,.013f,Map.Blade,enamel);
                blades.Case(i*.722f,-.061f,-.312f,.094f,.063f,.332f,.028f,.016f,metal,metal);
                blades.Box(i*.722f,-.487f,-.312f,.115f,.064f,.327f,metal);
                blades.Box(i*.722f,-.411f,-.312f,.109f,.029f,.319f,band);
            }
            ew.rear=primary.Make(u,"EW - rear antenna bank",new Vector3(0,1.257f,0),Vector3.zero,Vector3.zero,0);
            ew.tips=telescopes.Make(u,"EW - telescopic whips",new Vector3(0,1.267f,0),Vector3.zero,Vector3.zero,0);
            ew.blades=blades.Make(u,"EW - forward blades",new Vector3(0,1.253f,0),Vector3.zero,Vector3.zero,0);
        }
    }
}
