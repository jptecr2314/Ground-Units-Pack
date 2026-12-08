# Asset provenance for v0.1

| Area | Source and distribution |
| --- | --- |
| AFV8 chassis, axles and body finish | The deck is rebuilt in the runtime from the installed AFV8 chassis and its atlas. The mod adds its own deck fittings, placement and surface mapping. |
| NL-98 and IRM geometry | The mod resolves the relevant installed game models. Authored recipes select, position and animate the pieces. |
| Anvil Twin, AeroSentry, SAM variants and LCV variants | The runtime resolves the corresponding installed donor meshes and materials. The mod supplies authored edits, trims, cut descriptions and placement. |
| Launchers, decals, finishes and strategic structures | The Blueprinter content bundle includes mod-authored meshes, fits, finishes and decals. Design adaptations of game equipment are credited to Shockfront Studios in the [third-party notices](THIRD-PARTY-NOTICES.md). |
| Strategic Laser audio | Nine generated audio samples are included as build inputs under [runtime resources](runtime/resources/StrategicLaser300M). |
| Unity shaders | Serialized Lit and fallback shaders from Unity's Core RP and URP 14.0.12, credited in the [third-party notices](THIRD-PARTY-NOTICES.md). |

The v0.1 ZIP contains one Blueprinter content bundle and 20 project DLLs. BepInEx, Blueprinter, HarmonyX and Nuclear Option's assemblies are loaded from the user's installation. The older AFV8 body used as a reference during development was replaced by the current reconstruction from the installed game chassis.

The v0.1 bundle was checked against the installed 0.34.6 asset files. The comparison covered 874 mesh payloads, 43 texture payloads, 72 serialized materials and 24 serialized shaders in the bundle. It found eight exact matches, all Unity Core RP fallback shader objects. This fingerprint check establishes exact matches on the compared data. The component descriptions above credit the underlying game designs and derived fits.
