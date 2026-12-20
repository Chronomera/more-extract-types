# More Extract Types source

Build this standalone BepInEx plugin against the pinned R.E.P.O. v0.5.4 Windows Mono assemblies. The project uses the shipped Weighted Extract 0.1.0 source as its baseline.

```powershell
./Build.ps1 -GameDirectory 'C:\Path\To\REPO' -LoaderCore 'C:\Path\To\BepInEx\core'
dotnet run --project checks/Checks.csproj -c Release
```

The build script compiles and verifies the Thunderstore archive layout. Build references stay outside the archive. The .NET 11 check runner exercises rules and placement logic without Unity.

Release builds go into `release/` by default. Upload the generated `MoreExtractTypes-<version>.zip` to the R.E.P.O. community on Thunderstore. The archive includes the plugin, manifest, player README, changelog, and 256×256 icon. Update the project version, BepInEx plugin version, manifest, and changelog together for subsequent releases.

- `ExtractionRules`, `ExtractionSettings` and `ValuableData` share selection, requirements and item data across extraction points.
- `Placement`, `LiftRoom` and `CargoLift` add one optional room at a verified stock connection. They own load capture, lift motion and bonus settlement. `PlatformBalance` moves the kinematic support in the physics tick.
- `StandardExtractions` checks the native mandatory roster and completion path. It budgets disjoint example loads and restores stock behavior if a constraint is no longer feasible. The native monetary quota remains in force.
- `MissionClock` measures scaled game time from level generation completion. `RivalsBridge` keeps the original optional Weighted protocol and crew settlement path.
- `InspectionMode` adds a one-shot F6 solo inspection mission, fills available map connections and groups the remaining rooms in a test wing. `DoorwayAudit` measures the finished thresholds and checks the native navigation crossings.

See [player settings](package/README.md), [development status](DEVELOPMENT_STATUS.md), and [the validation matrix](TESTING.md).
