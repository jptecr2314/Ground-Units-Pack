# Jp.T Ground Units Pack 0.1.8.2

## Manual fire with Playable Vehicles

With Playable Vehicles installed, select a weapon station and use the normal fire control. The SPG 127, MLRADS, RGM-98, MLRS, MLRS (LR) and GLCM-225 now accept manual fire without an AI target. Ammo, reload times and launcher animations still apply. A shot without a lock does not guarantee guidance.

Switching stations or returning control to the AI cancels pending manual launches. The AI uses its own targeting rules.

Offline tests with Nuclear Option 0.35.4, Blueprinter 2.2.2 and Playable Vehicles 1.2.7 confirmed a shot and an ammo deduction at all 10 tested stations. Eight resumed autonomous fire after handoff. The two RGM-98 IRM-S1 stations fired manually, but autonomous fire was not observed on either the returned vehicle or an AI-only control. Multiplayer remains untested.

## Installation

1. Close Nuclear Option. Install BepInEx 5 and Blueprinter 2.2.1 or later.
2. In NOMM, update **Jp.T Ground Units Pack** or import `Jp.T-Ground-Units-Pack-0.1.8.2-NOMM.zip` and enable it. Keep only one copy active. Disable any separate AFV8 pack or standalone copies of included units.
3. Start the game. Open **Mission Editor** and look under **Vehicles** for mobile units and **Buildings** for the two laser sites.

The pack targets Nuclear Option 0.35.4. The vehicle roster and laser sites were also checked in the 0.35.4 editor with BepInEx 5.4.23.6 and Blueprinter 2.2.2.

Use the NOMM ZIP for installation. The source archives are for developers.

Unofficial community mod by Jp.T. Requires a legitimate copy of Nuclear Option. Developed with substantial generative AI assistance in code, modeling, textures, integration and testing.
