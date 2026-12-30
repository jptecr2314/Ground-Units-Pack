# Jp.T Ground Units Pack 0.1.8.5

## Windows dedicated server fix

This update fixes the AFV8 chassis error that stopped Blueprinter from starting the Windows dedicated server. It also restores the LCV-25 AA and both LCV-45 variants to the server catalogue.

The dedicated server keeps the bounds of some meshes but strips their vertices. The pack now checks those vertices only when it needs to draw the vehicles. The client keeps the existing models and textures.

Update the server and all clients to 0.1.8.5. Use one copy of the pack per installation.

## Verification

We reproduced the startup failure on the official Windows dedicated server and tested the fix on both the server and the Direct3D 11 client. All 21 vehicles and the RGM-98 missile registered at matching indices. The collider count matched for each vehicle, and both builds registered all 21 parachute and 21 retro landing profiles.

These were offline startup tests. Player connections and live multiplayer gameplay remain untested.

## Installation

1. Close Nuclear Option. Install BepInEx 5 and Blueprinter 2.2.1 or later.
2. In NOMM, update **Jp.T Ground Units Pack** or import `Jp.T-Ground-Units-Pack-0.1.8.5-NOMM.zip` and enable it. Keep only one copy active. Disable the standalone VXT-42, any separate AFV8 pack or standalone copies of included units.
3. Start the game. Open **Mission Editor** and look under **Vehicles** for mobile units and **Buildings** for the two laser sites.

The pack targets Nuclear Option 0.35.4. Use Blueprinter 2.2.2 for the tested configuration.

Use the NOMM ZIP for installation. The source archives are for developers.

Unofficial community mod by Jp.T. Requires a legitimate copy of Nuclear Option. Developed with substantial generative AI assistance in code, modeling, textures, integration and testing.
