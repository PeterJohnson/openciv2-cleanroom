# Native scenario briefing interaction

The desktop native scenario profile consumes the selected locale's `documents`
and `text` catalogs for S01 briefings. `ScenarioBriefingContent` resolves the
selected manifest scenario ID, validates unique briefing associations and message
IDs, and retains both source receipts. A missing association selects the registered
`scenario.loaded` message in the same locale; a missing required message rejects
before starting the candidate. A filename never selects another native briefing.

This consumer validates the selected message against the S01 signature below.
It does not establish completeness of unrelated messages, credits, labels, help,
facts, menus or the other native runtime services. See the [desktop audit](../m5-acceptance.md) for their coverage.

Available parameters are `name` (text), `technologyParadigm` (integer), `start`
(text) and `end` (text). A message declares the subset it uses. Unknown parameters,
wrong types and undeclared references reject. `name` is the selected scenario ID;
this manifest version has no separate scenario display-name field. The owner
supplies the raw technology paradigm and F04-converted dates, formatted with
the selected native `calendar.*` labels. Annual and monthly labels are consumed
only when formatting those dates; classic labels are not consulted. Text/title/choice
runs concatenate literally once: Unicode, whitespace and strings resembling
classic `%STRING0` tokens are never expanded again.

The registered choices are `continue` and optional `reselect`. `continue` must
exist, and IDs must be unique. Their result mapping is owned by S01, independent
of array order and translated labels: continue accepts; reselect restarts setup
only when the host's retry question is accepted, otherwise cancels. Default
choice may name a declared choice or be null; absent/null leaves the owner's
Continue default. Defaults never submit a decision. Authored input fields are not
part of this interaction and reject. Other choices cannot manufacture mechanics.

## Desktop selection and persistence

The setup screen's **Start package** action selects a native content manifest.
Missing pinned base manifests are requested explicitly. There is no adjacent
pack/script discovery. The resolver validates every pinned identity and contained
file; the host captures its exact reads before setup. When multiple complete
locales exist, the user selects one across all five localized components. A
separate scenario choice lists declared nonnull starting worlds.

The package supplies world, gameplay, events, briefing, city names/preferences,
registered native text consumers and bound sound resources. A scenario declaring
`ruleSource: "package"` installs native rule definitions/names without calling the
host rule/label loader. Omitted/`"host"` keeps the existing hybrid rule selection.
Package-rule scenarios may leave the classic-content folder empty. In that case,
the desktop retains explicit absences for classic text, sounds and council movies
without searching the filesystem. Selected stock sound fallback remains available;
native catalogs supply the registered text/name consumers. The save directory is
only the logical path base and output location. An explicitly supplied content
folder keeps the hybrid resource behavior. In the
hybrid profile, native unit events can bind an unnamed installed classic
unit through the selected package's explicit compatibility mapping, after validating
the complete native rule catalog. This supplies identity, while the installed
classic rules continue to supply gameplay operands and names. That hybrid profile
is intentional; omitted/host rule selection still requires a classic-content
folder. The no-folder path supports authored packages with complete required
inputs; it does not supply a redistributable base catalog. Optional rules selection must match the
package's captured gameplay identity. Native sounds decode the bound resource
bytes; no classic filename search is used. The desktop stock music provider maps
logical tracks to the [selected playlist](desktop-options.md#settings-and-launch).
Unavailable tracks retain the
media contract's skip policy.

Single-player scenario starts write `Single-Scenario.oc2save`. Loading a native capsule
writes `Single-Loaded.oc2save`. Load distinguishes the capsule magic and routes through
`LoadScenarioContinuation`, including classic-mode packages. Exact sources and
selected locale survive removal of the original mounts. Failed/cancelled package
selection or a damaged save preserves the active game. Desktop native owner/task
checkpoints and producer-free replay now have separate retained-state profiles;
see [scenario checkpoints](desktop-scenario-checkpoint-format.md) and
[replay](../replay-format.md) for their admitted operations and limitations.
