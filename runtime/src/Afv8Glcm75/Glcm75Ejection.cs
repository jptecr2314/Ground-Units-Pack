using UnityEngine;
namespace Japensou.NuclearOption.Glcm75 {
 // A short launch guide. Only this private GLCM-75 clone delays motor/steering.
 public sealed class Glcm75Ejection:MonoBehaviour {
  public float clearDistance=4.2f,speed=20;
  public bool Released {get;private set;}
  public bool Configured {get;private set;}
  Rigidbody body,carrierBody;Missile missile;Transform carrier;Vector3 startLocal,axisLocal;Quaternion rotationLocal;bool gravity;float drag;
  public void Configure(Unit owner,Transform anchor){
   body=GetComponent<Rigidbody>();missile=GetComponent<Missile>();carrier=owner.transform;carrierBody=owner.rb;
   if(anchor){body.position=anchor.position;body.rotation=anchor.rotation;transform.SetPositionAndRotation(anchor.position,anchor.rotation);}
   startLocal=carrier.InverseTransformPoint(body.position);axisLocal=carrier.InverseTransformDirection(transform.forward);rotationLocal=Quaternion.Inverse(carrier.rotation)*body.rotation;gravity=body.useGravity;drag=body.drag;Configured=true;Released=false;Glcm75Plugin.AddGuide(missile,this);
   body.useGravity=false;body.drag=0;body.angularVelocity=Vector3.zero;
   var launcher=owner.GetComponentInChildren<Glcm75AiLauncher>();if(launcher && anchor)Glcm75Exhaust.Eject(launcher.assembly,launcher.CurrentShot);
  }
  public bool Guide(){
   if(Released || !Configured || !body || !carrier)return false;
   float progress=Vector3.Dot(carrier.InverseTransformPoint(body.position)-startLocal,axisLocal);
   if(progress>=clearDistance){Released=true;body.useGravity=gravity;body.drag=drag;Glcm75Plugin.RemoveGuide(missile,this);return false;}
   body.useGravity=false;body.drag=0;body.angularVelocity=Vector3.zero;body.rotation=carrier.rotation*rotationLocal;
   // Constrain the short guided stroke to its bore, including a moving carrier.
   body.position=carrier.TransformPoint(startLocal+axisLocal*progress);
   body.velocity=(carrierBody?carrierBody.GetPointVelocity(body.position):Vector3.zero)+carrier.TransformDirection(axisLocal)*speed;
   return true;
  }
  void OnDisable(){if(Configured&&!Released&&body){body.useGravity=gravity;body.drag=drag;}Glcm75Plugin.RemoveGuide(missile,this);Configured=false;}
  void OnDestroy(){Glcm75Plugin.RemoveGuide(missile,this);}
 }
}
