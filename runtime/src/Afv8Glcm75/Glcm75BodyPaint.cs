using System;
using System.Linq;
using UnityEngine;
namespace Japensou.NuclearOption.Glcm75 {
 // Native editable material, baked once for all own previews/projectiles.
 public static class Glcm75BodyPaint {
  static Material graphite;
  static readonly string[] letters={"01110100011000111111100011000110001","11110100011000111110100011000111110","01111100001000010000100001000001111","11111100001000011110100001000010000","01111100001000010111100011000101111","10001100011000111111100011000110001","10000100001000010000100001000011111","10001110111010110101100011000110001","11110100011000111110100001000010000","10001100011000101010010100010000100","00000000000000011111000000000000000","01110100011001110101110011000101110","00100011000010000100001000010001110","11111000010001000100010001000011111","11111000010000101111000010000111110","10001100011000111111000010000100001","11111100001000011110000010000111110","01110100001000011110100011000101110","11111000010001000100010000100001000","01110100011000101110100011000101110","01110100011000101111000010000101110"};
  // Glyph lookup avoids font/runtime UI dependencies.
  static string Glyph(char c){switch(c){case 'A':return letters[0];case 'C':return letters[2];case 'F':return letters[3];case 'G':return letters[4];case 'L':return letters[6];case 'M':return letters[7];case 'V':return letters[9];case '-':return letters[10];default:return c>='0'&&c<='9'?letters[11+c-'0']:null;}}
  public static void Apply(GameObject root){
   var renderers=root.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("Own-")).ToArray();
   if(!graphite){
    const int size=2048;var pixels=new Color32[size*size];var masks=new Color32[pixels.Length];uint seed=75029;
    for(int y=0;y<size;y++)for(int x=0;x<size;x++){
     seed=1664525*seed+1013904223;float grain=((seed>>24)/255f-.5f)*2.4f;float mottling=Mathf.Sin(x*.011f+y*.019f)*.7f+Mathf.Sin(x*.043f-y*.017f)*.45f;
     int shift=(int)(grain+mottling);int k=(size-1-y)*size+x;pixels[k]=new Color32((byte)(60+shift),(byte)(66+shift),(byte)(74+shift),255);masks[k]=new Color32(18,0,0,(byte)(50+shift));
    }
    Action<int,int,Color32> dot=(x,y,c)=>{if(x>=0&&x<size&&y>=0&&y<size)pixels[(size-1-y)*size+x]=c;};
    Action<int,int,int,int,Color32> rect=(x,y,w,h,c)=>{for(int py=y;py<y+h;py++)for(int px=x;px<x+w;px++)dot(px,py,c);};
    var dark=new Color32(39,44,51,255);var edge=new Color32(76,82,89,255);var stencil=new Color32(146,150,152,255);var ochre=new Color32(163,131,46,255);
    // The physical panel/UV positions stay aligned with the existing normal map.
    foreach(float u in new[]{.13f,.36f,.73f,.91f}){int x=24+Mathf.RoundToInt(u*2000);rect(x,24,2,1156,dark);rect(x+2,24,1,1156,edge);}
    foreach(float v in new[]{.1f,.4f,.6f,.9f})rect(324,1180-Mathf.RoundToInt(v*1156),1520,1,new Color32(52,58,66,255));
    rect(240,24,21,1156,ochre);rect(261,24,3,1156,new Color32(99,83,43,255));
    Action<string,int,int,int,bool> text=(label,ox,oy,scale,reverse)=>{int width=label.Length*6*scale;for(int ci=0;ci<label.Length;ci++){var glyph=Glyph(label[ci]);if(glyph==null)continue;for(int y=0;y<7;y++)for(int x=0;x<5;x++)if(glyph[y*5+x]=='1'){int px=ci*6*scale+x*scale,py=y*scale;rect(ox+(reverse?width-px-scale:px),oy+(reverse?7*scale-py-scale:py),scale,scale,stencil);}}};
    foreach(float v in new[]{.25f,.75f}){
     int y=1180-Mathf.RoundToInt(v*1156);bool reverse=v>.5f;text(Glcm75Plugin.MissileDisplayName,630,y-18,3,reverse);text("AFV8-225-013",634,y+12,1,reverse);
     int x=1364;rect(x,y-23,95,1,edge);rect(x,y+22,95,1,dark);rect(x,y-23,1,46,edge);rect(x+94,y-23,1,46,dark);
     foreach(int dx in new[]{6,88})foreach(int dy in new[]{-17,17})rect(x+dx,y+dy,2,2,new Color32(109,112,115,255));
     // Small service warning and a narrow caution stripe, not oversized logos.
     int tx=370,ty=y-8;for(int row=0;row<14;row++){int half=row/2;rect(tx-half,ty+row,half*2+1,1,ochre);}rect(tx,ty+5,1,4,dark);dot(tx,ty+11,dark);
    }
    // Separate UV islands for wings/hinges: matte graphite, subtle edge wear.
    for(int row=0;row<6;row++)for(int col=0;col<4;col++){int x=16+col*508,y=1220+row*116;rect(x,y,492,1,edge);rect(x,y+99,492,1,dark);}
    var texture=new Texture2D(size,size,TextureFormat.RGBA32,true,false){name="GLCM75 dark graphite body albedo",wrapMode=TextureWrapMode.Clamp};texture.SetPixels32(pixels);texture.Apply(true,false);
    var mask=new Texture2D(size,size,TextureFormat.RGBA32,true,true){name="GLCM75 matte coating metal smoothness",wrapMode=TextureWrapMode.Clamp};mask.SetPixels32(masks);mask.Apply(true,false);
    var original=renderers.Single(r=>r.name=="Own-static-shell").sharedMaterials[0];graphite=new Material(original){name="GLCM75 dark graphite matte coating"};graphite.SetTexture("_BaseMap",texture);graphite.SetColor("_BaseColor",Color.white);graphite.SetTexture("_MetallicGlossMap",mask);graphite.EnableKeyword("_METALLICSPECGLOSSMAP");graphite.SetFloat("_Metallic",1);graphite.SetFloat("_Smoothness",1);graphite.SetFloat("_BumpScale",.16f);
   }
   foreach(var renderer in renderers){var materials=renderer.sharedMaterials;materials[0]=graphite;renderer.sharedMaterials=materials;}
  }
 }
}
