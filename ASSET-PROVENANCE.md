# Asset provenance for v0.1.8.4

| Area | Source and distribution |
| --- | --- |
| AFV8 chassis, axles and body finish | The deck is rebuilt in the runtime from the installed AFV8 chassis and its atlas. The mod adds its own deck fittings, placement and surface mapping. |
| NL-98 and IRM geometry | The mod resolves the relevant installed game models. Authored recipes select, position and animate the pieces. |
| Anvil Twin, AeroSentry, SAM variants and LCV variants | The runtime resolves the corresponding installed donor meshes and materials. The mod supplies authored edits, trims, cut descriptions and placement. |
| Launchers, decals, finishes and strategic structures | The Blueprinter content bundle includes mod-authored meshes, fits, finishes and decals. Design adaptations of game equipment are credited to Shockfront Studios in the [third-party notices](THIRD-PARTY-NOTICES.md). |
| Strategic Laser audio | Nine generated audio samples are included as build inputs under [runtime resources](runtime/resources/StrategicLaser300M). |
| Cargo profiles and Retro Kit | The pack embeds 20 side-profile illustrations made from the vehicles' orthographic views, the Type-12 kit's authored mesh and two original texture atlases. See [cargo integration](CARGO.md). |
| Unity shaders | Serialized Lit and fallback shaders from Unity's Core RP and URP 14.0.12, credited in the [third-party notices](THIRD-PARTY-NOTICES.md). |

## Support vehicles and FGA-30

The three AFV8 support vehicles use equipment geometry built in code with original UV layouts and finish maps. FGA-30 uses the installed Anvil chassis, stock weapons, selected donor mesh indices and an authored assembly layout. The mod supplies the optics, mounting hardware, pod housings and markings. The runtime reads the native materials locally. The four new silhouettes and five gameplay screenshots illustrate these variants. Original Nuclear Option vehicle designs and game artwork belong to Shockfront Studios. Thanks to Nuggets for the supply carrier and mixed-armament Anvil suggestions.

## VXT-42

The original Brick Rigs design is credited to VXCOM in the supplied vehicle metadata. Adapted for Nuclear Option by Jp.T. The custom geometry and Forest atlas are embedded in VXT42.dll. The game supplies the donor vehicle, tracks and native weapon components at runtime. The side profile was rasterized from the assembled vehicle. The catalogue photo shows the same exterior from the standalone preview.
