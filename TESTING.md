# Validation

The build targets the pinned Windows Mono assembly for R.E.P.O. v0.5.4. Isolated game runs use BepInExPack 5.4.2305 and redirect stock save paths to test-only locations. Unity fixtures move actual stock valuables, observe the native extraction state and reconcile currency, total haul and completion. The local run folders contain the fixture results and Unity logs under `.local/more-extract-types-standard-test`.

## Return routes and display polish (1.7.0)

- A solo Headman Manor fixture checked the Balanced terminal before quota setup, during cranking and unwind, and from the unload alarm through completion. It also exercised the display handler with a simulated remote quota.
- The same fixture loaded a stock valuable on Weight Precision and measured the rendered bounds of the range and mass rows, including a long range and live reading.
- The Rivals bridge negotiates room support with capability and settlement protocol fields. Live shared play remains outside this display test.

## Warning, crank, and drawer tuning (1.5.1)

- An offline audio fixture checked Weighted's selection of the native alarm, fallback, three-second warning lifecycle and reset, as well as nearby warning lights and Balanced's one-shot bottom stop. The stock alarm member was checked against the pinned game assembly.
- The Balanced crank simulation measured 1.12 seconds for the first 10% of an empty unwind and 6.48 seconds to reach the bottom. It checked acceleration past powered speed, load ordering, the exact bottom stop, and lifting a heavy load with two contributors.
- Drawer alignment checks covered deliberate inward approach, lateral and rotational correction, and withdrawal. The guide applies no vertical force. The offline motor test verified the custom falloff, including 10% gain at 15 m and zero at 22.5 m.
- In-mission listening and visual checks for the new warnings, the revised drawer handling, and live two-player cranking remain pending.

## Extraction controls, recovery, and test modes (1.5.0)

- The Balanced geometry audit verified that the revised lining removes the overlapping slab and wall faces while retaining floor, collision, and spiral ramp coverage. The final Unity run used the stock grab beam at four crank positions across two room orientations. The wheel and cradle advanced at the same steady rate and unwound on idle, reversal, release, and overload.
- A Weighted rider boarded during ascent and stayed alive until the upper discharge. The native head was already falling when it revived in place at 6.47 m. The living rider cleared the open hatch and landed at floor level. The hatch closed afterward and the shipment paid 7K once.
- The Conveyor fixture verified held-only guidance, empty and loaded dock poses, deliberate pull-out, idle belt motion at 0.60 m/s, separate drops, and payout after outlet arrival. Two shipments paid 50K without changing the mandatory extraction counter.
- A Museum fixture verified reachable, distinct drawer homes under ordinary distribution and the F5 override. It exercised actual marker clearance, native beam release before recovery, an outside replacement home, and home restoration from a simulated handoff payload. The same fixture verified all eight F6 rooms, four drawers at the cabinet, and a held Expiring timer that starts at ten seconds and warns at three seconds. The fixture invokes the selection directly and suppresses enemies during the run.
- Offline waveform checks covered all eight warning cues. The revised signals measured about 14 dB stronger at the source than the previous cues, with headroom in the modeled mix. In-mission listening, visual inspection of the Balanced seam, and live Rivals host migration remain unverified.

## Activation and machinery changes (1.4.0)

- Two McJannek Station missions verified automatic activation and the real Zehs 1.2.0 add-on. All five goal-based rooms rejected invalid cargo, canceled when the load was removed, and committed valid cargo in the appropriate mode. Weighted counted the flat stock Arctic USB stick in both runs. Balanced and Expiring had no confirmation control, and Conveyor Chutes retained four Send controls.
- A McJannek Station mission docked an Arctic Coffee Cup and Calculator together. The ready light survived a momentary displacement. Send rejected the displaced item while it was out of bounds. The fixture verified intentional pull-out and fresh grabs after the 0.4-second window.
- In a Gilded run, the player reached 19.36 m above the deck, cleared the ceiling and open iris, and landed at 50 HP from 100 through ordinary impact damage. Committed cargo rose 27.13 m. Loose cargo peaked at 32.95 m.
- Five Expiring cases verified live ejection from the leading and center carriages at their own tunnel crossings, intact ejection of a preloaded head, safe exit before departure, and exclusion of an inactive car.
- Unity played the three-pulse warnings across all eight custom rooms and verified cancellation, rearming, immediate completion, distinct mechanism cues, and reduced Conveyor motor gain. In-mission listening and live multi-client Rivals testing remain pending.

