# Changelog

## 1.7.7

- Added configurable `[Hotkeys]` for solo tests, inspection tours, test cases, travel, and the single-extract picker. The overlays show the selected keys, and the default Shift and Ctrl combinations carry over to the new bindings.

## 1.7.6

- Closed a gap beneath Balanced's recovery walkway that allowed players to fall outside the map.

## 1.7.5

- Added separate **Test Bag** and **Test Cart** buttons in both solo inspection tours. Try the room's bag delivery and cart pickup without spending a quota slot.

## 1.7.4

- Expiring surplus bags vary their heading by up to three degrees either way as they emerge from the departure tunnel. A returned cart still receives the bag after it clears the opening.

## 1.7.3

- Expiring has recessed dark rail tunnels. Surplus bags emerge straight from the departure tunnel before dropping to the floor or into the returned cart.

## 1.7.2

- Balanced shows the required dollar amount above the live value of qualifying cargo on the cradle.

## 1.7.1

- Balanced's compact terminal shows the load needed to arm Required Inspection, then the applicable shipment amount.
- Value Precision joins Weight Precision in showing the required range above the live reading.
- Inspection shortcuts stay in the inspection overlay. In-world terminals show gameplay requirements and warnings.
- Expiring ships and pays for surviving cargo below its surplus threshold. Empty runs pay nothing and leave the stock point available.

## 1.7.0

- Conveyor Chutes requests one pictured item per drawer and pays for each shipment at the outlet. The first valid drawer completes a required point. Later drawers stay available, and Sends can overlap. An unused request changes only after its last matching copy is gone.
- We were a little dumb and forgot about the carts. Freight lifts, Balanced, and the tram unload qualifying valuables and return your cart.
- Cart returns emerge from recessed dark passages. Expiring's cart opening is set square into the side wall, with its pickup mat aligned across the room-side apron.
- Removed the obsolete wall trim between Expiring's carriage doors and cart opening.
- Balanced has low solid lips on the left, right, and far edges of the tilting cradle. The doorway edge stays open for loading.
- Balanced uses a compact terminal that shows the current required dollar amount.
- Balanced uses ordinary deck friction and checks its actual upper intake for qualifying cargo.
- Dashed cargo outlines appear only during the extraction alarm before cargo is sent.
- Weighted fits its physical shaft throat to the marked deck. Protruding valuables can strike it and take ordinary impact damage.
- Quantity's ceiling-fed surplus tube carries the bag tied end trailing, then drops it at the room-side outlet.
- Weight Precision feeds the bag onto a shelf, carries it overhead to the front-right pickup, drops it above the returned cart, and parks the empty gripper.
- Weight Precision shows the required range and live mass on two lines within the terminal.
- Quantity feeds the clear slide from an enclosed duct attached to the back wall.
- Value Precision returns the bag through a recessed wall feeder and down a glass slide to an open tray for manual pickup.
- Required Conveyor inspection can arm a test bag with Shift+F4 and release it from the short return belt. Drawer payouts still go directly to the run balance.
- Conveyor rooms reserve distinct usable valuables for unfinished requests and refresh requests as copies are used or lost.
- Required-room setup checks reachable mission loot, physical load fit and a reserve for losses. The allocation can carry a real surplus bag forward to later dollar quotas and counts each credit once.
- Required custom rooms return native surplus bags through their own machinery. Conveyor Chutes credits its per-item payouts directly.
- Rivals uses the assigned crew's quota and marks opposing crews' surplus as **Rival Bag**. A shared tram settles each crew's carriage separately.
- **Shift+F6** arms required inspection for the next solo mission. **F4** sets an exact-quota test and **Shift+F4** sets a surplus test. Inspection uses the real stock quota count and accepts setup input in rooms entered on foot.
- Balanced responds to weight, the crank, and release during setup. Quantity's surplus tube clears the door swing and drops bags onto the room side.
- Gilded cushions direct landings on its pad. Floor and item-on-item impacts use the normal damage rules.
- Gilded leaves carts on the floor. A rejected required shipment returns captured valuables to the room in front of the pad, and the extractor is ready for another attempt.
- Gilded's surplus irises have slim upright bronze trim around the moving blades.
- Moving cargo can qualify and stays grabbable during transit. The active intake decides which items ship, including arrivals added after launch.
- Overhanging freight stays loose and can hit the shaft during ascent.

## 1.6.0

