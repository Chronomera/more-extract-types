# Development status

## Approved machine designs

| Extraction | Approved concept | Design status |
| --- | --- | --- |
| Weighted | Chain Freight | Complete |
| Quantity | Pneumatic Lift | Complete |
| Weight Precision | Freight Cage | Complete |
| Expiring | Baggage Tram | Complete |
| Gilded | Bullion Iris | Complete |
| Balanced | Suspended Cradle | Complete |
| Value Precision | Sight Glass | Complete |
| Conveyor Chutes | Switchback | Complete |

Value Precision uses the original Sight Glass concept with its liquid column, two limit collars and current-value display.

### Conveyor Chutes

Conveyor Chutes replaces Compact. In the Switchback layout, four drawer slots face the loading aisle along the front of the conveyor. Small removable drawers are scattered around the room. Each has space for a couple of very small valuables. Players fill the drawers, carry them to the conveyor, and release them into open slots. Extraction becomes available only when every drawer is docked. Once activated, the exposed S-shaped belt visibly carries the valuables around two turns and out through an opening in the side wall.

### Balanced extraction

The Suspended Cradle hangs over a 10.8 m wide pit and lowers into it when extraction begins. Its platform rests 32 cm below the loading walkway, across a 64 cm gap, and tilts as cargo or semibots shift. The monetary target still gates extraction. Imbalance neither blocks extraction nor produces a warning.

### Expiring layout and Rivals compatibility

Standalone Expiring uses an enclosed three-carriage train with inaccessible rail passages at both ends. The center carriage opens its room-facing sliding door for solo cargo. The countdown starts with the level. At zero, all three carriages depart with the eligible cargo aboard. Any semibot aboard the loading carriage dies, and its recoverable head is ejected onto the accessible room floor.

In a shared Rivals mission, use one train with three enclosed carriages alongside a longer platform. The host assigns one active carriage per crew at mission start. Each crew sees **Allied extraction** over its own loading door and **Rival extraction** over doors assigned to other crews. Unassigned carriages stay closed and inactive. The train has one shared deadline. At departure, each active carriage settles its eligible cargo independently to its assigned crew. The longer platform provides a loading apron and a room-side head recovery area for each carriage. Both rail passages remain inaccessible.

## Release status

Version 1.0.0 lowers the Suspended Cradle's death trigger to within 85 cm of the pit floor. The descent keeps committed cargo on the cradle until unloading.

Version 0.2.11 fits the Station and Swiftbroom room openings to their stock connectors, removes coplanar tram surfaces, and adds the native extraction safe area to each custom loading surface. The Suspended Cradle uses a stock death pit below its resting tilt range and excludes cargo committed for payout.

Version 0.2.10 fits the Museum opening to its stock connector, gives the Conveyor slots clearance from the belt, and places all four drawer stands on the loading side. The inspection wing is separated from generated map and truck geometry.

Version 0.2.9 gives every custom room a map-specific shell with native materials and adds a finished doorway return and threshold. Switchback's readout is above the sockets. A fresh grab releases a docked drawer before activation.

Version 0.2.8 adds solid Switchback socket geometry and grab-beam docking and removal. Drawer impact and break events are initialized when the drawer is built.

Version 0.2.7 attaches the impact detector required by the stock grab beam to Switchback drawers and adds a grab collider to each drawer pull.

Version 0.2.6 removes the type headings from the room displays. The readouts show the active requirement or countdown and cargo feedback. Rivals carriage signs identify ownership.

Version 0.2.5 widens the Suspended Cradle pit, separates the resting deck from the loading walkway and gives the solo tram three carriages with the center carriage active.

Version 0.2.4 builds all eight approved bonus room machines, keeps the native housing for supported mandatory substitutions, and extends the optional Rivals bridge to the three-carriage Baggage Tram. The F6 inspection roster now includes Switchback in place of Compact. The game runtime fixture rendered the rooms and verified machine movement. A full Swiftbroom walk-through and live multiplayer carriage test remain pending.

Version 0.2.3 skips native navigation setup in standalone inspection rooms. Map-connected rooms retain their room volume, path points and minimap tiles.

Version 0.2.2 removes the optional quota room, adds textured room-side surrounds in Swiftbroom, and puts front-facing terminals beside the platforms. The next machine art pass is in concept review.

Version 0.2.1 adds a one-shot F6 inspection mode for the next solo mission. It suppresses enemy spawning, places all nine room variants, and provides keyboard travel, an inspection light and a measured doorway report. The original screenshot identified a Swiftbroom doorway for inspection. The checks distinguish collision and navigation issues from visual seams, which can be inspected in the lit rooms.

More Extract Types 0.2.0 uses the shipped Weighted Extract 0.1.0 source. The source archive had no Git history to import. This workspace copy lives in a standalone companion project. The previous ZIP and the existing plugin GUID and configuration keys provide the baseline for upgrades.

| Phases | Status |
| --- | --- |
| 1–3 | Renamed project and package, added shared rules and spawn configuration, and carried forward the optional Weighted lift and Rivals bridge. |
| 4–9 | Implemented Quantity, the two Precision types, Gilded, Compact, Balanced and Expiring. |
| 10 | Deferred at the user's request. The future creature is a chest mimic styled for its map. |
| 11–12 | Added bounded feasibility checks, per-level budgets and stock fallbacks. New types use solo authority. Rivals still uses its existing Weighted room and crew settlement protocol. |
| 13–14 | Built the Thunderstore ZIP and passed automated and isolated solo game checks. See [the validation matrix](TESTING.md) for remaining multiplayer coverage. |

Bonus types use the verified optional room slot. The existing native roster identifies mandatory points. Quantity, Value Precision, Weight Precision and Gilded are eligible for mandatory placement and keep the stock dollar obligation and settlement. Conveyor Chutes, Balanced and Expiring use the optional room's physical or timed lifecycle.

The host controls Weighted and, with the updated bridge on every client, Expiring in supported Rivals missions. Weighted keeps the legacy reservation and payout path. Expiring reserves and settles cargo independently for each assigned crew. The payout ledger passed checks for duplicate claims, separate crew balances, replay and matching snapshots.

The provisional bonus dollar target starts at $3,000 and rises by $500 per level to $8,000 before per-type tuning. Quantity starts at three valuables and grows toward eight. Precision ranges use loaded level valuables when a bounded search finds an anchor. Mandatory replacements reserve disjoint example loads and fall back to stock when the constraint becomes infeasible.

The current distributable is `MoreExtractTypes-1.0.0.zip`, built by `Build.ps1`. The shared tram also requires a Rivals build with the tram bridge on every client.
