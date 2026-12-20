# M5a — Desktop layout and playability

**Linux desktop · single-player and hotseat · M5a-07 remains open independently of M6**

See the [desktop checks](m5a-progress.md) and [open play review](testing/m5a-review-record.md).

From an illustrated title screen, a player should be able to start a world,
choose a civilization and reach the first turn without configuring paths.
In a city, they should be able to see where citizens work, understand
a food shortage, move a worker and judge the effect on production in one view.
On returning to the map they should immediately see whose turn it is, which
unit can act and what to do next.

[M5](m5-acceptance.md) qualified the underlying features. Its
[bundled play review](m5-desktop.md#bundled-desktop-play-review) records the
scrolling sidebar. At `fbbb42f8`, [CityManagementView](../src/OpenCiv2.App/CityManagementView.cs)
presents coordinates and yields as buttons and splits Workers, Production and
Information across tabs. Those arrangements fail this milestone even when every
individual command works.

## What must match

Use the classic desktop game's **grouping, relative placement, visible content
and direct manipulation** for the screens below. Players familiar with the game
should find the same information together and see the consequences of a choice
where they made it. Preserve useful modern aids such as search, accessible text,
scaling and keyboard navigation. Match the [mouse controls](#mouse-controls)
and [desktop key bindings](m5a-commands.md). Exact dimensions, palettes, fonts,
decoration, window mechanics, gesture timing and pixel comparisons with the
original remain optional.

These are desktop product requirements, like [P02's map feature set](algorithms/P02-map-rendering-and-minimap.md#minimum-map-visual-feature-set).
They narrow the general presentation freedom in P01–P10 for the named screens.
[X01](algorithms/X01-classic-compatibility-contract.md#presentation-and-semantic-interaction-policy)
still governs compatibility. Keep original UI procedures as reference, including
all drawing-time side effects superseded by explicit preparation. Preserve the
[cleanroom boundary](architecture.md#1-cleanroom-and-compatibility-boundary).

## Delivery order

Track each row in the [review ledger](m5a-progress.md). Record the build, evidence and remaining defects against the
row as it lands. Start the [command](m5a-commands.md) and [dialog](m5a-dialogs.md)
inventories with the baseline. Wire menus and keys as each destination lands.
The startup and city work can proceed together. Review both before extending
their common design to the remaining dialogs.

| ID | Deliverable | Acceptance |
| --- | --- | --- |
| M5a-01 | Illustrated title, setup and first turn | Capture the current launcher, city, map and a choice dialog as baselines. Compare the main regions with classic references. Deliver [game startup](#game-startup) and graphics setup. Pass the [startup exercise](#startup-exercise). |
| M5a-02 | Graphical city and worker assignment | Ship the [city layout](#city-management) with live terrain, citizens, outputs and production visible together. Pass the [worker exercise](#worker-exercise) through the real desktop session. |
| M5a-03 | Complete city management | Finish the lower panels, production, unit and improvement dialogs, city cycling and return to play. Pass the city cases below in both local modes. |
| M5a-04 | Map, status and orders | Simplify the [turn screen](#turn-screen). Verify [mouse controls](#mouse-controls), [turn progression](#turn-progression) and [live effects and notices](#live-effects-and-notices) from map to city to next turn. |
| M5a-05 | Complete dialog and report coverage | Apply the [shared theme](#shared-desktop-presentation) and close the [dialog inventory](m5a-dialogs.md) across all delivery rows. Require the graphical [spaceship](m5a-dialogs.md#spaceship) and other specialized views. Test automatic and nested choices with stock and custom content. |
| M5a-06 | Complete menus and hotkeys | Separate [command availability](m5a-commands.md#command-availability) from buttons before removing them in M5a-04. Wire every [menu item, mnemonic and shortcut](m5a-commands.md) to its intended dialog or behavior. Reconcile all routes with real desktop input and outcome checks. |
| M5a-07 | Desktop play review | Pass the [acceptance checks](#acceptance-checks) and [hands-on play review](testing/m5a-playability.md). Fix blocking defects and rerun affected cases before closing M5a. |

## Shared desktop presentation

Use one classic-inspired theme from the title through normal play, city
management, choices and reports. Carry the illustrated or textured backgrounds,
beveled frames, heading type, button styles, icons, scrollbars and selection
highlights across screens. Keep dense figures on quiet, high-contrast panels.
Use the same symbols for citizens and resources wherever they recur. Check
ordinary prompts and long lists for unstyled toolkit controls. Preserve
native file pickers, platform conventions and accessible control behavior.

- Use the [supported graphics and fonts](BUILDING.md#avalonia-desktop). Make the
  active graphics mode obvious. Provide a visible way to select and remember
  valid local packages on first use and to repair moved or invalid paths. Keep
  explicit launch options usable. Distinguish these packages from a classic
  data folder. Label limited preview graphics wherever they could be mistaken
  for the finished game. Qualify normal play with the full graphics loaded.
- Use compact framed groups, clear captions, aligned figures, recognizable unit,
  building, terrain, citizen and resource imagery, and consistent selected,
  disabled and focused states. Give stocks, costs and progress a visual scale
  with readable numbers. Pair symbols and color with labels or accessible
  equivalents. Reuse [map and interface art](content/map-assets.md) and
  honor authored names and graphics under F03/P03/P04 precedence.
- Keep the decision, its subject and its primary actions together. Reserve
  scrolling for long lists and prose. Move diagnostics, automation controls and
  infrequent configuration out of the main play area while keeping them
  reachable. Keep prompts in front of their owner, restore focus on dismissal
  and prevent input from reaching the map behind them.
- Share command implementations across pointer, keyboard and accessibility
  actions. Preserve [input-specific gates and outcomes](m5a-commands.md#context-and-precedence).
  Provide focus indicators, accessible names and values for drawn regions,
  keyboard traversal and an explicit way back. Explain blocked actions within
  the observer's knowledge.

## Game startup

At `fbbb42f8`, [NewGameView](../src/OpenCiv2.App/NewGameView.cs) opens with
folder paths, a seed and checkboxes. Give ordinary desktop launch a title
screen of its own. Carry the artwork, framing, typography and selection cues
through the setup questions and into the introduction.

### Title and main menu

![Title menu concept with a framed list of game choices over a sunset between two cities](m5a-title.svg)

*Original design sketch for M5a. The arrangement and visual emphasis are the
target. The illustration, wording and colors are examples. Evaluate the
running desktop and any original-game observations separately.*

- Fill the window with an illustrated historical panorama. Keep a prominent
  game title above a compact central menu. Leave enough of the scene visible
  on either side to frame the choices. Use a restrained ornamental border,
  a readable display face, strong contrast and a visible focus marker. Keep
  the menu legible over every part of the background as the window resizes.
- Offer Start a New Game, Customize World, Premade World, Play a Scenario,
  Load a Saved Game and Hotseat as visible rows. Highlight the ordinary new
  game on first entry. Accept a single click or a keyboard selection. Keep
  the whole menu visible at 800×600. Put Settings, Tools and Quit below it.
  Preserve Return to Game when setup was opened from a running game.
- Start a New Game with bundled content goes straight to world size.
  Keep optional rules, seed, content and graphics paths in settings. Offer the scenario package editor
  in Tools. Ask for a required file or missing content at the relevant choice.
  Keep graphics recovery reachable from the title even without the atlas.
  The title art and menu must work on a clean installation.
- The [stock media](content/free-media.md#validation-and-missing-content) omit
  the opening movie. Show the illustrated title immediately in that case.
  Honor P10 preferences and supported media. If an intro plays, allow immediate
  skip by key or click, consume that input once and stop its audio on exit.
  Keep direct game, save and replay launches on their requested paths.

### Setup and entry

Keep one focused question or related group in the foreground. Show short
option sets together with the current selection marked. Use a list for longer
sets. Anchor the heading, relevant art, choices and available Continue, Back
or Cancel actions in the same frame. Keep the selected row and actions visible
when descriptions scroll.

| Stage | What the player sees and does |
| --- | --- |
| World | Compare sizes by name and nominal tile count. For a custom world, illustrate land mass, land form, climate, temperature and age as each choice arises. Use representative terrain vignettes, independent of generation and gameplay RNG. Show invalid size feedback beside the fields. |
| Challenge and rules | Compare difficulty levels, opponent counts and barbarian activity. Keep remembered choices and Random distinct. Group the advanced rules and show the applicable starting years when offered. |
| Civilization | Pair the selected civilization with its leader and a portrait or emblem. Make leader, custom names and titles easy to review. Show the four city styles side by side using the active city art. Preserve opponent selection where enabled. |
| Load and scenarios | Present the selected file and permitted summary before entry. Distinguish saves, premade maps, classic scenarios and native packages. Frame the [S01 briefing](algorithms/S01-scenario-loading-and-parameters.md#common-briefing-after-a-successful-load) with authored text, dates and permitted illustration. Show the active unit only when S01 allows it. Preserve the generic fallback and cancellation path. |
| Hotseat | Show mode, seat roster and current setup step. Separate public choices from private credentials. Conceal the outgoing seat before prompting the incoming player. |
| Transition to play | Keep the scene visible while preparing a world or reading a save. Describe the work actually underway and offer cancellation where supported. Give the F05 introduction a distinct illustrated panel with the chosen leader, civilization and starting knowledge. Enter the correct turn, private handoff or restored decision. |

Follow [F05 entry](algorithms/F05-game-setup-and-starting-positions.md#2-from-the-main-menu-to-a-new-world)
and [wizard choices](algorithms/F05-game-setup-and-starting-positions.md#4-player-tribe-and-opponent-choices)
through the existing setup requests and replies. Preserve accepted preferences,
choice identities, cancel destinations and random draws. Browsing the menu,
changing focus and previewing art never start a world or consume a choice.
F06 restores saves with their own state. A failed or cancelled replacement
leaves the prior session recoverable.

## City management

Use [P06](algorithms/P06-city-interface.md#desktop-city-overview) and its
[Appendix D](algorithms/P06-city-interface.md#appendix-d-original-presentation-reference)
for the content and spatial relationships. This sketch shows the default
arrangement. The broad left area is for people, land and output. The right
column keeps growth and the current build visible while assigning labor.

```text
+-----------------------------------------------------------------------+
| City name, owner, size and condition               Previous    Next   |
+-----------------------------------------------+-----------------------+
| Citizen faces by mood and specialist role     | Food storage          |
+----------------------+------------------------+ stock / capacity      |
|                      | Food    eaten  surplus | growth or shortage    |
|   Local terrain      | Shields support waste  +-----------------------+
|   city and workers   |         net production | Current build + art   |
|   yields on tiles    | Trade   corruption     | shields / cost, turns |
|                      | Tax   luxury   science | Buy       Change      |
+----------------------+------------------------+                       |
| Supported units      | Present units          | Automation and advice |
| and support costs    | Pollution and trade    +-----------------------+
+----------------------+ routes, supply, demand | Info   Map   Happiness|
| Improvements, upkeep |                        | Rename     City View  |
| and wonders          | or Map / Happiness     | Close or Proceed      |
+----------------------+------------------------+-----------------------+
```

At the default window size the overview opens fully composed. The player can
read citizen moods, the work map, resource balances, stocks and the current
build together without scrolling or switching tabs. The lower panels show
their headings and first entries or a meaningful empty state. Long rosters
scroll within their own panels. At minimum size keep the map, citizens, net
balances, growth, build progress and primary actions together. Compact the
secondary detail first.

### Work map

1. Render the actual surrounding land and water in the world map's diamond
   orientation, centered on the selected city. Use the same terrain, coast,
   river, resource, improvement and permitted city/unit imagery as the main
   map at a readable scale. Clip the work area to the W01 radius. Show edge
   gaps and unknown terrain correctly. A coordinate list, scenic illustration
   or overview of the empire cannot substitute for the work map.
2. Distinguish the city center, worked tiles, available idle tiles and blocked
   tiles. Overlay food, shield and trade symbols for worked tiles, including
   the center where applicable. On pointer or keyboard focus identify the tile,
   its assignment and disclosed yields, distinguishing potential yields from
   collected output. Keep unknown values distinct from zero. Indicate selection
   without obscuring the terrain.
3. Map both pointer hits and keyboard movement to the same city-relative
   [C02 positions](algorithms/C02-city-tiles-and-worker-assignment.md#manual-assignment-commands).
   Keep the radius index through W01 wrapping and scaling. A click on yield
   art belongs to its tile. Reject clicks in gaps and outside the radius.
   Center 20 requests automatic placement. Indicate how to do this before the
   player activates it. Preserve C02's special case for selecting an available
   tile with no free specialist.
4. Show every accepted change on the map, citizen strip, balances, stocks and
   production estimate together. Keep the player's focus on the relevant tile
   or citizen. Distinguish a rejected change from a successful reassignment.
   Use the resulting session state for every panel.

### Remaining city actions

- Selecting a specialist acts on that citizen. Show its role and any rule
  restriction. Show disorder and celebration prominently. The Happiness view
  explains the C04 mood stages. Switching the lower detail between Units/Trade,
  Support Map and Happiness keeps the work map and stocks in place.
- Separate units present from units supported. Use identifiable unit images,
  status and applicable costs. Selecting one opens the appropriate actions.
  Show the city and its supported units on the support map with P06 disclosure.
  Identify trade partners, commodities and route yields where available.
- Show the build image, name, automation mode, progress, remaining turns when
  meaningful, and Change and Buy together. Show improvement upkeep and wonder
  status. Open sell from the selected improvement. Keep costs, consequences
  and the affected city visible through confirmation.
- Offer rename, previous/next eligible city and close or proceed in their
  owning contexts. Opening a different city replaces the whole overview.
  Return to the map or originating report with the correct selection.
  Provide the distinct illustrated City View and the [city shortcuts](m5a-commands.md#city-and-dialog-keys).
  The viewer can use new art and must remain separate from both functional maps.

## Turn screen

The default play surface has a single menu bar, a dominant world map, a
compact status column and a bottom strip for messages and the current turn.
Keep these regions visible together at both [review sizes](#review-matrix).
The player must be able to read the current situation and act without
scrolling the sidebar. The map gets most of the available width even at
800×600. Long lists belong in the screens that own them.

```text
+-----------------------------------------------------------------------+
| Game  Kingdom  View  Orders  Advisors  World Cheat Editor Civilopedia |
+-----------------------------------------------+-----------------------+
|                                               | Navigable minimap     |
|                                               | and viewport          |
|                                               +-----------------------+
|                                               | Civilization and date |
|                  World map                    | Population, treasury  |
|                                               | Government and rates  |
|            Cursor and active unit             | Research and progress |
|            Visible orders and effects         +-----------------------+
|                                               | Move / View / target  |
|                                               | Unit art and status   |
|                                               | Orders and moves left |
|                                               | Terrain and features  |
+-----------------------------------------------+-----------------------+
| Message and affected location                 | Turn status / End Turn|
+-----------------------------------------------+-----------------------+
```

Use the platform menu placement and all [nine groups](m5a-commands.md#classic-command-checklist)
under their visibility rules. Preserve [MV01–MV30](testing/map-rendering.md)
and W03 knowledge throughout.

The lower status area follows the inspected object or active unit. Show unit
artwork, remaining HP, moves, orders, owner and location where disclosed.
Include the terrain and improvements of the inspected square. For a city
show its identity and permitted build information. With no unit, clear stale
orders and show the selected square. Keep the current actor, outstanding
decision and any running turn clock visible. A private handoff conceals the
entire play surface.

### Remove duplicate controls

At `fbbb42f8` the [play view](../src/OpenCiv2.App/SinglePlayerView.cs) places
file and music buttons above the map and stacks orders, reports, settings and
city details in a scrolling column. Remove these collections from ordinary
play. Preserve each action through its intended route.

| Take off the default screen | How the player reaches it |
| --- | --- |
| Eight direction buttons, work and unit order banks | Direct map actions, Orders and keyboard commands |
| Map view expander, zoom presets, grid and centering buttons | View menu, map gestures, minimap and hotkeys |
| Full unit and city lists, locate and management buttons | Stack selection, Find City, map inspection and reports |
| City report, refresh, production, buy and advice controls | City overview and its production controls |
| Reports, advisors, government, help and settings buttons | Corresponding menu groups, hotkeys and contextual help |
| Persistent save/load, music, editor and hotseat toolbars | Game, Cheat, Editor and appropriate session menus |
| Expanded message list | Current message in the bottom strip with access to recent notices |
| Console, diagnostics, script and automation panels | Explicit tools with a way back to the map |

Allow temporary controls for an active task, such as cancelling a target or
stopping a running script. Keep essential feedback and a direct End Turn
action when eligible. The same restriction applies to permanent icon banks.
First [separate command availability from widgets](m5a-commands.md#command-availability).
Prove the commands still work with the old controls absent.

### Mouse controls

Use [P01 selection and click behavior](algorithms/P01-map-projection-and-interaction.md#7-selection-and-the-map-click-controller)
and [P05 input rules](algorithms/P05-input-and-command-dispatch.md#command-and-input-obligations).
Match the gesture and its meaning in context. Preserve local accessibility
options and U02/U04/U05 validation.

| Input | Required desktop behavior |
| --- | --- |
| Left click | Resolve the displayed tile. In View, inspect a city with the permitted disclosure or activate a unit through the stack chooser as applicable. In Move, try Goto, paradrop, directional movement, city, then local top unit in that order. An inaccessible city consumes its click. |
| Right click on the main map | Enter View, select and center for inspection under P01. With a paradrop cursor, center without entering View or dropping. Never commit a move or open a city through the left-click route. |
| Double click | Use the last accepted tile for terrain help when visible, unowned and otherwise eligible under P01. Prevent duplicate orders and input leaking through a new dialog. |
| Directional movement | With mouse movement enabled in Move, show the appropriate one of eight directions around the active unit. Commit the indicated direction only for the current actor and a valid gesture. |
| Hold left or use Shift with left press | In eligible Move mode arm coordinate Goto, immediately for Shift. Distinguish a short click and a drag from a hold. Show the target cursor, permitted route and destination. Early release cancels the timer. Once armed, keep Goto through release for the ensuing click and submit the target once. Keep the Goto City chooser separate. |
| Target or cancel | Distinguish Goto, valid or invalid paradrop and ordinary inspection. Escape cancels pending targeting without issuing an order. Clear stale gestures on capture loss, focus change, modal entry or handoff. |
| Navigate | Support drag pan, zoom, edge scrolling and centering from the minimap. Keep the viewport marker accurate across the wrapped seam. Stop scrolling at flat bounds and when a dialog takes focus. |

### Turn progression

Follow [F04's human phase](algorithms/F04-turn-sequencing.md#human-movement-phase)
and [U04 activation](algorithms/U04-unit-orders-and-activation.md#activation-and-focus).
In Move, follow each newly active unit with the selection, highlight, status
and keyboard target together. When inspecting elsewhere, visibly distinguish
the cursor from the actor that will receive an order. Keep the camera steady
for a comfortably visible unit. Bring an offscreen unit into view according
to the local and foreign follow settings. Respect enemy movement pauses.

After a move, Wait, Skip, automation, founding, disband or loss, reflect the
next eligible unit or the actual waiting state. Restore focus to the caller
after every decision. On return to the map the next legal keystroke must
work without a refocusing click. Discard the key that dismissed the dialog.
With no active unit, advance automatically only if F04 records a prior
input wait, Always Wait is off and the city-window-opened flag is clear.
Otherwise show a clear end-of-turn prompt. Let F04 update both flags.

### Live effects and notices

Exercise [P02 MV19–MV25](algorithms/P02-map-rendering-and-minimap.md#overlays-overview-and-effects)
in ordinary games. Feed the desktop real observer-filtered routes, work
counters, events and outcomes. Gallery scenes alone cannot close these rows.

- Show movement, combat participants, impacts and the disclosed result. Leave
  surviving units, casualties and city changes consistent with the settled
  state. Test normal, fast and reduced or skipped animation, including an
  interrupted effect. Honor sound, music and enemy-pause preferences. Use
  P10's supported media and fallback rules. Keep outcomes and required
  decisions available with audio muted or unavailable.
- Exercise grid, city radius, ownership and bare-terrain modes. Return to
  normal detail with the same camera, selection and eligible orders.
- Show the active route preview, known trade partners and applicable C07
  trade-bonus paths, worker progress, growth, disorder and production status.
  Respect fog and remembered knowledge. Use the actual work counter and
  distinguish unavailable information from zero.
- Put routine information in the message strip. Retain readable access when
  several events arrive together. Give production completions, discoveries,
  disorder, diplomatic contact and attacks distinct subjects and outcomes.
  Offer a direct return to the relevant city, tile, report or counterpart
  when authorized. Revalidate the target and conceal private notices at handoff.
- Keep questions requiring a response prominent until resolved under their
  owner, including genuine timeouts. Preserve authored text, notification
  settings, acknowledgement and continuation rules. Dismissing a notice,
  replaying media or changing speed cannot repeat or skip a game operation.


## Menus and hotkeys

Apply the [M5a-06 command checklist](m5a-commands.md) to all desktop screens.
Keep the nine classic groups and their actions discoverable in ordinary
bundled play. Cover title, setup, game, city, report, editor and contextual
menus, including every submenu, shortcut and dynamically inserted entry.
A menu or hotkey for a particular report, editor or file action must open
that destination directly. Verify live labels, check marks, eligibility,
target selection and accepted effects with the appropriate input focus.

## Dialogs and reports

Use the [complete dialog inventory](m5a-dialogs.md) for M5a-05, including
screens reached outside the menus. The table below summarizes common
layouts. Apply these requirements alongside each inventory case.

The middle column is required at normal size. Keep the same relationships
legible at minimum size, allowing lists and explanatory text to scroll.
Use [P04](algorithms/P04-text-and-dialogs.md#text-and-interaction-obligations),
[P07](algorithms/P07-advisors-reports-and-history.md#report-information-and-actions)
and [P08](algorithms/P08-civilopedia-and-technology-tree.md#encyclopedia-obligations)
for authored content, report meanings and links. Check each task through the
actual menus, map or owning dialog.

| Screen | Layout and content | Player check |
| --- | --- | --- |
| Hotseat handoff | A private handoff covers the entire play surface. Carry the [startup](#game-startup) framing and seat identification through authentication and resume. | Verify a concealed seat change, failed authentication and successful return. |
| Production and confirmations | Identified city and current build above an illustrated, aligned list of choices with costs and turns where meaningful. Show selection details, restrictions, advice and confirm/cancel together. Show price, available funds and consequences before purchase or sale. | Compare a unit and a building, inspect a restriction, change the build, cancel and accept a purchase or sale in eligible states. Recheck the city and treasury. |
| Units and stacks | Unit images and status rows with owner, name, movement, orders and home where disclosed. Put eligible actions beside the selection. | Select between two units of one type, inspect, activate and return to the correct map or city target. |
| City Status and Attitude | Aligned city rows with food, shields, trade and build progress in Status, citizen faces and disorder cues in Attitude. Keep headers visible. | Find a struggling city, open it, correct an assignment and return to the same report and row. Test equal city names. |
| Defense and Trade | Group unit types with icons and aligned counts. Put city tax and science beside building counts and upkeep in Trade, with totals and commodity search. | Compare forces, locate a commodity and reconcile reported amounts with the prepared values. |
| Science, research and tax rates | Show the current advance and progress over known advances. Group candidates with meaningful descriptions and help. Align tax, science and luxury controls with holds, caps, percentages and forecast. | Inspect an advance, choose research, preview rates, cancel and commit under V02/V03. |
| Foreign Minister, intelligence and negotiations | Identify the counterpart and attitude, separate permitted details from actions, and keep proposal, requested return and responses together. Honor authored text and identity cues. | Inspect a known rival, try allowed and blocked contact, and answer a local negotiation without exposing private information. |
| Notices, help and Civilopedia | A clear subject and relevant image above readable authored text, with distinct responses below. Group topic navigation beside the illustrated entry, facts and related links. | Read a long scenario message, follow prerequisites, and return to the pending decision without selecting an answer. |
| [World and score reports](m5a-dialogs.md#advisors-government-and-world-reports) | Illustrated wonders and top cities, aligned demographic and score figures, dated casualty records, power curves, rating ladder and Hall of Fame. | Follow the locked-score sequence and compare historical series with the stored samples. |
| [Spaceship](m5a-dialogs.md#spaceship) | Assembled ship beside six part counts, performance figures and success. Show owner, launch eligibility and flight state. | Inspect a rival and a ship under construction. Launch a ready local ship, return to its updated view, then test the text fallback separately. |
| Council, throne and technology tree | Recognizable speakers, an illustrated upgradable room and a navigable diagram of dependencies. | Hear or read an opinion, select an upgrade and follow a prerequisite. Verify return to each caller. |

Preserve the in-game editors, movie controls, captions and ending sequences
under their inventory cases. Exact cinematic staging remains optional.
Network lobbies, chat and peer qualification stay in M6.

## Implementation boundaries

Start with [CityInformation](../src/OpenCiv2.Session/CityInformation.cs) and the
[prepared report](../src/OpenCiv2.Contracts/CityManagementReport.cs). The report
has tile indices, coordinates, assignment, availability and nullable yields.
Join it to a matching observer-filtered map projection for terrain and overlays.
Supply missing facts through owned projections, including support and mood
details. Never read the unrestricted world from a control. Reuse the map's
asset selection and drawing path, with local projection, clipping and hit tests
independent of main camera pan and zoom.

Bind the city, map, rules and assets to the same observer and current state.
Invalidate stale views, pending input and cached images on replacement,
transfer, deletion, content changes and handoff. Conceal tooltips, focus and
accessibility data along with pixels. Revalidate target identities at dispatch.
If prepared models change, check native persistence, replay and pending-choice
restoration. Keep layout out of gameplay, classic saves and wire formats.

Preserve P06/P07/V08 preparation and the owners of commands, defaults and
cancellation. Repaint, resize, local detail switches and hovering consume
published values. Test that they cause no extra C02/C03 work, RNG changes
or commands. A deliberate open or refresh can have required effects. Compare
runs with the same semantic operations. Never replay a purchase or reverse an
accepted assignment on close.

## Acceptance checks

### Startup exercise

1. Launch from a fresh profile with bundled content and no classic installation.
   Verify the illustrated title and all primary actions fit immediately.
   Reach world size from Start a New Game without entering a path or seed.
   Check the graphics setup and recovery path separately with missing packages.
2. Play through a standard start and a customized world. Exercise Back, an
   invalid size, a leader rename and visual city-style selection. Check the
   [observed setup sequence](m1-original-setup-observations.md#observed-behavior)
   including the 19×80 retry at 50×80, parameter order and remembered choices.
   Compare the introduction and first turn with the accepted choices. Repeat an
   equivalent seeded run with extra focus changes, resizing and intro skip
   where available. Check identical gameplay state and RNG progression.
3. Exercise premade map, scenario and package entry, native save restore,
   hotseat authentication and return to an existing game after a failed load.
   Check that a cancelled picker restores focus and a skip never accepts a
   game choice. Verify authorized content and privacy at each transition.
4. Capture the title, world and civilization choices, city styles, briefing,
   introduction and first map at both review sizes. Use both pointer and
   keyboard from launch. A new background behind the old path form or a
   polished title followed by generic setup forms fails M5a-01.

### Worker exercise

Use a real owned city with a worked non-center tile, a different eligible
tile with different yields, and a blocked tile. Start with no free specialists.
Record the prepared values.
Repeat by pointer and by keyboard from equivalent starts.

1. Open the city from the map. Identify the worked tile, food balance and
   current build without changing panels. Select the worked tile and verify
   the released worker, specialist and resulting output against C02/C03.
2. Change a specialist role where eligible. Assign a specialist to the other
   tile. Verify the correct radius index, changed citizen strip, worked yields,
   net balances and resulting build estimate against the prepared report.
3. Try a blocked tile and a gap. Verify no illegal assignment. Exercise center
   auto-placement and the no-specialist case separately. Verify C02's automatic
   allocation in both cases. It may leave the chosen tile idle.
4. Switch lower detail, resize, cycle cities and return. Verify assignments
   survive as the rules prescribe. Confirm no stale overlays or unintended
   actions. Close and reopen from City Status.

### Review matrix

| Evidence | Required cases |
| --- | --- |
| Visual review | Capture the real default **1200×850** and minimum **800×600** desktop windows in logical units. Include the complete city, before/after worker views, turn screen and each dialog family above. Repeat the title menu, map, city and a long choice at fractional display scaling. Check readable type, simultaneous information, unclipped controls, focus and target alignment. |
| City extremes | Exercise a small city, a crowded city with specialists and long lists, deficit/disorder, contrasting terrain, improvements, shared-radius conflict, flat edge, wrapped seam and fog. Test all 21 radius positions and boundary hits at multiple scales. Compare projected terrain and yields with authorized inputs. |
| Interaction | Run the [focused checks](testing/m5a-playability.md#focused-checks) for theme, screen clutter, gestures, turn flow, effects and notices. At both sizes test minimap centering, switching units, blocked orders, founding with the last settler, enemy pauses and next activation. |
| Live play | Complete all [six playthroughs](testing/m5a-playability.md#playthroughs), including the 30-turn opening and management of 15 or more cities. Exercise city management in hotseat. Repeat representative map, city and dialog checks with changed art, rules, long text and duplicate names. |
| Ease of play | [Compare common tasks with classic play](testing/m5a-playability.md#compare-with-classic-play). Investigate extra actions, scrolling, interruptions, lost focus and missing information. |
| Dialogs and reports | Reconcile the [resource index](testing/m5a-dialog-index.md) and [per-case results](m5a-dialogs.md#evidence-and-closure). Exercise each trigger, variant and return path. Capture the distinct layouts at both sizes, including ordinary graphical operation and failure recovery. |
| Menus and hotkeys | Attach [per-route evidence](m5a-commands.md#implementation-and-evidence) for all fixed, dynamic and additional actions, mnemonics, shortcuts and context variants. Check blocked and stale paths as well as successful ones. |
| Regression | Extend the [desktop checks](testing/README.md) for real input, accepted subjects and outcomes, cancel, stale and repeated input, focus return, hidden information and replay. Rerun affected M5 checks and [map comparisons](testing/map-rendering.md), including retained versus fresh drawing. Preserve the existing performance and platform gates. |

For each delivery row record the build, content profile, scenario or save,
window and scale, steps, expected and observed result, and links to inspectable
captures and test results. Compare grouping, placement and visible information
with the cited classic reference sections or independently observed screens.
Identify the source of each comparison and explain intentional departures.
Keep restricted material external. Distinguish cleanroom regression captures
from original-game evidence and X02 execution.

**Exit gate.** Require evidence for all seven delivery rows and the complete
[play review](testing/m5a-playability.md), including mouse-driven and
keyboard-only sessions using normal controls.
Record where players struggled to find actions or lost context. Fix and
recheck missing visual groups, ambiguous targets, inaccessible actions, stale
values, clipping that hides decisions, privacy leaks and gameplay regressions.
Passing model tests, a mockup or a collection of screenshots alone cannot
close M5a. Carry forward the [M5 deferrals](m5-acceptance.md) and
[M2 follow-ups](m2-closeout.md#explicit-follow-up-work) at their existing scope.
