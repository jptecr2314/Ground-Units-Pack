using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
using Newtonsoft.Json;
using Japensou.NuclearOption.Assets;
namespace Jpt.GroundUnits.Anvil30 {
 public sealed partial class Vehicle {
#pragma warning disable 0649
    class Piece {public string parent,mat;public float[] p,uv;public int[] tri;}
    class Cell {public string side;public float[] p;}
    class Layout {public Piece[] parts;public Cell[] cells;public int[] pipe,at;}
#pragma warning restore 0649
    static Layout Load(){
        using var data=new StreamReader(typeof(Vehicle).Assembly.GetManifestResourceStream("anvil30.layout"));
        var recipe=JsonConvert.DeserializeObject<Layout>(data.ReadToEnd());
        if(recipe.cells.Length!=42||recipe.pipe.Length!=48||recipe.at.Length!=176)throw new InvalidDataException("Anvil 30 layout");
        return recipe;
    }
    static Mesh Shape(Mesh source,int count,int[] subset,Func<Vector3,Vector3> fit){
        if(source.vertexCount!=count)throw new InvalidDataException("Native mesh changed: "+source.name);
        var mesh=NativeMeshCopy.Read(source);
        var pts=mesh.vertices;
        if(subset!=null){
            var keep=new HashSet<int>(subset);var indices=mesh.triangles;
            var triangles=new List<int>();
            for(int i=0;i<indices.Length;i+=3)
                if(keep.Contains(indices[i])&&keep.Contains(indices[i+1])&&keep.Contains(indices[i+2]))
                    triangles.AddRange(new[]{indices[i],indices[i+1],indices[i+2]});
            if(triangles.Count<12)throw new InvalidDataException("Missing donor faces "+source.name);
            mesh.triangles=triangles.ToArray();
            for(int i=0;i<pts.Length;i++)if(!keep.Contains(i))pts[i]=pts[subset[0]];
        }
        mesh.vertices=pts.Select(fit).ToArray();mesh.RecalculateBounds();
        mesh.name="Anvil 30 "+source.name;return mesh;
    }
    static MeshRenderer Art(Transform parent,string label,Mesh mesh,Material mat,Vector3 position=default){
        var obj=Node(parent,label,position).gameObject;
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=obj.AddComponent<MeshRenderer>();r.sharedMaterial=mat;return r;
    }
    // Bake once on the clone. Never modify the vanilla atlas shared by other vehicles.
    static Material FieldPaint(Material stock,bool rack=false){
        var tex=stock.GetTexture("_BaseMap");
        if(!tex)return new Material(stock);
        int w=Math.Min(1024,tex.width),h=Math.Min(1024,tex.height);
        var prev=RenderTexture.active;
        var tmp=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var map=new Texture2D(w,h,TextureFormat.RGBA32,true){name="Anvil 30 field finish"};
        try{
            Graphics.Blit(tex,tmp);RenderTexture.active=tmp;
            map.ReadPixels(new Rect(0,0,w,h),0,0,false);
        }finally{RenderTexture.active=prev;RenderTexture.ReleaseTemporary(tmp);}
        var pixels=map.GetPixels32();
        for(int i=0;i<pixels.Length;i++){
            var c=pixels[i];
            if(rack){
                if(c.g<24||c.g>194||Math.Abs(c.r-c.b)>36)continue;
            }else if(c.g<c.b+11||c.g<48||c.r>c.g+12)continue;
            int x=i%w/9,y=i/w/9;
            float n=Mathf.PerlinNoise(x*.18f+6,y*.26f+3)+.27f*Mathf.PerlinNoise(x*.55f,y*.7f);
            float shade=rack?Mathf.Min(175,c.g*1.05f+29):c.g;
            if(n<.53f)c=new Color32((byte)(shade*.59f),(byte)(shade*.69f),(byte)(shade*.51f),c.a);
            else if(n>.765f)c=new Color32((byte)(shade*1.05f),(byte)(shade*1.01f),(byte)(shade*.78f),c.a);
            else if(rack)c=new Color32((byte)(shade*.86f),(byte)(shade*.92f),(byte)(shade*.62f),c.a);
            pixels[i]=c;
        }
        map.SetPixels32(pixels);map.Apply(true,true);
        var mat=new Material(stock);mat.SetTexture("_BaseMap",map);return mat;
    }
    static void Assemble(Encyclopedia e,Layout layout,Dictionary<string,Transform> maps,Transform slide,Optics rig,Gun sourceGun){
        var pitch=maps["pitch"];var yaw=maps["yaw"];
        var native=yaw.GetComponent<MeshRenderer>().sharedMaterial;
        var hull=rig.unit.GetComponent<MeshRenderer>();
        var suit=FieldPaint(native);
        foreach(var r in new[]{hull,yaw.GetComponent<MeshRenderer>(),pitch.GetComponent<MeshRenderer>()})
            r.sharedMaterial=r.sharedMaterial.GetTexture("_BaseMap")==native.GetTexture("_BaseMap")?suit:FieldPaint(r.sharedMaterial);
        var source=e.vehicles.Single(d=>d.jsonKey=="AFV8_IFV").unitPrefab.GetComponentInChildren<Turret>(true);
        var at=Shape(source.GetComponent<MeshFilter>().sharedMesh,598,layout.at,p=>p+new Vector3(1.105f,-.173f,.57f));
        var atPaint=FieldPaint(source.GetComponent<MeshRenderer>().sharedMaterial);
        atPaint.SetColor("_BaseColor",new Color(.65f,.65f,.56f));
        var pipe=Shape(sourceGun.GetComponent<MeshFilter>().sharedMesh,304,layout.pipe,p=>new Vector3(p.x-1.549344f,p.y+.070242f,p.z>4.4f?p.z-1.10133f:(p.z-2.635713f)*.7f+2.073f));
        Art(slide,"30 mm",pipe,sourceGun.GetComponent<MeshRenderer>().sharedMaterial);
        var cradle=pitch.GetComponent<MeshFilter>();
        cradle.sharedMesh=Shape(cradle.sharedMesh,260,null,p=>p.z>1.61f?new Vector3(.9f*p.x,p.y,1.61f+(p.z-1.61f)*.365f):p);
        var pair=e.weaponMounts.Single(w=>w.jsonKey=="IRMS1_internalx2").prefab.GetComponentsInChildren<MeshFilter>(true);
        var anchor=pair.First(f=>f.sharedMesh&&f.sharedMesh.name=="rocketpodMount1");
        var missile=pair.First(f=>f.sharedMesh&&f.sharedMesh.name=="SAM_IR1");
        var rail=pair.First(f=>f.sharedMesh&&f.sharedMesh.name=="launcher_IRM-S1");
        var olive=FieldPaint(rail.GetComponent<Renderer>().sharedMaterial,true);
        rig.stores=new MeshRenderer[4];
        int store=0;
        foreach(var arm in rig.arms){
            Art(arm,"AT lower",at,atPaint);
            Art(arm,"AT upper",at,atPaint,Vector3.up*.453f);
            var irm=Node(arm,"IRM seat",new Vector3(0,-.204f,.248f));
            Art(irm,"Rack",anchor.sharedMesh,olive);
            foreach(int side in new[]{1,-1}){
                var angle=Quaternion.Euler(0,0,30*side);
                Art(irm,"Rail",rail.sharedMesh,olive,new Vector3(side*.071f,-.107f,.204f)).transform.localRotation=angle;
                var round=Art(irm,"IRM",missile.sharedMesh,missile.GetComponent<Renderer>().sharedMaterial,new Vector3(side*.133f,-.214f,.204f));
                round.transform.localRotation=angle;rig.stores[store++]=round;
            }
        }
        Material Plain(float r,float g,float b){
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor",new Color(r,g,b));mat.SetFloat("_Smoothness",.33f);return mat;
        }
        var support=AccessTools.TypeByName("Jpt.GroundUnits.Support.EquipmentFinish");
        var recon=(Material)AccessTools.Method(support,"Get").Invoke(null,new object[]{e.vehicles.Single(v=>v.jsonKey=="AFV8_APC").unitPrefab.GetComponent<MeshRenderer>().sharedMaterial});
        var paints=new Dictionary<string,Material>{{"recon",recon},{"eye",native},{"pod",olive},
            {"steel",Plain(.065f,.073f,.06f)},{"seal",Plain(.012f,.016f,.017f)},{"olive",Plain(.13f,.14f,.076f)},{"cap",Plain(.09f,.09f,.073f)}};
        foreach(var part in layout.parts){
            var mesh=new Mesh{name=part.parent+" "+part.mat};
            var vs=new Vector3[part.p.Length/3];var uv=new Vector2[vs.Length];
            for(int i=0;i<vs.Length;i++){vs[i]=new Vector3(part.p[i*3],part.p[i*3+1],part.p[i*3+2]);uv[i]=new Vector2(part.uv[2*i],part.uv[2*i+1]);}
            mesh.vertices=vs;mesh.uv=uv;mesh.triangles=part.tri;mesh.RecalculateNormals();mesh.RecalculateTangents();
            Art(maps[part.parent],mesh.name,mesh,paints[part.mat]);
        }
    }
 }
}