## Extraction recovery and shaft changes (1.3.0)

- Isolated solo runs verified revival with a native death head in all eight optional extractors. Weighted also killed and revived a live occupant during a shipment. The revival fixture checked 1 HP, the head reset, and protected payout and progression. The mandatory extractors continue to use the native head-recovery step on a successful extraction.
- Expiring passed three native cases. A rider could leave while the doors closed, a rider who remained died only after closure and revived at the rear before losing the mission, and a head already on board revived at the same apron.
- All six shaft variants passed open and closed clearance checks. Gilded pulled a tumbling player to 12.78 m and released the player to fall when airflow stopped. A revived player fell through the open iris and landed alive at 1 HP.
- Two Conveyor Chutes recipes paid independently in a generated Museum mission. Each drawer stayed in its slot, its two valuables left separately, and the second shipment revived a head from the tray. The idle tray did not trigger revival.
- The Rivals regression suite passed. Live multi-client checks remain pending for replicated revival positions and a simultaneous crew wipe during extraction.

## Conveyor cabinet

- A generated Headman Manor mission accepted a native pair in an external drawer and snapped it into the cabinet. Ray checks found the enclosure on all six faces and the native grab target on the exposed brass pull. The trapdoors swung open and both valuables passed behind the inspection glass while the drawer stayed docked.
- A generated Museum mission checked both Send buttons from the loading aisle, sent two valid pairs separately, and revived a native head during the second shipment. The drawer poses and mandatory progression stayed fixed.

## Recorded extraction audio (1.2.1)

The Unity audio fixture loaded 36 recorded clips across all eight optional rooms. It verified the stock SFX mixer, spatial sources, loop boundaries and fades, silence when the Balanced crank is still, and quieter playback while it unwinds. The Expiring check verified separate boarding and closing sounds, a warning before departure, and one moving rail cue after the doors close. Generated solo missions also exercised two drawer payouts and a Gilded suction payout after the audio changes.

## Launch controls and machinery (1.2.0)

- The solo Unity fixture fired the stock grab beam at all six manual bonus types. It checked readiness gating and sent two drawers with independently spawned copies. The second pair's original examples were destroyed before sending. Only the loaded copies were consumed, and both shipments credited the run without advancing the stock quota.
- The physics fixture checked that Balanced raises empty, unwinds on release or overload, and raises a heavier load with stronger opposing torque. The fixture supplies torque directly to the stock grabbable wheel's rigidbody.
- Real Manor frog prefabs stayed quiet on all eight custom loading surfaces and while committed to shipment. Normal frog behavior resumed outside the loading area. The geometry fixture checked all eight rooms under the four map finishes for overlapping coplanar faces around the ceiling openings.
- The Gilded fixture verified a stationary deck, visible airflow, a stronger pull nearer the inlet, and one cargo payout. A standing player outside the deck stayed clear. A player tumbling from the same position was carried into the shaft and died through the native death path.
- A generated Headman Manor mission spawned Weighted with `GlobalDefault=None`. The native hinge and room finishes resolved, all three tested threshold lanes had floor support, and the doorway joined the stock navigation mesh with no measurable floor step.
- The Unity audio fixture checked all 36 cues, spatial sound sources, crank direction, suction intensity, and the source moving with Expiring. Offline checks also sampled nine loop seams. Live two-client Rivals coverage is pending.

## Balanced recovery and crank (1.1.0)

The isolated Unity fixture checks the platform and full-height cargo envelope at 32 heights and 24 directions of maximum tilt. It checks 71 points along the spiral ramp for continuous support and player clearance and verifies both landings. The pit contains no scripted damage trigger. Injected crank turns verify upward travel, increased resistance under load, braking on release, and no lift motion when turning backward.

