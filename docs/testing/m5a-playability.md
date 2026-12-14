# M5a desktop play review

**Human review pending.** Use the [review record](m5a-review-record.md)
to attach playthroughs and comparisons. This is the acceptance procedure for [M5a-07](../m5a-desktop.md#delivery-order)
on Linux desktop. Run it on the integrated build, alongside the
[screen checks](../m5a-desktop.md#acceptance-checks) and the
[command checklist](../m5a-commands.md). Link each observation to its
[dialog case](../m5a-dialogs.md). Keep a record of findings and retests
for each row. Previous M5 runs remain regression evidence for their own builds.

## Conditions

Use normal player controls and full graphics. Keep the console, scripts,
external automation, editor and debug tools out of the playthroughs. Prepare
saves beforehand for situations that take a long time to reach. Record the
build, content, seed or save, rules, seat, options, window size, display scale
and input method. Start from a clean profile for the opening game.

Include a mouse-driven session using menus and map gestures, allowing typing
for text fields, and a keyboard-only session using menus and shortcuts. In
each, play through unit selection, movement, city management, a decision and
turn transition. Use the same starting position for this comparison. Run the
screen checks at both 1200×850 and 800×600 logical units, plus the fractional
scaling cases in the [review matrix](../m5a-desktop.md#review-matrix).

## Playthroughs

| Case | Required play | What to verify |
| --- | --- | --- |
| Opening | Start a bundled game and play **30 consecutive turns**. Found a city, improve land, explore, manage workers, change production and choose research. | From startup onward, the next decision is apparent. No scrolling past button collections, refocusing clicks, inaccessible choices or unexplained waits. |
| Established empire | Manage **at least 15 cities** and numerous units, including stacks, workers and units with standing orders. Use reports to find a problem, visit multiple cities and resume movement. | The correct city opens even with duplicate names. Report position, actor, focus and orders survive round trips. Review responsiveness with long lists and many activations. |
| War | Play a sustained campaign over multiple turns with player and opponent movement, combat, casualties and a change of control. | Follow visible attacks and their outcomes. Check enemy pauses, lost targets, city changes and next-unit selection. No hidden movements appear in the map, notices or audio. |
| Late game | Use railroads, trade routes, diplomacy and spaceship production. Inspect a rival, add a part and launch a ready local ship. Use prepared positions for [SP01–SP06](../m5a-dialogs.md#spaceship) and the endings. | Compare the assembled ship before and after construction, check figures, eligible controls and the in-flight return. Verify one launch, then test media and graphical failures separately. Check routes and successive decisions during a busy turn. |
| Hotseat | Manage a city in hotseat. Play at least two private handoffs between two seats, including a rejected password and a successful return. | Conceal map, menus, tooltips, notices, sounds, focus and stale commands before the next seat. Restore only the incoming player's permitted view and preferences. |
| Recovery | Save, quit the application, restart, load and keep playing. Repeat with a supported pending decision and a failed or cancelled replacement. | Recover the right player, selection, decision and permitted view. Accept the restored choice once and reach the following turn. Keep the previous session usable after failed replacement. |

## Focused checks

Collect these observations during play or replay a prepared position using
ordinary controls. Link the results to the affected M5a rows.

1. **Screen and theme.** Inspect the [turn layout](../m5a-desktop.md#turn-screen)
   with a settler, an ordinary unit, a stack, an inspected city and no active
   unit. Check all fixed regions together without scrolling. Open each major
   dialog family and compare the shared frames, art, type, controls and focus
   states. Confirm command access with the former toolbar and sidebar buttons
   absent, including in hotseat and after resizing.
2. **Mouse.** Exercise every [gesture](../m5a-desktop.md#mouse-controls) in
   Move and View where applicable. Test movement pointers both enabled and
   disabled, all eight directions, quick release, hold, Shift, drag, double
   click, right click, edge scrolling, minimap, flat limits and a wrapped seam.
   Cancel and retry Goto and paradrop. Lose capture or change the active unit
   during targeting. Verify tile identity, cursor feedback and exactly the
   intended effects. A cancelled or stale gesture must issue no order.
3. **Turn flow.** Check Wait, Skip, standing orders, a blocked order, unit
   loss and founding with the last settler. Test Always Wait on and off,
   including a phase with no prior input wait and a city opened before the
   phase ends. Compare with [F04](../algorithms/F04-turn-sequencing.md#human-movement-phase).
   Verify automatic focus, voluntary inspection and return from dialogs.
   Record unexpected camera jumps or an action sent to the wrong unit.
4. **Live feedback.** Trigger every [effect and notice](../m5a-desktop.md#live-effects-and-notices)
   from a real session. Review movement, a battle and successive notices
   at normal speed, at fast speed and with reduced effects. Check music,
   sound cues, mute, interruption and missing-media fallback. Repeat from the
   same state and inputs and compare settled gameplay, random state and
   pending decisions. Preserve genuine deadlines. Check links to affected
   locations, including a city that changed hands.
5. **Dialogs.** Follow the [inventory and closure procedure](../m5a-dialogs.md#evidence-and-closure).
   Include automatic notices, missions, editor children and reports that
   cannot arise in the opening game. Use separate prepared sessions for
   editor and cheat checks. Keep the ordinary playthroughs free of cheats.

## Compare with classic play

Compare equivalent tasks in the original game and the cleanroom build using
independent observations under the [cleanroom boundary](../architecture.md#1-cleanroom-and-compatibility-boundary).
Include giving an order to a stack member, reassigning a worker, changing
production, investigating disorder from a report, checking a spaceship's
readiness and completing a busy turn.
Use comparable starting situations, input methods and preferences. Record the
source and version for each observation. Keep restricted files external.

For each task record the starting view, goal, actions, outcome and return
point on both sides. Count clicks or keystrokes, required scrolling, modal
interruptions and focus corrections. Note when the player lost the target,
missed information or had to search for a command. Explain deliberate
differences such as an accessibility aid. Reproduce and remove unnecessary
steps. Pixel equality and identical random outcomes across games are outside
this review.

**Pass condition.** Attach results for every playthrough, focused check and
comparison. Link suitable captures or recordings and affected regression
tests. Record defects, fixes and reruns. Missing required behavior, misplaced
or obscured controls, lost context, avoidable interruptions, privacy failures
or unresolved gameplay differences block M5a. A missing comparison stays open
until supported by independent evidence. Keep broader platform, device and
performance claims within their [existing scope](../m2-closeout.md#explicit-follow-up-work).
