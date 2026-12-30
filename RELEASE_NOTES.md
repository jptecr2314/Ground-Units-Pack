# Jp.T Ground Units Pack 0.1.8.4

## Dedicated server startup

Dedicated servers can now register the AFV8 LSV, Recon, EW and RGM-98 without a graphics device. Clients keep the custom hulls, missile nose and optics.

The pack tried to read graphics buffers while building the AFV8 hull and both versions of the RGM-98 model. On a headless server this could stop Blueprinter during startup or leave the launcher out of the vehicle list.

Update the server and all clients to 0.1.8.4 before joining. This patch keeps the existing vehicle IDs, weapons and cargo options.

## Verification

Offline startup checks with and without graphics returned matching catalogue indices for all 21 vehicles and the RGM-98 missile. Both configurations registered 21 parachute and 21 retro cargo profiles. A live multiplayer session has not been tested.

## Installation

1. Close Nuclear Option. Install BepInEx 5 and Blueprinter 2.2.1 or later.
2. In NOMM, update **Jp.T Ground Units Pack** or import `Jp.T-Ground-Units-Pack-0.1.8.4-NOMM.zip` and enable it. Keep only one copy active. Disable the standalone VXT-42, any separate AFV8 pack or standalone copies of included units.
3. Start the game. Open **Mission Editor** and look under **Vehicles** for mobile units and **Buildings** for the two laser sites.

The pack targets Nuclear Option 0.35.4. Use Blueprinter 2.2.2 for the tested configuration.

Use the NOMM ZIP for installation. The source archives are for developers.

Unofficial community mod by Jp.T. Requires a legitimate copy of Nuclear Option. Developed with substantial generative AI assistance in code, modeling, textures, integration and testing.
