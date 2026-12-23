# More Extract Types

More Extract Types adds eight configurable extraction challenges to R.E.P.O. v0.5.4. Bonus rooms can appear in **Headman Manor**, **McJannek Station**, **Museum of Human Art**, and **Swiftbroom Academy** with the default settings. A bonus room needs a clear slot with a compatible native doorway.

Optional rooms use the map's wall, floor and ceiling materials, with regional architecture and lighting. The room-side doorway uses the adjacent module's materials on the jambs and threshold where available.

| Extraction | Requirement |
| --- | --- |
| Standard Quota | The game's mandatory dollar-target extractor, with its original controls. |
| Weighted | Reach the mass target. The stock extraction alarm and local red lights warn for three seconds before the lift rises. |
| Quantity | Requires a minimum number of distinct valuables. |
| Value Precision | The combined current value must be within the displayed range. |
| Weight Precision | The combined base mass must be within the displayed range. |
| Gilded | Reach the dollar target with valuables in good condition. Eligible loose valuables count if they reach the upper intake during the 8.2-second pull, including late arrivals. A cart under the intake stays on the floor. Uncaptured cargo falls back with normal physics. If a required shipment falls short, collect the captured items in front of the pad and reload. Suction can also pull in a tumbling semibot, and the iris waits for the shaft to clear. |
| Conveyor Chutes | Bring the wooden drawers back to the cabinet. Opening the room assigns one small valuable type per drawer. Load any copy of the pictured item, dock the drawer, and grab **Send**. The drawer pays when its item reaches the belt outlet. An unused request changes only after the last copy is gone. |
| Balanced | Grab the wheel and sweep the beam clockwise to raise the tilting platform, even when empty. A heavy load rises more slowly, and players cranking together combine their grab strength. Before unloading, the cradle accelerates down to a mechanical stop if the load overpowers the crew or the crew stops cranking. Meet the dollar target to unload at the top. The platform stays parked after a successful extraction. The pit has a spiral recovery ramp, and falling valuables take normal impact damage. |
| Expiring | Load valuables before the countdown ends. In solo, use the open center carriage. All three carriages depart automatically, even if empty. Closed carriages carry any remaining riders to the departure tunnel. As each carriage reaches the wall, it throws its riders back into the room, killing them on ejection. Loaded heads are also thrown back into the room for recovery. |

Weighted, Quantity, both Precision variants, and Gilded start their warning as soon as the load qualifies, including while cargo is moving. Keep the load eligible through the warning. Balanced uses its crank, and Expiring leaves at its deadline. To send a Conveyor Chutes drawer, aim at its green button and use your normal **Grab** input. **Interact** also works on custom buttons. Send the next matched drawer as soon as its button turns green. Earlier shipments can still be on the belt. The outlet credits only the valuables released by their requested drawers.

Cargo remains physical and grabbable until it enters the active intake. Every eligible arrival can contribute to the payout, including valuables added after launch. Bonus payouts use current dollar values, the extraction's reward multiplier, and stock whole-thousand credit. Bonus rooms pay into the run balance independently of the mandatory quota.

With Zehs's [ExtractionPointConfirmButton](https://thunderstore.io/c/repo/p/Zehs/ExtractionPointConfirmButton/), the five goal-based bonus rooms add a **Confirm** control for a qualifying load. In a shared Rivals mission, every player needs the add-on to enable confirmation. The confirming player's crew owns the shipment. For automatic activation, the crew that qualified the load owns it.

Numeric requirements vary per extractor and progress with the map quota and run level. Precision can anchor to feasible shipments from the generated loot. Type and difficulty affect payout. Conveyor Chutes starts at a 5× reward before difficulty and config adjustments. Weighted and Standard Quota start at 1×.

On freight lifts, stock-style loading protection covers cargo fully inside the rim. Expiring protects cargo inside active carriages while boarding, and Conveyor Chutes protects cargo inside the drawers and along the belt. Gilded cushions direct contact with the top of its pad. Goods that hit the floor or other valuables take damage under the normal impact rules. Frog valuables stay quiet while resting on the loading surfaces or waiting for payout at the intake.

