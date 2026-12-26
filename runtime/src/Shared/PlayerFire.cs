using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Compiled into each independent launcher plugin. No hard dependency on PV.
internal static class PlayerFire
{
    static readonly Type Session = AccessTools.TypeByName("PlayableVehicles.VehicleSession");
    static readonly Type Driver = Session?.Assembly.GetType("PlayableVehicles.VehicleDriver");
    static readonly Type Ai = Session?.Assembly.GetType("PlayableVehicles.GroundAiDriver");
    static readonly PropertyInfo Vehicle = Session == null ? null : AccessTools.Property(Session,"Vehicle");
    static readonly PropertyInfo Current = Session == null ? null : AccessTools.Property(Session,"Driver");
    static readonly PropertyInfo Turrets = Driver == null ? null : AccessTools.Property(Driver,"Turrets");
    static readonly PropertyInfo Selected = Turrets == null ? null : AccessTools.Property(Turrets.PropertyType,"SelectedStation");

    // PV suspends GroundVehicle while its own driver (including its AI driver)
    // owns movement. Distinguish that from a destroyed or inactive unit.
    internal static bool Operational(Unit unit)
    {
        if (!unit || unit.disabled || !unit.gameObject.activeInHierarchy) return false;
        return unit.enabled || (Ai != null && unit.GetComponent(Ai) is Behaviour ai && ai.isActiveAndEnabled)
            || (Driver != null && unit.GetComponent(Driver) is Behaviour driver && driver.isActiveAndEnabled);
    }

    internal static bool Driving(Unit owner) => owner && !owner.enabled && Vehicle != null && ReferenceEquals(Vehicle.GetValue(null),owner) && owner.LocalSim && Current?.GetValue(null) is Behaviour driver && driver && driver.isActiveAndEnabled && driver.gameObject==owner.gameObject;

    internal static Behaviour Control(Unit owner, WeaponStation station)
    {
        if (station == null || !owner || owner.disabled || !owner.LocalSim ||
            Selected == null || !ReferenceEquals(Vehicle?.GetValue(null),owner)) return null;
        var driver = Current?.GetValue(null) as Behaviour;
        if (!driver || !driver.isActiveAndEnabled || driver.gameObject != owner.gameObject) return null;
        var controller = Turrets.GetValue(driver);
        return controller != null && ReferenceEquals(Selected.GetValue(controller),station) ? driver : null;
    }

    // A delayed release belongs to the original controller, not to the next
    // person or AI to take the seat. Do not use Unity's destroyed-object == null.
    internal static bool Continue(Behaviour driver, Unit owner, WeaponStation station, Unit target)
    {
        if (ReferenceEquals(driver,null)) return target && !target.disabled;
        return driver && ReferenceEquals(driver,Control(owner,station));
    }
}
