using System;
using HarmonyLib;
using UnityEngine;
namespace JpT.Mods.NuclearOption.Nl98 {
 [DefaultExecutionOrder(150)]
 public sealed class IrmSelfDefenseLauncher:MissileLauncher {
  public Turret defenseTurret;
  public Transform baseYaw,seat,bank;
  public UnitPart structuralPart;
  public GameObject[] storedVisuals;
  public Transform[] exits;
  static readonly System.Reflection.FieldInfo Range=AccessTools.Field(typeof(Turret),"targetRange");
  static readonly System.Reflection.FieldInfo Cell=AccessTools.Field(typeof(MissileLauncher),"currentCell");
  public const float StandbyDelay=.75f,StandbyRate=90f;
  Unit aimTarget;Quaternion commanded;bool haveCommand;int seenAmmo=-1;bool seenIntact;
  float lastAimAt=-100,lastEngagedAt=-100;bool settled;
  Turret registered;
  void Bind(){if(registered!=defenseTurret){Afv8Nl98Plugin.Unbind(registered,this);registered=defenseTurret;}Afv8Nl98Plugin.Bind(registered,this);}
  void Start(){Bind();}
  void OnDestroy(){Afv8Nl98Plugin.Unbind(registered,this);}
  Transform armHinge;Quaternion deployedArm;float foldedAngle;bool armResolved;
  public const float FoldedArmAngle=90f,ArmRate=60f;
  void ResolveArm(){if(armResolved)return;armResolved=true;for(var t=seat?seat.parent:null;t&&t!=bank;t=t.parent)if(t.name.EndsWith("single arm hinge",StringComparison.Ordinal)){armHinge=t;deployedArm=t.localRotation;break;}}
  public bool ArmExtended{get{ResolveArm();return !armHinge||foldedAngle<.1f;}}
  public float ArmFoldAngle=>foldedAngle;
  void MoveArm(bool fold,float dt){ResolveArm();if(!armHinge)return;var orientation=seat.rotation;foldedAngle=Mathf.MoveTowards(foldedAngle,fold?FoldedArmAngle:0,ArmRate*dt);float sign=armHinge.name.StartsWith("IRM L |",StringComparison.Ordinal)?-1:1;Nl98Pose.Local(armHinge,deployedArm*Quaternion.AngleAxis(sign*foldedAngle,Vector3.forward));Nl98Pose.World(seat,orientation);}
  public bool IsThreat(Unit candidate) {
   var m=candidate as Missile;
   return attachedUnit && !attachedUnit.disabled && m && !m.disabled &&
    m.NetworkHQ && attachedUnit.NetworkHQ && m.NetworkHQ!=attachedUnit.NetworkHQ &&
    m.targetID==attachedUnit.persistentID;
  }
  bool Healthy(){return attachedUnit && !attachedUnit.disabled && structuralPart && structuralPart.hitPoints>0 && !structuralPart.IsDetached();}
  public bool HasActionableThreat(){
   if(!Healthy() || ammo<=0 || !defenseTurret || !defenseTurret.enabled || !info || !seat)return false;
   var target=defenseTurret.GetTarget();if(!IsThreat(target))return false;
   float range=Vector3.Distance(target.transform.position,seat.position);
   return range>=info.targetRequirements.minRange && range<=info.targetRequirements.maxRange;
  }
  public bool PreparedFor(Unit target) {
   if(!Healthy() || ammo<=0 || !IsThreat(target) || !baseYaw || !seat || !bank)return false;
   var delta=target.transform.position-seat.position;float distance=delta.magnitude;
   Range.SetValue(defenseTurret,distance);
   if(distance<info.targetRequirements.minRange || distance>info.targetRequirements.maxRange)return false;
   aimTarget=target;lastAimAt=Time.time;
   if(!ArmExtended)return false;
   var local=baseYaw.parent.InverseTransformDirection(delta);
   float az=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
   float relativeElevation=Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg;
   float turn=Mathf.MoveTowardsAngle(Mathf.DeltaAngle(0,baseYaw.localEulerAngles.y),az,180*Time.fixedDeltaTime);
   Nl98Pose.Local(baseYaw,Quaternion.Euler(0,turn,0));
   // Keep the body clear of the nearby module. Physical mount geometry has
   // elevation limits even though azimuth is unrestricted.
   float elev=Mathf.Clamp(relativeElevation,0,60)*Mathf.Deg2Rad;
   float a=az*Mathf.Deg2Rad;
   var direction=baseYaw.parent.TransformDirection(new Vector3(Mathf.Sin(a)*Mathf.Cos(elev),Mathf.Sin(elev),Mathf.Cos(a)*Mathf.Cos(elev)));
   var desired=Quaternion.LookRotation(direction,attachedUnit.transform.up);
   commanded=Quaternion.RotateTowards(haveCommand?commanded:seat.rotation,desired,180*Time.fixedDeltaTime);haveCommand=true;Nl98Pose.World(seat,commanded);
   return relativeElevation>=-25 && relativeElevation<=85 &&
    distance>=info.targetRequirements.minRange && distance<=info.targetRequirements.maxRange &&
    Mathf.Abs(Mathf.DeltaAngle(turn,az))<2 && Vector3.Angle(seat.forward,delta)<Mathf.Min(25,info.targetRequirements.minAlignment);
  }
  bool ExitClear() {
   if(exits==null || exits.Length!=2)return false;
   int i=Mathf.Clamp((int)Cell.GetValue(this),0,1);var p=exits[i];
   // Native raycast masks retain environment/vehicle occlusion, with no
   // collision disabling or target deletion used to manufacture interception.
   return !Physics.Raycast(p.position,p.forward,2.5f,~PhysicsLayers.ExclusionZonesMask,QueryTriggerInteraction.Ignore);
  }
  public override void Fire(Unit owner,Unit target,Vector3 velocity,WeaponStation station,GlobalPosition aimpoint) {
   if(owner!=attachedUnit || Safety || !isActiveAndEnabled || !Healthy() || !IsAttached() || ammo<=0 || (!PlayerFire.Control(owner,station) && (!IsThreat(target) || !PreparedFor(target) || !ExitClear())))return;
   base.Fire(owner,target,velocity,station,aimpoint);SyncVisuals();
  }
  void SyncVisuals(){
   bool intact=structuralPart && structuralPart.hitPoints>0 && !structuralPart.IsDetached() && attachedUnit && !attachedUnit.disabled;
   if(seenAmmo==ammo && seenIntact==intact)return;seenAmmo=ammo;seenIntact=intact;
   int next=Mathf.Clamp((int)Cell.GetValue(this),0,1),loaded=Mathf.Clamp(ammo,0,2);
   if(storedVisuals!=null)for(int i=0;i<storedVisuals.Length;i++)if(storedVisuals[i]){
    bool visible=false;if(intact)for(int j=0;j<loaded;j++)visible|=(next+j)%2==i;
    storedVisuals[i].SetActive(visible);
   }
  }
  void LateUpdate(){
   if(registered!=defenseTurret)Bind();
   SyncVisuals();
   if(!Healthy() || !baseYaw || !seat || !bank)return;
   if(PlayerFire.Driving(attachedUnit)){settled=false;MoveArm(false,Time.deltaTime);return;}
   if(HasActionableThreat()){
    settled=false;
    lastEngagedAt=Time.time;MoveArm(false,Time.deltaTime);
    if(haveCommand)Nl98Pose.World(seat,commanded);
    else seat.rotation=Quaternion.RotateTowards(seat.rotation,Quaternion.LookRotation(baseYaw.forward,bank.up),StandbyRate*Time.deltaTime);
    return;
   }
   if(haveCommand && Time.time-lastEngagedAt<StandbyDelay){Nl98Pose.World(seat,commanded);return;}
   haveCommand=false;aimTarget=null;
   ReturnToRest(Time.deltaTime);
  }
  void ReturnToRest(float dt){
   if(settled && Nl98Pose.Same(baseYaw.localRotation,Quaternion.identity) && Nl98Pose.Same(seat.rotation,bank.rotation) && foldedAngle==FoldedArmAngle)return;
   var previous=seat.rotation;
   float yaw=Mathf.MoveTowardsAngle(Mathf.DeltaAngle(0,baseYaw.localEulerAngles.y),0,StandbyRate*dt);
   Nl98Pose.Local(baseYaw,Quaternion.Euler(0,yaw,0));
   // Neutral heading follows the NL-98 bank, instead of keeping the last
   // combat bearing. The upper seat and lower bearing return smoothly.
   Nl98Pose.World(seat,Quaternion.RotateTowards(previous,Quaternion.LookRotation(baseYaw.forward,bank.up),StandbyRate*dt));
   if(Mathf.Abs(Mathf.DeltaAngle(0,baseYaw.localEulerAngles.y))<.5f&&Quaternion.Angle(seat.rotation,Quaternion.LookRotation(baseYaw.forward,bank.up))<.5f)MoveArm(true,dt);
   settled=foldedAngle==FoldedArmAngle && Nl98Pose.Same(baseYaw.localRotation,Quaternion.identity) && Nl98Pose.Same(seat.rotation,bank.rotation);
  }
 }
}
