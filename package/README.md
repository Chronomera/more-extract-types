# More Extract Types

More Extract Types adds configurable extraction challenges to R.E.P.O. v0.5.4. Solo missions can get an optional extraction room in McJannek Station, the Museum of Human Art, or Swiftbroom Academy. It uses a compatible native doorway and skips the room when no clear slot fits.

Optional rooms use the map's wall, floor and ceiling materials, with regional architecture and lighting. The room-side doorway uses the adjacent module's materials on the jambs and threshold where available.

| Extraction | Requirement |
| --- | --- |
| Standard Quota | The game's mandatory dollar-target extractor, with its original controls. |
| Weighted | Chain Freight starts automatically when the settled load reaches the mass target. |
| Quantity | The Pneumatic Lift requires a minimum number of distinct valuables. |
| Value Precision | The Sight Glass shows the combined current value against two limit collars. |
| Weight Precision | The Freight Cage requires the combined base mass to fit within its displayed range. |
| Gilded | Reach the Bullion Iris's dollar target with valuables that meet the condition requirement. Remove any rejected cargo before activation. |
| Conveyor Chutes | Find all four drawers on stands on the loading side. Put up to two very small valuables in each drawer, then push it into an open slot with the grab beam. Grab a seated drawer again or pull outward with the beam that seated it. The button between the middle slots starts extraction when all four drawers are docked. |
| Balanced | The Suspended Cradle hangs just below the loading walkway over a wide pit and tilts under cargo and semibots. Meet the dollar requirement and activate to lower the cradle. Falls into the pit use the game's usual lethal pit rules for semibots and loose items. |
| Expiring | Load the Baggage Tram before its countdown runs out. In solo, use the open center carriage. All three carriages depart automatically, even if empty. A semibot aboard dies and its recoverable head is ejected onto the loading apron. |

For manually operated bonus points, aim at the green control and press your bound **Interact** input. Weighted launches after its load settles. Expiring launches at its deadline by default. Bonus payout uses current dollar value and stock whole-thousand credit. Bonus settlement leaves the mandatory point count and quota intact.

Custom loading surfaces use the stock extraction protection for dropped valuables. On the tram it applies inside active carriages, and on the conveyor it applies inside the drawers.

In **StandardOnly** and **All** mode, solo mandatory points can use the Quantity, Precision and Gilded rules on their native machinery when a feasible load exists. Activate the stock button and meet both the variant requirement and the point's monetary share. Layout restrictions, event levels and runs with insufficient eligible loot fall back to the stock quota.

Mandatory extractors keep the game's cash-bag tax returns for surplus. Optional bonus rooms pay their full eligible cargo directly into the run balance. Precision extracts require a load within the displayed range.

## Install or upgrade

1. Install BepInExPack 5.4.2305 on the Windows Mono build of R.E.P.O. v0.5.4.
2. Replace the old Weighted Extract plugin with this package. Keep `BepInEx/config/com.manaengine.weightedextract.cfg`. The plugin GUID and existing `[Lift] RequiredMass`, `[Placement] ChancePercent`, and `[Placement] GlobalDefault` keys carry over directly.
3. Import the ZIP as a local mod in Thunderstore Mod Manager or r2modman. For manual installation, merge the archive's `BepInEx` folder into the modded installation.

## Settings

The game generates its settings in `BepInEx/config/com.manaengine.weightedextract.cfg` on first launch. Restart the game after editing the file.