## Optional Rivals ownership

An isolated Unity fixture exercised the six manual types with a simulated Rivals payout bridge. It checked that an unready or distant activation is ignored, the first valid activation wins, a failed reservation clears ownership, and another crew can retry. The Rivals ledger checks covered Weighted payout, independent Expiring carriage payout, and replication.

A live two-client check is pending. For each manual type, load valuables with one crew and activate with the other. The activating crew should receive the full payout. Repeat with both crews pressing at once, then with the load withdrawn before commitment. For Conveyor Chutes, verify that either client can dock and pull a drawer and that both clients see the drawers travel at extraction. In Expiring, verify the carriage labels on both clients and the corresponding payouts at departure.

## Release cradle descent (1.0.0)

The isolated runtime measures the pit trigger against the foundation, commits a $4,200 test load on the tilted cradle, and follows it to the unloading state. At the bottom, the native pit requests lethal player damage and loose-item destruction while sparing that committed load. The live 0.2.11 test log also recorded a bonus settlement worth $4,200 and the expected 4K credit.

## Native doorways, drop protection, and pit behavior (0.2.11)

The isolated R.E.P.O. renderer checked the stock door and adjoining stock room on all three supported maps from both sides. The fixture checked fitted jamb sizes with the stock doors in place, raised tram floors, non-overlapping shell faces, and door clearance with all three carriages open. The stock safe-area trigger armed the impact detector on a physics overlap. The native pit requested lethal player damage and loose-item destruction. Cargo on the resting cradle and committed cargo were spared. All eight machinery checks and 77 rule checks passed. The isolated fixture did not run a full generated Steam mission.

## Museum doorway and Conveyor clearance (0.2.10)

The Unity fixture joined the custom Museum room to renderers from a stock Museum module and the stock Museum double door. It reproduced the exposed opening on 0.2.9 and verified the fitted jamb against the stock leaves on 0.2.10. It acquired each loose drawer with the stock grab ray, checked all four seated drawers against the conveyor colliders, acquired the rightmost drawer from its dock, and simulated an outward pull until it slid more than 0.8 m. Redocking and the first extraction tick passed, along with all eight machine checks and 77 rule checks. The isolated run did not start a generated Steam mission.

## Regional rooms and seated drawer grabs (0.2.9)

The isolated game renderer captured all eight machines and compared the Weighted room across the three supported maps. The fixture verified that stock wall and floor materials load for each map, the doorway reveal faces into the aperture, and the jamb and threshold pick up the test passage's wall and floor materials. It raycast to the rightmost docked drawer's handle, used the native grab method to release it, then docked it again and activated the conveyor. All eight machinery checks and all 77 rule checks passed. Steam initialization blocked a generated Swiftbroom mission in the isolated environment.

## Drawer sockets and callbacks (0.2.8)

The isolated Unity fixture checked the physical socket walls, shelves and backstops. After acquiring a drawer through the native grab method, the fixture moved the beam target into and out of a socket. The drawer seated while held, withstood a short tug, detached on an outward pull, and could dock again. Activation released a held drawer and started belt travel with all four drawers. The native light, medium and heavy impact and break callbacks completed with the drawer's runtime events initialized. All 77 extraction rule checks passed.

## Drawer grab (0.2.7)

The isolated Unity fixture reproduced the reported `PhysGrabber.GridObjectsInstantiate` exception on 0.2.6 with a ray hit on a drawer. On 0.2.7 the stock impact detector registered all six drawer colliders, the ray hit the pull, and the native grab method completed. Rejection feedback, docking all four drawers, and belt travel passed in the same room fixture. All 77 extraction rule checks passed.

## Requirement readouts (0.2.6)

The isolated Unity fixture verified a working load readout across all eight rooms and checked that none retained an extraction type heading. It also verified the condition requirement and named rejection, solo tram door status, and a drawer refusing an unqualified object with a message. All 77 extraction rule checks passed.

## Cradle clearance and solo tram (0.2.5)

