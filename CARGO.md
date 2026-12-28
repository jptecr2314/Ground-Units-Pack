# Vehicle cargo integration

Jp.T Ground Units Pack provides a side-profile cargo icon and two single-vehicle mounts for each of its 21 vehicles. The two mounts share the same icon. A compatible aircraft mod selects the loads that fit its hold and controls placement and release.

![Side profiles for the original 16 vehicles](media/cargo-profiles.png)

## Native cargo in Nuclear Option 0.35

On the C-75 Mercator, choose **Unit Cargo** and open **Manage Cargo**. The game reads all 21 pack vehicle definitions from the encyclopedia. It checks the remaining space, payload, mission permissions, vehicle depot and faction inventory. A mission with no stock can have an empty vehicle list. Assign vehicles to the faction in the mission editor or use a scenario with unrestricted supply.

The C-75 carries one VXT-42 Warlord at 64 t. Its six-canopy rig is mass-adjusted by the vehicle itself.

On the VL-49 Tarantula, use the native cargo selector for parachute delivery. The front and rear short bays also offer separate **[RK]** loads for the LCV-25 Radar and AA 23. Unload the rear bay first. The single-load retro rails are for offline play. The pack leaves the native bay, other vehicles and supply rules intact.

Aircraft authors can use the same definitions with UnitCargo.TryAddUnit. Use the original case for Encyclopedia.Lookup and let CargoManagerUI check supply before loading. The Courier owns its cargo controls and delivery selection. The public mounts below are also available to aircraft using single-load rails.

## Single-load integrations

| Option | Mount key |
| --- | --- |
| `[Parachute]` | `jp_ground_units_cargo_<vehicle jsonKey in invariant lowercase>` |
| `[RK]` | `JP_RDK_jp_ground_units_cargo_<vehicle jsonKey in invariant lowercase>` |

For the RGM-98, look up `jp_ground_units_cargo_jp_afv8_rgm98` or `JP_RDK_jp_ground_units_cargo_jp_afv8_rgm98` in `Encyclopedia.WeaponLookup` after the catalogue loads. Each mount carries one vehicle, and `MountedCargo.cargo` points to its original vehicle definition. The pack includes the shared Type-12 Retro Landing Kit 0.5.2 runtime.

On 0.35, reference Type12RetroKit.dll for the single-load MountedCargo component. Native UnitCargo bays use a separate system. Test cargo offline. Multiplayer release is unsupported.

## Aircraft integration in v0.1.3 (historical flight checks)

| Aircraft | Station | Compatible vehicles |
| --- | --- | --- |
| MC-260 Chimera | Front or rear cargo bay | LCV-25 AA 23 mm, LCV-25 Radar |
| MC-260 Chimera | Mission Bay | AFV8 SPG 127, AFV8 GLCM-225 |
| VL-49 Tarantula | Front or rear cargo bay | LCV-25 AA 23 mm, LCV-25 Radar |
| UH-90 Ibis | Native sling hook | LCV-25 AA 23 mm, LCV-25 Radar |

Select **[Parachute]** or **[RK]** in the Chimera or Tarantula loadout. A single LCV-25 occupies one bay. When carrying an LCV-25 with another load behind it, use the rear station first and wait for the load to clear the ramp. The Chimera integration uses Aryx's separate add-on and was verified with version 1.2.4.

For the Ibis, pick up the vehicle with the sling hook. Its side profile appears in the hook HUD. In offline play, Fire releases with a parachute from 75 m above ground. Hold Left Alt while releasing to select the Retro Kit. The key is configurable under `Ibis cargo`. The Retro Kit requires a safe touchdown prediction before release. Near the ground, Fire uses the standard sling unload.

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

    var api = plugin.Instance.GetType().Assembly.GetType("JpT.Mods.NuclearOption.GroundUnits.CargoProfiles");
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
| AFV8 LSV | `jp_afv8_lsv` |
| AFV8 Recon | `jp_afv8_recon` |
| AFV8 EW | `jp_afv8_ew` |
| VXT-42 Warlord Phalanx Mk.III | `jp_vxt42_warlord` |
| FGA-30 Anvil | `jp_anvil_30` |
| FGA-57 Anvil Twin | `jp_anvil_twin57` |
| AeroSentry-57-2 | `jp_aerosentry_57_2` |
| AFV8 MADGMS | `jp_afv8_madgms` |
| Linebreaker SAM-T | `jp_linebreaker_sam_t` |
