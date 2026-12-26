# Ground Units Pack source

This folder contains the C# sources, resource inputs and component list for Jp.T Ground Units Pack 0.1.8.2. For normal play, install the NOMM ZIP.

To build the plugin assemblies on Windows, use PowerShell, the Roslyn C# compiler, Nuclear Option 0.35.4 with BepInEx 5 and Blueprinter 2.2.2. Set the four variables below to the game folder, Blueprinter DLL, compiler executable and an empty output directory.

```powershell
./Build.ps1 -GameRoot $game -BlueprinterDll $blueprinter -Compiler $csc -Output $output
```

The script builds the DLLs. It does not generate the Blueprinter content bundle or install files. Use the matching .nobp from the release ZIP. See [asset provenance](../ASSET-PROVENANCE.md) and [third-party notices](../THIRD-PARTY-NOTICES.md).

Jp.T