Load a head with valuables to revive a dead semibot during a normal extraction cycle, or use the head recovery tray beside the Conveyor Chutes slots. Heads do not contribute to requirements or payouts. Most extraction machinery can also revive a semibot killed during that shipment. Gilded revives inside the shaft after the airflow stops. Recover heads thrown out by Expiring and take them to another extraction point.

The Weighted, Quantity and Precision decks can carry a living semibot during ascent. Stay clear of the upper unloading mechanism. A semibot killed there revives while falling through the shaft. The hatch waits for the opening to clear.

In **StandardOnly** and **All** mode, a compatible map can host a required custom room backed by a native quota point. Conveyor Chutes has no dollar minimum. Its first completed drawer clears the point, and later drawers still pay the configured reward. Other required rooms use their own objective and the native monetary quota. In solo, Quantity, Precision and Gilded can also use the stock machinery when the layout has no custom room slot.

Weighted returns surplus on its lift and Balanced brings it down on the crank platform. Gilded uses a wall iris, Expiring sends the bag out of its dark departure tunnel with a small left or right spread, and Quantity feeds its clear overhead tube from the back wall and drops the bag at the cart bay. Value Precision sends the bag from a recessed wall feed down a glass chute to an open tray for manual pickup. Weight Precision drops the bag over the cart pickup on the front right, then returns the gripper to its starting position. Conveyor Chutes credits each shipped item directly to the run balance.

## Extraction gallery

Weighted

