using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
namespace Japensou.NuclearOption.Glcm75 {
 public sealed class Glcm75Visual:MonoBehaviour {
  static Mesh finishedExhaustMesh;static Material finishedExhaustMaterial;
  public static void FinishExhaust(GameObject root){
   var filter=root.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="Own-static-shell");var renderer=filter.GetComponent<MeshRenderer>();
   if(filter.sharedMesh==finishedExhaustMesh)return;
   if(!finishedExhaustMesh){
    var source=filter.sharedMesh;var mesh=UnityEngine.Object.Instantiate(source);mesh.name="GLCM75 shell with heat-stained nozzle";var positions=mesh.vertices;var normals=mesh.normals;var uv=mesh.uv;var nozzle=new System.Collections.Generic.List<int>();
    int count=mesh.subMeshCount;mesh.subMeshCount=count+1;
    for(int sub=0;sub<count;sub++){
     var keep=new System.Collections.Generic.List<int>();var triangles=source.GetTriangles(sub);
     for(int i=0;i<triangles.Length;i+=3){var ids=new[]{triangles[i],triangles[i+1],triangles[i+2]};bool exhaust=ids.All(k=>positions[k].z< -1.59f && positions[k].z> -1.82f && uv[k].x>.50f && uv[k].x<.75f && uv[k].y>.18f && uv[k].y<.24f);
      if(!exhaust){keep.AddRange(ids);continue;}nozzle.AddRange(ids);
      foreach(int k in ids){var p=positions[k];var radial=new Vector3(p.x,p.y+.01543f,0).normalized;bool inner=Vector3.Dot(normals[k],radial)<-.2f || (p.z> -1.68f && normals[k].z<-.4f);float depth=Mathf.Clamp01((p.z+1.8155f)/.22f);uv[k]=new Vector2((Mathf.Atan2(radial.y,radial.x)+Mathf.PI)/(2*Mathf.PI),inner?.02f+depth*.43f:.52f+depth*.46f);}
     }mesh.SetTriangles(keep,sub);
    }
    if(nozzle.Count!=598*3)throw new InvalidOperationException("GLCM75 exhaust finish surface contract changed: "+nozzle.Count/3);
    mesh.SetTriangles(nozzle,count);mesh.uv=uv;mesh.RecalculateTangents();
    var color=new Texture2D(512,256,TextureFormat.RGBA32,true){name="GLCM75 nozzle soot and heat bands",wrapMode=TextureWrapMode.Repeat};var metal=new Texture2D(512,256,TextureFormat.RGBA32,true,true){name="GLCM75 nozzle varied metal roughness",wrapMode=TextureWrapMode.Repeat};var pixels=new Color[512*256];var masks=new Color[pixels.Length];
    var tones=new[]{new Color(.055f,.045f,.035f),new Color(.28f,.19f,.12f),new Color(.20f,.15f,.23f),new Color(.13f,.18f,.25f),new Color(.24f,.26f,.29f)};
    for(int y=0;y<256;y++)for(int x=0;x<512;x++){float v=y/255f,u=x/512f;float streak=Mathf.Sin(u*251)*.016f+Mathf.Sin(u*57+v*19)*.025f;float grain=(Mathf.Sin(x*12.9898f+y*78.233f)*43758.5453f)%1*.012f;bool inner=v<.5f;Color c;
     if(inner)c=new Color(.055f,.048f,.042f)*(1+streak*4+grain);else{float t=Mathf.Clamp01((v-.52f)/.46f+Mathf.Sin(u*19)*.035f)*4;int band=Mathf.Min(3,(int)t);c=Color.Lerp(tones[band],tones[band+1],t-band);c+=new Color(streak+grain,streak+grain,streak+grain,0);}c.a=1;pixels[y*512+x]=c;masks[y*512+x]=new Color(inner?.25f:.72f,0,0,inner?.13f:.26f+streak);
    }color.SetPixels(pixels);color.Apply(true,true);metal.SetPixels(masks);metal.Apply(true,true);
    finishedExhaustMaterial=new Material(renderer.sharedMaterials[0]){name="GLCM75 heat-discolored nozzle and sooty throat"};finishedExhaustMaterial.SetTexture("_BaseMap",color);finishedExhaustMaterial.SetColor("_BaseColor",Color.white);finishedExhaustMaterial.SetTexture("_MetallicGlossMap",metal);finishedExhaustMaterial.SetFloat("_Metallic",1);finishedExhaustMaterial.SetFloat("_Smoothness",1);finishedExhaustMaterial.EnableKeyword("_METALLICSPECGLOSSMAP");finishedExhaustMaterial.DisableKeyword("_NORMALMAP");finishedExhaustMaterial.SetTexture("_BumpMap",null);finishedExhaustMesh=mesh;
   }
   filter.sharedMesh=finishedExhaustMesh;renderer.sharedMaterials=renderer.sharedMaterials.Concat(new[]{finishedExhaustMaterial}).ToArray();
  }
  public Transform[] surfaces;
  public Vector3[] deployedAngles;
  public string sourceHash;
  public int triangleCount;
  public Vector3 foldedSize;
  public Material launchFlameMaterial,launchSmokeMaterial,cruiseHeatMaterial;
  public void Bind(Missile missile){
   FinishExhaust(gameObject);
   if(surfaces==null || deployedAngles==null || surfaces.Length!=6 || deployedAngles.Length!=6)throw new InvalidOperationException("Own six-surface visual rig missing");
   var fins=new Missile.FoldingFin[6];
   for(int i=0;i<fins.Length;i++){
    surfaces[i].localRotation=Quaternion.identity;fins[i]=new Missile.FoldingFin();
    AccessTools.Field(typeof(Missile.FoldingFin),"fin").SetValue(fins[i],surfaces[i]);
    AccessTools.Field(typeof(Missile.FoldingFin),"foldAngle").SetValue(fins[i],Vector3.zero);
    AccessTools.Field(typeof(Missile.FoldingFin),"deployAngle").SetValue(fins[i],deployedAngles[i]);
    AccessTools.Field(typeof(Missile.FoldingFin),"deploySpeed").SetValue(fins[i],2f);
   }
   AccessTools.Field(typeof(Missile),"foldingFins").SetValue(missile,fins);
  }
 }
}
