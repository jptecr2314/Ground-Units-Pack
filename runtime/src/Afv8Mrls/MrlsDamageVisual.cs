using UnityEngine;
namespace Japensou.NuclearOption.Mrls {
    // Per-part appearance only. Native UnitPart remains the damage authority.
    public sealed class MrlsDamageVisual:MonoBehaviour {
        public UnitPart part;
        public Renderer[] targets;
        MaterialPropertyBlock block;
        Color[] original;
        float seen=float.NaN;
        static readonly int BaseColor=Shader.PropertyToID("_BaseColor");
        void Awake(){
            block=new MaterialPropertyBlock();original=new Color[targets.Length];
            for(int i=0;i<targets.Length;i++)original[i]=targets[i].sharedMaterial.GetColor(BaseColor);
        }
        void OnEnable(){seen=float.NaN;}
        void LateUpdate(){
            if(!part || seen==part.hitPoints)return;seen=part.hitPoints;
            float damage=1-Mathf.Clamp01(seen/100f),shade=Mathf.Lerp(1,.28f,damage);
            for(int i=0;i<targets.Length;i++)if(targets[i]){
                targets[i].GetPropertyBlock(block);var c=original[i]*shade;c.a=original[i].a;
                block.SetColor(BaseColor,c);targets[i].SetPropertyBlock(block);
            }
        }
    }
}
