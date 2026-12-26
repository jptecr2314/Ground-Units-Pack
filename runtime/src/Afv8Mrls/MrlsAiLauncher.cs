using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using UnityEngine;
namespace JpT.Mods.NuclearOption.Mrls {
 // Native ground WeaponStation/Turret chooses targets and initiates every shot.
 // This class only sequences the already-approved moving launcher and hatch.
 public sealed class MrlsAiLauncher:MissileLauncher {
  public const float LaunchElevation=35;
  public MrlsAssembly assembly;
  public UnitPart structuralPart;
  public Vector3 visualCenter;
  public float frontOffset,rearOffset,releaseOffset;
  public MrlsEjection ActiveEjection {get;set;}
  public bool Busy {get;private set;}
  public int CurrentShot {get;private set;}
  public int ShotOrdinal {get;private set;}
  public int CurrentRound {get;private set;}
  public float CenterOffset=>CurrentRound==0?frontOffset:rearOffset;
  public float GuideTravel=>releaseOffset-CenterOffset;
  public string LastAbort {get;private set;}
  readonly GroundLaunchStop stop=new GroundLaunchStop();readonly MlrsFireSafety fireSafety=new MlrsFireSafety();
  Quaternion[] closed;GameObject preview,reservePreview;Coroutine pending;Turret turret;Unit requested;
  Transform shiftedAnchor;Vector3 anchorRest;
  Quaternion lockedYaw,lockedPitch;
  Quaternion rigYaw,rigPitch;bool rigValid;
  public int ticks,searches;
  static readonly System.Reflection.FieldInfo Cell=AccessTools.Field(typeof(MissileLauncher),"currentCell");
  static readonly System.Reflection.FieldInfo TargetRange=AccessTools.Field(typeof(Turret),"targetRange"),TraverseAngle=AccessTools.Field(typeof(Turret),"traverseAngle"),ElevationAngle=AccessTools.Field(typeof(Turret),"elevationAngle"),Stations=AccessTools.Field(typeof(Turret),"weaponStations");
  public void BindTurret(){if(!turret)turret=GetComponentInParent<Turret>();if(turret)MrlsPlugin.Bind(turret,this);}
  static bool SameRotation(Quaternion a,Quaternion b){float x=a.x-b.x,y=a.y-b.y,z=a.z-b.z,w=a.w-b.w;float dx=x*x+y*y+z*z+w*w;x=a.x+b.x;y=a.y+b.y;z=a.z+b.z;w=a.w+b.w;return Mathf.Min(dx,x*x+y*y+z*z+w*w)<1e-12f;}
  static void Pose(Transform node,Quaternion value){if(!SameRotation(node.localRotation,value))node.localRotation=value;}
  bool Usable(){return isActiveAndEnabled && attachedUnit && !attachedUnit.disabled && attachedUnit.gameObject.activeInHierarchy && structuralPart && structuralPart.hitPoints>0 && !structuralPart.IsDetached();}
  public bool CanConsider(Unit target)=>fireSafety.Consider(target);
  public bool PreparedFor(Unit target){
   if(ammo<=0 || !target || !assembly || Busy || !stop.Ready() || !fireSafety.Ready(attachedUnit,target,assembly.launchPoints[MrlsMagazine.CellAt(MrlsMagazine.Capacity-ammo)]))return false;
   var d=assembly.yaw.parent.InverseTransformDirection(target.transform.position-transform.position);float yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
   if(!turret)BindTurret();
   if(turret)TargetRange.SetValue(turret,d.magnitude);
   return Mathf.Abs(Mathf.DeltaAngle(assembly.yaw.localEulerAngles.y,yaw))<.4f && Mathf.Abs(Mathf.DeltaAngle(assembly.pitch.localEulerAngles.x,-LaunchElevation))<.2f;
  }
  void Aim(Unit target,float dt){
   var d=assembly.yaw.parent.InverseTransformDirection(target.transform.position-transform.position);float desired=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
   float pitch=Mathf.MoveTowardsAngle(assembly.pitch.localEulerAngles.x,-LaunchElevation,30*dt);Pose(assembly.pitch,Quaternion.Euler(pitch,0,0));
   if(-Mathf.DeltaAngle(0,pitch)>=34.98f)Pose(assembly.yaw,Quaternion.Euler(0,Mathf.MoveTowardsAngle(assembly.yaw.localEulerAngles.y,desired,35*dt),0));
   if(turret){TraverseAngle.SetValue(turret,Mathf.DeltaAngle(0,assembly.yaw.localEulerAngles.y));ElevationAngle.SetValue(turret,Mathf.DeltaAngle(0,pitch));}
  }
  public override void Fire(Unit owner,Unit target,Vector3 velocity,WeaponStation station,GlobalPosition aimpoint){
   var driver=PlayerFire.Control(owner,station);
   if((!driver && !stop.Ready()) || Busy || !gameObject.activeInHierarchy || !Usable() || Safety || !IsAttached() || owner!=attachedUnit || !owner.LocalSim || station==null || ammo<=0 || (!driver && !MrlsPlugin.SurfaceEligible(target)))return;
   if(!driver){float range=Vector3.Distance(owner.transform.position,target.transform.position);if(range<info.targetRequirements.minRange || range>info.targetRequirements.maxRange)return;}
   ShotOrdinal=MrlsMagazine.Capacity-ammo;if(ShotOrdinal<0 || ShotOrdinal>=MrlsMagazine.Capacity)return;
   CurrentShot=MrlsMagazine.CellAt(ShotOrdinal);CurrentRound=MrlsMagazine.RoundAt(ShotOrdinal);Busy=true;LastAbort="";requested=target;pending=StartCoroutine(Sequence(owner,target,velocity,station,aimpoint,driver));
  }
  IEnumerator Sequence(Unit owner,Unit target,Vector3 velocity,WeaponStation station,GlobalPosition aimpoint,Behaviour driver){
   if(closed==null)closed=assembly.hatches.Select(x=>x.localRotation).ToArray();
   try{
    if(!turret)BindTurret();
    // AI calls only after PreparedFor; keep the pose fixed through the hatch cycle.
    lockedYaw=assembly.yaw.localRotation;lockedPitch=assembly.pitch.localRotation;
    shiftedAnchor=assembly.launchPoints[CurrentShot];anchorRest=shiftedAnchor.localPosition;shiftedAnchor.localPosition=anchorRest+Vector3.forward*CenterOffset-visualCenter;
    ShowPreview(ref preview,Vector3.zero);
    if(CurrentRound==0)ShowPreview(ref reservePreview,Vector3.back*(frontOffset-rearOffset));
    yield return new WaitForSeconds(.075f);
    for(float t=0;t<.35f;t+=Time.deltaTime){if(!Usable() || !PlayerFire.Continue(driver,owner,station,target) || (!driver && !stop.Ready()))yield break;Hatch(Mathf.Clamp01(t/.35f));yield return null;}
    Hatch(1);if(!Usable() || !PlayerFire.Continue(driver,owner,station,target) || (!driver && !stop.Ready()) || (!driver && !fireSafety.Ready(owner,target,shiftedAnchor,true))){LastAbort=fireSafety.Reason;yield break;}
    Cell.SetValue(this,CurrentShot);int before=ammo;ActiveEjection=null;
    base.Fire(owner,target,owner.rb?owner.rb.GetPointVelocity(transform.position):velocity,station,aimpoint);
    if(ammo==before){LastAbort="Native ground launcher rejected shot";yield break;}
    if(preview)preview.SetActive(false);
    float limit=Time.time+1;
    while(ActiveEjection && !ActiveEjection.Released && Time.time<limit)yield return null;
    yield return new WaitForSeconds(.05f);
    for(float t=0;t<.35f;t+=Time.deltaTime){Hatch(1-Mathf.Clamp01(t/.35f));yield return null;}
   }finally{Close();pending=null;Busy=false;requested=null;}
  }
  void ShowPreview(ref GameObject item,Vector3 position){if(!item)item=Instantiate(assembly.previewPrefab,assembly.transform,false);item.transform.SetParent(shiftedAnchor,false);item.transform.localPosition=position;item.transform.localRotation=Quaternion.identity;item.transform.localScale=assembly.previewPrefab.transform.localScale;item.SetActive(true);}
  void StowPreview(GameObject item){if(!item)return;item.SetActive(false);if(assembly)item.transform.SetParent(assembly.transform,false);}
  void Hatch(float amount){if(closed!=null&&assembly.hatches[CurrentShot])Pose(assembly.hatches[CurrentShot],closed[CurrentShot]*Quaternion.AngleAxis(-110*amount,Vector3.right));}
  void Close(){StowPreview(preview);StowPreview(reservePreview);if(shiftedAnchor)shiftedAnchor.localPosition=anchorRest;shiftedAnchor=null;if(closed!=null&&assembly&&assembly.hatches[CurrentShot])Pose(assembly.hatches[CurrentShot],closed[CurrentShot]);}
  public void Tick(){
   ticks++;
   if(!assembly)return;
   if(!Usable()){stop.Release();if(Busy){StopAllCoroutines();Close();pending=null;Busy=false;requested=null;}rigValid=false;return;}
   if(!turret)BindTurret();
   stop.Tick(this,turret,true,Busy);
   // Complete the native local target transition for runtime-created mounts.
   // ChooseTarget owns the decision; never acquire an extra contact here.
   if(turret && attachedUnit.LocalSim && turret.GetTarget() && !turret.enabled){turret.SetStowed(false);turret.SetTarget(turret.GetTarget().persistentID,((WeaponStation[])Stations.GetValue(turret))[0].Number);}
   if(Busy){Pose(assembly.yaw,lockedYaw);Pose(assembly.pitch,lockedPitch);}
   else if(turret && turret.GetTarget())Aim(turret.GetTarget(),Time.deltaTime);
   var y=assembly.yaw.localRotation;var p=assembly.pitch.localRotation;
   if(!rigValid||!SameRotation(y,rigYaw)||!SameRotation(p,rigPitch)){
    if(assembly.ramAxis && assembly.ramBase && assembly.ramTip){var d=assembly.ramTip.position-assembly.ramBase.position;assembly.ramAxis.position=assembly.ramBase.position;if(d.sqrMagnitude>.001f)assembly.ramAxis.rotation=Quaternion.FromToRotation(Vector3.up,d);if(assembly.ramRod)assembly.ramRod.localPosition=new Vector3(0,d.magnitude-1.0276433338262492f,0);}
    rigYaw=y;rigPitch=p;rigValid=true;
   }
  }
  void OnDisable(){stop.Release();StopAllCoroutines();Close();pending=null;Busy=false;requested=null;rigValid=false;}
  void OnDestroy(){MrlsPlugin.Unbind(turret,this);if(preview)Destroy(preview);if(reservePreview)Destroy(reservePreview);}
  public override void Rearm(int count,WeaponStation station){if(Busy)return;base.Rearm(count,station);}
 }
}
