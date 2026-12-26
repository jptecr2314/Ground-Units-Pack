using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using UnityEngine;
namespace JpT.Mods.NuclearOption.Glcm75 {
 // Native ground WeaponStation/Turret chooses targets and initiates every shot.
 // This class only sequences the already-approved moving launcher and hatch.
 public sealed class Glcm75AiLauncher:MissileLauncher {
  public const float LaunchElevation=35;
  public Glcm75Assembly assembly;
  public UnitPart structuralPart;
  public Glcm75Ejection ActiveEjection {get;set;}
  public bool Busy {get;private set;}
  public int CurrentShot {get;private set;}
  public string LastAbort {get;private set;}
  Quaternion[] closed;GameObject preview;Coroutine pending;Turret turret;Unit requested;
  Quaternion lockedYaw,lockedPitch;
  GameObject cachedPreview;bool rigValid;Vector3 lastBase,lastTip,lastRod;Quaternion lastRamRotation,lastYaw,lastPitch;
  static readonly System.Reflection.FieldInfo Range=AccessTools.Field(typeof(Turret),"targetRange");
  static readonly System.Reflection.FieldInfo Traverse=AccessTools.Field(typeof(Turret),"traverseAngle"),Elevation=AccessTools.Field(typeof(Turret),"elevationAngle");
  void Bind(){var found=GetComponentInParent<Turret>();if(found!=turret){Glcm75Plugin.Unbind(turret,this);turret=found;}Glcm75Plugin.Bind(turret,this);}
  void Start(){Bind();}
  void ShowPreview(){if(!cachedPreview)cachedPreview=Instantiate(assembly.previewPrefab,assembly.launchPoints[CurrentShot],false);cachedPreview.transform.SetParent(assembly.launchPoints[CurrentShot],false);cachedPreview.transform.localPosition=Vector3.zero;cachedPreview.transform.localRotation=Quaternion.identity;cachedPreview.SetActive(true);preview=cachedPreview;}
  void StowPreview(){if(cachedPreview){cachedPreview.SetActive(false);cachedPreview.transform.SetParent(transform,false);}preview=null;}
  void OnDestroy(){Glcm75Plugin.Unbind(turret,this);if(cachedPreview)Destroy(cachedPreview);}
  static readonly System.Reflection.FieldInfo Cell=AccessTools.Field(typeof(MissileLauncher),"currentCell");
  bool Usable(){return PlayerFire.Operational(attachedUnit) && structuralPart && structuralPart.hitPoints>0 && !structuralPart.IsDetached();}
  public bool PreparedFor(Unit target){
   if(!target || !assembly || Busy)return false;
   var d=assembly.yaw.parent.InverseTransformDirection(target.transform.position-transform.position);float yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
   if(!turret)Bind();
   if(turret)Range.SetValue(turret,d.magnitude);
   return Mathf.Abs(Mathf.DeltaAngle(assembly.yaw.localEulerAngles.y,yaw))<.4f && Mathf.Abs(Mathf.DeltaAngle(assembly.pitch.localEulerAngles.x,-LaunchElevation))<.2f;
  }
  void Aim(Unit target,float dt){
   var d=assembly.yaw.parent.InverseTransformDirection(target.transform.position-transform.position);float desired=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
   float pitch=Mathf.MoveTowardsAngle(assembly.pitch.localEulerAngles.x,-LaunchElevation,30*dt);GlcmPose.Local(assembly.pitch,Quaternion.Euler(pitch,0,0));
   if(-Mathf.DeltaAngle(0,pitch)>=19.98f)GlcmPose.Local(assembly.yaw,Quaternion.Euler(0,Mathf.MoveTowardsAngle(assembly.yaw.localEulerAngles.y,desired,35*dt),0));
   if(turret){Traverse.SetValue(turret,Mathf.DeltaAngle(0,assembly.yaw.localEulerAngles.y));Elevation.SetValue(turret,Mathf.DeltaAngle(0,pitch));}
  }
  public override void Fire(Unit owner,Unit target,Vector3 velocity,WeaponStation station,GlobalPosition aimpoint){
   var driver=PlayerFire.Control(owner,station);
   if(Busy || !isActiveAndEnabled || !Usable() || Safety || !IsAttached() || owner!=attachedUnit || !owner.LocalSim || station==null || ammo<=0 || (!driver && !Glcm75GameplayProfile.SurfaceEligible(target)))return;
   if(!driver){float range=Vector3.Distance(owner.transform.position,target.transform.position);if(range<info.targetRequirements.minRange || range>info.targetRequirements.maxRange)return;}
   CurrentShot=(8-ammo)%8;Busy=true;LastAbort="";requested=target;pending=StartCoroutine(Sequence(owner,target,velocity,station,aimpoint,driver));
  }
  IEnumerator Sequence(Unit owner,Unit target,Vector3 velocity,WeaponStation station,GlobalPosition aimpoint,Behaviour driver){
   if(closed==null)closed=assembly.hatches.Select(x=>x.localRotation).ToArray();
   try{
    if(!turret)Bind();
    // AI calls only after PreparedFor; keep the pose fixed through the hatch cycle.
    lockedYaw=assembly.yaw.localRotation;lockedPitch=assembly.pitch.localRotation;
    ShowPreview();
    yield return new WaitForSeconds(.075f);
    for(float t=0;t<.35f;t+=Time.deltaTime){if(!Usable() || !PlayerFire.Continue(driver,owner,station,target))yield break;Hatch(Mathf.Clamp01(t/.35f));yield return null;}
    Hatch(1);if(!Usable() || !PlayerFire.Continue(driver,owner,station,target))yield break;
    Cell.SetValue(this,CurrentShot);int before=ammo;ActiveEjection=null;
    base.Fire(owner,target,owner.rb?owner.rb.GetPointVelocity(transform.position):velocity,station,aimpoint);
    if(ammo==before){LastAbort="Native ground launcher rejected shot";yield break;}
    StowPreview();
    float limit=Time.time+1;
    while(ActiveEjection && !ActiveEjection.Released && Time.time<limit)yield return null;
    yield return new WaitForSeconds(.05f);
    for(float t=0;t<.35f;t+=Time.deltaTime){Hatch(1-Mathf.Clamp01(t/.35f));yield return null;}
   }finally{Close();pending=null;Busy=false;requested=null;}
  }
  void Hatch(float amount){GlcmPose.Local(assembly.hatches[CurrentShot],closed[CurrentShot]*Quaternion.AngleAxis(-110*amount,Vector3.up));}
  void Close(){StowPreview();if(closed!=null)for(int i=0;i<8;i++)if(assembly.hatches[i])assembly.hatches[i].localRotation=closed[i];}
  void LateUpdate(){
   if(!assembly)return;if(!turret)Bind();
   if(Busy){GlcmPose.Local(assembly.yaw,lockedYaw);GlcmPose.Local(assembly.pitch,lockedPitch);}
   else if(Usable() && turret && turret.GetTarget())Aim(turret.GetTarget(),Time.deltaTime);
   if(Usable() && assembly.ramAxis && assembly.ramBase && assembly.ramTip){
    var bp=assembly.ramBase.localPosition;var tp=assembly.ramTip.localPosition;
    if(!rigValid || !GlcmPose.Same(lastYaw,assembly.yaw.localRotation) || !GlcmPose.Same(lastPitch,assembly.pitch.localRotation) || (bp-lastBase).sqrMagnitude>1e-10f || (tp-lastTip).sqrMagnitude>1e-10f || !GlcmPose.Same(lastRamRotation,assembly.ramAxis.localRotation) || (assembly.ramRod && (assembly.ramRod.localPosition-lastRod).sqrMagnitude>1e-10f)){
    var d=assembly.ramTip.position-assembly.ramBase.position;assembly.ramAxis.position=assembly.ramBase.position;if(d.sqrMagnitude>.001f)assembly.ramAxis.rotation=Quaternion.FromToRotation(Vector3.up,d);if(assembly.ramRod)assembly.ramRod.localPosition=new Vector3(0,d.magnitude-2.3f,0);lastBase=bp;lastTip=tp;lastRamRotation=assembly.ramAxis.localRotation;lastYaw=assembly.yaw.localRotation;lastPitch=assembly.pitch.localRotation;if(assembly.ramRod)lastRod=assembly.ramRod.localPosition;rigValid=true;}}else rigValid=false;
   if(Busy && !Usable()){StopAllCoroutines();Close();pending=null;Busy=false;requested=null;}
  }
  void OnDisable(){rigValid=false;StopAllCoroutines();Close();pending=null;Busy=false;requested=null;}
  public override void Rearm(int count,WeaponStation station){if(Busy)return;base.Rearm(count,station);}
 }
}