- `[Distribution] ExtractionReplacementMode` defaults to `BonusOnly`. Use `All` for both categories, `StandardOnly` for mandatory points, or `Disabled` for stock only. Set `EnableMod = false` to disable the expansion.
- `CustomExtractionChance` controls whether each eligible point enters the draw. `AllowStandardQuota` includes the original quota type in draws for mandatory points. Set `PreserveMinimumStandardExtractions`, `MaximumCustomExtractions`, and `AllowDuplicateTypes` to constrain assignments.
- Each custom type has its own section and supports `Enabled`, `SpawnWeight`, per-category permissions, a one-based level range, an instance cap and multipliers. Zero spawn weight removes the type from the draw. `-1` means unlimited for maximum level and instance caps. An empty pool skips the optional room or keeps the ordinary mandatory point.
- `[Placement] ChancePercent` remains the chance of looking for a bonus room. Leave `GlobalDefault = None` for map-specific rooms or choose `Station`, `Museum`, or `Academy` for eligible unassigned maps.
- `[Expiring]` sets departure bounds in seconds, scaling, warning lead, optional solo early activation and the remote countdown. The countdown begins when level generation finishes. The tram carries loose valuables fully inside the carriage.

| Section | Type-specific settings |
| --- | --- |
| `Lift` | `RequiredMass` uses base mass units. The original default is 16. |
| `Quantity` | `MinimumQuantity`, `MaximumQuantity` and `QuantityScalingMultiplier` set the count range and additional items per level. |
| `ValuePrecision`, `WeightPrecision` | `TargetRequirementMultiplier`, `MinimumTolerance`, `PercentageTolerance`, `MaximumTolerance` and `AllowExactPrecision` are separate for each type. Fixed bounds use dollars or mass units. |
| `Gilded` | `MinimumConditionPercentage` is the required ratio of current to original item value. `RequiredValueMultiplier` adjusts the dollar target. |
| `ConveyorChutes` | Enable or weight the Switchback in the bonus room draw. The four seated drawers are its activation requirement. |
| `Balanced` | `MaximumTiltAngle`, `TiltSensitivity`, `TiltResponseSpeed`, `TiltDamping` and `RequiredValueMultiplier` tune the cradle. `IncludeNonValuableWeight` lets equipment and movable props affect tilt. Semibots always contribute. |
| `Expiring` | `MinimumDepartureTime`, `MaximumDepartureTime`, `DepartureTimeScaling`, `WarningTime`, `AllowManualActivation` and `ShowRemoteCountdown` control the deadline and its presentation. |

For bonus-only variety, use `BonusOnly` and leave the individual types enabled. For variety across both categories, use `All`. To force Quantity for testing, set `All`, `CustomExtractionChance = 100`, `AllowStandardQuota = false`, and disable every custom type except Quantity. Leave Quantity eligible in both categories and use `AllowDuplicateTypes = true`.

## Room inspection mode

Press **F6** at the menu or during a mission to arm the next solo mission. Press **F6** again before it loads to cancel. The request is used once. The inspection mission disables enemy spawning and loads one sample of each of the eight custom room types, regardless of the usual distribution settings.

- **F10** visits the next doorway. **Shift+F10** returns to where you started. Release any held item before travelling.
- Native doorways are used wherever the map has room. Any remaining samples are together in a walkable inspection wing on the same map.
- Each doorway has an inspection light. The mode checks floor support, steps, fixed obstructions and native navigation where applicable. Stock hinged doors are reported separately. Find the results in `BepInEx/LogOutput.log` under `Inspection doorway`.
- Expiring holds its timer for inspection. Visit its doorway and press **Ctrl+F10** to start the countdown.

## Multiplayer

The optional Rivals bridge supports Chain Freight and adds Baggage Tram when every player has the updated bridge. Chain Freight pays the activating crew. The tram has three adjacent carriages, with one open carriage per assigned crew and clear **Allied extraction** and **Rival extraction** labels. All carriages depart at the same deadline. Each crew receives the value of the cargo in its own carriage. Other variants and mandatory-point replacements are available in solo. Ordinary co-op uses the stock extractors.

This package targets one inspected game assembly. On other game builds the plugin logs that it is disabled. To troubleshoot a missing room, check replacement mode, map assignment, the placement chance and `BepInEx/LogOutput.log`. Enable `EnableDebugLogging` to see bonus assignment details.
