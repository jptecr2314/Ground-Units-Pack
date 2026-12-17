# Asset provenance through v0.1.5

| Area | Source and distribution |
| --- | --- |
| AFV8 chassis, axles and body finish | The deck is rebuilt in the runtime from the installed AFV8 chassis and its atlas. The mod adds its own deck fittings, placement and surface mapping. |
| NL-98 and IRM geometry | The mod resolves the relevant installed game models. Authored recipes select, position and animate the pieces. |
| Anvil Twin, AeroSentry, SAM variants and LCV variants | The runtime resolves the corresponding installed donor meshes and materials. The mod supplies authored edits, trims, cut descriptions and placement. |
| Launchers, decals, finishes and strategic structures | The Blueprinter content bundle includes mod-authored meshes, fits, finishes and decals. Design adaptations of game equipment are credited to Shockfront Studios in the [third-party notices](THIRD-PARTY-NOTICES.md). |
| Strategic Laser audio | Nine generated audio samples are included as build inputs under [runtime resources](runtime/resources/StrategicLaser300M). |
| Cargo profiles and Retro Kit | The pack embeds 16 side-profile illustrations made from the vehiclesâ€™ orthographic views, the Type-12 kitâ€™s authored mesh and two original texture atlases. See [cargo integration](CARGO.md). |
| Unity shaders | Serialized Lit and fallback shaders from Unity's Core RP and URP 14.0.12, credited in the [third-party notices](THIRD-PARTY-NOTICES.md). |

The v0.1 ZIP contains one Blueprinter content bundle and 20 project DLLs. BepInEx, Blueprinter, HarmonyX and Nuclear Option's assemblies are loaded from the user's installation. The older AFV8 body used as a reference during development was replaced by the current reconstruction from the installed game chassis.

The v0.1 bundle was checked against the installed 0.34.6 asset files. The comparison covered 874 mesh payloads, 43 texture payloads, 72 serialized materials and 24 serialized shaders in the bundle. It found eight exact matches, all Unity Core RP fallback shader objects. This fingerprint check establishes exact matches on the compared data. The component descriptions above credit the underlying game designs and derived fits.

The v0.1.2 content bundle retains the same asset objects as v0.1. The additional two DLLs supply the cargo provider and the shared Type-12 Retro Landing Kit.

The v0.1.3 integration changes the cargo provider to add station options, release handling and the Ibis HUD. It uses the existing silhouettes and Type-12 runtime. The Chimera add-on is installed separately.

The v0.1.4 update changes runtime navigation, AFV8 chassis geometry and LCV45 material handling. It introduces no new third-party assets.

The v0.1.5 bundle migrates the v0.1.4 manifest to Unity 6 PhysicsMaterial references for Debris, Metal and TankTread. No artwork was added.
