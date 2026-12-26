using System;
using System.Collections;
using HarmonyLib;
using UnityEngine;
namespace JpT.Mods.NuclearOption.Nl98 {
    public sealed class Nl98Launcher:MissileLauncher {
        public Transform[] hatches,storedPositions;
        public GameObject previewPrefab;
        public UnitPart structuralPart;
        public Transform ramAxis,ramBase,ramTip,ramRod;
        public float rodLength=2.3f;
        public IrmSelfDefenseLauncher[] selfDefense;
        float defenseHoldUntil;
        bool DefenseHasPriority(){
            if(selfDefense!=null)foreach(var defense in selfDefense)
                if(defense && defense.isActiveAndEnabled && defense.HasActionableThreat()){defenseHoldUntil=Time.time+2;break;}
            return Time.time<defenseHoldUntil;
        }
        public const float TraverseClearanceElevation=20f;
        readonly LaunchCycle cycle=new LaunchCycle();
        Quaternion[] closed;
        GameObject preview,cachedPreview;
        bool rigValid;Vector3 lastBase,lastTip;Quaternion lastRamRotation,lastYaw,lastPitch;Vector3 lastRod;
        void Bind(){var found=GetComponentInParent<Turret>(true);if(found!=aimTurret){Afv8Nl98Plugin.Unbind(aimTurret,this);aimTurret=found;}Afv8Nl98Plugin.Bind(aimTurret,this);}
        void Start(){Bind();}
        void ShowPreview(int cell){if(!cachedPreview)cachedPreview=Instantiate(previewPrefab,storedPositions[cell],false);cachedPreview.transform.SetParent(storedPositions[cell],false);cachedPreview.transform.localPosition=Vector3.zero;cachedPreview.transform.localRotation=Quaternion.identity;cachedPreview.SetActive(true);preview=cachedPreview;}
        void StowPreview(){if(cachedPreview){cachedPreview.SetActive(false);cachedPreview.transform.SetParent(transform,false);}preview=null;}
        void OnDestroy(){Afv8Nl98Plugin.Unbind(aimTurret,this);if(cachedPreview)Destroy(cachedPreview);}
        Coroutine pending;
        int generation;
        float nextRequest;
        Turret aimTurret;
        Unit requestedTarget;
        bool preparing;
        bool traversePreparation;
        static readonly System.Reflection.FieldInfo TraverseAngle=AccessTools.Field(typeof(Turret),"traverseAngle"),ElevationAngle=AccessTools.Field(typeof(Turret),"elevationAngle"),TraverseRate=AccessTools.Field(typeof(Turret),"traverseRate"),ElevationRate=AccessTools.Field(typeof(Turret),"elevationRate"),TargetRange=AccessTools.Field(typeof(Turret),"targetRange");
        static readonly System.Reflection.FieldInfo CurrentCell=AccessTools.Field(typeof(MissileLauncher),"currentCell");
        static readonly System.Reflection.FieldInfo NativeFireInterval=AccessTools.Field(typeof(MissileLauncher),"fireInterval");
        public override void Fire(Unit owner,Unit target,Vector3 inheritedVelocity,WeaponStation station,GlobalPosition aimpoint) {
            if(!isActiveAndEnabled || owner==null || owner!=attachedUnit || Safety || !IsAttached() || Time.time<nextRequest || !Usable())return;
            var driver=PlayerFire.Control(owner,station);
            if(preparing || cycle.Busy || pending!=null || (!driver && (!target || target.disabled)))return;
            if(hatches==null || hatches.Length!=8 || storedPositions==null || storedPositions.Length!=8 || !previewPrefab)return;
            if(ammo<=0)return;
            requestedTarget=target;preparing=true;
            if(closed==null) {closed=new Quaternion[8];for(int i=0;i<8;i++)closed[i]=hatches[i].localRotation;}
            pending=StartCoroutine(Sequence(owner,target,inheritedVelocity,station,aimpoint,driver));
        }
        bool AimSettings(Unit target,out float yaw,out float elevation,out float range) {
            if(!aimTurret)Bind();yaw=elevation=range=0;
            if(!aimTurret || !target || target.disabled)return false;
            var frame=aimTurret.transform.parent;var delta=target.transform.position-transform.position;
            var local=frame?frame.InverseTransformDirection(delta):delta;float horizontal=new Vector2(local.x,local.z).magnitude;range=delta.magnitude;
            yaw=horizontal>.01f?Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg:Mathf.DeltaAngle(0,aimTurret.transform.localEulerAngles.y);
            float limit=aimTurret.GetTraverseRange();if(limit<360)yaw=Mathf.Clamp(yaw,-limit,limit);
            elevation=LaunchCycle.LaunchElevation(horizontal,local.y);return true;
        }
        public bool PreparedFor(Unit target) {
            if(DefenseHasPriority() && !cycle.Busy)return false;
            float yaw,elevation,range;if(!AimSettings(target,out yaw,out elevation,out range))return false;
            TargetRange.SetValue(aimTurret,range);
            return Mathf.Abs(Mathf.DeltaAngle(aimTurret.transform.localEulerAngles.y,yaw))<.5f && Mathf.Abs(Mathf.DeltaAngle(transform.localEulerAngles.x,-elevation))<.1f;
        }
        void AimTowards(Unit target,float dt) {
            if(DefenseHasPriority() && !cycle.Busy){
                if(!aimTurret)Bind();
                float parkPitch=Mathf.MoveTowardsAngle(transform.localEulerAngles.x,0,(float)ElevationRate.GetValue(aimTurret)*dt);
                Nl98Pose.Local(transform,Quaternion.Euler(parkPitch,0,0));ElevationAngle.SetValue(aimTurret,Mathf.DeltaAngle(0,parkPitch));return;
            }
            float yaw,elevation,range;if(!AimSettings(target,out yaw,out elevation,out range))return;
            float currentYaw=aimTurret.transform.localEulerAngles.y;
            float currentElevation=-Mathf.DeltaAngle(0,transform.localEulerAngles.x);
            float yawError=Mathf.Abs(Mathf.DeltaAngle(currentYaw,yaw));
            if(traversePreparation && yawError<.5f)traversePreparation=false;
            if(!traversePreparation && (yawError>5f || (yawError>=.5f && currentElevation<9.98f)))traversePreparation=true;
            float pitchGoal=traversePreparation?Mathf.Max(elevation,TraverseClearanceElevation):elevation;
            float p=Mathf.MoveTowardsAngle(transform.localEulerAngles.x,-pitchGoal,(float)ElevationRate.GetValue(aimTurret)*dt);
            // Lift first; keep the transit attitude until the horizontal turn ends.
            float y=currentYaw;
            if(!traversePreparation || currentElevation>=TraverseClearanceElevation-.02f)
                y=Mathf.MoveTowardsAngle(currentYaw,yaw,(float)TraverseRate.GetValue(aimTurret)*dt);
            Nl98Pose.Local(aimTurret.transform,Quaternion.Euler(0,y,0));Nl98Pose.Local(transform,Quaternion.Euler(p,0,0));
            TraverseAngle.SetValue(aimTurret,Mathf.DeltaAngle(0,y));ElevationAngle.SetValue(aimTurret,Mathf.DeltaAngle(0,p));TargetRange.SetValue(aimTurret,range);
        }
        bool Usable(){return PlayerFire.Operational(attachedUnit) && (structuralPart==null || (!structuralPart.IsDetached() && structuralPart.hitPoints>0));}
        IEnumerator Sequence(Unit owner,Unit target,Vector3 velocity,WeaponStation station,GlobalPosition aimpoint,Behaviour driver) {
            int ticket=generation;
            while(ReferenceEquals(driver,null) && !PreparedFor(target)){
                if(ticket!=generation || !owner || !Usable() || !target || target.disabled || ammo<=0){Cancel();yield break;}
                yield return null;
            }
            if(ticket!=generation || !cycle.Begin(Time.timeAsDouble,ammo)){Cancel();yield break;}
            preparing=false;int cell=cycle.Cell;
            // No native projectile or rigidbody exists until native Fire is released.
            // Stored anchors remain active: native OnEnable disables launchTransforms.
            ShowPreview(cell);
            while(cycle.Busy && ticket==generation) {
                if(!owner || !Usable() || !IsAttached() || ammo<=0 || !PlayerFire.Continue(driver,owner,station,target)){Cancel();yield break;}
                double now=Time.timeAsDouble;
                hatches[cell].localRotation=closed[cell]*Quaternion.AngleAxis(-110*cycle.Open(now),Vector3.up);
                if(cycle.Release(now,preview!=null) && (driver || PreparedFor(target)))break;
                yield return null;
            }
            if(ticket!=generation || !cycle.Busy || !owner || !Usable())yield break;
            // Preserve native ammo accounting, costs, effects, reload and network spawn.
            CurrentCell.SetValue(this,cell);
            int before=ammo;
            try { base.Fire(owner,target,velocity,station,aimpoint); }
            catch(Exception error) { Debug.LogException(error,this); }
            finally { StowPreview();cycle.Complete(ammo<before); }
            nextRequest=Time.time+Mathf.Max(.35f,(float)NativeFireInterval.GetValue(this)-(float)(LaunchCycle.Delay+LaunchCycle.Opening)+.01f);
            yield return new WaitForSeconds(.35f);
            if(hatches[cell])hatches[cell].localRotation=closed[cell];
            pending=null;requestedTarget=null;
        }
        void LateUpdate(){
            if(!aimTurret)Bind();
            if(Usable() && aimTurret && !PlayerFire.Driving(attachedUnit) && (aimTurret.enabled || preparing || cycle.Busy || DefenseHasPriority()))AimTowards(requestedTarget?requestedTarget:aimTurret.GetTarget(),Time.deltaTime);
            if(Usable() && ramAxis && ramBase && ramTip){
                var bp=ramBase.localPosition;var tp=ramTip.localPosition;
                bool moved=!rigValid || !aimTurret || !Nl98Pose.Same(lastYaw,aimTurret.transform.localRotation) || !Nl98Pose.Same(lastPitch,transform.localRotation) || (bp-lastBase).sqrMagnitude>1e-10f || (tp-lastTip).sqrMagnitude>1e-10f || !Nl98Pose.Same(lastRamRotation,ramAxis.localRotation) || (ramRod && (ramRod.localPosition-lastRod).sqrMagnitude>1e-10f);
                if(moved){
                ramAxis.position=ramBase.position;
                var direction=ramTip.position-ramBase.position;
                if(direction.sqrMagnitude>.0001f)ramAxis.rotation=Quaternion.FromToRotation(Vector3.up,direction);
                if(ramRod)ramRod.localPosition=new Vector3(0,direction.magnitude-rodLength,0);
                lastBase=bp;lastTip=tp;lastRamRotation=ramAxis.localRotation;lastYaw=aimTurret?aimTurret.transform.localRotation:Quaternion.identity;lastPitch=transform.localRotation;if(ramRod)lastRod=ramRod.localPosition;rigValid=true;
                }
            }else rigValid=false;
            if((cycle.Busy || preparing) && !Usable())Cancel();
        }
        void Cancel(){
            generation++;
            StowPreview();
            if(closed!=null && hatches!=null)for(int i=0;i<Math.Min(hatches.Length,closed.Length);i++)if(hatches[i])hatches[i].localRotation=closed[i];
            cycle.Complete(false);pending=null;
            preparing=false;requestedTarget=null;
            traversePreparation=false;
        }
        void OnDisable(){ StopAllCoroutines();Cancel();rigValid=false; }
        public override void Rearm(int count,WeaponStation station){
            // In-flight opening is aborted without spending ammo; base owns reload timing.
            if(cycle.Busy || preparing){StopAllCoroutines();Cancel();}
            base.Rearm(count,station);
        }
    }
    public sealed class Nl98FinDeploy:MonoBehaviour {
        public Transform[] hinges;
        public Transform axialRoll;
        public float clearDistance=4.2f,openingDistance=.55f;
        Vector3 launchPosition;
        Quaternion[] folded;
        Quaternion storedRoll;bool deployed;
        void OnEnable(){
            deployed=false;launchPosition=transform.position;
            if(folded==null || folded.Length!=hinges.Length){folded=new Quaternion[hinges.Length];for(int i=0;i<hinges.Length;i++)folded[i]=hinges[i].localRotation;if(axialRoll)storedRoll=axialRoll.localRotation;}
            else {for(int i=0;i<hinges.Length;i++)if(hinges[i])hinges[i].localRotation=folded[i];if(axialRoll)axialRoll.localRotation=storedRoll;}
        }
        void LateUpdate(){
            if(deployed)return;
            float f=Mathf.Clamp01((Vector3.Distance(transform.position,launchPosition)-clearDistance)/openingDistance);
            for(int i=0;i<hinges.Length;i++)if(hinges[i])hinges[i].localRotation=Quaternion.Slerp(folded[i],Quaternion.identity,f);
            if(axialRoll)axialRoll.localRotation=Quaternion.Slerp(storedRoll,Quaternion.identity,f);
            deployed=f>=1;
        }
    }
}