- Sized Quantity and the two Precision lifts close to the stock chute and gave Weighted a roomier tray. The freight lifts have grated loading thresholds, red cargo boundaries, three warning beats, and distinct ascent speeds.
- All eight bonus extractors use the stock R.E.P.O. extraction alarm alongside their own machinery sounds.
- Gilded also collects valuables in good condition that reach the intake after the shaft starts pulling. Loose cargo that falls short when suction ends drops back through the iris.
- The tram counts stacked cargo up to the carriage's clear ceiling height.
- The four freight lifts and Balanced can destroy cargo that crosses the marked boundary when a qualifying shipment starts. Cargo outside the machine's reach remains safe.
- Balanced accelerates faster on release. A hard bottom stop jolts loose cargo and briefly lifts drop protection for one small impact.

## 1.5.1

- Weighted plays the stock R.E.P.O. extraction alarm and pulses nearby red warning fixtures for three seconds before ascent. Withdrawing the qualifying load cancels the warning and resets the lights. The other bonus extractors pair local warning fixtures with their own cues.
- Balanced accelerates as it unwinds and hits a mechanical stop at the bottom. Heavy loads raise more slowly, and players actively cranking together can combine their grip strength. Removed the floating ramp label.
- Conveyor Chutes centers and straightens the drawer during deliberate insertion while the player supplies the lift. The continuous belt motor fades to 10% at 15 m and is silent at 22.5 m.

## 1.5.0

- Removed overlapping faces at Balanced's pit lining and upper walkway. The crank now raises at a steady rate during an active clockwise sweep. Heavier loads require more grab strength and unwind faster.
- Freight platforms carry living riders during ascent. The upper unloading mechanism can kill a rider at discharge. The falling head revives inside the shaft, and the hatch waits until the rider clears it.
- Conveyor Chutes guides a held drawer as it approaches an open socket. The drawer seats in the correct orientation and releases on a deliberate outward pull. The belt runs at a constant crawl, and each drawer pays when its final item reaches the outlet.
- Conveyor drawers start at distinct reachable map locations in normal missions. Lost drawers return to a safe home. Shared room state carries recovery homes and dock assignments across an authority change.
- F5 selects one bonus extractor for the next normal solo mission. F6 arms the all-extract inspection tour, which keeps its drawers at the cabinet. Ctrl+F10 starts the inspection tram's ten-second countdown.
- All eight bonus extractors use stronger industrial warnings with distinct cues for each machine. The Conveyor motor stays quiet while running continuously.

## 1.4.0

- Weighted, Quantity, Value Precision, Weight Precision, and Gilded start automatically once a qualifying load settles. Removing cargo during the warning cancels the cycle. With Zehs's ExtractionPointConfirmButton installed, these five bonus rooms use a grab-beam Confirm control. Shared Rivals rooms enable it when every player has the add-on.
- Goal-based decks now detect thin valuables lying flat, including USB sticks.
- All eight bonus rooms have a prominent three-pulse activation warning and distinct mechanism cues. The Conveyor's continuous motor sound is quieter.
- Conveyor Chutes drawers get a brief settling window after docking, so the grab beam and shifting cargo are less likely to knock the drawer loose or extinguish its ready light. Send still verifies both pictured items.
- Gilded pulls cargo farther up its shaft. Caught semibots fall back through the open iris and can take ordinary landing damage.
- Expiring carries riders until their own carriage reaches the departure tunnel, then throws them into the room with a lethal impact. Heads already aboard are thrown back intact for recovery.
- Use the same More Extract Types version on all clients for shared bonus rooms.

## 1.3.0

- All eight bonus extractors can revive a semibot during a shipment. Heads contribute no cargo value and receive the stock 1 HP revival.
- Expiring kills riders only after the doors close and before departure. It revives passengers at the rear apron or ejects their recoverable heads there.
- Shaft extractors have longer travel, distinct closures, and visible drive mechanisms. Gilded releases revived semibots back down the shaft before the iris closes. Suction can bring players into the shaft, where their fall can cause impact damage.
- Conveyor Chutes uses a trapdoor cabinet with low wooden drawers. Each dock encloses the drawer, and the contents drop separately onto a conveyor behind lit inspection glass. The empty drawer can be pulled out again.
- Shared bonus rooms require the same More Extract Types build on every client.

## 1.2.1

- Replaced synthesized machine audio with edited recordings for all eight bonus extraction types. Controls, warnings, movement, and payout cues follow the machine's stages and use the game's sound effects volume.
- Balanced clicks as the wheel turns and plays softer chain movement as it unwinds. Expiring signals before closing the doors, then the rail sound follows the departing tram. Conveyor Chutes has separate socket, belt, and outfeed sounds.

## 1.2.0

