using System;using UnityEngine;
namespace JpT.Mods.NuclearOption.Mrls {
 public sealed class MrlsEjection:MonoBehaviour {
  public static event Action<MrlsEjection> ClearedTube;
  public bool Released{get;private set;}public bool Configured{get;private set;}
  public int CellIndex{get;private set;}public int SalvoRound{get;private set;}public int Ordinal{get;private set;}
  public float RequiredTravel{get;private set;}
  Rigidbody body,ownerBody;Missile missile;Transform carrier;Vector3 startLocal,axisLocal;Quaternion rotationLocal;bool gravity;float drag;Collider[] colliders;bool[] enabledBefore;
  public void Configure(Unit owner,Transform anchor,float requiredTravel,int cell,int round,int ordinal){
   Released=false;Configured=false;RequiredTravel=requiredTravel;CellIndex=cell;SalvoRound=round;Ordinal=ordinal;
   body=GetComponent<Rigidbody>();missile=GetComponent<Missile>();ownerBody=owner.rb;carrier=owner.transform;body.position=anchor.position;body.rotation=anchor.rotation;transform.SetPositionAndRotation(anchor.position,anchor.rotation);
   startLocal=carrier.InverseTransformPoint(body.position);axisLocal=carrier.InverseTransformDirection(transform.forward);rotationLocal=Quaternion.Inverse(carrier.rotation)*body.rotation;gravity=body.useGravity;drag=body.drag;
   colliders=GetComponentsInChildren<Collider>(true);enabledBefore=new bool[colliders.Length];for(int i=0;i<colliders.Length;i++){enabledBefore[i]=colliders[i].enabled;colliders[i].enabled=false;}
   body.useGravity=false;body.drag=0;body.angularVelocity=Vector3.zero;Configured=true;MrlsPlugin.AddGuide(missile,this);
  }
  public bool Guide(){
   if(Released||!Configured||!body||!carrier)return false;
   float progress=Vector3.Dot(carrier.InverseTransformPoint(body.position)-startLocal,axisLocal);
   if(progress>=RequiredTravel){Released=true;Restore();MrlsPlugin.RemoveGuide(missile,this);ClearedTube?.Invoke(this);return false;}
   body.useGravity=false;body.drag=0;body.angularVelocity=Vector3.zero;body.rotation=carrier.rotation*rotationLocal;body.position=carrier.TransformPoint(startLocal+axisLocal*progress);
   body.velocity=(ownerBody?ownerBody.GetPointVelocity(body.position):Vector3.zero)+carrier.TransformDirection(axisLocal)*20;return true;
  }
  void Restore(){if(body){body.useGravity=gravity;body.drag=drag;}if(colliders!=null)for(int i=0;i<colliders.Length;i++)if(colliders[i])colliders[i].enabled=enabledBefore[i];}
  void OnDisable(){if(Configured&&!Released)Restore();MrlsPlugin.RemoveGuide(missile,this);Configured=false;}
  void OnDestroy(){MrlsPlugin.RemoveGuide(missile,this);}
 }
}
