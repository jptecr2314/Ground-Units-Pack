# Runtime source for Jp.T Ground Units Pack 0.1.2

This directory contains the source and embedded build inputs for all 22 custom DLLs shipped in [release v0.1.2](https://github.com/jptecr2314/Ground-Units-Pack/releases/tag/v0.1.2). See [release verification](verified-release.json) for the public ZIP hash and the corresponding DLL hashes.

The source is available for inspection and reproduction of the runtime build. Contributors retain the applicable rights to their work. [Third-party notices](../THIRD-PARTY-NOTICES.md) and [asset provenance](../ASSET-PROVENANCE.md) identify the external components and rights holders.

## Build

Use a local Nuclear Option 0.34.6 installation with BepInEx 5 and Blueprinter 2.1.2. Pass the Roslyn `net472` compiler from Microsoft.Net.Compilers.Toolset. The build resolves references from the supplied installation and writes the 22 runtime DLLs to the chosen output directory.

```powershell
./Build.ps1 -GameRoot <installed-game-root> -BlueprinterDll <installed-Blueprinter_2.1.2.dll> -Compiler <path-to-csc.exe> -Output <output-directory>
```

[Component inputs](components.json) lists the exact C# files, embedded resources and compiler flags. The rebuild was compared to the release using managed instructions, local variables, exception handlers, member signatures, assembly references and embedded resource hashes. Most original builds used non-deterministic compiler output, so PE hashes can differ between rebuilds.

The Blueprinter `.nobp` is distributed as mod content in the release ZIP. The runtime source directory contains no game or dependency DLLs.
