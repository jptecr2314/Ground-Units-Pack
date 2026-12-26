using System;
using UnityEngine;
namespace JpT.Mods.NuclearOption.Mrls {
 public static class MrlsMagazine {
  public const int Cells=60,Capacity=120;
  public const float TubeLength=4f,EndClearance=.02f,ExitClearance=.12f;
  static readonly int[] order=BuildOrder();
  static int[] BuildOrder(){
   var rows=new[]{0,4,1,3,2};var result=new int[Cells];int n=0;
   for(int pair=0;pair<6;pair++)for(int j=0;j<5;j++){
    result[n++]=rows[j]*12+pair;
    result[n++]=rows[(j+2)%5]*12+(11-pair);
   }
   return result;
  }
  public static int CellAt(int ordinal){if(ordinal<0 || ordinal>=Capacity)throw new ArgumentOutOfRangeException(nameof(ordinal));return order[ordinal%Cells];}
  public static int RoundAt(int ordinal){if(ordinal<0 || ordinal>=Capacity)throw new ArgumentOutOfRangeException(nameof(ordinal));return ordinal/Cells;}
  public static Bounds VisualBounds(GameObject preview){
   bool first=true;var bounds=new Bounds();
   foreach(var f in preview.GetComponentsInChildren<MeshFilter>(true))if(f.sharedMesh){var b=f.sharedMesh.bounds;for(int i=0;i<8;i++){var v=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));var p=preview.transform.InverseTransformPoint(f.transform.TransformPoint(v));if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);}}
   if(first)throw new InvalidOperationException("IGR-18 visual geometry missing");return bounds;
  }
 }
}