The isolated Unity fixture verified the 32 cm step down and 64 cm loading gap at rest. The cradle cleared the pit walls and loading walkway at the 22° tilt limit in 24 directions at rest, mid-descent, and full depth. The solo tram rendered with three carriages and a countdown board above the labels. The fixture verified that the center doors open and close, the outer doors stay closed, and all three carriages clear the tunnel on departure.

## Machine designs (0.2.4)

The isolated Unity fixture rendered every custom room with Swiftbroom finishes and exercised the chain, piston, cage, tram doors and departure, iris, cradle descent, value column and four drawer sockets. It verified eight standalone rooms skip native navigation and a connected room keeps its volume, points and minimap tiles. The 77 extraction rules checks and the targeted Rivals Weighted, tram and replication checks passed. A full Swiftbroom run stopped at Steam initialization in the test environment. Carriage assignment, head recovery and payout still need a live shared run.

Visit Switchback in F6 inspection. Place two tiny valuables in a drawer and release it horizontally beside an open slot. Try activation with one slot empty, then seat all four drawers and activate. Inspect the two exposed belt turns and check that consumed cargo credits once. In Expiring, start the held timer with **Ctrl+F10** and board before zero. The train should leave and the recoverable head should land on the room side of the tracks.

## Inspection room navigation (0.2.3)

The isolated Unity check calls `LiftRoom.AddNavigation` on eight standalone room roots and one map-connected root. It runs the native `RoomVolume.Setup` iterator on any volumes created in the standalone rooms. The 0.2.2 DLL reproduced eight null references. The 0.2.3 DLL created no navigation objects in those eight rooms and produced zero setup exceptions. Both builds created one volume with a collider, two linked path points and nine minimap tiles in the connected room. All 77 rule checks passed.

Steam initialization prevented a full Headman Manor mission in the test environment. For a live regression check, arm F6 before a solo mission and visit each room with F10. After `Inspection ready`, confirm the log contains no `RoomVolume.cs:107` errors, including when all eight rooms are in the inspection wing.

## Doorway, terminal and quota fixes (0.2.2)

| Scenario | Result |
| --- | --- |
| Swiftbroom inspection | Eight custom rooms, zero enemies and zero flagged doorway probes. Signs beside all eight decks faced the loading approach. The room-side Balanced doorway render showed the textured masonry, and the Weighted render showed the meter facing the approach. |
| Legacy optional quota settings with every custom type disabled | Zero optional rooms and one native mandatory extractor in the Station test level. |
| Automated checks | 77 passed, including checks that Standard Quota only participates in mandatory draws. |

## Room inspection (0.2.1)

Press **F6** before launching a solo mission. Repeat it before the level starts to cancel. In the inspection mission, **F10** should visit nine distinct room types, **Shift+F10** should return to the original position, and **Ctrl+F10** should start the Expiring countdown from its held state. The native enemy roster should remain empty. `Inspection doorway` entries in `BepInEx/LogOutput.log` report support and clearance across three threshold lanes, the largest sampled floor step, and direct NavMesh continuity for native connections. With the inspection light on, separately inspect the visible arch, header and wall edges from both sides.

| Isolated R.E.P.O. v0.5.4 run | Evidence |
| --- | --- |
| Swiftbroom Academy | Final 0.2.1 binary passed with nine rooms, zero enemies, keyboard travel and held expiry. The native Balanced doorway had continuous sampled floor support, a zero measured step, zero fixed clearance hits and connected navigation. The audit separately recorded the stock hinged door. |
| Museum of Human Art | All nine rooms, zero enemies, keyboard travel and held expiry passed. Three native doorways and six inspection wing doorways passed the probes. |
| McJannek Station | All nine rooms, zero enemies, keyboard travel and held expiry passed. The three native thresholds showed stock hinged-door hits and connected navigation. The six inspection wing thresholds were clear. |
| Normal Station mission, F6 unused | The normal generator placed the single configured Weighted room. Cancellation, cargo removal, stock payout and the native quota checks passed with the final 0.2.1 binary. |

## Extraction gameplay (0.2.0)