![Weighted freight lift](https://raw.githubusercontent.com/Chronomera/more-extract-types/main/docs/gallery/weighted.png)

Quantity

![Quantity extraction room](https://raw.githubusercontent.com/Chronomera/more-extract-types/main/docs/gallery/quantity.png)

Value Precision

![Value Precision extraction room](https://raw.githubusercontent.com/Chronomera/more-extract-types/main/docs/gallery/value-precision.png)

Weight Precision

![Weight Precision extraction room](https://raw.githubusercontent.com/Chronomera/more-extract-types/main/docs/gallery/weight-precision.png)

Gilded

![Gilded suction room](https://raw.githubusercontent.com/Chronomera/more-extract-types/main/docs/gallery/gilded.png)

Conveyor Chutes

![Conveyor Chutes drawer cabinet](https://raw.githubusercontent.com/Chronomera/more-extract-types/main/docs/gallery/conveyor-chutes.png)

Expiring

![Expiring baggage tram](https://raw.githubusercontent.com/Chronomera/more-extract-types/main/docs/gallery/expiring.png)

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
- `[Placement] ChancePercent` controls the chance of looking for a bonus room. For eligible maps outside the four native themes, `GlobalDefault` can use `Station`, `Museum`, `Academy`, or `Manor`. Its default is `None`.
- `[Expiring]` sets departure bounds in seconds, scaling, warning lead and the remote countdown. The countdown begins when level generation finishes. The tram carries loose valuables fully inside the carriage.

| Section | Type-specific settings |
| --- | --- |
| `Lift` | `RequiredMass` is the starting mass before level progression and variation. The default is 16. |
| `Quantity` | `MinimumQuantity`, `MaximumQuantity` and `QuantityScalingMultiplier` set the count range and additional items per level. |
| `ValuePrecision`, `WeightPrecision` | `TargetRequirementMultiplier`, `MinimumTolerance`, `PercentageTolerance`, `MaximumTolerance` and `AllowExactPrecision` are separate for each type. Fixed bounds use dollars or mass units. |
| `Gilded` | `MinimumConditionPercentage` is the required ratio of current to original item value. `RequiredValueMultiplier` adjusts the dollar target. |
| `ConveyorChutes` | Configure eligibility, spawn weight, and the per-drawer reward. Slots without an available pair stay closed. |
| `Balanced` | `MaximumTiltAngle`, `TiltSensitivity`, `TiltResponseSpeed`, `TiltDamping` and `RequiredValueMultiplier` tune the cradle. `IncludeNonValuableWeight` lets equipment and movable props affect tilt. Semibots always contribute. |
| `Expiring` | `MinimumDepartureTime`, `MaximumDepartureTime`, `DepartureTimeScaling`, `WarningTime` and `ShowRemoteCountdown` control the deadline and its presentation. |

For bonus-only variety, use `BonusOnly` and leave the individual types enabled. For variety across both categories, use `All`. To force Quantity for testing, set `All`, `CustomExtractionChance = 100`, `AllowStandardQuota = false`, and disable every custom type except Quantity. Leave Quantity eligible in both categories and use `AllowDuplicateTypes = true`.

## Room inspection mode

To rebind the shortcuts below, edit `[Hotkeys]` in `BepInEx/config/com.manaengine.weightedextract.cfg` with the game closed. Use `None` to disable a key. Shift and Ctrl combinations follow the configured key.

| Setting | Default | Action |
| --- | --- | --- |
| `RequiredTestCase` | `F4` | Prepare a case in required inspection |
| `SoloTest` | `F5` | Open or close the single-extract picker |
| `Inspection` | `F6` | Arm or cancel an inspection tour |
| `RoomVisit` | `F10` | Visit the next inspection room |
| `PickerPrevious` / `PickerNext` | `LeftArrow` / `RightArrow` | Choose an extraction |
| `PickerConfirm` / `PickerAlternateConfirm` | `Enter` / `NumpadEnter` | Arm the selected extraction |

Press **F5** at the menu or during a mission to open the single-extract picker. Use **Left/Right** to choose a custom extraction and **Enter** to arm it for the next normal solo mission. Press **F5** to close the picker or **Ctrl+F5** to cancel the armed request. The mission keeps its usual enemies, loot and mandatory extractors. The selected bonus room needs a compatible native slot. Conveyor drawers scatter around the map in this mode.

Press **F6** to arm bonus inspection or **Shift+F6** to arm required inspection for the next solo mission. Repeat the same shortcut before the mission loads to cancel. Each tour disables enemy spawning, builds all eight room types, and keeps the Conveyor drawers by the cabinet.

- **F10** visits the next doorway. **Shift+F10** returns to where you started. Release any held item before travelling.
- Native doorways are used wherever the map has room. Any remaining samples are together in a walkable inspection wing on the same map.
- Grab or interact with **Test Bag** or **Test Cart** on the inside wall by the doorway. Test Bag delivers a stock money bag of a random size. Test Cart brings out or stages a stock cart at the room's pickup. Try the cart first to see how it catches a bag in rooms with a cart catch. Move the cart clear of the pickup before requesting another. These controls leave the inspection quota and extraction timer alone.
- Each doorway has an inspection light. The mode checks floor support, steps, fixed obstructions and native navigation where applicable. Stock hinged doors are reported separately. Find the results in `BepInEx/LogOutput.log` under `Inspection doorway`.
- Expiring holds its timer for inspection. Visit its doorway and press **Ctrl+F10** to start a 10-second countdown.
- In required inspection, walk into a room or visit it with **F10**. At Conveyor Chutes, press **Shift+F4** to arm a $1,500 test bag, then send one pictured item. Grab **Release Bag** at the short return belt, or finish the remaining drawers to see the automatic release. **F4** selects the normal direct payout. In other rooms, load qualifying cargo and press **F4** for exact quota or **Shift+F4** for surplus. The tram can start its countdown without a test case. Set one first to choose the surplus threshold. Balanced's panel shows the load needed for setup, and its crank works during setup.

A completed case uses one real stock quota slot. Wait for a pending surplus return before arming another room. The room reports when all stock quota slots have been used. Arm a fresh solo inspection to repeat a completed case.

## Multiplayer

Rivals can draw optional types supported by every player in the session. The first crew to activate a shared extract owns its payout. For the automatic goal-based rooms, that is the crew whose delivery qualifies the load. For Balanced it is the crew that starts the lift by cranking. The crew that sends the first Conveyor Chutes drawer owns the remaining slots and their payouts.

Use the same More Extract Types build on every client for shared bonus rooms. Conveyor Chutes and scaled shared payouts also require Rivals 0.1.43 or later on every client. Required Conveyor Chutes needs a Rivals build with single-drawer quota support on every client. [Rivals on Thunderstore](https://thunderstore.io/c/repo/p/Mana_Engine/Rivals/)

Expiring assigns one carriage to each participating crew, marked **Allied extraction** or **Rival extraction**. The carriages share a departure time and each crew gets the credit for its own cargo. Shared required rooms need the matching Rivals playtest build on every client. An opposing crew's surplus carries a **Rival Bag** label. Ordinary co-op uses the stock extractors.

A solo required tram with surviving cargo can complete an available stock point for the value it actually delivers, even below the surplus threshold. An empty departure leaves the stock point available. In Rivals, a below-threshold delivery pays via the crew's tram payout and leaves its stock quota open.

This package targets one inspected game assembly. On other game builds the plugin logs that it is disabled. To troubleshoot a missing room, check replacement mode, map assignment, the placement chance and `BepInEx/LogOutput.log`. Enable `EnableDebugLogging` to see bonus assignment details.

## Audio credits

Bonus room sounds use the game's sound effects volume. All eight bonus extractors play the installed game's extraction alarm. Each room has an original warning for cases where the stock audio is unavailable and retains its own machinery sounds. The idle Conveyor Chutes motor is loudest in the room and fades to silence at 22.5 m. The recordings below were edited for timing, distance, and loudness. They are CC0 and were recorded by Joseph Sardin, with additional contributors listed where applicable. [BigSoundBank licensing](https://bigsoundbank.com/licenses.html)

| Extraction | Recordings |
| --- | --- |
| Weighted | [Manual chain hoist, mounted](https://bigsoundbank.com/manual-chain-hoist-mounted-s1133.html) |
| Quantity | [Pneumatic cylinder](https://bigsoundbank.com/pneumatic-cylinder-small-3-s1493.html), [air compressor](https://bigsoundbank.com/air-compressor-s1487.html) |
| Value Precision | [Water meter and pressure switch](https://bigsoundbank.com/water-meter-s1304.html) |
| Weight Precision | [Elevator](https://bigsoundbank.com/elevator-3-floors-s1711.html), [roller shutter](https://bigsoundbank.com/manual-roller-shutter-opening-int--s2469.html) |
| Gilded | [Air extractor](https://bigsoundbank.com/air-extractor-s1032.html), [ventilation](https://bigsoundbank.com/ventilation-3-s2434.html), [sliding door opening](https://bigsoundbank.com/car-sliding-door-opening-s1510.html) and [closing](https://bigsoundbank.com/car-sliding-door-closing-s1511.html), [sliding door by RodolpheKay](https://bigsoundbank.com/opening-closing-an-sliding-door-s0336.html) |
| Conveyor Chutes | [Roller shutter](https://bigsoundbank.com/volet-roulant-manuel-fermeture-ext-2-s2475.html), [metal drawers](https://bigsoundbank.com/metal-drawers-1-s0792.html), [falling sheet steel](https://bigsoundbank.com/chute-barre-d-acier-en-tole-4-s1774.html) |
| Balanced | [Manual winch #1](https://bigsoundbank.com/manual-winch-1-s0901.html), [manual winch #2](https://bigsoundbank.com/manual-winch-2-s0902.html), [manual chain hoist, downhill](https://bigsoundbank.com/manual-chain-hoist-downhill-s1134.html) |
| Expiring | [Tram departure](https://bigsoundbank.com/tram-starts-and-departs-1-s3538.html), [sliding door opening](https://bigsoundbank.com/car-sliding-door-opening-s1510.html) and [closing](https://bigsoundbank.com/car-sliding-door-closing-s1511.html), [train door beeps with Axeline T.](https://bigsoundbank.com/train-door-beeps-s3343.html) |
| Common cues | [Old switch](https://bigsoundbank.com/old-switch-s0540.html), [thermostat relay](https://bigsoundbank.com/thermostat-1-s2191.html), [industrial bell](https://bigsoundbank.com/industrial-doorbell-s1269.html) |
