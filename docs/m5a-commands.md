# M5a desktop menus and hotkeys

**M5a-06 · Linux single-player and hotseat** · [Desktop evidence by route](m5a-progress.md#command-routes).

Use this checklist while building [M5a](m5a-desktop.md). Each menu entry and
each key must reach the intended decision or produce the intended effect in
the current context. A visible caption, a registered command or a button on
another screen cannot establish that a route works. Pair each route with the
[dialog inventory](m5a-dialogs.md) using the [menu ID index](testing/m5a-dialog-index.md#classic-commands-and-resources).
Check the destination, its child decisions and return as well as dispatch.

## Required coverage

- Use [P05's menu order and IDs](algorithms/P05-input-and-command-dispatch.md#menu-ids-and-resource-order)
  for the nine classic groups and all **99 fixed commands**. Include the
  session-inserted hotseat item separately. Preserve the familiar groups,
  order and separators in the bundled game as well as the classic adapter.
  Allow additional commands alongside them. Check hidden, enabled, checked
  and relabeled states under [P05 §6](algorithms/P05-input-and-command-dispatch.md#6-main-menu-availability).
- Implement the [command routes](algorithms/P05-input-and-command-dispatch.md#7-main-menu-command-execution),
  [keyboard conditions](algorithms/P05-input-and-command-dispatch.md#8-map-keyboard-and-character-controllers),
  [key combinations](algorithms/P05-input-and-command-dispatch.md#key-press-entry-and-routing)
  and [character bindings](algorithms/P05-input-and-command-dispatch.md#character-entry-and-case-sensitive-shortcuts).
  Use the input source, modifiers and current state to select the operation.
  Keep a shared implementation of each operation. Preserve differences in
  admission, targeting, follow-up actions and cancellation between routes.
- Include the title and setup choices, every nested or contextual menu, live
  insertions, dialog shortcuts and all additional desktop commands. Walk the
  [bundled tree](../data/content/classic-en/menus.en.json), accepted classic
  `MENU`, [native trees](content/data-format.md#63-menus) and built-in fallback.
  Preserve valid authored labels, order and repeated action identities. Extend
  the registered actions and bundled catalog together. Keep previously supported
  custom catalogs and saved menu content usable. Provide access to any missing
  classic actions alongside valid custom menus without rewriting authored data.
- Populate the intended report, category, tab, chooser or editor section on entry.
  Carry the correct player, selected object, arguments, defaults and live prices
  through confirmation and dismissal. An immediate order acts once. A targeting
  action enters the required mode and waits for its target. Cancelling a draft
  returns to the correct caller and preserves already accepted effects.

## Classic command checklist

IDs are hexadecimal. A dash means P05 assigns no direct shortcut to that row.
Menu navigation and available mnemonics still apply. Single letters below are
characters. Case matters where both cases have different effects. See
[context and precedence](#context-and-precedence) for additional keys and variants.
The tables specify expected results. See the [route ledger](m5a-progress.md#command-routes)
for the tested contexts, effective bundled access letters and local denials.

### Game and Kingdom

| ID | Shortcut | Destination or effect |
| --- | --- | --- |
| 101 | Ctrl+O | Game Options |
| 102 | Ctrl+P | Graphic Options |
| 103 | Ctrl+E | City Report Options |
| 104 | Ctrl+Y | Multiplayer Options for the current session |
| 105 | — | Game Profile with roster and settings |
| 106 | — | Pick Music with track selection and playback controls |
| 110 | Ctrl+S, S | F06 Save Game with the correct file choice and result |
| 120 | Ctrl+L | Current-game Load picker and P05 §9 continuation |
| 130 | Ctrl+J | Join a running hotseat game when joining is allowed |
| 131 | Ctrl+W | Local player's password dialog |
| 132 | Ctrl+T | Change Timer for the authorized session owner |
| 1f0 | Ctrl+R | Retire confirmation and retirement sequence |
| 1f1 | Ctrl+Q | Quit confirmation and mode-specific quit sequence |
| 1f2 | Ctrl+H | Inserted hotseat command, confirm exit under P05 §7 |
| 201 | T | Tax Rate with live rates, holds and preview |
| 205 | H | View Throne Room outside hotseat |
| 210 | C | Find City with permitted results, centering and eligible city opening |
| 220 | R | Revolution decision under V02 |

The inserted N04 item may carry the label Change Player. Follow its command
identity and exit confirmation. Test it separately from Quit, Retire and the
ordinary private handoff. Exercise both cancel and accept on disposable sessions.

### View

| ID | Shortcut | Destination or effect |
| --- | --- | --- |
| 301 | v from View | Move Pieces and focus the active unit |
| 302 | v from Move | View Pieces and enter cursor inspection |
| 310 | z | Zoom in one step |
| 311 | x | Zoom out one step |
| 320 | Ctrl+Z | Maximum zoom |
| 321 | Z | Standard zoom centered on the current cursor |
| 322 | X | Medium zoom |
| 324 | Ctrl+X | Minimum zoom |
| 327 | Ctrl+G | Toggle Map Grid, update the check, redraw and remember the preference |
| 328 | — | Arrange Windows, restore the primary layout and close auxiliary views as specified |
| 330 | t | Show Hidden Terrain temporarily, then restore the view without revealing unknown tiles |
| 340 | c in View | Center on the cursor. In Move, c centers on the active unit |

### Orders

| ID | Shortcut | Destination or effect |
| --- | --- | --- |
| 401 | b | Build City with naming or Join City under C01 |
| 410 | r | Road or Railroad |
| 411 | i | Irrigation, Farmland or the indicated terrain change |
| 412 | m | Mine or the indicated terrain change |
| 413 | o | Transform to the indicated terrain |
| 417 | e | Build Airbase |
| 418 | f for Settle | Build Fortress |
| 41b | k | Automate Settler |
| 420 | p or P for Settle | Clean Pollution, subject to paradrop priority |
| 421 | P | Pillage for a non-settler |
| 430 | u | Unload |
| 440 | g | [Goto City chooser](algorithms/U04-unit-orders-and-activation.md#goto-city-list) with eligible destinations and show-all behavior |
| 441 | p | Paradrop targeting for an eligible unit |
| 442 | l | Airlift destination selection |
| 445 | h | Home City or U04's alternate home action |
| 450 | f for other roles | Fortify |
| 451 | s | Sleep |
| 460 | D | Disband with the applicable target and confirmation |
| 468 | a | Activate from the stack using U04 selection |
| 470 | w | Wait |
| 480 | Space in Move | Skip this unit |
| 490 | Ctrl+N | End Player Turn |

Verify live order labels and availability as the unit, terrain, city, technology
and movement mode change. Keep the coordinate Goto gesture separate from the
city chooser. Test the target and order after selection and cancellation.

### Advisors and World

| ID | Shortcut | Destination or effect |
| --- | --- | --- |
| 507 | Ctrl+C | Human chat in eligible network sessions only |
| 500 | Ctrl+Shift+T | High Council, with the P05 preview condition |
| 501 | F1 | City Status |
| 502 | F2 | Defense Minister |
| 503 | F3 | Foreign Minister |
| 504 | F4 | Attitude Advisor |
| 505 | F5 | Trade Advisor |
| 506 | F6 | Science Advisor |
| 508 | Ctrl+D | Casualties |
| 601 | F7 | Wonders of the World |
| 602 | F8 | Top Five Cities |
| 603 | F9 | Score, followed by Fame and History when score-locked |
| 605 | F11 | Demographics |
| 606 | F12 | [Spaceship chooser and graphical report](m5a-dialogs.md#spaceship) when rules permit |

Cover Shift-modified menu selections in single-player cheat mode. Test Council
preview and the five world report alternatives in P05 §7, including the two
distinct spaceship ending selectors. Keep Shift+function-key editor commands
separate. P05 assigns no plain F10 report.

### Cheat and Editor

| ID | Shortcut | Destination or effect |
| --- | --- | --- |
| 701 | Ctrl+K | Toggle Cheat with the applicable confirmation or restriction |
| 711 | Shift+F1 | Create Unit |
| 712 | Shift+F2 | Reveal Map chooser |
| 713 | Shift+F3 | Select human control |
| 721 | Shift+F4 | Set year |
| 722 | Shift+F5 | Eliminate a civilization |
| 731 | Shift+F6 | Complete research for the chosen civilization |
| 732 | Ctrl+Shift+F6 | Edit Technologies |
| 740 | Shift+F7 | Force Government |
| 748 | Shift+F8, Ctrl+Shift+F8 | Change Terrain. Menu and Shift+F8 reset the retained selection first. Ctrl+Shift+F8 retains it |
| 750 | Ctrl+Shift+D | Destroy Units. Only the menu adds the trailing refocus |
| 752 | Shift+F9 | Change Money |
| 755 | Ctrl+Shift+U | Edit Unit |
| 760 | Ctrl+Shift+C | Edit City |
| 765 | Ctrl+Shift+K | Edit King |
| 768 | Ctrl+Shift+P | Scenario Parameters |
| 770 | Ctrl+Shift+S | Save Scenario |
| 801 | Ctrl+F | Toggle Scenario Mode |
| 802 | Ctrl+Shift+1 | Advances editor |
| 803 | Ctrl+Shift+2 | Cities editor |
| 804 | Ctrl+Shift+3 | Effects editor |
| 805 | Ctrl+Shift+4 | Improvements editor |
| 806 | Ctrl+Shift+5 | Terrain editor |
| 807 | Ctrl+Shift+6 | Tribes editor |
| 808 | Ctrl+Shift+7 | Units editor |
| 809 | Ctrl+Shift+8 | Events editor |

Apply P05 §§6–8 and S03/S04 separately for each entry path. Exercise cheat
on/off, scenario mode, content location and protected hotseat. Preserve editor
drafts and unit, tile or city identity. In single-player cheat mode, the
character Y toggles only RevealMap and redraws under S03. The active-unit
character Q requests the local throne upgrade under P09. Neither is a menu
alias for the reveal chooser or normal throne display.

### Civilopedia

| ID | Shortcut | Destination or effect |
| --- | --- | --- |
| 901 | — | Advances |
| 903 | — | Improvements |
| 905 | — | Wonders |
| 907 | — | Units |
| 909 | — | Governments |
| 90b | — | Terrain |
| 90d | — | Game Concepts |
| 9f0 | — | About, then the selected credits |

## Context and precedence

- Give the current input owner first use of keys. Route menu access keys,
  dialog navigation and text editing in their own context. Preserve explicitly
  admitted commands such as Save during a pending choice. Test keyboard focus
  in fields, pickers, menus, lists and drawn regions. Typing names, passwords
  or console text must never move units, spend resources or end a turn.
- For map input match full modifier combinations. For character input resolve
  original uppercase C, D, H, R, S, T, X and Z before case folding. A blocked
  uppercase command consumes its match. For example H in hotseat cannot fall
  through to Home. For other letters use both cases unless a specific case is
  required. Test Shift, Caps Lock, keypad aliases, auto-repeat and the key-up
  that follows dismissal. One gesture cannot also trigger a second command
  via text input, menu activation or a parent control.
- In Move mode the eight direction keys issue the U02 move. In View mode
  they move the cursor and keep it on screen under P01 without changing
  map knowledge. Apply P05's active-unit and input gates. Map camera
  shortcuts must yield to these bindings during play.

| Direction | NE | E | SE | S | SW | W | NW | N |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Key | Page Up | Right | Page Down | Down | End | Left | Home | Up |
| Keypad | 9 | 6 | 3 | 2 | 1 | 4 | 7 | 8 |

- Enter inspects the city at the cursor, with the permitted full, limited or
  undisclosed result. In View mode Space also inspects. Enter while waiting
  for end of turn in View clears the wait first. In Move mode Space skips.
- With a pending paradrop target, another Paradrop request or lowercase p
  cancels targeting. Otherwise test lowercase p with the paradrop flag first,
  then the Settle role for pollution, then uppercase P for pillage. Test the
  no-action case too.

### City and dialog keys

With a city open and Enter-closes-city enabled, give these city actions
priority under P05 §8. Letter matches here are case-insensitive. Test the
preference off separately. Escape closes an open city independently. During
city processing apply the P05 close and modal-notice rules first.

| Keys | P06 result |
| --- | --- |
| Down, Right, keypad 2 or 6 | Previous eligible city |
| Up, Left, keypad 8 or 4 | Next eligible city |
| Enter, E, X | Close or proceed in context |
| A, C | Change Production |
| B | Buy Production |
| H, I, M | Happiness, central information, support map respectively |
| R | Rename the current city |
| V | Open the distinct illustrated City View for this city |

Provide the City View control as well as its key. Keep the viewer separate
from the interactive work map. Support left/right panning when wider than the
viewport and Enter, Space or Escape to dismiss without acting on the parent.

Include [prompt keys and characters](algorithms/P04-text-and-dialogs.md#prompt-keys-and-characters),
[Civilopedia navigation](algorithms/P08-civilopedia-and-technology-tree.md#keyboard),
[throne keys](algorithms/P09-council-and-throne-room.md#original-throne-key-bindings)
and the screen-specific inputs of P06–P10 in the test inventory. Check list
and column navigation, Home/End, paging, first-letter search, focus traversal,
default, cancel, media skip and return to the right caller where applicable.
Preserve the owning operation's choices when a dialog disallows cancellation.

### Menu access and content

Show the effective shortcuts and focus indicators. Test opening each group,
following nested entries by keyboard, invoking each mnemonic and escaping
one level. Preserve classic access markers, escaped ampersands and authored
text. Keep native labels literal. Display working bindings separately if a
supplied hint disagrees with the command. Suffixes and order hints cannot register
commands. Resolve localized or duplicate captions by stable entry identity.
Disambiguate collisions without silently executing a different command.
Keep access and hints correct after dynamic relabeling, resizing, locale
changes, save restoration and seat changes.

## Command availability

Do this part of M5a-06 **before** removing [duplicate controls](m5a-desktop.md#remove-duplicate-controls)
in M5a-04. At `fbbb42f8`, [button creation](../src/OpenCiv2.App/SinglePlayerView.cs)
registers the handler. [Menu construction and dispatch](../src/OpenCiv2.App/SinglePlayerView.Menus.cs)
consult the control's presence, visibility and enabled state. [Shortcut handling](../src/OpenCiv2.App/SinglePlayerView.Shortcuts.cs)
also checks for the control. Removing or hiding a button can break both routes.

1. Register each command, stable identity, arguments and handler independently
   of constructing a button. Preserve content bindings and validation. Derive
   required actions from the host's supported capabilities. An absent optional
   service and a supported command with no on-screen button are different cases.
2. Derive label, visibility, enabled and checked state from the current session,
   viewer, mode, focus, decision and target under the owning rules. Each menu,
   contextual control and shortcut uses the relevant input conditions. Recheck
   eligibility at dispatch. Preserve the distinctions in [context and precedence](#context-and-precedence).
3. Run the route inventory with the old toolbar and sidebar buttons **never
   constructed**. Test supported and missing optional services, changed mode,
   pending decisions, blocked orders and private handoffs. Check focus on
   return to the map. A hidden copy of each removed button fails this check.

## Implementation and evidence

At `fbbb42f8`, start with [menu registration](../src/OpenCiv2.App/DesktopMenuActions.cs),
[menu dispatch](../src/OpenCiv2.App/SinglePlayerView.Menus.cs),
[game shortcuts](../src/OpenCiv2.App/SinglePlayerView.Shortcuts.cs) and
[map input](../src/OpenCiv2.App/Map/MapControl.cs). The bundled tree has
62 action entries in eight groups. The counts describe different inventories.
Check every route from the visible UI. In particular, check Ctrl+E, the
inserted hotseat item, city keys, directional input, Load, Pick Music, Hidden
Terrain and Goto City. At this baseline, for example, the gameplay key switch
omits Ctrl+E and the map takes plain arrows for panning.

1. Before rewiring, build a test inventory from the tables and cited owners.
   Expand aliases, mode variants and local dialog keys into separate cases.
   Compare it in both directions with the actual menu trees, runtime entries
   and key handlers. Report missing, additional, conflicting and unreachable
   cases. A missing registration cannot remove its own test.
2. Route each input through current authority and target validation. Keep
   admission specific to the input path. Do not derive direct-key permission
   from a menu's visible or enabled state. Recheck actor, target, phase and
   menu generation at delivery. Discard stale events after modal transitions,
   load, city transfer, detach, timeout or hotseat handoff.
3. Extend the [desktop menu checks](testing/README.md) with actual Avalonia
   input. Activate each eligible row from the visible menu and each applicable
   key independently from equivalent starting states. Test access keys as
   well as direct shortcuts. Assert the exact dialog and initial selection
   or immediate effect, then accept and cancel where offered. Check target,
   result, retained state, view and focus on return, and command count.
   Verify expected differences between input sources explicitly.
4. Exercise both local modes, bundled and classic content, nested custom
   menus, pending choices, disabled and hidden cases, stale targets and
   failures. Confirm that blocked paths give the prescribed refusal,
   deferral or no action. Keep play possible without an original installation.
   Test local denial of network-only actions now, including Chat and Ctrl+C.
   Track their positive cases in M6 with the corresponding peer evidence.
5. Publish one result per entry, binding and meaningful context with source,
   build, content, starting state, input, expected and actual destination,
   accepted effects, test ID and evidence link. Resolve uncertain mappings
   through the owner contract or independent observation. Preserve provenance
   separately from cleanroom regressions.

**Exit gate.** Reconcile all 99 fixed IDs, the inserted hotseat command,
all documented shortcuts, local and dynamic entries and every extra desktop
action. Require passing evidence for every applicable case. Explain each
mode restriction with its owning predicate. No missing local handler,
placeholder, wrong destination, silently swallowed valid key, duplicate
dispatch or unexamined binding can pass. Repeat the inventory check when
commands, content or shortcuts change.
