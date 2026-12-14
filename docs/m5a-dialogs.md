# M5a desktop dialog inventory

**M5a-05 · Linux single-player and hotseat** · [Desktop results by case](m5a-progress.md#dialogs).
[Unassisted play and independent comparisons](testing/m5a-review-record.md) remain open.

Use this inventory with the [desktop layout](m5a-desktop.md), the
[command checklist](m5a-commands.md) and the [resource index](testing/m5a-dialog-index.md).
A command check establishes how the player gets somewhere. Each row here
defines what the player finds, what they can do and where play resumes.
Include automatic requests, nested choices, reports, scenes, notices and
error states. One row may cover several variants of the same interaction.
Test each listed variant. Shared controls may implement several rows.

## How to use this inventory

- Start with the [cleanroom contracts](algorithms/README.md) for MGE 5.4.0f
  patch 3. The visual requirements here are product decisions. The cited
  owners determine eligibility, values, disclosure, cancel behavior and
  gameplay effects. Resolve any uncertain behavior in the owning spec or
  through independent observation. Keep original material external under the
  [cleanroom boundary](architecture.md#1-cleanroom-and-compatibility-boundary).
- Apply the [shared presentation](m5a-desktop.md#shared-desktop-presentation)
  to every local screen. Keep the subject, information needed for the decision,
  highlighted selection and actions visible together. For confirmations,
  show the affected target and consequences before committing. For notices,
  follow [message and acknowledgement rules](m5a-desktop.md#live-effects-and-notices).
  Do not turn every text fragment into a separate modal.
- Where the table calls for a scene, illustration, graph, tree or assembled
  object, require it in the normal graphics profile. Pair it with readable
  values, keyboard access and accessible descriptions. A generic text prompt,
  stock placeholder, static screenshot or missing-media fallback cannot pass
  a graphical check. New art and responsive arrangements are welcome.
- Exercise each eligible action and meaningful refusal, cancellation and
  return. Restore the invoking map, list row, draft, pending choice or next
  turn as its owner requires. Revalidate stale subjects, preserve real
  deadlines, consume dismissal input once and conceal private content through
  handoff. Never add a Cancel action to a mandatory decision without support
  from its owner.
- Local rows apply to M5a. [Network screens](#network-screens) separate
  present-day restrictions from M6 execution. [Resource boundaries](#resource-boundaries)
  identify dormant, optional and uncertain entries. Record the disposition
  of every indexed variant, including those without a distinct window.

## Find a screen

- [Entry and setup](#entry-and-setup) · ST01–ST15
- [Local sessions and preferences](#local-sessions-and-preferences) · HS01–OP09
- [Map, orders and movement](#map-orders-and-movement) · MP01–MP18
- [City management, trade and turn events](#city-management-trade-and-turn-events) · CI01–TR03
- [Advisors, government and world reports](#advisors-government-and-world-reports) · AD01–WR08
- [Spaceship](#spaceship) · SP01–SP06
- [Diplomacy and missions](#diplomacy-and-missions) · DP01–ES08
- [Help, authored content and endings](#help-authored-content-and-endings) · HL01–EN05
- [Cheat, scenario and in-game editors](#cheat-scenario-and-in-game-editors) · ED01–ED23
- [Network screens](#network-screens) · NW01–NW07
- [Resource boundaries](#resource-boundaries) · XR01–XR05

## Entry and setup

Apply [the startup sequence](m5a-desktop.md#game-startup) and [F05](algorithms/F05-game-setup-and-starting-positions.md).
Check the actual order, remembered choices, Back, random options and a failed
start. Repeat the first turn with an equivalent seed after browsing help.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| ST01 | Launch, return to title · F05/P10 | Illustrated title, foreground menu, setup, load, scenario, multiplayer and exit paths. Keep graphics recovery accessible. | Skip the optional opening, start, back out and re-enter. Skipping consumes no menu choice. |
| ST02 | Select multiplayer · N01/N04 | Mode chooser differentiating local seats and supported connections. | Open hotseat and return to title. Check unavailable providers and defer actual peer setup to NW01. |
| ST03 | Choose a world · F05/W02 | Size presets and custom dimensions together with scale, allowed bounds and validation. | Set a rejected size, correct it and continue with the accepted dimensions. |
| ST04 | Customize a world · F05/W02 | Terrain illustrations for land mass, form, climate, temperature and age. Mark each current choice. | Change each parameter, revisit one, confirm and inspect the resulting setup. |
| ST05 | Start on a premade map · F05/F06 | Map picker, map summary and separate resource and start-location randomization choices. | Cancel the picker. Load a map with authored starts and compare kept and randomized choices. |
| ST06 | Game challenge · F05/N04 | Named difficulty, civilization count and barbarian levels. Show applicable limits per mode. | Exercise normal and multiplayer counts and random selection before returning to rules. |
| ST07 | Rules and exceptions · F05 | Standard and custom choices, advanced switches and accelerated-start parameters with selected values. | Toggle opponent selection, flat world, accelerated start and space race. Verify later screens honor the choices. |
| ST08 | Choose civilization · F05 | Gender, tribe, leader, editable names and custom forms, followed by illustrated city styles. | Edit and cancel names, confirm a style, go back and verify identity and graphics on entry. |
| ST09 | Pick rivals · F05 | One identified opponent slot and remaining eligible tribes per choice, including random where offered. | Choose several, revisit and verify each final slot. Reject conflicts without losing other choices. |
| ST10 | Scenario or package · S01/F06 | Selected world and content, illustrated briefing or fallback, scenario name, paradigm, dates and loaded notice. | Try present and absent briefings and both new and restored entry. Check S01 substitutions, cancellation and initial visibility. |
| ST11 | World ready · F05 | Player introduction, ruler and people, starting knowledge and situation in a framed illustrated view. | Dismiss to the proper first turn or private seat. Verify starting information and no duplicate initialization. |
| ST12 | Load game · F06 | File chooser, source and outcome. Distinguish wrong type, incompatible version, damage and missing content. | Try each error and cancel. Keep the old session usable. Load a valid save and restore its correct interaction. |
| ST13 | Save game · F06 | Format and destination, replacement question where applicable, success or actionable failure. | Cancel, reject an unsupported pending save, fail a write and complete a valid round trip. Restore caller focus. |
| ST14 | Graphics, audio or resource failure · P03/P10 | Affected resource, available fallback, retry or settings action. Keep supported authored warnings recognizable. | Remove a package, recover it, decline an optional effect and resume. Preserve required game choices. |
| ST15 | Scenario side selection · S01 §§4–7 | Seat, available sides, leader, city and military counts, disabled claimed sides and permitted name edits. | Select sides and set difficulty and advanced options where offered. Test retry, cancellation and correct first player in both modes. |

## Local sessions and preferences

Follow [N04](algorithms/N04-hotseat-and-player-handoff.md) and
[P05](algorithms/P05-input-and-command-dispatch.md). Check both local modes
where applicable. Exercise accepted and rejected changes.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| HS01 | Start hotseat · N04 §§2–3 | New, premade, customized or restored game, seat count, roster, player and tribe per seat. | Reject a non-hotseat save and an invalid roster. Complete two distinct seats and enter the right handoff. |
| HS02 | Set, change or verify password · N04 | Seat name and private masked fields, confirmation, mismatch and refusal feedback. | Try wrong, changed and valid credentials. Cancel without disclosing another seat's state. |
| HS03 | Pass control · N04 §§4–5 | Opaque handoff, incoming seat identification, turn and eligible authentication. Distinct AI-turn wait. | Complete two handoffs and an interrupted one. Check focus, sound and concealed map before revealing the new seat. |
| HS04 | Join during play · N04 §6 | Eligible civilizations, new player identity, no candidates, capacity and result. | Cancel, try full and no-AI cases, then join. Return to the authorized view and verify roster. |
| HS05 | Leave hotseat · N04 §7 | Seat-specific confirmation, retirement or takeover consequences and last-human outcome where applicable. | Test the inserted command separately from Quit and Retire. Cancel, confirm and observe the next seat or session exit. |
| OP01 | Game Options · P05/F06 | Grouped gameplay and turn switches with current values, including Always Wait. Follow F06 for saved versus live settings. | Change one, cancel and reopen. Apply and verify its effect at the next turn boundary. |
| OP02 | Graphic Options · P05/F06 | Grouped display, animation, movement pointer and follow preferences as supported. | Toggle, accept and test map feedback. Reopen to verify persistence for the correct player. |
| OP03 | City Report Options · P05/F06 | Notification categories, enabled states and any associated city-view choices. | Choose opposing settings and trigger both events. Preserve required replies and return to the originating city. |
| OP04 | Multiplayer Options · N01/N04 | Mode-specific options, current values, authority and negotiated versus local changes. | Change a permitted option, verify restricted cases and cancellation. Peer proposals use NW04. |
| OP05 | Game Profile · P05/N04 | Current rules, settings, player and civilization roster with permitted detail. | Inspect before and after a seat change. Close without changing control or exposing secrets. |
| OP06 | Turn timer · N01/N03/N04 | Current duration, presets, unlimited choice and bounded custom input. | Cancel or accept custom time as host, check another seat's restrictions and the actual deadline. |
| OP07 | Pick Music · P10 | Track list, selected track, playback state and controls, scenario choices and unavailable source feedback. | Select, stop, change and return. Check missing media, privacy and resumption after foreground playback. |
| OP08 | Find City · P05/W03 | Searchable list of known cities with distinguishing owner or location. | Resolve duplicate names, center or open where eligible, cancel and retry after losing knowledge. |
| OP09 | Menu or shared prompt · P04/P05 | Menu group and nested choices or a focused title, subject, text, controls, defaults and optional Help. Respect checkboxes, numeric edits and keyboard focus. | Check each menu, field, list, confirmation and dismissal in long or translated content. Preserve result identity and prevent click-through. |

## Map, orders and movement

Check [map gestures and turn flow](m5a-desktop.md#mouse-controls) with
[U04](algorithms/U04-unit-orders-and-activation.md) and [U05](algorithms/U05-transport-and-special-movement.md).
Commands with no dialog are included so every menu entry has a destination.
Keep them direct.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| MP01 | View menu, map and minimap · P01/P02 | Map, focus, viewports and active target. Distinguish temporary hidden terrain and ordinary modes. | Test each zoom, focus, grid, center and arrange action. Dismiss hidden terrain and verify restored detail and disclosure. |
| MP02 | Orders and end turn · F04/U04/W04 | Active unit, orders, waiting state, remaining movement and turn cue. | Exercise immediate orders without intervening prompts, verify activation and both explicit and automatic phase ends. |
| MP03 | Select from stack · U04 | Illustrated unit rows, orders, moves and differentiators. | Activate one of two similar units. Cancel, change the stack and try a stale selection. |
| MP04 | Goto City · U04 | Identified eligible destinations, current unit and show-all choice. | Toggle the filter, select and verify the actual order. Cancel to map without moving. |
| MP05 | Home City · U04/C05 | Unit, present and prospective support, or explanation of refusal. | Apply an eligible change, test alternate home handling and a caravan, then inspect both support lists. |
| MP06 | Disband · U01/U04 | Unit and location with confirmation and applicable consequences. | Decline then accept. Check the unit, credited production where applicable and next activation. |
| MP07 | Build or join city · C01 | Site, settler, editable proposed name or existing population, limits and rejection reason. | Cancel naming, found and inspect the city-picture notice, join, and test proximity, sea, population and city-count restrictions. |
| MP08 | Terrain job · W04 | Tile, proposed improvement or transformation and applicable missing prerequisite or existing work. | Exercise each command and a rejection. Verify progress or unchanged orders and return to the unit. |
| MP09 | Pillage · W04 | Target tile and available improvements with consequences. | Choose among multiple targets, cancel and retry. Check the resulting tile and activation. |
| MP10 | Transport and landfall · U05 | Ship, cargo identities and disembark or remain-aboard choices where applicable. | Try blocked and successful landfall, unload and port wakeup. Verify the active unit and cargo state. |
| MP11 | Paradrop · U05 | Target cursor, range and specific origin or destination refusal. | Cancel targeting. Try moved unit, invalid origin, ocean, occupied, distant and legal tiles. Check the landing. |
| MP12 | Airlift · U05 | Available airports, destination and interception warning with applicable ship, aircraft or capacity restrictions. | Cancel at both steps. Check no destination, accepted lift, interception and resulting city availability. |
| MP13 | Movement interruption · U02/U05 | Reason and affected unit or square for unavailable actions, terrain, ZOC, attack restrictions, exhaustion, fuel, ship loss or long move. | Exercise each refusal, stop and continue a long move and check the next focus after loss. |
| MP14 | Border encounter · U02/V04 | Intruder, territory, expulsion, attack, cancellation and resulting protest or withdrawal. | Choose each available response, try an illegal expulsion and verify position, diplomacy and focus. |
| MP15 | Hostile action · U06/V04 | Counterpart, current treaty, sneak attack or declaration prompt, Senate decision and exceptions. | Refuse or pursue an attack, provoke intervention and check combat and diplomatic steps including DP10. |
| MP16 | Battle, special attack and result · U06/U07 | Visible attacker and defender, weapons decision when applicable, defenses, combat modifiers, losses, promotion and ransom. | Check ordinary and stack results, interception and cancellation before a special attack. Restore surviving target or next unit. |
| MP17 | Village, landing or uprising · W06/U02 | Site and distinct outcome, prize or danger, barbarian warning and applicable ransom price. | Check each reward or empty result. Pay and refuse a ransom. Follow an authorized alert back to its location. |
| MP18 | Inspect foreign city · P01 §7/P06 | City identity, owner, disclosed demand and other allowed details in a compact popup, or authorized investigation view. | Compare unknown, visible with Trade, investigated and owned cities. Verify a blocked city click never activates a unit underneath. |

## City management, trade and turn events

Use the [city layout](m5a-desktop.md#city-management), [P06](algorithms/P06-city-interface.md),
[C06](algorithms/C06-city-production-and-purchasing.md) and [C07](algorithms/C07-trade-and-commodities.md).
Exercise the same child screens from the map, reports and city processing
where admitted. Verify the current city after every return.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| CI01 | Open city or change detail · P06 §§2–7 | Graphical radius, citizens, balances, growth, build, improvements, trade and support with switchable detail. | Run the worker exercise, specialist refusal, happiness and support views. Cycle, close and test mandatory Proceed. |
| CI02 | City View · P06 §9 | Separate illustrated panorama reflecting the selected city, buildings and wonders. | Compare two different cities. Pan and dismiss by keyboard and pointer, retaining the management view. |
| CI03 | Rename · C01/P06 | Current name, editable replacement and feedback on invalid input. | Cancel, accept, change cities and check the map and reports. |
| CI04 | Present and supported units · P06 §6 | Separate action menus with unit art, home, location, condition and eligible orders. | Inspect, center, activate, cancel and test a changed home or deleted unit. Check the originating city or map. |
| CI05 | Change Production · P06/C06 | Current item, illustrated candidates by type, cost, time, restrictions and help. | Compare unit, improvement, wonder and special products. Open help, return to selection and test a blocked choice. |
| CI06 | Switch production · C06 | Previous and proposed items, retained shields and actual switching penalty where due. | Cancel, switch within and across categories, then switch again and check stored shields. |
| CI07 | Advisor and automatic production · P06/A02 | Advisor modes, recommendation, name, art and explanation with applicable default or wonder text. | Review military and domestic advice and automation choices. Check actual production and future behavior on return. |
| CI08 | Buy · C06 | Item, purchase price, current funds and disorder or insufficient-funds explanation. | Decline, attempt unaffordable purchase, then buy once. Verify treasury and build progress. |
| CI09 | Sell · C06 | Selected improvement, price, eligibility and sale restrictions. | Cancel, sell, attempt a second sale and try the Palace. Check upkeep, treasury and ownership. |
| CI10 | Production completion · C06/P06 | City picture or preview, completed unit, building or wonder and next order. Identify obsolete, invalid and automatically upgraded builds. | Test automatic and prompted reselection, a settler that would empty a city, and a delayed notice. Resume the correct city pass. |
| CI11 | Supplies, growth and upkeep · C03–C05 | Named city, stores, starvation, lost population, support or forced sale, growth limits and affected item. | Review each variant, visit the city where permitted and verify consequences on return. |
| CI12 | Order and celebration · C04/V02 | City, mood change, cause or consequence and permitted remedy. | Trigger disorder, revolt, restoration and both celebration transitions. Open the city and return to the right turn. |
| CI13 | Wonder race and completion · C06/C08/P10 | Wonder and city, construction, change, near completion, expiry or world effect. Integrate the completion illustration or supported movie. | Start, change and lose a race. Check completed and expired wonders with movie, skip and fallback. Verify effects once. |
| CI14 | City capture or revolt · C09/V01/V03 | Identified sides, city, proceeds, affected wonders, allied reactions, partisans and eligible technology spoils. | Check both perspectives, recapture and a rival with several wonders. Choose captured knowledge when offered and resume capture. |
| CI15 | Capital threatened · C09/V01 | Relocation or escape question, price, destination and resulting government or civil war news. | Decline and accept with sufficient funds. Check palace ownership, schism, subsequent notices and control. |
| CI16 | Turn news · F04/V01/W05 | Pollution, disaster, warming, population milestone and civilization loss with appropriate location, scale and observer. | Verify warnings versus actual changes. Review consecutive notices and a target that no longer exists. |
| TR01 | Produce caravan or freight · C07 | Cargo chooser, home supplies, food, demand lookup, destination list and load confirmation. | Inspect a commodity, back out and choose another. Test empty supply, food and confirmed cargo. |
| TR02 | Caravan city entry · U02/C07 | Origin and destination, cargo, delivery, food transfer and wonder help when available. | Cancel and choose each permitted action in home and foreign cities. Check stack order, route, payout, shields and unit consumption. |
| TR03 | Commodity search · P07 §7/C07 | Commodity selection, labeled supply and demand city rows, nationality where known and empty result. | Choose a good and inspect cities, retry with no match and return to the correct report or cargo choice. |

## Advisors, government and world reports

Use the [P07 report definitions](algorithms/P07-advisors-reports-and-history.md#report-information-and-actions)
and [preparation rules](algorithms/P07-advisors-reports-and-history.md#report-preparation-independent-of-layout).
Apply each report's own disclosure policy, including global rankings. Repaint,
scroll and resize without repeating appraisal, city processing or scoring.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| AD01 | City Status · P07 §3 | Aligned city rows with food, production, trade and current build. | Open a city, change production and return to the updated row and scroll position. |
| AD02 | Defense Minister · P07 §6 | Unit art, abilities, combat and move values, active and production counts and permitted loss comparisons. | Inspect several types, compare two civilizations and verify totals after a loss. Return to the caller. |
| AD03 | Foreign Minister · P07 §10 | Rank, reputation, identifiable leaders, attitudes, relations, intelligence, Contact and Help or no eligible target. | Compare single-player and hotseat. Test the human-contact filter, AI, unavailable intelligence and blocked contact, including PEACENOBETRAY. Retain the selected counterpart. |
| AD04 | Embassy and intelligence · P07 §9 | Identified ruler, traits, government, treasury, research, known advances, treaties and cities as permitted. | Inspect a city, return, test missing intelligence and verify each appraisal occurs at its specified boundary. |
| AD05 | Attitude Advisor · P07 §3 | City rows with citizen faces, specialist roles, unrest and distinguishing city names. | Open a city in disorder, reassign a worker and return to its changed row. |
| AD06 | Trade Advisor · P07 §7 | Aligned city taxes and science, improvement counts, costs and totals, with Supply Search. | Reconcile totals, run TR03, return to the same report and dismiss. |
| AD07 | Science Advisor · P07 §8 | Advance grid with discovery and category cues, current research, beakers, cost, forecast and Research action. | Enter RS02 and return. Test no target, active research and a custom technology list. |
| AD08 | Casualties · P07 §13 | Dated visual timeline with participant identities, unit images and event location where recorded. | Scroll to an earlier event, locate an eligible loss, return and test an empty record. |
| AD09 | High Council · P09 §§2–6 | Distinct advisor portraits or supported clips assembled in one view, highlighted speaker, captions and opinion choices. | Try an invitation, manual visit, each speaker, chapter continuation, preview, replay and dismissal. Verify privacy and return with missing video. |
| AD10 | Throne Room · P09 §§7–11 | Illustrated room composed from the player's actual pieces and overlays. Distinguish viewing from an earned upgrade. | Inspect and exit. Select a highlighted eligible piece by pointer and keyboard in separate runs. Check one persisted upgrade and an interrupted choice. |
| GV01 | Tax Rate · P07 §18/V02 | Government, cap, three linked graphical rates with holds, percentages, income, costs and research forecast. | Lock each rate, change another, test forced limits, cancel and commit. Compare treasury preview and next report. |
| GV02 | Revolution · V02 §5/V03 §11 | Government, consequence, confirmation and separate newly available government invitation. | Cancel, start a revolution, exercise the discovery route and check delayed versus immediate next steps. |
| GV03 | Government selection · V02 | Eligible forms, explanatory help, current state and announcement of change or overthrow. | Test voluntary and forced transitions, return from help and resolve follow-up rate adjustment. |
| RS01 | Choose research · V03 §§4–5 | Available advances, recommendation and reasons, Help, Goal, future technology and no-target cases. | Choose through normal and forced paths, inspect help and return, verify the actual target and pending decision. |
| RS02 | Research goal · V03 §6 | Advance, unit or improvement selection, prerequisites and identified paths for research or theft. | Select a goal, follow a prerequisite, check unavailable and exhausted paths and return to the right chooser. |
| RS03 | Advance received · V03 §§9–12 | Illustrated advance, source, unlocks, obsolete items, government opportunity and specific new ability notices. | Check research, gifts and capture. Follow help and choose next research. Preserve each grant and its follow-up order. |
| WR01 | Wonders of the World · P07 §11 | Era headings and illustrated wonder rows with name, location and owner or destruction state. | Compare empty, occupied and destroyed entries. Close back to the map. |
| WR02 | Top Five Cities · P07 §4 | Ranked city illustrations, owner, size, citizen moods and wonder symbols. | Test tied scores and fewer than five cities. Verify identities, rank and return without changing city state. |
| WR03 | Civilization Score · P07 §15/V08 | Aligned component values, deductions, pending and earned points, total and special scenario or cheat status. | Compare a live game and locked score. Check ordinary dismissal versus the Fame and History sequence. |
| WR04 | Demographics · P07 §12 | Thirteen labeled metrics, values and units with ranks and permitted rival information. | Check ties, hidden information and no cities. Return with the correct observer and unchanged prepared values. |
| WR05 | Historian · F04/P07 §5 | Historian, topic and ranked civilization entries with applicable disclosure. | Trigger the periodic report. Verify each topic with prepared cases, dismiss and resume the interrupted turn. |
| WR06 | Power history · P07 §14 | Time-series graph with recognizable civilization colors, labels, dates and legend. | Compare curves to saved samples, including a lost civilization. Continue in the owning score or ending sequence. |
| WR07 | Fame and rating · P07 §16/V08 | Ranked title ladder with ruler, rating and achieved position emphasized. | Check different titles and a boundary rank. Continue to the next scheduled report. |
| WR08 | Hall of Fame · P07 §17/V08 | Ranked records, ruler, title, civilization, date, population or objectives, score, difficulty, flags, rating and highlighted result. | Compare Close-only and Reset-enabled visits on disposable records. Check insertion, reset and reinsertion in the V08 caller before returning. |

## Spaceship

**Require a graphical ship during ordinary play.** See [V07 §§2–8](algorithms/V07-spaceship.md#7-reports-and-graphical-launch-boundary),
[P07 §19](algorithms/P07-advisors-reports-and-history.md#19-spaceship-presentation)
and [P10 launch playback](algorithms/P10-audio-video-and-animation.md#spaceship-launch).
At `fbbb42f8` the [local command](../src/OpenCiv2.Session/LocalGameplaySession.Civilizations.cs)
supplies no graphical window to [ship selection](../src/OpenCiv2.Session/SpaceshipPresentationOperation.cs).
The [M5 launch checks](m5-desktop.md#native-spaceship-report-to-launch-flow)
remain valuable for text and continuation. Require new graphical evidence.

Put the ruler and civilization above a large assembled ship against space.
Group six part counts and performance figures down the left, keep the hull and
attached parts legible to the right, emphasize success and put Exit and any
eligible Launch action below. Use permitted assets or original component art.
Show the effect of each installed part, including the difference between
installed and supported components. Use [P07's assembly records](algorithms/P07-advisors-reports-and-history.md#appendix-c-spaceship-artwork-records)
as a reference for relationships. No fixed pixel coordinates, star animation,
typewriter timing or original resource library are required.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| SP01 | World → Spaceships or F12 · P05/V07 §7 | Civilizations with existing ships in V07 order, identified owner and explicit no-ships state. | Test disabled space race, none, single and multiple ships including a rival. Cancel to the caller or select the intended ship. |
| SP02 | Build or add a part · C06/V07 §§4–5 | Structural part progress and counts, component choice between propulsion and fuel, and module choice among habitation, life support and solar energy. | Try each subtype, full capacity and reselection. Compare before and after from city processing. Check first ship and no further parts. |
| SP03 | Inspect current or rival ship · P07 §19 | Assembled ship, raw counts, capacity warning, population, support, energy, mass, structural completeness and qualifier, flight time and success. Show readiness or flight status. | Compare incomplete, ready, over-capacity, rival and in-flight saves. Vary all six parts individually and compare to V07. Exit without launching. |
| SP04 | Launch and return · V07 §§6–7/P10 | Local ready ship's Launch control, distinct launch-request state, private launch presentation or fallback and updated in-flight display. | Check local readiness, rival denial, skip, interruption, no movie and re-entry. Test automatic launch separately. Verify one launch and the saved arrival after settled reload. |
| SP05 | Graphical initialization fails · V07 §7 | Readable status report, raw counts, over-limit warning, fuel and Fusion data, flight and success or arrival status. Include confirmation on the eligible text route. | Force a real initialization failure, decline and accept confirmation separately. Check arrival-year equality. Already-open suppression must not spawn a second dialog. |
| SP06 | Arrival, recall or loss · V07 §8/F04 | Owner, event, relevant year, surviving ship state and any scheduled outcome. | Check first arrival, return and destruction. Reopen the chooser and verify race state and transition to EN03 where applicable. |

## Diplomacy and missions

Use [V04](algorithms/V04-diplomacy-and-treaties.md),
[V05](algorithms/V05-diplomatic-negotiation.md) and [V06](algorithms/V06-espionage-and-bribery.md).
Keep the counterpart, relationship, proposal and reply options together.
Test each side's knowledge separately. Verify consumed movement, transfers,
treaty changes, unit survival and follow-up decisions at the owning boundary.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| DP01 | Emissary and audience · V05 §§2,6 | Recognizable ruler or herald panel, nation, attitude, greeting, demands, eligible science detail and reply area. Caption supported media. | Try accepting, refusing and compulsory audiences, including first contact, nuclear status and a media failure. Resume the proper caller. |
| DP02 | Diplomatic conversation · V05 §§5–6 | Persistent identities, current statement, proposal categories, available responses, patience and farewell. | Move between proposals, back out where allowed, exhaust patience and end. Verify whose turn resumes. |
| DP03 | Technology exchange or sale · V05 §3 | Offered and requested advances, price, refusal reason or counteroffer with links to knowledge. | Compare no eligible exchange, gift, sale, acceptance and refusal. Inspect help and return before agreeing. |
| DP04 | Tribute, threats and restitution · V05 §6 | Demanded technology, money or other terms, consequences and response choices. | Pay, substitute a permitted offer or refuse. Check escalation, actual transfer and resulting conversation. |
| DP05 | Treaty and alliance · V04/V05 | Standing agreement, requested change, added conditions, scenario or Senate restrictions and response. | Try peace, ceasefire and alliance, cancel an agreement, reject a condition and check both sides. |
| DP06 | Gifts and requests for aid · V05 §§4–5 | Type chooser, available advances, money, maps or units and requested or offered amount with giver and recipient. | Give and request aid. Test invalid, rejected and accepted replies. Return to negotiation with correct holdings. |
| DP07 | Favor and third-party war · V05 §4 | Known candidate civilizations, target, conditions, price and acceptance or refusal. | Back out of a target, negotiate a price, test existing alliances and check resulting declarations. |
| DP08 | Alliance called or violated · V04/V05 | Attacker, ally, help request, proposed intervention, consequences and response. | Assist or refuse, inspect subsequent alliance and war notices, and resume the interrupted turn. |
| DP09 | Withdraw troops or resolve intrusion · V04/V05 | Affected territory or city, intruders, demand, terms and result. | Request withdrawal, refuse or comply. Verify locations and each side's subsequent notice. |
| DP10 | Diplomatic news · V04/U06 | Named parties and distinct peace, alliance, war, ambassador and expiry messages. | Check each eligible observer and return from multiple announcements to the right decision. |
| ES01 | City mission · V06 §§3–4 | Agent, city and valid mission choices. Show embassy result or investigated city with restricted controls. | Cancel, open an embassy and investigate. Check fallback, disclosure and correct return to agent or map. |
| ES02 | Technology theft · V06 §5 | Available targets, random versus specific choice, risk and no-technology result. | Try a selected target, cancel and check both success and failure against delivered knowledge. |
| ES03 | Sabotage or poison · V06 §6 | Identified city, production or eligible improvement targets and alternative mission outcomes. | Exercise allowed targeted and untargeted choices, refusal and water-supply result. Check only the affected city. |
| ES04 | Plant device · V06 §7 | Eligible mission, treaty warning, refusal and disclosed outcome. | Test cancellation and each resolved outcome, then verify incident and observer notices. |
| ES05 | Incite revolt · V06 §8 | Target government, quoted cost, treasury, eligible terms or immunity. | Decline, try insufficient funds and accept an eligible quote. Follow through CI14 and reconcile funds. |
| ES06 | Unit mission · V06 §9 | Identified unit, bribe or sabotage action, cost, resistance and transfer result. | Try two different targets. Decline, try an immune target and accept. Check unit identity and ownership. |
| ES07 | Agent result · V06 §2 | Capture, escape, veteran outcome, interception or loss with permitted location and agent identity. | Review attacker and defender reports and resume with any surviving agent in its actual city. |
| ES08 | Incident and scandal · V06 §11 | Identified participants, alleged action, applicable treaty or pretext, available responses and diplomatic outcome. | Resolve leniency and hostile paths including allied and Senate cases. Verify continuation after each. |

## Help, authored content and endings

Use [P08](algorithms/P08-civilopedia-and-technology-tree.md),
[P10](algorithms/P10-audio-video-and-animation.md#17-ending-presentations)
and [V08](algorithms/V08-scoring-victory-and-retirement.md). Check authored
substitutions and fallback, skip and replay where supported. Replaying media
must never repeat a grant, launch, score or retirement.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| HL01 | Civilopedia and contextual help · P04/P08 | Category index, scrollable entries, illustration, facts, description and links with visible current selection. | Check every category, duplicate names, unavailable description and Back. Restore the exact pending caller and selection. |
| HL02 | Advances and technology tree · P08 §§12–13 | Graphical prerequisite and successor relationships around a selected advance, facts, effects and eligible unlocks. | Follow both directions, select an unlock and return. Verify links with a custom tree and omitted advances. |
| HL03 | Improvements and wonders · P08 §11 | Distinct illustrated lists and detail pages with cost, upkeep, prerequisites, effects and obsolescence where relevant. | Exercise both categories, authored facts and links from city production. Return to the same build option. |
| HL04 | Units · P08 §11 | Unit sprite, rules, costs, movement, strength, requirements and abilities. | Inspect a replacement unit, follow its technology link and return to the selected unit. |
| HL05 | Governments · P08 | Named systems, characteristics and authored descriptions. | Compare two governments, follow a link and return to the original chooser or category. |
| HL06 | Terrain and resources · P08 §10 | Tile images with yields, specials, improvements and transformations grouped for comparison. | Enter from a double click and the index. Check resource identity, terrain rules and return to map. |
| HL07 | Concepts · P08 | Navigable topic list, formatted explanations and links. | Inspect two topics with identical names and return from a long entry without losing position. |
| HL08 | Tutorial and contextual hints · P04/P05/F04 | Subject and image, clear guidance, dismissal and relevant help actions. | Test first move, city, research, unit, government, work, trade and disorder triggers. Check suppression, repeat gates and return to the task. |
| HL09 | Event message or scenario choice · S01/S02 | Authored title, text, substitutions, selected illustration or media and applicable responses. | Trigger multiline, localized and consecutive events, verify recipients and resume once. Test a pending native scripted choice separately. |
| HL10 | About and credits · P05/P10 §16 | Edition choice where applicable, framed credits, readable scrolling and exit. | Exercise each supported credit source and return to the invoking title or game where available. |
| EN01 | Retire or reach the end year · V08 §§5–7 | Explicit retirement confirmation, scheduled warning or forced retirement and applicable rule consequences. | Cancel voluntary retirement, accept and test scheduled retirement. Check resulting score and continuation. |
| EN02 | Quit or close · V08/N04 | Correct player and session consequence, confirmation and any permitted save route. | Cancel back to the current game, then confirm. Compare hotseat exit and application close. Do not award retirement twice. |
| EN03 | Space victory or rival arrival · V08/P10 | Illustrated arrival sequence or supported movie with launch date, people, arrival year, ruler and distinct rival captions. | Exercise both outcomes and the no-video prompt. Verify signed selectors, substitution variants and next report. |
| EN04 | Defeat or conquest · V08/P10 | Defeat captions and ruler or a visual sequence of conquered peoples, names, portraits and dates where available. | Check both endings, early skip and missing media. Continue to the required reports without duplicate results. |
| EN05 | Scenario conclusion and continued play · S01/V08 | Warning, objectives and result, locked score and eligible continuation choice. | Check win, loss, expiry and Keep Playing. Verify the resulting session or exit and WR03–WR08 sequence as applicable. |

## Cheat, scenario and in-game editors

Use [S03](algorithms/S03-world-and-scenario-editors.md) and
[S04](algorithms/S04-rules-and-asset-editors.md). Exercise on disposable worlds
and copies of content. Check each entry, nested picker, preview, validation,
cancel or close, publication and failure path against its owner. Keep immediate
edits distinct from drafts. Reopen saved content. Preserve the familiar grouping
of fields and previews without requiring native property sheets.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| ED01 | Toggle Cheat · S03 §2 | First-use warning, consequences, protected game and password restrictions. | Decline, enable and disable. Test protected hotseat refusal and remembered status. |
| ED02 | Create Unit · S03 §4 | Owner, unit type and art, veteran, obsolete and prerequisite options, placement feedback. | Change filters, cancel and place a unit. Test the unit limit in the editor and normal city production. |
| ED03 | Reveal Map and human assignment · S03 §3 | Distinct civilization selectors with normal, all or no-human choices where permitted. | Compare reveal with changing control and the separate letter shortcut. Return to the correct observer. |
| ED04 | Year, funds and civilization edits · S03 §3 | Current turn or treasury with editable value, or identified civilization selector for elimination and government changes. | Check limits, recomputed date, government choice and elimination. Verify the intended civilization after each action. |
| ED05 | Research and technology edits · S03 §3 | Civilization chooser, completion route, technology status list, individual and all-item controls. | Check normal completion separately from give or take. Verify grants, loss and availability on return. |
| ED06 | Change Terrain or Destroy Units · S03 §§3–4 | Current square, terrain picker and repeated placement feedback. Preserve direct stack deletion where specified. | Test retained versus reset selection and both deletion routes on empty and occupied tiles. Check refocus. |
| ED07 | Edit Unit · S03 §5 | Selected unit, hit points, home-city selection and applicable state fields. | Choose from a stack, change home and health, cancel a child and verify the correct unit. |
| ED08 | Edit City · S03 §5 | Identified city with size, shields, improvements and copy-source list where applicable. | Edit, select a source among duplicates and inspect the refreshed city. Check disappearance during editing. |
| ED09 | Edit King · S03 §6 | Ruler, name, counterpart, treaty, last contact, attitude, reputation and research fields grouped by subject. | Edit one relationship, switch subjects, verify direction and retained values. Return to the correct ruler. |
| ED10 | Scenario parameters · S01/S03 §7 | Rules and toggles, victory and objective fields, paradigm, calendar increment, start, duration and name. | Edit each child, cancel one, verify date and objective display on subsequent scenario load. |
| ED11 | Scenario mode and save · S03 §7 | Mode state, folder and filename chooser, existing-directory or replacement warning, success and error. | Toggle, cancel folder creation, handle a bad name and save a valid scenario. Verify the selected destination. |
| ED12 | Advances editor · S04 §3 | Rule list, name, prerequisites, era, flags and dependencies next to the current entry. | Edit, follow help and verify references after reloading. |
| ED13 | Cities editor · S04 | City graphics grouped by style, size and applicable icon choices with previews. | Change one slot, inspect other styles and round-trip the selected art. |
| ED14 | Effects editor · S04 §7 | Named cosmic rules, descriptions, current values and allowed ranges. | Check a boundary and an invalid value, return from help and verify the selected rule. |
| ED15 | Improvements editor · S04 §4 | Building and wonder list, cost, upkeep, dependency, expiration and icon selection. | Change a building and a wonder. Inspect icon assignments, validate and reopen. |
| ED16 | Terrain editor · S04 §6 | Tile art, resource variants, yields, movement, work and transformation fields alongside terrain and overlay choices. | Review base, special, river, coast, forest, hill, mountain and variant art with help. Verify resulting tile rules. |
| ED17 | Tribes editor · S04 §7 | People and leaders, titles, cities, government and commodity name lists with related graphics. | Rename a tribe and dependent names, inspect duplicates and verify city-list binding after reload. |
| ED18 | Units editor · S04 §5 | Unit art, attributes, abilities, role, technology links and sound selector. | Edit flags and rename a unit. Check linked events, image and assigned sound. |
| ED19 | Events editor · S03 §§8–12 | Event list, selected trigger and ordered actions, add, edit, delete, help, storage use and file diagnostics. | Exercise each supported trigger and action through ED20–21. Cancel deletion, reject overflow and reload edited events. |
| ED20 | Trigger details · S03 §§9–10 | Condition-specific tribe, unit, speaker, city, time, chance and technology selectors plus matching help. | Exercise each picker, missing city, wildcard, invalid number and cancellation where applicable. Reopen the correct event. |
| ED21 | Action details · S03 §11 | Parameter fields, target pickers, map point and rectangle selection, creation, amount, sound, track and multiline text editors. | Exercise every supported variant and its help. Preview where supported, cancel a map pick and check action order. |
| ED22 | Shared graphics and sound tools · S04 §§9–12 | Sheet and slot browser, enlarged pixel grid, palette, markers, tools, preview, import, save and sound selection. | Draw and undo, import one and all, change a sound, cancel and test failed output. Verify affected slots only. |
| ED23 | Contextual cheat actions and warnings · S03/P05 | Preview selectors for wonder movie and council, throne upgrade, production completion, range or resource warnings. | Try modified routes to council, wonder, defeat, conquest and both arrival previews. Check throne upgrade, free completion and city disband shortcuts and the return to play. |

## Network screens

Positive peer cases belong to **M6** under
[N01](algorithms/N01-multiplayer-session-and-lobby.md), N02–N05, V05 and
[P07 §§21–24](algorithms/P07-advisors-reports-and-history.md#21-chat-visibility-messages-and-history).
In M5a verify local availability and denial for each route, including Chat.
Shared controls in HS and OP still need working local paths.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| NW01 | Network entry and discovery · N01 §§2–5 | Host or join, game type, connection, address, player and game names, available sessions and status. | Check supported discovery, direct address, refresh, invalid input and cancellation back to setup. |
| NW02 | Lobby, connection and joining · N01 §§6–10 | Players and claims, password and civilization choice, current stage, game transfer, rejection, version or content mismatch. | Host and join, try conflicting claims and a running game. Test cancel, timeout, failure and handoff to play. |
| NW03 | Waiting and turn transition · N02/N03 | Turn owner, production, human or AI progress, time remaining and simultaneous-turn instructions. | Exercise expiry during a decision, pending requests and resumption without stale input. |
| NW04 | Timer and rules proposals · N01/N03 | Proposer, proposed value, affected players, vote, restrictions and final result. | Accept and reject from different seats. Verify agreed rules and deadline on both sides. |
| NW05 | Chat and interception · P07/V06 | Recipient and visibility controls, participants, history, entry and allowed intercept notices. | Send private and public messages in a test session. Test no contact, expiry, concealed content and return to map. |
| NW06 | Human audience and parley · P07/V05 | Counterpart, request, wait, offer columns, maps, gold, treaties, technology, cities and units with permission prompts. | Exercise busy, cancel, decline, accept and counteroffer. Check disclosure requests, transfers, withdrawal and return on both peers. |
| NW07 | Leave, loss and host transfer · N01 §§11–13 | Identified affected player, wait, disconnect, host change, recovery or exit result. | Check client loss, reassignment, reconnection and orderly quit with the correct remaining players. |

## Resource boundaries

Track these separately from local gameplay. A resource name alone does
not establish a reachable dialog. Establish the caller and applicable version
before claiming support or excluding a newly observed path.

| Case | Entry and owner | Layout and content | Actions, return and acceptance check |
| --- | --- | --- | --- |
| XR01 | Dormant e-mail branches · N04 §9 | Recorded setup, address and save notices. The target's ordinary menu does not select this mode. | Verify no unsupported playable path is advertised. Retain F06 format obligations. |
| XR02 | Optional providers and legacy host errors · X01/N01/P10 | Provider, daemon, physical media and memory diagnostics when applicable. | Document reachability, check supported failure recovery and keep unsupported providers unavailable. |
| XR03 | Companion map editor candidates · P05/F05 | Unsaved map, world analysis, start placement, seed, warnings and map output resources. | Review the caller before exclusion. Test any shared in-game picker or warning under ST03–05 or ED11. Separate executable work stays outside M5a. |
| XR04 | Unconfirmed diagnostics or placeholders · P04 | Development counters, data entry, debugging and reserved ending text without established normal entry. | Trace any live consumer and promote it to a specific case before closure. Never use placeholder text as an ending. |
| XR05 | Tutorial boundary · P04 | End marker in the indexed tutorial file. | Verify the marker does not create a tutorial topic. |

## Evidence and closure

1. Start the inventory with the baseline. Expand each ID into cases for its
   actual callers, modes, branches and [resource variants](testing/m5a-dialog-index.md).
   Cross-check both ways against P04–P10, the gameplay and editor owners,
   classic input sections, bundled content and live desktop entry points.
   Include custom actors, names, rules, scenarios and nested Help. Add any
   newly discovered screen or path even if no menu or text identifier exists.
2. Record the ID and variant, owner section, triggering save or steps, build,
   profile, mode, viewer and expected result. Enter through normal controls
   or an actual game event. Verify visible information, layout, enabled
   actions, input, returned focus, resulting state and accepted effect count.
   Link the regression test, observed result, capture and any independent
   reference with its provenance. A test fixture can prepare the starting
   state. It cannot stand in for opening the screen.
3. Apply the [review sizes](m5a-desktop.md#review-matrix) to every distinct
   layout. Capture the real screen at both sizes. Include the longest,
   empty, unavailable and private states that affect layout. Variants sharing
   the same layout may reference the same visual evidence with separate
   content and behavior checks. Test mouse and keyboard. Repeat relevant
   paths in hotseat with handoff and after supported save restoration.
4. Report each case as open, passed, failed, M6 peer case or outside the
   applicable profile with supporting evidence. Record the failing build,
   fix and retest. A name without a verified caller needs a documented
   disposition. A working command, an inventory count or an old M5 result
   alone cannot qualify a screen. Missing local behavior, unreviewed
   variants and unexplained exclusions keep M5a open.
