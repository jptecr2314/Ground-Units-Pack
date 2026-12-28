using System.Collections.Generic;
using UnityEngine;

namespace Jpt.GroundUnits.Warlord
{
    // Only track seekers assigned to this specific tank. No world searches.
    public sealed class Phalanx : MonoBehaviour
    {
        [SerializeField] GroundVehicle tank;
        [SerializeField] UnitPart turret;
        [SerializeField] ParticleSystem port,starboard;
        readonly List<Missile> inbound=new List<Missile>(4);
        int left=2,right=2;
        float ready;

        internal void Configure(GroundVehicle vehicle,Transform yaw,Transform main){
            tank=vehicle;
            turret=yaw.GetComponent<UnitPart>();
            var source=main.Find("TankCannonSmoke").GetComponent<ParticleSystem>();
            ParticleSystem Bank(int sign){
                var puff=Instantiate(source,yaw,false);
                puff.name=sign<0?"Phalanx L":"Phalanx R";
                puff.transform.localPosition=new Vector3(sign*1.55f,.65f,.38f);
                puff.transform.localRotation=Quaternion.LookRotation(new Vector3(sign,.28f,.5f));
                var settings=puff.main;
                settings.playOnAwake=false; settings.loop=false;
                settings.stopAction=ParticleSystemStopAction.None;
                return puff;
            }
            port=Bank(-1);starboard=Bank(1);
        }
        internal static void OnTarget(Missile __instance,Unit ___target,MissileSeeker ___seeker,WeaponInfo ___info){
            if(!___seeker || !___info || !___info.missile || ___info.bomb || ___info.glideBomb || !(___target is GroundVehicle gv) || !gv || !gv.IsServer ||
               !gv.TryGetComponent<Phalanx>(out var bank))return;
            if(bank.left+bank.right>0 && !bank.inbound.Contains(__instance))bank.inbound.Add(__instance);
        }
        void FixedUpdate(){
            if(inbound.Count==0)return;
            if(!tank||!tank.IsServer||tank.disabled||!turret||left+right==0){inbound.Clear();return;}
            Missile best=null;
            float closest=32f*32f;
            bool useLeft=false;
            for(int i=inbound.Count-1;i>=0;i--){
                var m=inbound[i];
                if(!m||m.disabled||!m.isActiveAndEnabled||(!m.CheckIsTarget(tank)&&!m.CheckIsTarget(null))){
                    inbound.RemoveAt(i);continue;
                }
                // A seeker can lose its lock after launch. Keep only a close, still inbound threat.
                if(!m.CheckIsTarget(tank) && (m.transform.position-transform.position).sqrMagnitude>250000f){inbound.RemoveAt(i);continue;}
                if(Time.fixedTime<ready||turret.hitPoints<=0||!m.NetworkHQ||m.NetworkHQ==tank.NetworkHQ||!m.rb)continue;
                Vector3 delta=m.transform.position-turret.transform.position;
                float square=delta.sqrMagnitude;
                if(square>=closest||Vector3.Dot(delta,m.rb.linearVelocity)>=0||!m.IsArmed())continue;
                if(Vector3.Cross(delta,m.rb.linearVelocity.normalized).sqrMagnitude>25f)continue;
                Vector3 bearing=turret.transform.InverseTransformDirection(delta.normalized);
                if(bearing.z<-.34f||bearing.y>.71f||(bearing.x<0?left:right)==0)continue;
                best=m;closest=square;useLeft=bearing.x<0;
            }
            if(!best)return;
            inbound.Remove(best);
            ready=Time.fixedTime+2f;
            if(useLeft)left--;else right--;
            var puff=useLeft?port:starboard;
            if(puff)puff.Play(true);
            best.TakeDamage(10000f,0f,1f,0f,0f,tank.NetworkpersistentID);
        }
    }
}
