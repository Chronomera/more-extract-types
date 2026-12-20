# More Extract Types

More Extract Types adds configurable extraction challenges to R.E.P.O. v0.5.4. Solo missions can get an optional extraction room in McJannek Station, the Museum of Human Art, or Swiftbroom Academy. It uses a compatible native doorway and skips the room when no clear slot fits.

Optional rooms use the map's wall, floor and ceiling materials, with regional architecture and lighting. The room-side doorway uses the adjacent module's materials on the jambs and threshold where available.

| Extraction | Requirement |
| --- | --- |
| Standard Quota | The game's mandatory dollar-target extractor, with its original controls. |
| Weighted | Starts automatically when the settled load reaches the mass target. |
| Quantity | Requires a minimum number of distinct valuables. |
| Value Precision | The combined current value must be within the displayed range. |
| Weight Precision | The combined base mass must be within the displayed range. |
| Gilded | Reach the dollar target with valuables that meet the condition requirement. Remove any rejected cargo before activation. |
| Conveyor Chutes | Opening the door, or entering a doorless room, assigns pairs from the small valuables still on the map. Match the two items pictured beneath a slot, dock the loaded drawer, and press that slot's **Send** button. Each drawer processes and pays separately. |
| Balanced | Meet the dollar requirement, then grab the wheel and turn it clockwise to raise the tilting platform into the open shaft. Heavier loads resist turning and grab strength helps. Use the spiral ramp to recover from the pit. Valuables take normal impact damage when they fall. |
| Expiring | Load valuables before the countdown ends. In solo, use the open center carriage. All three carriages depart automatically, even if empty. A semibot aboard dies and its recoverable head is ejected onto the loading apron. |

For bonus points with a green control, aim at it and use your bound **Interact** input. Weighted launches after its load settles, and Expiring leaves at its deadline by default. Bonus payouts use the cargo's current dollar value, the extraction's reward multiplier, and stock whole-thousand credit. Bonus settlement leaves the mandatory point count and quota intact.

Numeric requirements vary per extractor and progress with the map quota and run level. Precision can anchor to feasible shipments from the generated loot. Type and difficulty affect payout. Conveyor Chutes starts at a 5× reward before difficulty and config adjustments. Weighted and Standard Quota start at 1×.

Custom loading surfaces use the stock extraction protection for dropped valuables. On the tram it applies inside active carriages, and on the conveyor it applies inside the drawers.

In **StandardOnly** and **All** mode, solo mandatory points can use the Quantity, Precision and Gilded rules on their native machinery when a feasible load exists. Activate the stock button and meet both the variant requirement and the point's monetary share. Layout restrictions, event levels and runs with insufficient eligible loot fall back to the stock quota.

Mandatory extractors keep the game's cash-bag tax returns for surplus. Custom mandatory payouts scale the currency and haul awards when the game posts them. Optional bonus rooms credit eligible cargo directly into the run balance.

## Installation

1. Install BepInExPack 5.4.2305 on the Windows Mono build of R.E.P.O. v0.5.4.
2. Install More Extract Types from the R.E.P.O. community in Thunderstore Mod Manager or r2modman. For manual installation, merge the archive's `BepInEx` folder into the modded installation.

## Support

Report bugs and request features on [GitHub Issues](https://github.com/Chronomera/more-extract-types/issues).

## Settings

The game generates its settings in `BepInEx/config/com.manaengine.weightedextract.cfg` on first launch. Restart the game after editing the file.

- `[Distribution] ExtractionReplacementMode` defaults to `BonusOnly`. Use `All` for both categories, `StandardOnly` for mandatory points, or `Disabled` for stock only. Set `EnableMod = false` to disable the expansion.
- `CustomExtractionChance` controls whether each eligible point enters the draw. `AllowStandardQuota` includes the original quota type in draws for mandatory points. Set `PreserveMinimumStandardExtractions`, `MaximumCustomExtractions`, and `AllowDuplicateTypes` to constrain assignments.
- Each custom type has its own section and supports `Enabled`, `SpawnWeight`, per-category permissions, a one-based level range, an instance cap and multipliers. Zero spawn weight removes the type from the draw. `-1` means unlimited for maximum level and instance caps. An empty pool skips the optional room or keeps the ordinary mandatory point.
- `[Requirements]` sets `TargetVarianceFraction`, `MassGrowthPerLevel`, `BonusQuotaShare` and `DifficultyPayoutBonus`. Each type's `PayoutMultiplier` scales its built-in reward. The default `1` uses the built-in reward and difficulty, while `0` disables direct payout for that type.
- `[Placement] ChancePercent` remains the chance of looking for a bonus room. Leave `GlobalDefault = None` for map-specific rooms or choose `Station`, `Museum`, or `Academy` for eligible unassigned maps.
- `[Expiring]` sets departure bounds in seconds, scaling, warning lead, optional solo early activation and the remote countdown. The countdown begins when level generation finishes. The tram carries loose valuables fully inside the carriage.

| Section | Type-specific settings |
| --- | --- |
| `Lift` | `RequiredMass` is the starting mass before level progression and variation. The default is 16. |
| `Quantity` | `MinimumQuantity`, `MaximumQuantity` and `QuantityScalingMultiplier` set the count range and additional items per level. |
| `ValuePrecision`, `WeightPrecision` | `TargetRequirementMultiplier`, `MinimumTolerance`, `PercentageTolerance`, `MaximumTolerance` and `AllowExactPrecision` are separate for each type. Fixed bounds use dollars or mass units. |
| `Gilded` | `MinimumConditionPercentage` is the required ratio of current to original item value. `RequiredValueMultiplier` adjusts the dollar target. |
| `ConveyorChutes` | Configure eligibility, spawn weight, and the per-drawer reward. Slots without an available pair stay closed. |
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

Rivals can draw optional types supported by every player in the session. The first crew to activate a shared extract owns its payout. For Weighted that is the crew whose delivery reaches its mass target. For Balanced it is the crew that starts the lift by cranking. The crew that sends the first Conveyor Chutes drawer owns the remaining slots and their payouts.

Conveyor Chutes and scaled shared payouts require Rivals 0.1.43 or later on every client. Existing bridge builds use stock shared credit on the optional types they support. Solo uses the type and difficulty multipliers directly. [Rivals on Thunderstore](https://thunderstore.io/c/repo/p/Mana_Engine/Rivals/)

Expiring assigns one carriage to each participating crew, marked **Allied extraction** or **Rival extraction**. The three carriages depart at the same deadline and each crew is paid for the cargo in its own carriage. Older compatible builds can join with Weighted and, when every player has carriage support, Expiring. Mandatory-point replacements are available in solo. Ordinary co-op uses the stock extractors.

This package targets one inspected game assembly. On other game builds the plugin logs that it is disabled. To troubleshoot a missing room, check replacement mode, map assignment, the placement chance and `BepInEx/LogOutput.log`. Enable `EnableDebugLogging` to see bonus assignment details.
