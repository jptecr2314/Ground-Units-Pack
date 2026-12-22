using UnityEngine;
namespace Jpt.GroundUnits.Anvil30 {
 [DefaultExecutionOrder(-1800)]
 public sealed class Optics:MonoBehaviour {
    public GroundVehicle unit;
    public Transform pitch,lift,pan,tilt,eye;
    public Transform[] arms,stages;
    public Turret turret;
    public UnitPart part;
    public TargetDetector sensor;
    public MissileLauncher rocket,ir;
    public MeshRenderer[] stores;
    float wait,extension,next,moving;
    Rigidbody body;
    void Awake(){body=GetComponent<Rigidbody>();}
    Unit marked;FactionHQ owner;
    int ammo=-1;
    void Clear(){
        if(owner && !ReferenceEquals(marked,null))owner.UpdateLasedState(marked,false);
        marked=null;owner=null;
    }
    void OnDisable(){Clear();wait=moving=extension=0;
        if(lift)lift.localPosition=Vector3.zero;
        if(stages!=null)foreach(var stage in stages)if(stage)stage.localPosition=Vector3.zero;
    }
    void OnDestroy()=>Clear();
    void FixedUpdate(){
        if(!unit||!turret||!pitch||!eye||!rocket){Clear();return;}
        foreach(var arm in arms)arm.localRotation=pitch.localRotation;
        bool active=unit.isActiveAndEnabled&&!unit.disabled&&part&&part.hitPoints>0&&sensor&&sensor.IsOperational();
        bool parked=active&&Mathf.Abs(unit.speed)<.45f&&body&&body.linearVelocity.sqrMagnitude<.25f;
        moving=parked?0:moving+Time.fixedDeltaTime;
        if(parked)wait+=Time.fixedDeltaTime;
        else if(!active||moving>.25f)wait=0;
        extension=Mathf.MoveTowards(extension,wait>=2?1.2f:0,.9f*Time.fixedDeltaTime);
        for(int i=0;i<3;i++)stages[i].localPosition=Vector3.up*(extension*(i+1)/3f);
        lift.localPosition=Vector3.up*extension;
        if(ir&&stores!=null&&ammo!=ir.ammo){
            ammo=ir.ammo;
            for(int i=0;i<stores.Length;i++)if(stores[i])stores[i].gameObject.SetActive(i>=4-ammo);
        }
        Unit target=active?turret.GetTarget():null;
        bool tracking=target&&!target.disabled&&target.NetworkHQ!=unit.NetworkHQ;
        var delta=tracking?target.transform.position-tilt.position:Vector3.zero;
        var local=pan.parent.InverseTransformDirection(delta);
        float heading=tracking?Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg:0;
        float angle=tracking?Mathf.Asin(Mathf.Clamp(local.normalized.y,-1,1))*Mathf.Rad2Deg:0;
        pan.localRotation=Quaternion.RotateTowards(pan.localRotation,Quaternion.Euler(0,heading,0),105*Time.fixedDeltaTime);
        tilt.localRotation=Quaternion.RotateTowards(tilt.localRotation,Quaternion.Euler(-Mathf.Clamp(angle,-4,25),0,0),65*Time.fixedDeltaTime);
        if(!unit.IsServer)return;
        if(!parked||extension<1.199f||!tracking||!unit.NetworkHQ||Vector3.Angle(eye.forward,delta)>3f){
            Hold();return;
        }
        if(marked!=target||owner!=unit.NetworkHQ){Clear();next=0;}
        if(Time.time<next)return;
        next=Time.time+.12f;
        if(!target.LineOfSight(eye.position,1000f)){Hold();return;}
        if(!marked){owner=unit.NetworkHQ;marked=target;owner.UpdateLasedState(marked,true);}
        rocket.Safety=false;
    }
    void Hold(){
        Clear();rocket.Safety=true;
        // The native turret reads Ready(), ignoring launcher.Safety.
        // Keep the AGR station on cooldown until the designator is on target.
        if(unit.weaponStations==null)return;
        foreach(var s in unit.weaponStations)if(s.WeaponInfo==rocket.info){
            s.LastFiredTime=Time.timeSinceLevelLoad;break;
        }
    }
 }
}