- Added native bonus rooms and matching doorway finishes for Headman Manor.
- Extraction buttons respond to the grab beam. Conveyor Chutes accepts any copy of each pictured valuable type and keeps the recipe if its original example is lost.
- Balanced can rise empty. Gravity unwinds the crank when released or when the load overpowers the player's grip.
- Gilded pulls cargo up through a ceiling intake while its deck stays still. The suction can catch tumbling semibots outside the platform and is lethal at the intake.
- Frogs stay inactive on custom loading surfaces and during shipment. Separated overlapping geometry around ceilings, the tram, and other machinery.
- Added spatial sound for each extraction mechanism, including Balanced's unwind and Gilded's suction.

## 1.1.0

- Balanced now rises into an open shaft under wheel power. Load weight increases crank resistance. The pit has a spiral recovery ramp, and loose valuables take normal impact damage.
- Conveyor Chutes samples exact pairs of small valuables on first opening or entry. Picture frames identify each slot's pair, and correctly loaded drawers process one at a time.
- Requirements vary by extraction and scale with run progress. Rewards depend on type and difficulty, with a 5× base for Conveyor Chutes.
- Compatible Rivals sessions can use the expanded optional roster. The activating crew owns the extract, and Expiring pays each crew for its own carriage. Sequential drawer shipments and scaled shared payouts use the updated Rivals bridge.

## 1.0.0

- Lowered Balanced's lethal zone to the final 85 cm above the pit floor. Cargo committed before descent is excluded from the hazard and unloaded normally.
- Initial public release with eight custom extractors and an in-game solo inspection mode.

## 0.2.11

- Fitted and checked the room-side doorway finishes against the stock McJannek Station, Swiftbroom Academy, and Museum of Human Art connectors.
- Raised Expiring's carriage floors and separated overlapping carriage shell faces to fix texture flicker.
- Custom loading decks, active tram carriages, and Conveyor drawers use the stock drop-damage protection.
- Balanced's pit uses stock lethal pit behavior. Committed extraction cargo is exempt during descent.

## 0.2.10

- Fitted custom Museum entrances to the stock doorway and extended the textured jamb into its frame.
- Moved all four Conveyor drawers to lit stands on the loading side. Seated drawers now clear the belt chassis, and the conveyor lifts them before moving them onto the belt.
- Moved the inspection wing clear of generated rooms and auxiliary truck routes.

## 0.2.9

- Extraction rooms use map-specific walls, floors, ceilings, trim and lighting in McJannek Station, the Museum of Human Art and Swiftbroom Academy. Doorway returns and thresholds use the connected room's finishes where available.
- Conveyor drawers release when grabbed again after docking. Pulling outward on the beam that seated a drawer also releases it before extraction begins.
- The Conveyor readout hangs above the slots and the activation button sits between the middle slots.

## 0.2.8

- Conveyor Chutes drawers snap into solid sockets while held and pull free with the grab beam until extraction begins.
- Initialized drawer impact and break callbacks to fix repeated null-reference errors.

## 0.2.7

- Fixed the grab exception on Conveyor Chutes drawers. The drawer pulls now have their own grab colliders.

## 0.2.6

- Removed extraction type names from in-room readouts. Readouts show load requirements, timers, and reasons to remove rejected cargo.

## 0.2.5

- Widened Balanced's pit and lowered the waiting cradle just below the loading walkway, with room for the platform's tilt and descent.
- Expiring has three carriages. The center carriage takes cargo in solo and the entire train departs at zero.

## 0.2.4

- Built distinct optional rooms for Weighted, Quantity, Weight Precision, Expiring, Gilded, Balanced and Value Precision.
- Replaced Compact with Conveyor Chutes. Dock every drawer and activate the belt to extract their valuables.
- Balanced now lowers into its pit with semibots contributing to the cradle's tilt. A qualifying dollar load can extract at any tilt.
- Expiring now departs through a rail tunnel and ejects the heads of semibots caught aboard. A compatible Rivals bridge assigns and pays the carriages by crew.

## 0.2.3

- Fixed a `NullReferenceException` in `RoomVolume.Setup` for each standalone room in the F6 inspection wing.

## 0.2.2

- Removed the optional quota room. F6 inspects the eight custom room types.
- Added original textured masonry to the interior face of Swiftbroom Academy extraction doorways.
- Moved extraction displays and controls beside the deck and aimed their faces toward the loading approach.

## 0.2.1

- Added an F6 solo room inspection mode with enemy spawning disabled, all nine room types, keyboard travel and doorway seam probes.

## 0.2.0

- Added per-type configuration and weighted replacement for quota, Quantity, Value Precision, Weight Precision, Gilded, Compact, Balanced and Expiring.
- Retained the original mass-triggered rooms and optional Rivals Weighted payout.

## 0.1.0

- Built standalone cargo elevators for Station, Museum and Academy, plus the optional Rivals crew payout bridge.
