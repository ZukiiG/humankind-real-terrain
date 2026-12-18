# Validation record

- Built with optimization enabled against the local Windows HUMANKIND and BepInEx 5.4.21 assemblies.
- Resolved all Harmony patches in a standalone .NET test harness.
- Verified that applying the terrain override preserves unrelated feature bits and that restoring returns the original flags.

Live Unity rendering and the settings window still need a gameplay check.

The default settings key was changed for this revision. Live gameplay remains unverified.


BepInEx 5.4.23.6 Windows x64 was downloaded from the official release. Both plugins compiled against its core assemblies, and standalone Harmony patch resolution passed for both the 5.4.21-built DLLs and the 5.4.23.6-built DLLs. No live Unity gameplay test was performed on 5.4.23.6.

