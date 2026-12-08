using UnityEngine;using UnityEngine.Rendering;
namespace Japensou.NuclearOption.StrategicLaser300M {
 public sealed class StrategicBeamLayers {
  Material core,halo,outer,flare;Texture2D strip,disc;LineRenderer c,h,o;LineRenderer[] filaments;Vector3[][] buffers;Transform lens;Mesh quad;
  static Material Make(Shader shader,Texture2D tex,Color color){var m=new Material(shader);m.name="SL300 additive beam";m.SetFloat("_Surface",1);m.SetFloat("_Blend",2);m.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);m.SetInt("_DstBlend",(int)BlendMode.One);m.SetInt("_ZWrite",0);m.SetInt("_Cull",0);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.SetOverrideTag("RenderType","Transparent");m.renderQueue=3000;if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",tex);if(m.HasProperty("_MainTex"))m.SetTexture("_MainTex",tex);Colour(m,color);return m;}
  static void Colour(Material m,Color c){if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",c);if(m.HasProperty("_Color"))m.SetColor("_Color",c);}
  static Texture2D Texture(bool radial){var t=new Texture2D(64,64,TextureFormat.RGBA32,false,true);t.wrapMode=TextureWrapMode.Clamp;var p=new Color[4096];for(int y=0;y<64;y++)for(int x=0;x<64;x++){float u=(x-31.5f)/31.5f,v=(y-31.5f)/31.5f;float a=Mathf.Pow(Mathf.Clamp01(1-v*v-(radial?u*u:0)),radial?2:3);p[y*64+x]=new Color(1,1,1,a);}t.SetPixels(p);t.Apply(false,true);return t;}
  static LineRenderer Line(Transform root,Material m,int count){var g=new GameObject("SL300 soft beam layer");g.transform.SetParent(root,false);var r=g.AddComponent<LineRenderer>();r.sharedMaterial=m;r.useWorldSpace=true;r.positionCount=count;r.alignment=LineAlignment.View;r.textureMode=LineTextureMode.Stretch;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;return r;}
  public bool Ready=>c;
  public StrategicBeamLayers(Transform root){var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");if(!shader||!shader.isSupported)return;
   strip=Texture(false);disc=Texture(true);core=Make(shader,strip,new Color(28,24,16,1));halo=Make(shader,strip,new Color(7,2,.12f,1));outer=Make(shader,strip,new Color(2.5f,.45f,.015f,1));flare=Make(shader,disc,new Color(22,13,3,1));c=Line(root,core,2);h=Line(root,halo,2);o=Line(root,outer,2);
   filaments=new LineRenderer[4];buffers=new Vector3[4][];for(int i=0;i<4;i++){filaments[i]=Line(root,halo,16);buffers[i]=new Vector3[16];}
   var g=new GameObject("SL300 optical corona");lens=g.transform;lens.SetParent(root,false);quad=new Mesh();quad.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(.5f,.5f,0),new Vector3(-.5f,.5f,0)};quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};quad.triangles=new[]{0,1,2,0,2,3};quad.RecalculateBounds();g.AddComponent<MeshFilter>().sharedMesh=quad;var renderer=g.AddComponent<MeshRenderer>();renderer.sharedMaterial=flare;renderer.shadowCastingMode=ShadowCastingMode.Off;g.SetActive(false);
  }
  static void Shape(LineRenderer r,Vector3 a,Vector3 b,float start,float end){r.SetPosition(0,a);r.SetPosition(1,b);r.startWidth=start;r.endWidth=end;r.enabled=true;}
  public void Draw(Camera camera,Vector3 a,Vector3 b,bool firing,float fade,float age){if(!Ready)return;float d=6+12*Mathf.Clamp01(Vector3.Distance(a,b)/120000);float pulse=firing?1:fade;
   Colour(core,new Color(28,24,16,1)*(firing?1:fade*.22f));Colour(halo,new Color(7,2,.12f,1)*pulse);Colour(outer,new Color(2.5f,.45f,.015f,1)*pulse);
   Shape(c,a,b,firing?2.4f:1.2f,d*(firing?.4f:.2f));Shape(h,a,b,10,d*1.8f);Shape(o,a,b,22,d*3.2f);
   var side=Vector3.Cross((b-a).normalized,camera.transform.forward).normalized;if(side.sqrMagnitude<.1f)side=camera.transform.up;
   for(int k=0;k<4;k++){var v=buffers[k];for(int i=0;i<16;i++){float t=i/15f;float edge=Mathf.Lerp(3,d*.5f,t);float w=Mathf.Sin(t*36+Time.time*13+k*1.7f);v[i]=Vector3.Lerp(a,b,t)+side*(edge*((k<2?-1:1)+.18f*w));}var r=filaments[k];r.SetPositions(v);r.startWidth=.4f;r.endWidth=.8f;r.enabled=true;}
   lens.position=a;lens.rotation=Quaternion.LookRotation(camera.transform.forward);lens.localScale=Vector3.one*(firing&&age<.2f?65:35)*Mathf.Max(.05f,fade);Colour(flare,new Color(22,13,3,1)*pulse);lens.gameObject.SetActive(true);
  }
  public void Clear(){if(!Ready)return;c.enabled=false;h.enabled=false;o.enabled=false;foreach(var f in filaments)f.enabled=false;lens.gameObject.SetActive(false);}
  public void Dispose(){Clear();foreach(var m in new[]{core,halo,outer,flare})if(m)Object.Destroy(m);if(strip)Object.Destroy(strip);if(disc)Object.Destroy(disc);if(quad)Object.Destroy(quad);}
 }
}
