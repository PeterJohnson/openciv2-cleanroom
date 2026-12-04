# Pending throne upgrade: OC2THR01

This component retains P09's private upgrade within F04 global advancement.
The enclosing owner supplies the matching world, process, RNGs, command and
accepted reply. Restore does not repeat spawning, warming, power calculation,
scoring, the progress award or authored-text loading.

The envelope contains eight ASCII bytes `OC2THR01`, the fields below, and a
SHA-256 over all preceding bytes. Its maximum length is 1 MiB. Integers are
little endian. Flags accept only zero or one; strings, lists and interactions
use the existing OC2OWN value encodings and budgets.

| Field | Encoding |
| --- | --- |
| Acceleration selection | i16 |
| Invocation | required string |
| Incoming turn | i16 |
| Civilization | i32 |
| Captured overlay mode | flag |
| Awarded progress | i16 |
| Persistent room | ten raw bytes |
| Earlier presentation failures | required string list |
| Authored text present | flag |
| Introduction and selection, when present | two nullable strings |
| Visible prompt | required InteractionSpec |

Absent and empty text remain distinct. The prompt must match the retained text,
room, selection mode and recipient, including the explicit decline option.
Overlay mode remains the original selector mode; restore does not recalculate
it from current piece levels. Binding verifies the incoming turn, local actor,
progress and all ten room bytes against the restored world. Earlier cosmetic
failures retain their messages and final failure outcome without rerunning their
callbacks. Invalid replies leave the choice pending. A valid selection or decline
continues with calendar advancement, unit reset, reputation, history and arrival
at their original boundaries. These later operations still read live inputs.

## Round owners: OC2ONE14 and OC2OWN18

The new versions are selected only while a global-turn throne choice is pending.
The pending round contains the existing actor, request, descriptor, update and
nullable accepted input, then completed-round count (i64), current civilization
(i32), required failure string, input-handled flag, and a bounded OC2THR01 block.
It represents turn-entry stage 1, with no trigger, prior entry failure, completion
or quit. The retained acceleration and invocation come from the component.

OC2ONE14 replaces the ordinary pending-round field with that required record,
keeps the player extension and remaining metadata, and appends three rate holds.
OC2OWN18 appends the required record, player extension and rate holds to base
scenario-owner metadata; its human-input field is null. Existing control and
edited-event prefixes retain their meanings. Exact frontend submission cursors,
private deliveries and any accepted reply remain part of the enclosing owner.
Earlier versions and their byte layouts are unchanged.

Scenario mode and exact hotseat mode skip throne awards under P09. OC2OWN18
supports a native package owner with ScenarioExport set and Scenario clear;
it does not relax either throne admission or the native owner’s HasScenario gate. No hotseat format change is needed. Desktop
resource, presentation and task archives retain their existing envelope formats.