| Scenario | Expected outcome | Environment and result |
| --- | --- | --- |
| Shipped Weighted baseline | Clean assembly build and original placement, map and payout rules | Local .NET 11 baseline build and 16 checks passed |
| Shared rules | Stable weighted tickets, caps, fallbacks, thresholds and precision endpoints | Local .NET 11, 75 checks passed including the baseline |
| Mandatory Quantity | One valuable can meet the dollar target without completing. Adding the threshold item starts extraction. Removing it before commitment cancels. A valid retry settles once. | R.E.P.O. solo on an isolated game copy, passed |
| Weighted lift | A sub-threshold load cancels, a restored load completes, stock quota stays separate | R.E.P.O. solo in Station with the legacy 16-mass setting, passed |
| Compact | A 5.06 × 3.74 m deck accepts on-deck cargo and rejects a valuable inside the old footprint but outside the new one. | R.E.P.O. solo in Station, passed |
| Balanced | Diagonal load physically tilts and moves cargo. An empty platform levels out and equal opposing loads stabilize. | R.E.P.O. solo, passed. The deck tilted 17.99° and moved a stock valuable 1.46 m. |
| Expiring, loaded | The deadline captures the existing cargo, awards actual payout once, removes the lift and preserves the mandatory objective. | R.E.P.O. solo in Station, passed with 12K credit |
| Expiring, empty | An undiscovered point expires with zero earnings and no progress change. | R.E.P.O. solo in Station, passed |
| Mandatory Gilded | Reject a mixed-condition load, cancel after damaged cargo enters during the warning, protect the rejected item and pay clean cargo once. | R.E.P.O. solo, passed |
| Mandatory Weight Precision | Both range endpoints qualify, overload stays in loading, dropping below the range cancels, and a valid retry settles once. | R.E.P.O. solo, passed |
| Mandatory Value Precision | Both range endpoints qualify, overload stays in loading, dropping below the range cancels, and a valid retry settles once. | R.E.P.O. solo, passed with a separate feasible shipment available |
| Mandatory loot infeasibility | Fall back to the stock chute when the only feasible exact-value shipment disappears. | Observed in the first isolated Value Precision fixture |
| Rivals co-installation and legacy config | Find the shipped bridge, read a custom legacy mass setting and preserve stock Weighted settlement during a solo run. | R.E.P.O. solo in Museum with Rivals 0.1.38 installed, passed at 13.5 mass units |
| Ordinary co-op and shared Rivals missions | Unsupported types preserve stock multiplayer. Matching Rivals peers see the same Weighted lift and only the activating crew is paid. | Real two-client check pending. The co-installation run exercised solo gameplay. |

## Gameplay checks

Use a disposable solo run. Force one eligible type using the distribution settings in the [player README](package/README.md). For a bonus room, start in Station, Museum or Academy and use another generated layout if a compatible connection is unavailable.

1. Force Quantity at threshold three. Load an item with multiple colliders and two other valuables. Verify the total is three. Remove any item, then restore it and activate. Verify that each cargo item pays once.
2. Force each Precision variant in turn. Check underload, both displayed endpoints, overload, and damage or removal just before activation. Verify that the displayed range and activation agree.
3. Force Gilded. Mix qualifying and damaged loot, then remove the item named on the terminal. Damage a qualifying item during the countdown before the hatch opens. Check that rejection cancels the lift and leaves that item intact.
4. Force Compact, then load cargo that overhangs. Place a second valuable outside the reduced deck where the larger platform would reach. Only cargo within the new bounds should qualify.
5. Force Balanced. Start empty and stable. Add off-center weight in both axes. Observe a loose valuable moving on the tilted support. Remove the load, then test equal loads on opposing sides and test a player counterweight with that option enabled.
6. Set a short Expiring timer. Run once with an empty point and once with loose cargo on the deck. Keep away until the deadline in the empty case. The platform should be unavailable for the rest of both runs, with only the loaded run earning its actual cargo value.
7. In two compatible Rivals sessions, verify Weighted with both crews present, including threshold cancellation, simultaneous delivery, ownership and payout. Repeat with a mismatched client version and verify the shared optional room is skipped when compatibility requirements fail.

