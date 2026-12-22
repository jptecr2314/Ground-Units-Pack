# Jp.T Ground Units Pack

Expand the **Nuclear Option Mission Editor** with **20 AI ground vehicles and two strategic structures**. The roster includes mobile air defense, a deployable radar truck, rocket artillery, missile carriers, and armored gun platforms. You can place them alongside stock units in your own missions.

**[Download v0.1.7 for NOMM](https://github.com/jptecr2314/Ground-Units-Pack/releases/download/v0.1.7/Jp.T-Ground-Units-Pack-0.1.7-NOMM.zip)** · [Browse the vehicles](#vehicle-catalogue) · [Installation](#installation)

## Changes in v0.1.7

Use the **AFV8 LSV** to rearm a column, park the **Recon** to watch the approach and deploy the **EW** to jam an emitting radar. The tracked **FGA-30 Anvil** combines four weapon stations with a telescopic laser designator. [Flight checks and limitations](https://github.com/jptecr2314/Ground-Units-Pack/releases/tag/v0.1.7)

![FGA-30 Anvil with its sight raised in Nuclear Option](media/vehicles/jp-anvil-30.png)

| New vehicle | How to use it | In game |
| --- | --- | --- |
| **AFV8 LSV** | Park near friendly units to resupply them from a 4,000 kg reserve. | [View](media/vehicles/jp-afv8-lsv.png) |
| **AFV8 Recon** | Stop to extend the optical mast. The sight scans and follows contacts, then folds when the vehicle moves. | [View](media/vehicles/jp-afv8-recon.png) |
| **AFV8 EW** | Park within sight of an emitting radar tracked by your faction. The antenna array jams one contact at a time. | [View](media/vehicles/jp-afv8-ew.png) |
| **FGA-30 Anvil** | A 30 mm cannon, eight AT-145s, four IRM-S1s and 42 AGR-18s. Stop for two seconds to deploy the sight. AGR-18 launch waits for laser designation. | [Parked](media/vehicles/jp-anvil-30.png) · [Moving](media/vehicles/jp-anvil-30-moving.png) |

## Vehicle gallery

![In-game portraits of the original 16 Jp.T Ground Units Pack vehicles](media/ground-units-gallery.jpg)

[Rebuilt AFV8 chassis from the rear](media/vehicles/jp-afv8-spg127-deck.webp) and [from above](media/vehicles/jp-afv8-spg127-top.webp).

## Vehicle catalogue

### Air defense and surveillance

| Vehicle | In-game role and equipment | Photo |
| --- | --- | --- |
| **AFV8 MLRADS** | Long-range air defense with NL-98 missiles and IRM-S1 self-defense launchers. | [View](media/vehicles/jp-afv8-nl98.webp) |
| **AFV8 MADGMS** | Wheeled air defense with an IRM-S2 battery and a separate 35 mm autocannon. | [View](media/vehicles/jp-afv8-madgms.webp) |
| **Linebreaker SAM-T** | Tracked air defense with IRM-S2 missiles and a 35 mm turret. Cannon traverse is restricted while the launcher is engaged. | [View](media/vehicles/jp-linebreaker-sam-t.webp) |
| **AeroSentry-57-2** | Tracked gun air defense with two alternating 57 mm barrels and a shared 500-round supply. | [View](media/vehicles/jp-aerosentry-57-2.webp) |
| **LCV45 MMR-S3** | Light point-defense vehicle with two nine-cell MMR-S3 launcher banks. | [View](media/vehicles/jp-lcv45-mmr-s3.webp) |
| **LCV-25 AA 23 mm** | Light air defense with a twin 23 mm mount on the rear platform. | [View](media/vehicles/jp-lcv25-aa23.webp) |
| **LCV-25 Radar** | Mobile air surveillance. The rear radar unfolds and shares faction tracks when parked. | [View](media/vehicles/jp-lcv25-radar.webp) |

### Artillery and surface strike

| Vehicle | In-game role and equipment | Photo |
| --- | --- | --- |
| **AFV8 SPG 127** | Self-propelled 127 mm artillery. The AI brakes and stops to fire. | [View](media/vehicles/jp-afv8-spg127.webp) |
| **AFV8 MLRS** | Rocket artillery with 120 IGR-18 rockets in 60 tandem cells. It fires from a stop. | [View](media/vehicles/jp-afv8-mrls60.webp) |
| **AFV8 MLRS(LR)** | Long-range rocket artillery with 24 rockets. It also fires from a stop. | [View](media/vehicles/jp-afv8-mlrs-lr.webp) |
| **AFV8 GLCM-225** | Surface-strike vehicle carrying eight GLCM-225 cruise missiles. | [View](media/vehicles/afv8-glcm75.webp) |
| **AFV8 RGM-98** | Surface-strike variant carrying eight optical RGM-98 missiles in MLRADS-style cells. | [View](media/vehicles/jp-afv8-rgm98.webp) |

### Direct-fire support

| Vehicle | In-game role and equipment | Photo |
| --- | --- | --- |
| **AFV8 GMC** | Wheeled gun carrier with the Type-12 130 mm cannon in a compact turret. | [View](media/vehicles/jp-afv8-gmc.webp) |
| **AFV8-30 Terminator** | Armored support vehicle with twin 30 mm cannon barrels and four AT-145 missiles. | [View](media/vehicles/jp-afv8-dual30.webp) |
| **LCV45 Anvil 57 mm** | Light wheeled fire support with the FGA-57 Anvil turret and reduced chassis recoil. | [View](media/vehicles/jp-lcv45-anvil57.webp) |
| **FGA-57 Anvil Twin** | Tracked platform with two alternating 57 mm barrels feeding from a shared 500-round supply. | [View](media/vehicles/jp-anvil-twin57.webp) |

## Strategic structures

| Site | In-game role |
| --- | --- |
| **Strategic Laser 300 m** | Fixed AI laser site for large aircraft and ships. It needs a tracked target and a clear line of sight, then recharges between engagements. |
| **Strategic Laser 300 m (OP)** | A separate scenario variant with an additional impact explosion that can damage nearby units. |

## Installation

Requires **Nuclear Option 0.35.3**, **BepInEx**, and **Blueprinter 2.2.1**. The NOMM manifest declares version **0.1.7** on import. [Blueprinter 2.2.1](https://github.com/nikkorap/NOBlueprinter-Releases/releases/tag/2.2.1)

1. Close Nuclear Option and import the [release ZIP](https://github.com/jptecr2314/Ground-Units-Pack/releases/download/v0.1.7/Jp.T-Ground-Units-Pack-0.1.7-NOMM.zip) into NOMM.
2. Enable **Jp.T Ground Units Pack**. If you have an earlier **AFV8s Variants** pack or standalone copies of units and effects included here, disable those entries before starting the game.
3. Start the game and look for **Jp.T Ground Units Pack** on the Blueprinter loading screen.
4. Open the **Mission Editor** and place the units listed above under their faction and unit category. Availability in a base selector depends on the mission.

The release was tested in a clean offline profile with all 20 vehicles and both structures placed in a mission. The pack loads base-game meshes and materials from your installation.

## Aircraft cargo since v0.1.3

The following flight checks were made on 0.34.6. On 0.35 use **Manage Cargo** on the Mercator and Tarantula. Vehicle availability depends on depot stock and mission rules. Aircraft compatibility and delivery depend on each aircraft mod.

- **MC-260 Chimera** — either LCV-25 fits in the front or rear cargo bay. The Mission Bay carries the AFV8 SPG 127 or AFV8 GLCM-225. Requires Aryx's separately installed [Chimera add-on](https://github.com/Aryx3D/Aryx-MC260-Chimera). Tested with 1.2.4.
- **VL-49 Tarantula** — either LCV-25 fits in the front or rear cargo bay.
- **UH-90 Ibis** — the sling hook carries either LCV-25 and displays its silhouette. In offline play, use Fire for a parachute release or hold Left Alt while releasing for the Retro Kit.

When both bays are loaded, release the rear cargo first to clear the exit. [Aircraft instructions, cargo API and silhouettes](CARGO.md)

## Cargo delivery introduced in v0.1.2

All 20 vehicles have their own side-profile cargo icon. Compatible aircraft mods can load one vehicle per mount and select **[Parachute]** for native airdrop or **[RK]** for the included Type-12 Retro Landing Kit. The aircraft mod decides which vehicles fit and controls the release. [Cargo API, vehicle IDs and silhouettes](CARGO.md)

## Playable Vehicles fixes from v0.1.1

**0.35 compatibility warning** — Playable Vehicles v1.2.6 references removed game APIs. Leave it disabled until a compatible build is available.

- The AFV8 MADGMS 35 mm cannon now shares the turret's horizontal tracking when selected in Playable Vehicles.
- The FGA-57 Anvil Twin and AeroSentry-57-2 now sustain about 240 rounds per minute in total when the trigger is held, with alternating barrels and a shared 500-round supply.

## Highlights in v0.1

- The MLRADS NL-98 uses the native body and separate folding fins for its stored and in-flight models.
- Persistent smoke is included for the NL-98 in the MLRADS and Argus and for the stock Stratolance R9 on the Dynamo.
- The open-deck AFV8 chassis has a recessed platform, restored storage details, and visible wear across the top deck.

## Distribution and credits

This project is an unofficial community modification and is not affiliated with, sponsored by, or endorsed by Shockfront Studios Pty Ltd. Nuclear Option's original game assets and designs are © 2026 Shockfront Studios Pty Ltd. All rights reserved. The game's and studio's names are their trademarks. Contributors retain the applicable rights to their own mod content. [Nuclear Option EULA](https://store.steampowered.com/eula/2168680_eula_0)

The pack is free and requires a legitimate installation of the game. It was developed with substantial generative AI assistance in code, modeling, textures, integration and testing.

[Runtime source and build instructions](runtime/README.md) · [Asset provenance](ASSET-PROVENANCE.md) · [Third-party notices](THIRD-PARTY-NOTICES.md)
