# Bundled standalone English content

Start the desktop with no game arguments, leave **Other game content** on
**Modern** in **Settings → Game content**, and choose **Start a New Game**. The normal world, difficulty and civilization wizard
uses the embedded `openciv2.classic.en` revision 1 pack. Select **Hotseat** for the
same content with the normal roster and concealed handoffs. An explicit classic
folder or external package keeps its own selection behavior. [Classic save imports](desktop-options.md#loading-classic-saves)
use the same stock data by default and keep local overrides. Classic map and
scenario setup still need a data folder. Full native saves carry their own sources.

The pack supplies the approved stock rules, city names, preferences and classic
identity mapping, plus independently authored English presentation:

- 738 messages, including two local forms and stock-name production recommendations;
- 139 labels and all 101 P08 effect/resource facts;
- rule-associated Civilopedia topics and 20 general gameplay concepts;
- all 102 council era/opinion entries with conditional cross-advisor responses;
- named help for 22 global rules and 22 event editor topics, keyed by subject;
- the registered desktop menu surface and all four credits modes;
- an explicit empty event catalog and the existing classic gameplay bundle.

`ClassicContent.Builtin` mounts immutable embedded bytes, checks manifest hashes,
and admits the complete supported profile through the actual component readers.
Every registered fragment is checked with supplied semantic values before a new
owner starts. Desktop menus separately validate their registered action set.
Restored games retain the exact archived content, so a later built-in revision
cannot replace their choices or prose. No installation directory is searched.

The source components are in [data/content/classic-en](../../data/content/classic-en).
The four stock files remain in their separately approved data directory. To make
a complete external pack with those same bytes and notices:

```sh
python3 tools/stage_bundled_content.py build/content/classic-en
```

Select `build/content/classic-en/content.json` with **Start package**. The source
presentation directory by itself is not an external mount; embedding and staging
both compose its manifest with the four approved stock components.

## Provenance and scope

The stock rule and city-name data comes from the user-approved redistributable
`codex/classic-menus-civilopedia` revision
`03b586456fd42f3c55a4533deff65f190eb30753`. Its conversion receipt and original
copyright/license remain intact. This approval explicitly excludes that branch's
Civilopedia content, which is not imported. Conversion does not relicense stock
data under MIT.

English presentation is authored in this cleanroom repository under its license.
The text ledger records reused repository presentation strings against revision
`58e98c54` and independently authored entries. Original GAME, MENU, PEDIA,
DESCRIBE and COUNCIL prose is absent. Civilopedia describes mechanics rather than
reproducing historical articles; improvements/wonders use the P08 effect facts
without duplicating those facts in an additional description. Council captions
are shared across eras and do not claim original dialogue or original films.

Graphics, fonts and optional sound/video use the desktop's separately pinned
asset packages and notices. Missing optional movies retain their existing UI
behavior. This inventory covers registered desktop consumers. See the
[M5 audit](../m5-acceptance.md) for integrated editor, menu and media results.
Browser and additional-platform delivery stay deferred.

## Saving and evidence

Plain single-player native content uses [OC2DNC01](desktop-native-content-save-format.md)
for exact manual saves without the automation launcher. Hotseat uses OC2DHT and
requires authentication again after restart. Script-bearing saves retain their
separate approval and task-metadata requirements. The supported checkpoint domain
excludes pending founding. After standalone single-player manual or scenario
autosave loading, **Edit world → Scenario parameters** can export accepted edits
as a new package. See [save and export semantics](desktop-native-content-save-format.md).

The [M5 work record](../m5-desktop.md#bundled-standalone-english-desktop) records
production-reader tests and actual desktop entry/cold-restart evidence. These
are cleanroom integration regressions, not independent original-game observations.

## Local form and help bindings

The selected text locale supplies two desktop forms. Both declare choices
`accept` and `cancel`. A missing default inherits Accept, while a null default
requests neither button. An input can use its matching parameter, omit the
initial to inherit it, or supply a typed literal for the draft. Focus never
submits the form. Apply validates against the live seat and current operation.

- `hotseat.join-name` takes the `leader` text parameter and input. The optional
  length limit is 1–23 Unicode scalar values. The form cannot change the limit
  on password input. N04 retains the accepted name if a later step is cancelled.
- `options.graphics` uses matching Boolean parameters and checkbox inputs for
  `throne`, `diplomacy`, `heralds`, `advances`, `council` and `wonders`.
  The six bindings remain compatible with older packages. The desktop
  supplies true for `heralds` and shows only the five editable choices.
  Cancel discards the unsubmitted draft.
- Event help uses interaction subjects `events.events` for the overview and
  `events.<word>` for each S03 trigger and editable action, with its output word
  in lowercase. These topics take no parameters. Consumed is a status.
  In the event editor use **Selection help** for the selected action, trigger
  or overview, and **Trigger help** or **Action help** for a proposed kind.

The complete bundled profile requires both forms and all topics. Earlier
archives and partial packages without the forms use local controls. Captured
classic HELP sections come from saved resources. The desktop no longer
displays the old HERALDWARNING prompt or the animation switch.
