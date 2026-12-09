# Vehicle cargo integration

Jp.T Ground Units Pack v0.1.2 provides a side-profile cargo icon and two single-vehicle mounts for each of its 16 vehicles. The two mounts share the same icon. A compatible aircraft mod selects the loads that fit its hold and controls placement and release.

![Side profiles for the 16 vehicles](media/cargo-profiles.png)

| Option | Mount key |
| --- | --- |
| `[Parachute]` | `jp_ground_units_cargo_<vehicle jsonKey in invariant lowercase>` |
| `[RK]` | `JP_RDK_jp_ground_units_cargo_<vehicle jsonKey in invariant lowercase>` |

For the RGM-98, look up `jp_ground_units_cargo_jp_afv8_rgm98` or `JP_RDK_jp_ground_units_cargo_jp_afv8_rgm98` in `Encyclopedia.WeaponLookup` after the catalogue loads. Each mount carries one vehicle, and `MountedCargo.cargo` points to its original vehicle definition. The pack includes the shared Type-12 Retro Landing Kit 0.5.0 runtime.

## Choose a cargo icon from an optional dependency

Pass the vehicle's original ID, which is also available as `load.cargo.jsonKey`. Query on Unity's main thread after the catalogue loads. Treat the returned sprite as read-only and apply it to the aircraft selector's local copy of `WeaponInfo`.

```csharp
using BepInEx.Bootstrap;
using UnityEngine;

static Sprite GetGroundUnitsIcon(MountedCargo load)
{
    if (load == null || !load.cargo ||
        !Chainloader.PluginInfos.TryGetValue("jpt.groundunits.cargoprofiles", out var plugin) ||
        !plugin.Instance)
        return null;

    var api = plugin.Instance.GetType().Assembly.GetType("Japensou.NuclearOption.GroundUnits.CargoProfiles");
    var args = new object[] { load.cargo.jsonKey, null };
    return api?.GetMethod("TryGetSprite")?.Invoke(null, args) is true ? (Sprite)args[1] : null;
}
```

## Vehicle IDs

| Vehicle | Original ID |
| --- | --- |
| AFV8 MLRADS | `JP_AFV8_NL98` |
| AFV8 SPG 127 | `JP_AFV8_SPG127` |
| AFV8 GLCM-225 | `afv8_glcm75` |
| AFV8 MLRS | `jp_afv8_mrls60` |
| AFV8 MLRS(LR) | `jp_afv8_mlrs_lr` |
| AFV8 GMC | `jp_afv8_gmc` |
| AFV8-30 Terminator | `jp_afv8_dual30` |
| AFV8 RGM-98 | `jp_afv8_rgm98` |
| LCV45 MMR-S3 | `jp_lcv45_mmr_s3` |
| LCV45 Anvil 57 mm | `jp_lcv45_anvil57` |
| LCV-25 AA 23 mm | `jp_lcv25_aa23` |
| LCV-25 Radar | `jp_lcv25_radar` |
| FGA-57 Anvil Twin | `jp_anvil_twin57` |
| AeroSentry-57-2 | `jp_aerosentry_57_2` |
| AFV8 MADGMS | `jp_afv8_madgms` |
| Linebreaker SAM-T | `jp_linebreaker_sam_t` |
