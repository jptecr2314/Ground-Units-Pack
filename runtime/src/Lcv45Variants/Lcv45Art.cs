using UnityEngine;

namespace JpT.Mods.NuclearOption.Lcv45
{
    public sealed class Lcv45Mount : WeaponMount { }

    [DefaultExecutionOrder(-1900)]
    public sealed class Lcv45Art : MonoBehaviour
    {
        public Transform yaw, pedestal, pods, gun, barrel;
        public Mesh hull;
        public Material material;

        void Awake()
        {
            var vehicle = GetComponentInParent<GroundVehicle>();
            if (vehicle) Lcv45Plugin.BindOwners(vehicle);
        }
    }
}
