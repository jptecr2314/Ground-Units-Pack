using System.IO;
using UnityEngine;

namespace Jpt.GroundUnits.Support
{
    // One shared equipment material per source skin. Keep the APC material intact.
    internal static class EquipmentFinish
    {
        static Material source, shared, pane;

        internal static Material OpticalCover()
        {
            if(pane)return pane;
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {name="Recon optical cover",renderQueue=3000};
            m.SetColor("_BaseColor",new Color(.064f,.149f,.166f,.37f));
            m.SetOverrideTag("RenderType","Transparent");
            m.SetFloat("_Surface",1);
            m.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.One);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite",0);
            m.SetFloat("_Metallic",.37f);
            m.SetFloat("_Smoothness",.94f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("ShadowCaster",false);
            m.SetShaderPassEnabled("DepthOnly",false);
            return pane=m;
        }

        static Texture2D Read(string name,bool linear)
        {
            using var stream=typeof(EquipmentFinish).Assembly.GetManifestResourceStream("support."+name);
            if(stream==null)throw new InvalidDataException("Missing AFV8 support map "+name);
            using var data=new MemoryStream();
            stream.CopyTo(data);
            var map=new Texture2D(2,2,TextureFormat.RGBA32,true,linear)
            {
                name="AFV8_support_"+name,filterMode=FilterMode.Trilinear,
                wrapMode=TextureWrapMode.Clamp,anisoLevel=4
            };
            if(!ImageConversion.LoadImage(map,data.ToArray(),true)||map.width!=1024||map.height!=1024)
                throw new InvalidDataException("Invalid AFV8 support map "+name);
            return map;
        }
        internal static Material Get(Material native)
        {
            if(shared && source==native)return shared;
            var finish=new Material(native){name="AFV8 - support equipment"};
            var mask=Read("mask",true);
            finish.SetTexture("_BaseMap",Read("albedo",false));
            finish.SetTexture("_BumpMap",Read("normal",true));
            finish.SetTexture("_MetallicGlossMap",mask);
            finish.SetTexture("_OcclusionMap",mask);
            finish.SetFloat("_Smoothness",.90f);
            finish.SetFloat("_BumpScale",.72f);
            finish.SetFloat("_OcclusionStrength",.92f);
            finish.EnableKeyword("_NORMALMAP");
            finish.EnableKeyword("_METALLICSPECGLOSSMAP");
            finish.EnableKeyword("_OCCLUSIONMAP");
            finish.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            source=native;
            return shared=finish;
        }
    }
}
