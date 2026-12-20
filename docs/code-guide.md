# Reading and extending the source

For current desktop scope see the [M5 audit](m5-acceptance.md). Component
notes below also describe earlier implementation stages. Their open caller
lists record the limits of those individual changes.

Open `OpenCiv2.slnx` at the repository root for the headless core, CLI and tests.
Optional solutions in `solutions/` add the desktop application, Lua, SQLite and
performance probes. SDK/runtime/package versions are pinned centrally.

Read the owning behavioral specification and [architecture](architecture.md)
before changing a gameplay operation. The [coverage inventory](testing/coverage.md)
links supported APIs and tests; [implementation milestones](implementation-plan.md)
identify what remains. Contracts describe ownership and partial failure as well
as successful results. Required file/wire layouts are explicit codecs, never
runtime object layouts.

Whole-calculation extension ownership is described in [rule-calculations](rule-calculations.md):
`RuleCalculationBindings` dispatches optional C08 upkeep, shared C03/C04 building
content and C04 happiness; Formats binds/archives sources, while the optional Lua
adapter implements the guarded calculation profile. C# remains the default.

`Base/ClassicAssetKind` and `ClassicAssetTarget` are the shared semantic source
selections; moving the kind from Formats does not change OC2GFX01's numeric
encoding. `Formats/Graphics/ClassicAssetRouting` maps S04 rule/city/miscellaneous
choices to those targets, including connected Hills48…63 and Mountains32…47.
Legacy replay tags retain the former admission restriction; new live requests
always use the resolved mapping. `Contracts/IRuleAssetSource` is a trusted read-only
child query issued by `SinglePlayerGame.RuleAssets`. It requires the active
advance/unit/improvement/terrain parent session and exact revision, uses staged
names/category/epoch and captured rule-file context, and rejects publication
callbacks. It returns the parent marker row separately from the source cell;
that is metadata, not permission to read an out-of-range marker array. Queries
do not publish world revisions, read files, record commands or grant editing
capabilities. Graphics mutation, resource capture and UI binding remain separate.

`Formats/Graphics/ClassicAssetLayout` owns S04's twelve source-sheet layouts,
family filenames and bulk-import cell order, including unused picker cells.
`ClassicIndexedSprite` retains owned logical palette slots and transparency.
`ClassicAssetSheet` imports indexed BMP/GIF pixels through the bounded existing
sheet decoder, applies the classic palette offset, preserves initialized colors
outside the imported range, extracts normalized sprites, paints live extents and
encodes shield markers and deterministic original-readable BMPs. It also reads
unit markers and the two unnormalized EDITORPT backdrops. `ClassicAssetFamily`
retains accepted sprites/offsets, publishes independent bulk imports and composes
the selected writer, including the separate technology/building ICONS scopes.
`ClassicAssetFile` resolves scenario BMP/GIF then home GIF, diagnoses unavailable
sources, and prepares owned BMP bytes for `IExportFileStorage.ReplaceAll`.
The sheet-export host below supplies the exclusive asset context and retains
accepted resources even when file output fails. The pixel host and controls below
now join accepted drafts to this writer; independent sheet interchange remains separate.

`ClassicPixelEditor` owns the source-pixel working draft: fixed-point line/dot
strokes, clipped brushes, keyed undo swaps, palette/swatch operations, marker
overlays and fixed-extent import refresh. `ClassicPixelColors` is shared explicitly
within an editor owner; there is no process-global mutable palette selection.
Single import remains staged, while refresh after a separate family bulk import
cannot undo accepted sprites when the pixel draft is cancelled. `Snapshot` is
for preview only. P03 now resolves S04's encoded OK pair as logical palette9→7
using an independent original-editor observation. `PrepareAcceptance` applies
that conversion without publication. The host below repeats it over owned input
after current-selection validation.

`ClassicAssetSnapshot`/`ClassicAssetArchive` retain accepted families as immutable
native data. `ClassicAssetArchiveCodec` writes OC2GFX01 with exact live dimensions,
keys, palettes, editor backdrops and all 64 unit offsets; opening a family gives
a mutable copy. Its cumulative pixel budget counts every encoded occurrence.
`ClassicGameplayResources` now carries this archive through wave/folder updates;
OC2GRC02 adds it to desktop saves while empty graphics preserve OC2GRC01 bytes.
Native replay freezes initial graphics in OC2ENV03; ordinary media retains them
through OC2GRC02. `DesktopGraphicsJournal` matches explicit publications to v29
unit-import frames and rejects untracked changes, even if subsequently restored.
`DesktopGraphicsReplay` applies and verifies the same owned resource chain without
source access. Rendering refresh remains separate from persistence.

The [desktop art selection](content/desktop-art.md) belongs to each game.
`GraphicsPreferences.Artwork` holds the local installation and next-game
choice for all three families. `DesktopBases` resolves the explicit launch
choices or the local draft and captures the selected unit WAV and article
leaves. `ClassicBases` in OC2GRC09 and OC2ENV10 stores these inputs separately
from the F03 text closure, S02 waves and published edits. The S01 candidate
holds event audio until installation and hotseat reveal. `DesktopStockMedia.SelectArtwork`
resolves artwork acquisition policy.
Generated games and the F06 content callback capture an immutable
`Platform.Native/ClassicArtwork`. Setup receives its read-only selection.
`MapArtSelection` maps indexed files and optional data-only PNG bindings
to renderer and desktop keys. PEOPLE supplies full and compact portraits.
The desktop owner exposes `BaselineArt` alongside the mutable editor archive.
OC2GRC08 and OC2ENV09 carry admitted bytes and rejected logical identities
separately from that archive. The restored resolver never opens live files.
The graphics profile itself stays local. Native package export retains
its existing explicit resource roles.

`MapArtSelection.ApplyAccepted` layers UNITS, CITIES and accepted terrain over
the owner's fixed baseline selection. CITIES maps all 48 style/size/wall
variants, all 16 flags, fortification/fortress/airbase sprites and owner-tinted
occupied airbases.
Exact transparency keys and live extents are preserved. S04 bulk imports do not
refresh city markers or civilization colors: these remain from the selected
baseline, with stock defaults when absent. The archive conveys no city-anchor
or civilization-color mutation. `SinglePlayerView` uses the existing art-selection
refresh to invalidate renderer caches, restore removed families and recover after
a canceled candidate. `MapArtSelection.AcceptedTerrain` maps TERRAIN1 bodies,
resources and details, plus TERRAIN2 rivers, Forest, Hills, Mountains, mouths and
coasts. Separately loaded blend/fog sprites remain baseline art. `MapArtSelection.Load` also loads
ICONS cursor/grid/radius/disorder/explosion sprites. `AcceptedIcons` layers the
accepted cursor and eight explosion frames while retaining the other baseline
images. `RuleIconBindings` adds the 20 technology category/epoch and 66 building/
wonder keys shared by classic sheets, native selections, accepted archives and
the pinned atlas. `RuleIconSource` reads the selected art with cached stock fallback;
`RuleIconControl` owns disposable UI bitmaps. Rule editors show staged icons and
city reports show production/facilities without acquiring new query authority.
City views invalidate on art revision while retaining names and command targets.
Broader research/encyclopedia presentation and city import authority remain separate.

`Formats/Content/NativeCreditsContent` admits the selected documents locale's P10
credits, preserving authored identities and ordered literal blocks. Missing records
and empty blocks stay distinct. S01 retains separate briefing/message validation.
`Formats/Classic/ClassicCreditsText` maps the four standard IDs through F03 mode-1
lines; EOF and an @ line terminate, while read failure is a diagnostic. One leading
caret selects heading emphasis. It closes each owned stream and bounds imported
text to 65,536 lines / 1,048,576 characters; these are safety limits, not original
buffer emulation. `Platform.Native/ClassicCreditsResources` uses frozen search/home
bytes and explicit absences. Legacy archives diagnose uncaptured credits without
filesystem fallback. The existing text envelope needs no format revision.
`SinglePlayerGame` and `HotseatGame.PrepareCredits` apply owner readiness and
normal-seat gates without game commands, rules queries or RNG draws. Desktop
reference attachment selects native records before considering classic resources;
an empty native catalog never borrows classic credit text. `CreditsView` presents
standard and authored choices, releases content on close/detach/handoff and yields
to the actual turn deadline. Repaint and navigation do not advance the game.

`Formats/Content/NativeEncyclopediaContent.Load` admits the selected locale's
native encyclopedia against an installed `RuleDefinitions` snapshot. Authored
topic IDs, titles and literal prose remain separate from rule IDs, slots and
current names. `NativeEncyclopediaCatalog.Topics` retains authored entries;
`Entries` and both `Find` overloads expose only P08 list-eligible identities.
Every eligible rule requires one topic, including null-body unavailable prose.
Disabled-rule topics may be retained, but cannot become an eligible link target.
Concepts have null subjects and distinct IDs even when their titles match.
Scenario policies are inert content metadata, not disclosure permissions; their
application belongs to the reader. Reload the catalog against changed rules;
failed admission publishes no replacement or retained stale bindings.
`oc2 content validate-encyclopedia` validates this boundary and reports selected
source ownership/hash and counts. Classic input uses the adapter below; content
selection and desktop navigation retain their separate host boundaries. The page and
observer adapters below compose this catalog with current facts and private knowledge.

`Formats/Classic/ClassicEncyclopediaContent` reads P08 indices and authored prose/
facts through the existing F03 resolver. Category entries carry rule item and
description IDs separately; section receipts identify selected home/scenario
sources, with null for absent sections. Repeated names retain distinct identities.
`Description` counts headers after the selected index section, then preserves
untrimmed prose and the 4,095-character limit while omitting leading-semicolon
comments. `TextReader.ReadUntrimmed`
shares provider validation without changing the normal token/edge-trimming path.
Improvement, unit and advance fact readers retain their different marker rules,
all mandatory reads and the expiration-prefix spacing. Malformed indices, missing
required terminators/rows and selected empty unit facts reject safely; scans have
a 16 MiB budget. Results own their text and every used stream is closed.
The caller supplies current rules, label 704 and the terrain abbreviation profile;
the nominal `Gls` mapping remains a contract question. Desktop authored-page
composition uses the host adapter below; browsing controls remain host work.

`Platform.Native/ClassicEncyclopediaResources` binds these readers to owned text
inputs. `ClassicGameplayResources.Capture` freezes DESCRIBE/PEDIA in the selected
language, including absences in search/home/scenario directories. Its constructor
still accepts older envelopes: `IsCaptured == false` and nullable presence values
distinguish unknown input from a file known to be absent. Such archives remain
loadable, but Civilopedia reads report the uncaptured-input condition. No restored
path authorizes a filesystem read. `Policy` applies P08's distinct Scenario-flag,
directory and resource-presence gates; ordinary facts and concept descriptions
keep their separate behavior. Empty scenario files count as present, while the
existing F03 resolver may still obtain a missing section from home.

Accepted scenario-directory preflight extends the text closure with new inputs
before folder creation. Existing bytes and absences stay frozen; resolving a new
relative path retains the saved working identity even if that directory vanished.
`ClassicTextSnapshot.RetainFirst` bounds replay unions without replacing earlier
inputs. Ordinary/native recordings retain those unions independently of later
resource publications. This adds text rows within existing OC2TXT01/OC2GRC01/02
envelopes; it does not change their formats or require old saves to invent inputs.
`DesktopClassicGameplayContent.Encyclopedia` exposes the current captured source
for page preparation. The owner context below supplies active observer knowledge;
Desktop browsing uses `EncyclopediaView` below.

`Query/EncyclopediaRuleFacts` prepares immutable P08 numeric facts and relationships
from installed `RuleDefinitions`. It takes no world, player or RNG, never loads text,
and never invokes gameplay calculations. Unit values use signed bytes with HP/10
and movement/3; building costs/upkeep remain unsigned. Terrain facts retain the
base grassland shield exception, work-result precedence, road claims, resource
links and comparison label IDs with exact ordered typed format arguments.
Advance facts retain repeated prerequisite slots, unfiltered ordered dependents,
their other prerequisite, and wonder expiration identities. These relationships
are independent of whether the content catalog admits a navigation target.
The technology graph visits at most 100 nodes while retaining every nonnegative
edge, including repeats and cycles; it does not assert observer possession.
`Session/ResearchReference` now consumes these facts for existing private research
Help, including costs, scaled unit statistics, building/wonder facts and advance
dependents. It prepares one rule snapshot; later requests see changed custom names.
`Formats/Content/NativeResearchInformationText` supplies selected native notice
and fact fragments to this renderer and `Session/SinglePlayerResearchPresentation`.
The Session content context carries the binding; recipients, semantic operands,
discovery effects and prepared choices retain their existing owners. The reader
caches parsed fragments only. See the [text profile](content/data-format.md#research-notices-and-rule-derived-help).
Native page adapters and desktop browsing are described below.

`Formats/Content/NativeForeignText` provides P07 report/navigation fragments to
`ForeignMinisterOperation`, the S02 veto in `ForeignContactOperation`, and
`SinglePlayerIntelligence`. The latter renders immutable prepared embassy facts
for report, emissary and city-mission windows. Appraisal/disclosure and private
interaction ownership stay in their existing operations; text lookups add no
world queries. See the [native profile](content/data-format.md#foreign-minister-and-embassy-reports).

`Formats/Content/NativeAudienceText` binds selected V05 reception, conversation,
audience-offer and gift fragments through the local operation context. Session
interaction adapters retain their numeric choices, and the diplomatic/emissary
presenters retain scoped notices and branch operands. Shared reception callers
pass the same context; the binding adds no Core behavior or checkpoint support.
See the [audience profile](content/data-format.md#audience-conversation-and-gifts).
`Formats/Content/NativeDiplomacyText` supplies the remaining local V04/V05 choices
and notices: treaty/technology bargaining, favors, aid, border and attack
permission, and war/contact announcements. Every existing attack adapter now
carries its current operation context. Private versus viewer delivery and all
mechanic ordering stay with their existing owners. See the
[diplomacy profile](content/data-format.md#remaining-local-diplomacy).
`Formats/Content/NativeMovementText` supplies existing movement, trade, village,
combat and capture notices plus landfall, long-move, caravan, expulsion/fatigue,
palace and captured-technology choices. `OperationContext` carries the selected
reader; Core owns choices, disclosure, effects and checkpoint eligibility.
See the [movement profile](content/data-format.md#movement-trade-combat-and-capture).

`Formats/Content/NativeUnitActionText` supplies founding, disband, airlift,
terrain-work/rule explanations, ransom and lifecycle text through the same selected
operation context. Queries receive the reader only after ownership/token admission;
structured rule-result fields and all response values remain unchanged. This adds
no checkpoint support. See the [unit-action profile](content/data-format.md#native-unit-actions-and-lifecycle-text).

`Formats/Content/NativeProductionText` supplies C06 choice/quote descriptions,
settler abandonment, C07 cargo menus/reports and V07 part choices. The local
operation context carries its reader; Core retains numeric replies, captured
quotes and all effects. Joined native cargo reports have an aggregate text bound.
See the [production profile](content/data-format.md#native-production-transactions-and-city-turn-choices).

`Session/EncyclopediaContext` is the trusted host's explicit preparation boundary.
`SinglePlayerGame.PrepareEncyclopedia` and `HotseatGame.PrepareEncyclopedia` copy
current rules, labels (including null versus empty), Scenario mode and only the
active observer's own advance membership. Native scenarios rebuild the catalog
from retained bytes against the current rule snapshot, preserving selected source
receipts, authored topic IDs and policies. Invalid replacement content fails
without changing the world, RNG or an earlier owned snapshot. No file access or
editor capability is required. Uninitialized/stopped owners and in-progress content
edits have no context. Hotseat additionally rejects unauthenticated handoff,
password changes and temporary access to a different seat's private interaction.
`IDesktopGame` exposes this preparation port; desktop owners return no context
when disposed, and hotseat also respects its concealment/restoration/suspension
barriers. An old context is historical data, not a capability. The Civilopedia screen
must clear private snapshots/history on revocation and refresh against a new binding.
The native source-policy adapter and desktop controls are described below.

`Session/EncyclopediaPages` composes immutable detail pages and technology graphs
from that context and an explicit reader of already decoded authored text. It
uses current rule names, stable topic IDs, label null/empty distinctions and the
observer's own known-advance set. Prerequisites, other requirements, expiration,
terrain work and resource links retain rule identity even when a target is absent
from the eligible catalog; absent targets remain named but non-navigable. Authored
paragraphs and selected fact fragments stay literal and ordered. Resource comparison
labels accept literal text, `%%`, sequential `%s` and `%d` with typed arguments;
unsupported printf forms produce a diagnostic.
Prepare pages explicitly before display. A failed preparation publishes no page and
does not invalidate an earlier owned page. Drawing/navigation need no live query.
Source adapters must apply classic/native policy and fact selection before supplying
text. `DesktopEncyclopedia` now supplies the classic adapter from captured resources:
DESCRIBE associations/prose, ordered PEDIA facts and expiration text retain the distinct
scenario gates. It uses active rule names and does not guess the optional Gls suffix.
The desktop owner invokes this provider only after context admission; each book keeps
its selected immutable resources. New books see accepted resource replacements. Package
catalogs use `Session/NativeEncyclopediaPages`. The bundled manifest can
opt into classic articles. With classic rules, the selected base supplies
only compatible sections under F03 and P08. A scenario index owns its
subjects, including renamed ones.
That adapter loads the selected locale through `Formats/Content/EncyclopediaTextContent`
and the [semantic text registry](content/encyclopedia-text-profile.md). It applies
native scenario policies, typed resource facts and current names for disabled authored
links. `FindAuthored` exposes those names without changing `Find` eligibility.
`BindMissingSubjects` fills only absent snapshot IDs from validated native slot
mappings for the hybrid host. Runtime rules are unchanged. Native text and mapping
receipts survive the existing content archive; no new save format is introduced.
Desktop browsing uses `EncyclopediaView` below.

`InteractionOption.Illustration` is optional public `RuleIllustration` metadata.
`Session/ResearchIllustrations` captures technology category/epoch or unit/building
slots while preparing V03 questions. It neither changes offered values nor looks
up pictures. Native owner options use a local record-version discriminator, and
local JSON checkpoints use an optional typed object. Absent metadata stays absent
on legacy restore. Execution audit hashes deliberately exclude cosmetic illustration
metadata; native owner bytes and their integrity hash retain it exactly.
`App/RuleIllustrationView` resolves the selected art without owner queries.
`InteractionDialogView.RefreshArt` walks the visual tree because choice images live
inside button templates; it replaces pixels without rebuilding buttons, their
captured reply identities or current question. Missing images leave labels usable.

`EncyclopediaPages.AdvanceClassification` exposes category/epoch metadata from the
book's owned rule snapshot, without rereading content or current world state.
`App/EncyclopediaIllustrationView` captures only public topic/classification values;
it resolves artwork through `RuleIconSource` and holds no private book. Page headings,
related links and technology-tree nodes use it. Explicit graphics refresh replaces
only image controls; prose, selection, scroll/history and retained research decisions
remain intact. Illustrations do not perform owner queries or source reads during
layout. Missing artwork does not erase the page. `RuleIconBindings.LogicalSize`
distinguishes 36×20 ICONS bindings from the seven governments' 34×34 portrait bindings;
native art admission uses those extents rather than a shared icon-size assumption.

`App/EncyclopediaView` displays prepared topics, literal descriptions, fact rows and
technology prerequisites. Category/search filtering and Back/Forward history retain
stable IDs; layout does not query the owner or recapture text. Preparation failures
leave a previous detail page visible, while a failed whole-book refresh clears the
old catalog/history. `SinglePlayerView` opens the book explicitly, invalidates it when
the observed world revision changes, and discards it on editor/control changes,
private decisions and hotseat concealment. Native timer expiry also clears it before
the next game pump. Detaching the control releases its book and history. This view
does not pause gameplay clocks or grant any new observation authority.

`Contracts/EncyclopediaSubject` encodes an informational rule reference as a canonical
`CommandValue.Text` target (`oc2:encyclopedia:{advance|unit|improvement}:<slot>`).
`ResearchGoalInteraction` supplies it for real Help pages; improvement zero remains
unlinked because P08 excludes it. Research selection/completion and nested contact
checkpoint validation accept only the retained subject, while preserving legacy
null targets exactly. Existing interaction codecs retain the text without a schema
change. `InteractionDialogView` captures the dialog identity and subject in its link;
`SinglePlayerView` rechecks the current pending interaction and uses normal owner
admission. It overlays the book above the disabled question, restores focus on Close,
and discards the book on a different decision or observer. A target is not an
observation capability and cannot bypass hotseat gates.

`ClassicAssetImport` owns an S04 image picker: classic filename/type admission,
source identity and palette, cell preview, single draft import and confirmed
bulk publication. Invoke the pixel draft's `BeginImport` before opening a chooser
to restore its remembered paint tool even on cancellation or load failure. The
selected source cell never substitutes for the owner's current live target. Bulk refresh preserves draft dimensions/markers and survives
outer cancellation; it does not write sheets. `ClassicAssetImportFile` captures
an explicit native path within the 4 MiB input bound, translates separators and
releases the file before returning. These are data/workflow helpers, not host
editing authority. The trusted bulk UNITS port below supplies parent-session
admission and resource publication. Its desktop bulk picker is described below;
the pixel child below stages single-image imports until Apply.

`Session/RuleAssetImportHost` adds `IRuleAssetImporter` for current staged advance,
unit, improvement and terrain parents. The request resolves through `RuleAssets`;
its confirmed bulk import preserves other sheet kinds and publishes an owned
archive independently of parent Cancel. Shared callback guards prevent editor
reentry. Replay v30 captures the resolved target, source and parent draft and
provides an isolated `AssetArchivePublication` consumer. `DesktopRuleAssetImporter`
binds the port and inert previews to all ordinary and native owner entry paths. `DesktopAssetArchiveSource` shares bounded first-sheet
initialization with unit-only imports; accepted resources take precedence over
files. Mixed v29/v30 journals track each accepted sheet and audit source archives
against prior publications. Native saves and ordinary/native replay retain the
complete archive. `RuleAssetImportPanel` exposes supported image groups in the
technology, improvement and terrain rule panels. It captures the staged parent,
marks source cells omitted from bulk import, requires explicit confirmation and
cancels late chooser completions on close, parent Cancel or detachment. The
parent fields/export stay held while the child is open. The existing native file
picker and exact indexed preview are shared with units. The pixel child below
uses this current target; unsupported marker rows remain unavailable.

The standalone City graphics section uses the same importer with `RuleAssetParent.City`,
session zero and a current world-editor revision. Inspection requires enabled idle
editing and maps all 48 city rows and 20 miscellaneous choices through S04 routing.
Import holds gameplay only across source/publication callbacks, releases the hold
on failure, and keeps accepted groups when the browser closes. Replay v31 records
these city requests; older replay readers cannot interpret their authority. Desktop
controls offer the 48 cities, four fortification/airbase sprites and 16 live flags,
with all 18 flag source cells available for preview. Native cold saves and mixed
ordinary/native graphics replay retain their accepted resources. No image export or
pixel acceptance is implied by bulk publication.

`Session/RuleAssetExportHost` separately authorizes classic sheet output from an
admitted current asset selection. It freezes the accepted archive, keeps the
parent draft intact and holds the standalone city owner during callbacks. Missing
backdrops load only installation `EDITORPT.GIF`, preserving raw color9. A failed
load or atomic file replacement reports failure without changing accepted images.
`ClassicAssetFile` retains the existing source-sheet fallback and scoped writers;
exports never use an unsubmitted preview or create a GIF/backup file.

Replay v32 records the selection, archive, ordered file reads, write outcome and
attempted output hash. Replay reruns composition against those inputs with isolated
storage and never reopens recorded paths. Version37 permits the complete four-read
trace (EDITORPT plus scenario BMP/GIF and home GIF); tapes with at most two export
reads keep their legacy encoding. Older readers reject the extended version.
`DesktopAssetExportStorage` bounds reads
before allocation and uses native prepared replacement. The unit and generic asset
ports expose `IRuleAssetExporter`; their shared `AssetSheetExportPanel` shows a
separate destination confirmation and retains accepted images on cancellation or
failure. Native saves still use the lossless graphics archive independently of BMP
output. Pixel acceptance uses the dedicated host below; independent exported-sheet
interchange remains separate.

`Session/PixelAssetEditorHost` supplies `IPixelAssetEditor` only to trusted desktop
owners. It validates the exact staged selection/revision, whole source archive
identity, bounded owned pixels/extent, reserved palette entries and 64-row marker
backing. A nested bulk import may replace the live sprite with a different size or
key; the outer draft preserves its original extent/key, as S04 requires.
It applies P03's logical9→7 conversion, publishes the selected sprite/palette and
UNITS marker, then attempts the scoped classic BMP writer. Output failure retains
accepted resources and reports `asset_output_failed`; parent Cancel cannot undo
them. Non-unit rows >=64 are unavailable because S04's original offset read would
exceed the defined backing; no adjacent state or invented marker is supplied.

The [original five-family observation](m5-desktop.md#original-asset-interchange-and-capture-key)
resolves S04 OK's accepted-target key as the normalized top-left working
pixel. `ClassicPixelEditor.NormalizeAcceptance` now samples that pixel after
logical9→7 conversion. Existing graphics archives retain their recorded keys.
Replay v38 carries a per-frame capture flag; v36/v37 inputs retain their legacy
incoming-key behavior exclusively during replay, including mixed old/new histories.

Pixel replay (introduced in v36) captures the owned final draft, selected target, source archive,
publication hash, file outcomes and world/parent audit. Pixel frames count against
both recording and decoding budgets. `DesktopGraphicsJournal` permits first-read
initialization of the selected sheet, UNITS and missing selected backdrops only;
removing those additions must recover the exact previous archive hash. Source-free
replay composes against recorded reads without opening or writing recorded paths.
Native graphics archives already preserve accepted pixels, keys, palettes, markers
and backdrops; unsubmitted drafts are intentionally not checkpoints.

`DesktopPixelAssets` binds both existing desktop import adapters to this capability.
`PixelAssetPanel` offers pointer painting and a logical palette, numeric pixel/color
controls, tools/brushes, undo, clear, replace/swap, unit markers, staged single-image
import, Apply and Cancel. A per-content-owner color selection is shared across
children. Close/detach invalidates asynchronous import completions. Competing
parent-level import/export controls remain disabled while the child is open.
Within its picker, explicit bulk confirmation uses the existing unit/generic
host command, then refreshes the same draft/undo from the new accepted target.
The original extent/key and both marker values survive this refresh; the selected
source cell never replaces the target selection. Bulk publication writes no sheet
and survives pixel or rule Cancel. `PixelAssetPreview.AcceptedSprite` supplies the
owned raw target for this refresh, independently of its backdrop-composed preview.
Cursor bulk import stays disabled. `RuleAssetImportPanel.Targets` exposes a separate
host-filtered target selector for city styles/sizes/variants, flags and miscellaneous
images, explosions/cursor, terrain details, Forest/Hills/Mountains variants,
rivers/mouths and coasts.
The selected target remains independent of the imported source cell. Pixel drafts,
file selection and output confirmation lock the selector; changing selection
invalidates abandoned child work. Unsupported targets remain filtered by host
admission. Original pixel-window layout fidelity remains separate work.

`Session/UnitAssetImportHost` supplies a trusted bulk-import command under the
current unit-rule parent and exact revision. Its host services read an immutable
archive containing current UNITS state and publish a fully prepared replacement.
All 63 sprites change; markers, optional editor backdrops and other families
remain. Archive limits are checked before publication, and parent Cancel retains
accepted imports. The command opens no paths and writes no sheet files. Ordinary
and native owner replay v29 capture the source archive, input bytes, result,
output identity and unchanged rule/world audits; replay publishes owned archives
through an isolated callback. `DesktopUnitAssetImporter` binds this port on
generated, loaded and restored single-player owners. It reads accepted graphics
first, initializes missing UNITS through bounded classic fallback and publishes
to gameplay resources without sheet output. `ClassicAssetPalette` supplies
P03's initialized mode-0 colors. The resource journal verifies source continuity
and ordered publication; native saves and map refresh consume the accepted
archive. `UnitAssetImportPanel` binds this operation in desktop unit rules,
with inert cell previews and a separate all-63 confirmation. `AvaloniaAssetPicker`
captures at most 4 MiB and preserves the full classic path used by filename/type
admission. `IUnitAssetPreviewSource` rechecks the parent's captured revision before
reading source data and retains the current initialized palette. Previewing does
not publish, record a command or grant sheet-output authority. Closing, parent
cancellation and detachment discard pending picker completions. Single-image
pixel acceptance uses the separate child described above; generic imports own
the other supported asset families.

S04 technology-rule drafting lives in `Core/AdvanceRuleEditor`; it stages names
and fields, preserves Enabled on Apply and uses `RuleNormalization` for disabled
prerequisite chains. `Formats/Classic/RuleWriter` owns CIVILIZE vocabulary/output
and byte-preserving section replacement. `Formats/Classic/RuleFile` prepares the
S04 home/scenario output and publishes through `IExportFileStorage`;
`IO.Native/ClassicStorage` stages complete output before publication. These
components do not grant editor authority or refresh a running owner's rule identity.
`Session/AdvanceRuleEditorHost` supplies a separately issued trusted owner port,
revision/session checks, shared content-editing holds, clamp acknowledgment and
accepted output-failure outcomes. `RuleEditorStorage` records bounded
source bytes and publication outcomes; replay uses them without filesystem access.
Native owners retain initial and live rule snapshots separately. `RuleContinuationCodec` v2 and `ScenarioContinuationCodec` v3 carry initial/live
identities and exact definition carriers when tables change. The native load
profile restores these tables without F03 normalization, then checks rebound
providers before gameplay. Dynamic autosave storage retains edits in `.oc2save`,
including builtin-mode edits and owners restored from capsules or native saves.
`TribeRuleState` captures signed installed styles/personality separately from
tribe definition defaults. `RuleContinuationCodec` v3 and
`ScenarioContinuationCodec` v4 carry those 21 rows when they differ, using the
fixed-size `TribeRuleStateCodec`. Scalar-only edits trigger capsule autosaves;
ordinary and hotseat loaders restore them before F06 effects. Native definition
loading restores government0 titles directly because classic override triples
cannot encode that row. Tribe command/replay/UI integration remains separate.
`App/AdvanceRuleEditorPanel` owns desktop row inputs over that port; it stages
names and six fields, preserves independent unsubmitted inputs, and exposes
correction, cycle-repair, backup and output-failure results. `DesktopAdvanceRuleEditor`
binds native storage to generated, loaded and restored owners. Closing cancels the
exclusive draft. Icon/asset editing and standalone native rule/text resources
remain open.

`Core/ScenarioEventUnitNames` owns S04's four-field unit-name propagation over
shared S02 string identities, without changing selectors or compacting the pool.
`Formats/Classic/UnitRuleEditor` calls it for changed types in ascending order,
exports changed events before publishing rules and reports expected export failure
while continuing. Its owned drafts keep full 32-bit flags in Formats; only named
abilities enter gameplay tables. `RuleCompatibility.CaptureUnitFlags` supplies
initial metadata, and Apply publishes its replacement on the live table lifetime;
`ClassicUnitRuleApply.RetainedFlags` also returns an owned snapshot. Metadata survives
rule-input rebinding, native process versions3/4 and definition carriers in ordinary
and scenario F06 capsules. An explicit zero override prevents reimporting cleared
bits. Fresh-game replacement drops the old table association. Numeric bounds belong to setup, while Apply uses
the live road multiplier; no existing unit damage or movement is rescaled.
`ClassicRuleWriter.EncodeUnits/ReplaceUnits` emits signed-byte UNITS values and
lower-15 ability positions; `ClassicRuleFile.PrepareUnits` uses the shared staged
RULES/BAK path. Metadata-only drift selects continuation autosaves; full native
owners and existing replay audits retain it. `Session/UnitRuleEditorHost` supplies
an exclusive trusted draft with owned row/advance choices and captured RULES/EVENTS
contexts. It validates raw choices before narrowing, acknowledges corrections,
then reconciles native event media and exports renamed events before publishing
rules. Both file outcomes remain independent. Native event names retain matching
resource bindings; an aliased changed wave filename selects classic fallback.
Replay v24 records both outputs and world/draft/media hashes without filesystem
access. Earlier tapes retain their versions. `App/UnitRuleEditorPanel` stages
all fields and names and hosts a cancellable abilities child. Domain changes
only alter holds/range visibility. `DesktopUnitRuleEditor` binds qualified rules
and scenario event storage on generated, loaded and restored owners. Its admitted
read-only wave preview follows the same cascading aliases as Apply, excluding
unchanged declared native sounds. It captures any new classic media before Apply
and publishes resources even when text-file output fails. Nested assets and
independent original-game interchange remain open.

`Core/ImprovementRuleEditor` stages all 67 improvement/wonder names and fields.
Apply preserves the first wonder's live expiry and does not run C08 effects or
F03 normalization. `ClassicRuleWriter` emits IMPROVE and ENDWONDER, replacing
them in source order; `ClassicRuleFile.PrepareImprovements` uses the same owned
RULES/BAK publication as technologies. `Session/ImprovementRuleEditorHost` supplies the trusted revision/session port,
owned advance-name choices and correction acknowledgment. Shared `RuleEditingSession`
and `RuleEditorStorage` enforce holds and record file outcomes for the technology, improvement, unit and terrain rule editors.
Improvement edits use replay v23; technology-only tapes retain v22 encoding. Native
owners and F06 capsules retain the full edited table.
`App/ImprovementRuleEditorPanel` stages names and four fields, hides ordinary
expiry and shows first-wonder expiry read-only. `DesktopImprovementRuleEditor`
binds generated, loaded and restored owners to native output. Nested asset
editing remains open.

`Core/TerrainRuleEditor` owns S04's 33-row signed drafts and the 31-choice picker
mapping. It corrects nine numeric fields, validates newly selected results and
governments, and publishes only base-row work definitions. Resource-row auxiliary
drafts are inert; existing resource work state survives Apply. Untouched imported
government bytes and transformation=ImproveInPlace are retained even though new
choices use the nominal picker domains. Apply changes no tiles, regions or city
workspace. `ClassicRuleWriter.EncodeTerrain/ReplaceTerrain` writes all 33 rows,
including the omitted picker rows, using F03 terrain abbreviations and signed-byte
values. `ClassicRuleFile.PrepareTerrain` shares owned RULES/BAK publication.
`Session/TerrainRuleEditorHost` issues the trusted terrain port, enforces the
31 selectable rows and validates raw integer choices before narrowing. It owns
revision/session drafts, correction acknowledgment and the shared editing hold.
Imported signed bytes remain unchanged unless edited; accepted definitions survive
RULES output failure. Replay v25 records the raw requests, results, file inputs and
world/draft hashes; older tapes retain their existing versions. Native owners and
F06 capsules preserve all edited definitions.
`App/TerrainRuleEditorPanel` offers the 31 terrain/resource rows, stages names and
all fields, and changes auxiliary visibility without clearing values. Renaming
rebuilds all three result selectors while retaining their choices. Imported values
outside nominal selectors remain visibly retained until an explicit replacement;
Apply without field staging preserves them. `DesktopTerrainRuleEditor` binds
qualified RULES/BAK output for generated, loaded and restored owners. Nested asset
editing remains open.

`Classic/RuleWriter.Tribes` writes government names/generic titles and commodity
names, and replaces GOVERNMENTS, LEADERS and CARAVAN in registration order.
LEADERS consumes 21 source rows through F03's reader, keeps each old clamped gender
and exact remaining title suffix, and writes installed leader names, color, style
and traits. Custom-name markers do not select a civilization's local name here.
The shared section engine supports writers that consume source rows before the
separator scan. `ClassicRuleFile.PrepareTribes` owns the completed output through
the existing home/new/existing scenario publication path. Shared name validation
preserves F03 blank markers and literal punctuation/spacing while rejecting field
and line delimiters, NUL and control-Z.

`TribeRuleEditor` stages tribe styles/personalities, government names/generic
titles and commodities. It selects the first matching civilization without an
Alive filter and resolves visible names separately from raw local CITY headers.
`CityNames` and Apply repeat the lookup; Apply changes installed leader fields
without narrowing retained signed16 styles into separate byte-valued definition
defaults. Names and custom titles on installed leaders remain retained. Generic
title scratch uses owned bounded text under X01. `ClassicCityNameFile` performs
ordered, case-insensitive prefix rewriting with STOP exemptions and 255-character
chunks. Prepared publication distinguishes home/absent cases and atomically
replaces an existing scenario CITY; it does not delete unrelated CITY.TMP files.
`Session/TribeRuleEditorHost` performs CITY output before Apply and RULES afterward,
retaining accepted rule edits on either failure. Its separately issued port checks
revision/session/shape, admits nominal raw choices and shares the exclusive
editor/gameplay/save hold. Inspections include all tribes, governments, titles and
commodities; failed output closes the accepted session. CITY uses the established
ASCII comparison profile and reports unavailable comparisons as output failures.
`SinglePlayerReplayCodec.TribeRules` adds version26/tag27 with independent CITY and
RULES outcomes, world/process and draft hashes, and retention budgets for both
file images. Recorded inputs drive the real port without external files.
`App/TribeRuleEditorPanel` groups tribe fields, governments/titles and commodities,
retains independent pending inputs across groups, and requires explicit staging
before whole-session Apply. Imported choices stay visible and survive unstaged.
`DesktopTribeRuleEditor` supplies native CITY/RULES storage for generated, loaded,
scenario and restored owners. The panel reports each file outcome independently;
closing/cancelling discards the session. Nested assets remain open.

`ClassicRuleWriter.EncodeCosmic` consumes twenty-two 127-character text-mode
source chunks and writes staged named parameters with retained comment suffixes.
It preserves missing-comment `(null)` output and repeats the last successful
chunk at EOF; first-read EOF requires source backing and is rejected here.
`ReplaceCosmic` passes the consumed source offset to the shared separator scan.
`ClassicRuleFile.PrepareCosmic` owns the completed image under existing RULES/BAK
selection. Neither API publishes cosmic values or runs loader normalization.
`Core/CosmicRuleEditor` stores named, immutable live/default snapshots and clamps
edits at S04 bounds without F03's food-box correction. Finish returns an export
snapshot and closes; Cancel only closes. Neither can write to live tables.
`CosmicConversion.Parameters` owns classic parameter ordering. `ClassicCosmicDraft`
loads defaults with F03 and pairs DEBUG/EDITCOSMIC descriptions with named keys,
retaining resource fallback, workspace, line-window and close behavior. Description
reading stops below three bytes or after twenty-two rows.
`Session/CosmicRuleEditorHost` acquires the shared editing hold before resource
reads, captures directories/language and stages only offered description rows.
Failed preparation releases the hold; Finish exports without publishing live
parameters and closes even after output failure. `SinglePlayerReplayCodec.CosmicRules`
adds version27/tag28, allowing up to eight captured reads for RULES/DEBUG fallback
while preserving older tags' two-read limit. Replay and retention budgets include
resource reads as well as export outcomes. `App/CosmicRuleEditorPanel` offers only
resource-described rows, displays saved/default values and bounds, and stages
whole-number edits before export. Export never installs live cosmic values.
`DesktopCosmicRuleEditor` binds native storage on all desktop owner entry paths.
Generated desktop games set `GeneratedSinglePlayerServices.HomeDirectory` from
the selected content directory, independently of their autosave destination.
Native restoration preserves the recorded resource home.

`Core/Units/UnitRuleSounds` implements S04's six sound roles from staged values,
separately from combat playback. `ClassicUnitRuleEditor.SoundChoices` supplies
its current signed fields and decoded ability flags; names do not redirect fixed
unit identities. `ClassicUnitSoundFile` maps semantic choices to P10 filenames,
owns source bytes and publishes only into the existing scenario SOUND resource.
X01 atomic replacement preserves old files on failure and safely supports a
source already at the destination. A completed sound write survives parent-rule
cancellation. `Session/UnitSoundEditorHost` issues a separate child port under the
active unit-rule hold. It validates current revision/session, staged sound choice
and bounded WAV data before directory/file access. Sound writes keep the parent
open; parent/child callback reentry is rejected. Replay version28/tag29 captures
selected bytes, directory outcomes, output attempts and world/draft hashes.
Ordinary/native replay can update isolated media through `unitSoundPublished`;
that callback never grants filesystem authority. `DesktopUnitSoundEditor` binds
the child port on generated, loaded and restored desktop owners. It prepares a
bounded resource replacement before writing, then publishes file bytes to live
media and save callbacks. `ClassicStorage.ReplacementAffectsRead` resolves case,
directory and leaf-link aliases of the replaced directory entry; the resource
preflight preserves unrelated files and updates captured absences as well as
existing waves. Native replay retains those affected path lists in OC2ENV02 and
applies each successful sound output at its recorded point without filesystem
access. Ordinary generated/loaded/setup recordings use version-3 capsule profiles:
`DesktopReplayStartup` freezes F03/F06 reads under real semantic paths, and
`DesktopOrdinaryMediaCodec` retains the initial text context, first wave inputs
and ordered alias publications. Playback uses captured media and memory storage;
recorded content paths grant no native access. `UnitSoundEditorPanel` opens under
the unit draft, offers only staged roles, separates WAV selection/preview from
explicit replacement and retains accepted output after parent cancellation.
`IUnitSoundPreviewSource` revalidates the captured inspection before reading;
`DesktopUnitSoundEditor` uses the captured ordinary effect selection.
Only an uncaptured live editor can preview a bounded file directly. Restoring
an older capture does not reopen its missing files. Invalid overrides report failure. Preview uses the shared
presentation media provider directly without changing game options or RNG.
Closing, reloading or detaching cancels outstanding selection/playback; late results
cannot populate or overwrite a reopened child.

## Project map

Projects live in `src/`; case libraries and executable hosts live in `tests/`.

| Project | Responsibility | Useful starting point |
| --- | --- | --- |
| `OpenCiv2.Base`, `OpenCiv2.IO` | Arithmetic, PCG32/choices, owned values and byte/storage contracts | `Arithmetic.cs`, `Randomness/RandomContext.cs`, `Storage.cs`, `Documents.cs`, `PlatformServices.cs` |
| `OpenCiv2.Contracts` | Immutable client observations, commands and setup values | `Clients.cs`, `Commands.cs` |
| `OpenCiv2.Core` | Live state, map geometry/storage, rules and implemented gameplay leaves | `State/GameState.cs`, `MapStorage.cs`, `Rules/RuleInstaller.cs` |
| `OpenCiv2.Formats` | Classic codecs, content decoding/conversion, portable graphics readers and versioned checkpoints | `ClassicFiles.cs`, `Content/ContentPack.cs`, `LocalCheckpointCodec.cs` |
| `OpenCiv2.Session` | Authority, clients, continuations, setup/load/save and checkpoint ownership | `SessionRuntime.cs`, `CommandRuntime.cs`, `Checkpoint.cs` |
| `OpenCiv2.Network` | Messages, framing, queues, discovery, lobby, compression and state images | `PeerTransport.cs`, `MessageInbox.cs`, `NetworkLobby.cs`, `Discovery.cs`, `Sections.cs` |
| `OpenCiv2.Query` | Stored inspection/diffs, observer-filtered live values and static rule facts | `StoredInspection.cs`, `LiveProjection.cs`, `EncyclopediaRuleFacts.cs` |
| `OpenCiv2.IO.Native`, `OpenCiv2.Platform.Native` | Native filesystem, classic text and audio output adapters | `NativeFiles.cs`, `ClassicStorage.cs`, `NativeByteStore.cs`, `ClassicTextFiles.cs`, `NativeAudio.cs` |
| `OpenCiv2.Cli`, `OpenCiv2.Export.Sqlite`, `OpenCiv2.Cli.Sqlite` | CLI composition and optional native export | `Program.cs`, `SqliteSnapshot.cs` |
| `OpenCiv2.Automation` | Optional managed Lua-CSharp interpreter, scoped player API and resource budgets | `LuaMachine.cs`, `ScriptTask.cs` |
| `OpenCiv2.ViewModels`, `OpenCiv2.Console` | UI-independent player-client model and command parser | `SessionPanel.cs`, `CommandText.cs` |
| `OpenCiv2.MapRendering` | Skia map drawing, scene indexing, camera, minimap geometry and presentation timelines | `MapPainter.cs`, `MapScene.cs`, `MapRendererSession.cs` |
| `OpenCiv2.App`, `OpenCiv2.Desktop`, `OpenCiv2.Browser` | Avalonia integration, authored map/gallery, controls and input | `SeamSession.cs`, `SeamView.cs`, `MapControl.cs`, `Program.cs` |

`Formats/Content/ContentArchive` captures the exact inputs read by pack resolution
and remounts them from owned bytes. `ContentArchiveCodec` owns its bounded binary
envelope. It preserves inherited owners, locale selection, nested gameplay sources
and media receipts without filesystem access or script execution. Session still
owns world/event/task continuation, installed identity checks and execution grants;
the source archive alone is not a resumed game.

Shared cases are in `tests/OpenCiv2.FoundationCases`; native and browser
hosts execute the same portable cases. Native I/O and optional SQLite have their
own tests. `OpenCiv2.Conformance` and its two hosts exercise the selected X02
fixtures. Build commands and evidence checks are in the
[build guide](BUILDING.md). Public client APIs expose owned values;
mutable Core records and borrowed spans stay behind the session boundary.

`Core/MapGeneration*.cs` owns W02 terrain phases and finalization; `MapRegions`
owns W01 labeling and `GenerationPaths` supplies U03's bounded uniform-cost
connectivity domain. `Session/WorldGeneration` integrates the actual F05 world
entry child. See [generation inputs, retained state and evidence](map-generation.md).

`Core/StartingSites` and `Session/StartingPositionOperation` own F05 start search,
scoring and V01's late hint boundary. `StartingSites.State` retains candidate
attempts, choice epochs and captured regional counts. `CivilizationCreation.State`
and `.Operation` retain V01's catch-up advance and alive flag, bounded search,
late hint result and actual placement/contact children. Restore binds the owning
world, RNG and services without repeating accepted reset/grant/allocation effects.
The destruction owner extension retains these children through native save/load.
`Core/Research` composes V03 recommendation
with `Ai/AdvanceValuation` (A08), using `City/BuildingQueries` for C08 wonder
effects. These are the initial M4 dependency operations; the
[desktop work record](m4-desktop.md) distinguishes them from complete setup,
research, AI and desktop-game integration.
`Units/UnitMovement` and `UnitActivation` provide shared U02 movement budgets
and U04 selection rules used by the existing local commands.
`Units/UnitCreation` owns U01 initialization and composes the required revelation
and notice children. `UnitRevelation`, `MapKnowledge` and `UnitOrders` implement
local W03 surroundings/knowledge and U04 contact orders, using real A01 goal
insertion. The local creation caller uses this path; general V04 meeting services
and the generated desktop gameplay caller are still separate work.
`Core/CivilizationCreation` and `City/UnitAvailability` provide V01 local
reset/leader/admission/placement and C06 unit eligibility.
`Session/GeneratedGameInitialization` combines these with real U01/W03 and
F05 compensation, with cancellation and bounded search polls. `WorldEntry`
uses this implementation when its `Initialize` service is null. Accelerated
city packages are composed by `Core/AcceleratedStarts` and the cooperative
`Session/GeneratedGameAcceleration`. A null `WorldEntry.Accelerate` selects that
operation using explicit naming content. F05's Pikemen identity is fixed slot6,
verified from the user-identified original-data conversion and recorded in F05
Appendix D. The generated desktop gameplay caller remains open.

`City/CityCreation` owns local C01 allocation and initialization, composing
actual naming, C06 defender eligibility, C08 presence, U01 creation, W03
knowledge, `CityArea` claims and C07 `Commodities`. The local founding command
uses this constructor before the full C03 worker/output calculation.
`CityCreation.Begin` retains a first AI city's free defender through actual
contact decisions before clearing routes, surveying environmental flags and
refreshing commodities. `Create` remains the synchronous compatibility entry.
`CityCreation.Operation` owns explicit entry, defender and completion phases;
its `State` partial retains the allocated slot and actual unit-creation child.
Restore skips accepted allocation, naming, production and AI catch-up work.
The final route/environment/commodity pass uses live state after defender contact.
Hut/enclosing movement checkpoints and native file admission remain separate.
Founding awaits this child and forwards its contacts through `LifecycleContact`
before deleting the settler or applying the founding tail.
`City/CityFounding` now composes C01 founding and player Build/Join City with
actual basic unit deletion, city removal and nested lifecycle decisions. Naming
pauses after creation; cancellation removes that city and then adjusts the live
name cursor. Accepted founding clears center improvements and remembers features;
joining only changes size and deletes the unit. Its final city visit retains the
calculation processing mode until a reply. `Session/CityFoundingOperation` routes
private naming, lifecycle and final city-window decisions through scoped clients.
The desktop dialog accepts text with the same identity/latch guards as numbered
choices. `SettlementTactics.Site` now invokes direct founding for A03 decisions.
General desktop registration and the full tactical parent remain open.
`CityQueries` also supplies region/port and coastal predicates. Commodity
refresh includes the specified zero road-accumulator repair. `TradeRoutes` supplies
C07 directional removal, slot writing, append/replacement and refresh, using the
actual U03 connection query. Caravan cargo selection remains separate; entry and
delivery now use `CaravanTrade`. `Units/UnitCargo` supplies U01 transport grouping, lifting and repeated
capacity queries; `UnitLoss` composes actual grouping and basic deletion for
whole-stack/cargo-aware loss. `StackOperations.ShipsFirst` uses the two real
staging passes. `CityRetirement` now joins real C05 charges with U01 cargo-aware
and basic loss. Its synchronous and retained entry points share the C05 scan;
`CityRetirement.Operation` waits through actual V01 elimination/recreation and
V06/research decisions before removal presentation and restart. The session's
`CityRetirementOperation` routes those choices privately, and desktop upkeep waits
for it before the next calculation/mood/research stage. `CityRemoval` joins descending supported-unit
processing, real U01 role/stack queries, cargo loss, C07 route removal and C01
radius repair. It notifies the view owner after committed removal; the remote
request wrapper remains separate. `Units/Deletion.State`, `Units/UnitLoss.State`
and `City/CityRemoval.State` retain explicit checkpointable operations shared
by their existing iterator adapters. The owning lifecycle completes each returned
`CivilizationCheck` before advancing its parent. Checkpoints retain the removed
unit's synchronization tail, stack successor, cargo/redraw position and city
prefix; supported-unit traversal restarts from the live bound after each child.
They restore against a matching world/process image without repeating earlier
effects. Elimination/recreation and the destruction owner-file extension retain
those children. `CityFood` runs C05 starvation/growth before
recalculation and food accumulation after it, using actual removal/loss and
routes. Its retained operation waits through cargo loss, city cleanup, the captured
owner's elimination and recreation. `CityFoodOperation` routes private decisions;
the desktop caller retains incoming food/size across this child and bypasses
later city stages when removal completes. `CivilizationElimination` supplies V01's local last-city check with actual
U01 deletion, `SpyEscape`, `SpaceshipLifecycle` reset/loss and civilization
recreation. Famine-to-defeat, recursive last-settler checks, history, AI restart
and exploration clearing are tested together. `CivilizationElimination.Begin`
retains an explicit stack of child checks and actual V06 incidents across human
pretext replies and bounded creation search. U01 deletion/cargo loss and V06 escape
share their effect steps between synchronous and resumable callers. The synchronous
APIs still invoke their owning callbacks; the resumable operation runs actual
nested checks before completing each child's tail. `CivilizationEliminationOperation`
routes the current victim's prompt through the session's participant resolver.
General city/combat/mission caller joins and saved pending restoration remain open.
V01 restart
catch-up now calls actual V03 grants; forced retirement,
civil war and full outcome handling are separate work. Alder Valley's deletion
adapter now uses the real last-city check, although its admitted city-center
yields and absence of food routes/homed settlers cannot cause last-city famine.
C06 production selection remains a required food-turn continuation. Semantic
notifications leave tutorial hints, message preferences and view refresh to
presentation.

`City/CityWorking` owns C02 availability, signed tile yields, terrain suggestions,
ordered worker allocation and nominal specialist operations. Its world-owned
`CityCalculationWorkspace` retains totals, support inputs and job/mode state;
`TerrainSources` supplies the real W04 irrigation predicate, and availability
counts W05 AI pollution visits. `CityEconomy` supplies the full C03 calculation
parent, including capital/overlap, recurring food/trade, corruption/waste,
industrial production, W05 intensity and distribution. `CitySupport` provides
C05 box factors and military/support counts; `CityHappiness` provides C04's five
stages and normalization. The local founding/turn/load caller invokes this parent;
pure local display previews still use the authored profile's restricted yield
view. `CityMoodTurn` applies disorder duration/restoration, tax, celebration and
celebration growth using those live whole counters. Repeated Democracy disorder
calls actual `GovernmentChanges.Change`, including incoming Vendetta clearing,
all-city C03 recalculation and fixed Fanatics-to-Riflemen production substitution.
`GovernmentChanges` also owns availability, rate caps and local AI change notices;
player government selection and rate decisions remain explicit continuations.
The local desktop turn now uses the shared mood handler and complete local
production dispatch with actual A02 choice. Remaining V02 operations and general
F04 scheduling remain separate work.

`Session/SinglePlayerResearch` composes real V02 government policy, A08 stance,
V05 emissaries and retained V03 government/grant operations for one world and
RNG. Its science and captured-technology factories share those children, with
the caller's actual C06 production service and presentation adapters. Desktop
city science now uses this bundle. General movement/diplomacy composition and
generated-game presentation remain open; the authored profile still excludes
foreign research recipients. The grant and flow Session adapters report cosmetic
failures after finishing committed gameplay, retaining their successful result
values and preventing repeated grants on later polls.

`Session/SinglePlayerDiplomacy` composes the actual V04 war/contact and V05
audience/conversation graph with A08 stance, ordered advance exchange, V03 grants
and retained S02 permission actions. Technology, gifts, favors, demands, treaties,
map exchange, senate checks and ally help share those services. The explicit
presentation record supplies semantic notices and view effects; decisions remain
retained operations. A scenario dispatcher factory closes the unit-creation,
revelation and contact cycle before execution. Movement and generated-game host
composition remain open.

`Session/SinglePlayerLifecycle` joins that research/diplomacy graph to retained
unit creation/loss, espionage incidents, elimination/recreation, city removal,
retirement, civil war and scenario terrain/actions/triggers. The composition
owner supplies the same basic deletion service used by production, then binds
the scenario permission factory to this graph's dispatcher before execution.
Contextual recreation factories receive the owning operation's call path;
legacy one-argument constructors remain available. Operations that can prompt
use the retained lifecycle entries, including the incident child of spy escape.
Full desktop host admission and synchronous callback binding remain caller work.

`Session/SinglePlayerCombat` builds capture, partisans, paradrop/response,
nuclear effects, casualties and combat execution over those same lifecycle,
research, diplomacy and production services. One workspace carries combat
preparation, rounds, result and survivor state. CityTaken/UnitKilled use the
shared retained scenario triggers; child presentation diagnostics reach combat
completion. Semantic content, view and publication ports are explicit. Full
movement/mission/turn admission and the generated desktop host remain open.

`Session/SinglePlayerMissions` composes city visits, damage, theft, planted
devices, incitement and unit espionage over the same retained services. Required
readers supply authored mission and revolt options. Capture events, technology
grants and lifecycle escape decisions stay with their actual children. Mission
and land-entry parents retain child presentation errors for the final session
result; cooperative fallbacks mark themselves ready for another local step.
General native movement/mission admission remains open.

`Session/SinglePlayerMovement` joins those bundles to the full local U02
dispatcher. It constructs actual caravan delivery, retained C01 city creation
and W06 huts, expulsion, transport, foreign-unit/city entry, charge, relocation,
special movement loss and completion. Names, food/commodity backing and semantic
presentation ports are explicit. Viewer/entry inputs and admission remain with
the caller; generated desktop turns do not yet own this graph.

`Session/PlayerMovementCommands` admits an owned live unit and direction through
the player lane, rechecks both at execution, and retains actual U02 movement,
pending outcomes and U04 focus. `PlayerMovementBinding` supplies the gameplay
graph, content/view inputs and private interaction adapters. Its factory borrows
the current step through an accessor that is unavailable outside `Resume`.
The default authored desktop command still uses its bounded handler until the
general content/presentation binding is installed.

`Session/SinglePlayerGameplay` constructs those services from one world, installed
rules, RNG, content and semantic presentation. It owns actual stacks, cargo,
deletion, economy, A02 production, research, diplomacy, lifecycle, combat, missions,
movement and focus. The deletion and scenario-permission cycles close over the
actual lifecycle before any operation runs. Player government/rate decisions use
retained Session operations; unsupported synchronous callbacks fail explicitly.
The owner must rebuild the graph when replacing world/rules and supply a unique
call scope. Native content/presentation binding remains the next integration step.

`City/CapturePartisans.Begin` retains actual U01 creation through W03/V04 contact.
Fortification, veteran sampling and visibility follow the completed child; later
placement attempts read the live map while keeping the initial count/threshold.
`CityCapture` wraps those contact decisions in `LifecycleContact`, so existing
capture, mission and movement Session adapters route the correct participant
without adding a separate decision channel. The capture founder/turn tail waits
for all partisans. The explicit synchronous helper remains available to callers
with synchronous creation services.

`CityUnitProduction` handles C06's unit-at-entry branch with actual U01 creation,
veteran/transport initialization, first obsolete-type replacement, stock spending
and settler population/city-removal consequences. Its retained entry shares the
unit sequence, retains every U01 creation through W03 contact/scenario decisions,
asks for settler abandonment after creation/stock spending and
waits through actual city removal/elimination before the second creation and
completion notices. Its AI diplomat path uses real
nearest-unit queries and preserves the specified distance comparison. Retained
production uses C07 `CargoSelection` for AI cargo and human slot choices,
confirmation and commodity reports; the synchronous entry keeps its supplied
cargo callback. `CommodityReport` filters exact signed supply/demand membership
for the viewer without recalculation. A02 selection is provided by
`CityProductionChoice`; isolated production tests also retain controlled replies.
`CommoditySearch` applies the Trade prerequisite once and retains the report/list
loop; `CommoditySearchOperation` routes it privately. `trade.commodities` and the
desktop Advisors menu expose the search for admitted Trade-known saves. Reporting
does not change supply/demand, refresh the economy or automatically open a city.
The AI common tail runs `AiProductionPurchase`
with retained F04 human wonder ranges, regional policy and real V07 race queries.
Alder Valley now calls this service instead of its previous completion shortcut and uses shared `UnitAvailability`.
`CityProduction` supplies the local unit/nonunit parent, using actual ordinary
building storage, wonder ownership/effects, spaceship retargeting/assembly and
resumable Darwin research. The lifecycle-service overload also retains the unit
child; `CityProductionOperation` routes its cargo/abandonment/lifecycle choices and
research decisions privately and reports deferred child presentation failures.
The lifecycle-service overload also exposes retained spaceship `PartDecision`:
`SpaceshipConstruction.BeginAddPart` shares assembly with the synchronous entry,
and the session adapter waits for nominal component/module replies before the
production tail. Trusted core replies retain V07's signed behavior; the player
prompt admits only listed choices and has no cancellation sentinel.
It retains cost/net/item across choices, applies the
human wonder-priority early return, and runs the common tail once. The desktop
city pass now uses it; Temple and Library choices extend the authored profile.
Shared unit/improvement/wonder eligibility is available; the scenario wonder-flag
binding, full production dialog and generated-game callers remain open.

`SpaceshipPerformance` owns V07 calculation and group selection, using selected
spaceship/calendar values and retained `GameState.Spaceship` scratch. The capacity
queries consume those values explicitly. `SpaceshipConstruction` performs actual
assembly and automatic/local launch, including first-ship contacts and directed
diplomacy effects. `DiplomaticRelations` supplies V04's bilateral flag cascades.
A02 city reselection uses `CityProductionChoice`; human choices/presentation remain required children;
C06 nonunit completion now composes these services; spaceship reports and F04
arrival outcomes remain open.

`CityPass` owns F04 §6's entry reset, captured upper scan limit and descending
live city selection. The desktop retains it across actual production/research
decisions, then reports each city's balance or removal. Completion updates sizes
from the pass owner's alliances or the global Apollo marker and runs actual A08
rates/strategic scores after doubling Despotism into Anarchy. `CityAnalysis` adds
F04's support and leader/building/wonder contributions after the second full
recalculation, and publishes the weighted best-shield summary after terrain goals.
Both consume current full calculation values and the captured city-turn owner;
score publications narrow to signed16, while best-shield comparison precedes
narrowing. Existing recalculation and retirement contributions remain intact.
`SinglePlayerCityTurns` composes the complete per-city sequence over the shared
gameplay graph and retains a descending city pass across food/lifecycle,
production/creation/cargo and research decisions. It yields between cities,
preserves the food-removal bypass and runs actual A08 postprocessing. Required
presentation is supplied by the host; general desktop scheduling remains open.
`SinglePlayerCivilizationTurns` adds the complete F04 upkeep parent: ship-count
capture, treasury normalization, recovery, the shared city pass, actual V04/A08
diplomacy, A01 census and V02 finances, followed by ship presentation and optional
autosave. It retains private decisions, continues required tails after reported
presentation failures, and clears its processing flag on completion/disposal.
`SinglePlayerCityTurns.Spaceship` shares production’s actual construction service
with the later ship status/launch interaction.
`SinglePlayerRoundHost` retains F04's outer single-player loop across command
segments. It joins actual global/outcome/scenario entry, civilization upkeep,
human notices and human/AI movement. Input and round boundaries release command
ownership while preserving the world pin; ordinary player commands run between
input segments. It owns live civilization/resume admission, local view and timer
preparation, casualty-report snapshots, resume clearing, fallback movement and
explicit stop gates. `CaptureInput` retains the scan position, round counter,
fallback state, failure code and nested human input locals between segments.
`RestoreInput` seeds an unused host without replaying entry/upkeep; these locals
require the matching world/process/RNG, command state, session input-handled
latch, call scope and gameplay inputs. They do not enable saved-game continuation on their own.
`CaptureEvent`/`RestoreEvent` also retain the active segment at a turn-entry text
acknowledgment or nested technology grant, including its input-handled latch and suspended event pass. Restore
returns the segment for the owning command instead of repeating round entry.
Its command correlation, private interaction and queued reply still require owner
persistence; the native owner codec joins these states with those identities.
`SinglePlayerRoundEffects` supplies presentation only.
The general desktop profile still needs to bind its commands and presentation
and qualify generated games.
`SinglePlayerGameplayPresentation.Cities` constructs the city-turn presenter with
the same scoped research presentation. `SinglePlayerCityPresentation` routes
ordinary city information to its owner and explicit wonder/capital/space
announcements to the viewer. Window and media callbacks remain presentation;
spaceship part selection stays in the retained operation. `UnitCompletionNotice`
retains the producing city's owner/name through final-settler removal, avoiding
later reads from a reused slot. Shared city production withholds private unit/city
effect identities from another command initiator.
`SinglePlayerGameplayPresentation.Turns` binds border, uprising, warming,
observed war and casualty information through scoped recipient notices. Its
civilization and round factories retain required view, timer, history and storage
ports while supplying the shared informational behavior. Core retains disclosure
gates; the presenter does not infer recipients from command ownership.

`SessionRuntime.CaptureSinglePlayerInput` joins the retained round locals with
`SinglePlayerSession`'s handled-input latch. It runs only between player commands;
private player choices and accepted queued replies must settle before capture.
Scenario choices may coexist, but their records/queues need separate persistence
and do not set this player-input latch. `RestoreSinglePlayerInput` seeds an unused,
initialized graph with no pending commands and publishes its new input state.
The owner must supply the matching world, process, RNG, call scope and gameplay
inputs; no setup/load completion, accepted order or upkeep is replayed. These
trusted APIs do not expose a player capability or enable scripted native saves.

`LocalGameplaySession` constructs the shared gameplay, unit execution, city,
civilization, score and global-turn services over configured inactive state and
registers the common player commands. `SinglePlayerSession` adds its initialization,
round commands and checkpoint profile; `HotseatSession` selects the N04 owner
described below. Each starts its client session and owns its round pin. The shared
command scope borrows presentation context only while
resuming, rechecks admission at execution and rejects further commands after a
fatal round failure. Setup/load, additional commands and desktop view wiring
remain outer-host work; the existing Alder Valley profile is unchanged.
The local command lane is independent of the authored projection flag, so the
general session does not publish Alder Valley-specific choices or calculations.
The session owns a shared U01 traversal guard and replenishes its step allowance
at each active command resume. Nested gameplay children share the slice allowance;
long games do not consume a lifetime budget. Validation-depth and uninterrupted
traversal limits remain enforced. The guard is host execution policy, not saved
gameplay state or a new RNG/game-rule input.

`SinglePlayerGame.StartGenerated` is the outer owner for actual F05/W02/V01 setup
and the complete shared session. It creates a fresh runtime from selected
preferences, rejects supplied generation/initialization/acceleration children,
uses one selected values bundle and generated start hints, and installs the real
F04 autosave port. Setup cancellation returns no candidate; content/presentation
failure disposes only the candidate. The host supplies unique runtime identity,
content and presentation factories, storage and synchronous setup choices.
Player-facing consumers get frontend/console/automation bindings to the single
human seat. Participant routing does not assume that seat IDs equal civilization
numbers. The owner pumps commands, supports settled F06 saves, captures preferences
for later games and tears down pending commands and the round pin. It does not
replace the authored `LocalGame` profile.

`Formats/Content/NativeMenuContent` admits literal selected-locale menu trees;
`RequireActions` validates a consumer's registered and required surface. Local
owners expose only immutable menu content, not executable callbacks. In App,
`DesktopMenuActions` registers the main game's existing control identities and
`SinglePlayerView.Menus` renders the tree, mirrors control availability and routes
one accepted click to its existing handler. Client/target snapshots and menu
generations reject stale input. Detach, control rebind, hotseat concealment and
native deadlines invalidate outgoing controls. The existing content archive
retains source/locale; menu widget state is not a gameplay checkpoint.
`Formats/Classic/ClassicMenuText` reads P05's nine fixed MENU sections and command
IDs through F03, retaining earlier groups when a section is absent. It does not
turn label shortcut suffixes into bindings. `Platform.Native/ClassicMenuResources`
reads captured search/home inputs, distinguishing missing files from older archives
that never captured MENU. `DesktopEncyclopedia.Attach` binds those immutable reads
for ordinary single-player and hotseat hosts, including restored/replay owners.
Native selected catalogs take precedence. The App maps supported classic IDs to
existing handlers and leaves unsupported IDs disabled; More contains supplemental
groups for application actions without a classic binding. No file codec version changes.

`Formats/Content/ClassicRulesContent` supplies the approved embedded stock rules,
compatibility slots, city names and empty city preferences. It verifies the pinned
component hashes and uses the ordinary native readers. `Builtin.Sources` carries
immutable bytes for package/archive composition; installing rules copies mutable
tables and applies raw movement scaling once. This is not a complete presentation
pack. Source provenance and exclusions live in the gameplay data README.

`Session/NativeGeneratedContent` supplies a package-rule, null-world profile to
single-player and hotseat `StartNew`. It validates the selection before setup,
loads native rules/names for F05 and acceleration, initializes declared variables
and installs native events after setup. Existing `NativeScenarioBinding` owns
runtime text, city preferences, autosaves and retained package identity. Generation
does not dispatch ScenarioLoaded. `DesktopNativeScenario` offers these profiles;
`GeneratedGame` and `GeneratedHotseatGame` reuse the real setup wizard and explicitly
absent classic resources when no classic folder is selected. Their native saves,
owner restoration and replay reuse the existing formats.

`SinglePlayerSession.NeedsInput` clears when a player command ends the turn loop,
even while the retained human phase still holds its last input boundary. The host
can then advance final round cleanup and reach `Stopped`; this applies to ending
choices reached inside movement/capture as well as round-entry outcomes.

`StartNew` also admits F05's premade source. It uses `ClassicPremadeWorldSource`
through ordinary world entry, retains its map compatibility for export and runs
the actual W02 retained-map branch before starting placement and compensation.
The generated-only entry remains a wrapper with its narrower source admission.
Native setup supplies map-pattern/start-location questions and a millisecond
clock only when the preparation contract requests reseeding. The chosen classic
map's compatibility object also feeds gameplay content and scenario terrain edits.

`SinglePlayerGame.LoadClassic` stages F06 file selection/read into a fresh candidate,
then constructs the same complete graph using installed rules, starts and map
compatibility. The first advance runs `ClassicLoadDialog.BeginInstalled` through
the normal private decision lane: S02 loaded events precede retained U01/V01 cleanup.
It does not enter F04 until a subsequent advance. `Ready` gates installation and
save admission; a failed/cancelled initializer cannot advance gameplay. Imported
resume fields control F04's skip-upkeep branch. Classic saves receive an explicit
fresh RNG stream without requiring extra file metadata.

Both full owners pass `LocalAutosaveTarget` to `ClassicAutosave`: the chosen output
directory is independent of the loaded save and home text directories. Autosave
rotation, writing and subsequent Hall/preference I/O remain in that output root;
the content workspace stays intact. The lower-level classic-services overload
retains its scenario/home directory sequence for explicit format-adapter callers.

The generated presentation factory receives a deferred provider for the completed
gameplay graph. `SinglePlayerWindows` uses it on the operation lane for actual
P06 city preparation and P07 embassy appraisal. Founding/capture/hut and explicit
investigation windows retain an immutable `InteractionSpec.CityReport`. Foreign
investigation keeps its recipient-relative owned-unit fields and does not reveal
the map or populate the owned-city query cache. City identity and declared owner
are checked before calculation. `App/CityReportView` displays the prepared facts
and authored commodity names without gameplay access; repeated rendering does
not recalculate economy or production.

`Desktop/GeneratedGame` loads selected classic text data and supplies native
preferences, Hall/autosave/manual-save storage and media ports to the generated
owner. Its launch choices implement the F05 input interfaces without replacing
gameplay children. `Desktop/GeneratedGameSetup` implements the same F05 interfaces
with value-only questions rendered by `App/NewGameView`. The candidate runs on one
worker lane while the UI awaits replies; after completion its ownership transfers
to the UI lane. `SeamApp.SinglePlayer` pauses the old game while setup is visible
and disposes it only after a successful replacement. World-entry cancellation is
checked before generation and between bounded initialization/acceleration polls.
`Desktop/LoadedGame` selects scenario/home classic resources and the same media
adapter. `DesktopRuleSelection` freezes explicitly selected gameplay sources;
generated/loaded owners receive that bundle before initialization. `.oc2save`
loading uses the saved source archive and rejects a conflicting selection. Replay
profiles `/2` capture all declared rule sources and their backing identities.
A loaded candidate transfers to the UI lane for private load decisions;
the old game remains paused until `Ready`. Cancellation or failure disposes only
the candidate and returns to the setup/load screen.
`Desktop/LoadedGame.StartScenario` keeps the candidate on the worker lane through
F06 load decisions and S01 player selection. `DesktopScenarioSetup` renders owned
questions through the same setup view, expands the final associated briefing and
formats its dates from installed labels. Only the completed selected-human owner
transfers to the UI. Scenario recording and custom-rule admission remain deferred.
`App/SinglePlayerDesktopPresentation` binds actual semantic
presenters and retained windows; `SinglePlayerDesktopGame` owns release/save ports.
`App/SinglePlayerView` pumps bounded session slices, binds the shared map and
decisions, and submits player commands through `SessionPanel`. The command console
submits on key release so its Enter cannot accept a newly focused naming dialog.
`App/CityManagementView` adds owned-city worker/specialist, rename, production,
automation and improvement-sale controls over those same commands. Its callbacks
capture the report’s stable city target. Opening or refreshing prepares explicitly;
a completed action while the panel is open schedules a new preparation on the
command lane. Closed stale reports are hidden. Paint/layout consume reports only.
Closing discards the name draft without cancelling accepted work; investigation
continues to use the separate read-only `CityReportView`.
`Core/CivilizationText` resolves each installed/custom civilization-name marker,
including current-government and gender titles, without filling saved fields.
Advisor/intelligence preparation, emissary offers/greetings, the general status
projection and desktop notice presenters use it at their existing text-capture
points. Prepared reports retain their captured strings across later rule/name
changes. Diplomacy, attack permission, negotiated maps, expulsion, human incident
pretexts and research acquisition/completion now use the same resolver in Core.
Their constructors receive live rule state where definitions alone could not
resolve custom markers. Elimination history/destruction, actual rebel creation,
spaceship launch/loss and city-capture/Palace messages also resolve installed names
at their original capture points. Mission, combat/movement, production and trade
messages, stack rows and foreign commodity-report rows now follow the same policy.
Cargo/search providers receive live rule state; undisclosed commodity rows are
filtered before looking up an owner name. Remaining raw name-field accesses are
storage/naming internals or explicit custom-marker resolution. Premade setup,
ordinary load, city management and player automation are integrated. See the [desktop audit](m5-acceptance.md) for scenario
setup, captured resources and graphical advisor panels.

`LocalGameplaySession.Units` binds ordinary unit orders to the existing Core
services and retained Session interactions. U04 selectable-actor admission guards
ordinary orders; Disband retains P05's separate admission for exhausted units.
Work and map-coordinate Goto begin their real execution immediately. Wait owns
actual next-unit activation; Skip owns the negative-direction movement/completion
path. Founding, pillage and disband retain private decisions. A common outcome
tail preserves the command result while handling any resulting end condition.
The unit presenter also supplies home/disband view ports. Goto and pillage adapters
return reported presentation failures after preserving their committed effects.

`GameReportServices` carries the session's actual score service and selected
calendar into report/outcome continuations. `SinglePlayerSession.Reports` shares
that service with global turns, command tails and round opening/completion.
History and conquest dates use the selected calendar; scheduled retirement and
its post-report continuation share the selected end year. Explicit score/rating
operations accept the same score service. Classic-profile callers retain their
default construction; general session callers supply their owned services.

The shared session also binds U05 unloading, airlift and accepted-coordinate
paradrop. These commands retain U05's own checks instead of imposing ordinary
unit selectability: airlift and unloading can act on exhausted units. Unload
uses shared transport focus; airlift retains destination/fighter/lifecycle replies
and private notices. `Paradrop.BeginPlayer` shares `Enter`'s entry checks with
the actual target operation without changing cursor state. Direct `Begin` keeps
AI target semantics. Both paths share capture and revelation continuations.

`LocalGameplaySession.Cities` binds full production selection, direct changes,
purchases, sales and explicit advice/automation to `PlayerProductionOperation`.
The adapter retains actual C06 transactions and the opening switch snapshot
across private decisions. A02 advice is an explicit mutating operation; polling
does not repeat it. Automation uses the selected content's city preferences and
the actual chooser. City commands share the player-command outcome tail.

The same command owner uses `PlayerCityAssignments` for C02 resource-tile and
citizen actions, with actual cached/full C03 calculation. `city.rename` applies
an accepted logical name and recalculates. `city.prepare` explicitly prepares
economy and tile yields, saves the production snapshot and publishes an immutable
`CityManagementReport`. `IPlayerClient.ObserveCity` reads it without recalculation
and checks the current identity and owner. Preparation retains the current human
input boundary, so idle hotseat pumping leaves the published model available.
It keeps ordinary player-command admission and failure handling.
Every published gameplay change and
client-session end invalidates prepared reports. Desktop views consume these
facts; they do not use the authored profile's one-city worker projection.

`LocalGameplaySession.Civilizations` binds rates, revolution, research goals,
commodity search, spaceship selection/launch, score, history, Hall, Quit and
Retire. `PlayerRevolutionOperation` is shared with the authored host and retains
actual government/rate children. Research goals use P07's exclude-current entry;
they do not change research. Ordinary research selection stays in V03's retained
flow. Reports use the session's selected content, and spaceship launch uses its
actual `Cities.Spaceship` service. All commands recheck the local input phase and
retain their private decisions through the common player outcome tail.

`Core/AdvisorReports` explicitly prepares P07 city status/attitudes, Top Cities,
military census/losses, trade, science and wonders. It uses actual C03, C08 and
V03 operations where specified; stored-value reports never run C03. Attitudes
consume the refresh request once and refresh every owned city for Republic or
Democracy. `advisor.prepare` publishes an immutable Contracts report through
`AdvisorReportPublication`; `IPlayerClient.ObserveAdvisor` reads only that
observer's prepared model. Publication and session end invalidate cached reports.
Views may sort, page or repaint retained models without repeating gameplay work.
`AdvisorReports.Demographics` runs full C03 over all live cities, accumulates the
thirteen metrics, applies their ordered health/pollution effects and publishes
only the actor's values/ranks and permitted leader details. P05/P07 unrestricted
report access is a trusted presentation-mode input, not a player argument or an
inference from saved Scored state.

`App/AdvisorView` presents these ten owned report types with search, stable name
sorting, selected rule artwork and exact owned-city links. `SinglePlayerView.Advisors`
submits one `advisor.prepare` command for each explicit opening/refresh. It captures
the published result before retirement and holds the desktop pump at that input
boundary while the panel is open; pending commands still run and native timer expiry
releases the hold. Drawing and filtering never call gameplay or resource providers.
World changes clear the report with an explicit refresh action. Handoff, private
decisions, editor/control entry, timer expiry and detach discard private content;
city links recheck both the retained report and current observer/revision/target.
Science rows carry an explicit advance subject into the existing Civilopedia
content owner, independently of display order or duplicate names. Science's
Research Goals and Trade's Supply Search submit the existing V03/C07 commands;
they do not assign research or bypass the Trade-discovery check. Action and Help
callbacks recheck the current report, observer and revision before closing the
panel. `HoldInformationPump` also retains an ordinary Civilopedia snapshot at its
input boundary while it is current; pending work, changed revisions, native timer
expiry and handoff release that hold. Interaction-scoped Help keeps its existing
caller continuation semantics.
`AdvisorHeading.DateText` captures P04 annual/monthly formatting from the already
converted current year and installed labels; missing labels remain unavailable.
`TopCityRow.Names` captures current civilization and ordered wonder names during
the same preparation, so the desktop no longer consults Civilopedia rules to name
the report. Native local record versions retain this text; legacy records preserve
absent metadata and exact original bytes. Remaining P07 interactions and broader
P01–P10 presentation acceptance stay open.

`SinglePlayerProjection` supplies general `SinglePlayerObservation` facts from the
attached real session host, separately from the authored `ObserveLocalPlay` model.
It reads own civilization/research/rates and unit movement/health values without
calling mutating city preparation or the damage-normalizing HP operation. Active
unit identity is present only for an owned live unit. Command availability uses
the actual host admission rules and command-lane pending state. The host attaches
after round construction and detaches on disposal; session end removes the
attachment. `SinglePlayerSnapshot` checks revision and observer identity across
status/city/map reads. `SessionPanel.SinglePlayer` exposes the general model to
desktop consumers; graphical panels and host composition remain separate work.

`BuildingMaintenance` owns C08's quote and ordered payment/forced-loss pass.
The desktop city turn calls it through `CityHumanMaintenance` after research and
actual pollution/meltdown. The wrapper tests the captured owner's current human
control once for both children. Cosmetic upkeep failures retain diagnostics
without losing credits or later payments. Authored-profile admission remains
separate from the general mechanics. A forced Palace loss can be saved and
resumed. `WonderEffects` supplies Eiffel's one-time acquisition and Leonardo's
local upgrade pass, using `DiplomaticAttitudes` for V04's directed attitude guards
and retained evaluation scratch. That class also supplies global reputation
decay, now called after the desktop turn's unit reset. `ApolloRevelation` publishes
W03 exploration, feature memory and city sizes through actual world storage.
C06 production and V03 grant callers now compose these services. Other acquisition
callers remain pending; the effect services do not themselves acquire wonders or
complete research.

`ProductionOrders` owns C06's shared category/stock snapshot, switch forecast,
order assignment/counters, AI wonder start/switch/abandon continuation and
civilization reset scan. `GameState.Production` retains snapshot and notice state;
new worlds receive fresh state. Automatic requests require the A02 chooser as a
mutating child. The desktop production command starts its authored selection
transaction and saves its opening snapshot, then uses the direct manual-change
operation; the desktop city pass publishes the civilization-turn phase input.
The V03 reset caller is composed by
`ResearchFlow`; the desktop composes actual A02 policy. General P06 interaction
remains open.

`CityProductionChoice` owns A02's ordered survey and scoring with explicit
CITYPREF, optional unit/building recommendation destinations and actual child
services. Each call retains local captures across sales/airlift. The owner records
X01 repairs for invalid exhausted rule/treaty reads and rejects unbacked retained
city sizes. `TerrainImprovementChoice` supplies A03 §2; `SpatialControl` supplies
U02 adjacent nonallied and same-medium queries, shared with land movement.
`AiProductionAirlift` preserves orders, performs actual relocation/deletion and
uses semantic secondary draws for reachable human fighters. Worker priorities
are owned by `TerrainWorkerTactics`; generated-game orchestration remains open.

`CivilizationAssessment` owns A01 staging, ordered census, regional policy,
reverse goal assignment and goal aging. Its required children are the actual
production orders/policy, government transition, support, loss and elimination
services. Its `Begin` continuation retains actual elimination and retirement
children through nested incidents and bounded recreation. The synchronous entry
shares the same ordered stages. `CivilizationAssessmentOperation` routes private
lifecycle choices and holds later desktop financial notices until completion;
disposal/failure preserves the completed prefix. `AssessmentQueries` owns the
small role/quota/coastal queries; `PowerRanking` publishes retained
power/history and directed coordination using `CityObjectives` for V08 objective
values. `GovernmentPolicy` owns A08 post-city rates/strategic scoring and
government selection; F04 still supplies preceding score accumulation and its
complete maintenance caller. The desktop turn publishes power before advancing
and assesses its human civilization after city processing. `AiUnitPasses` now
owns the local two-pass reverse unit scan, captured scenario restriction, action
limits and conditional extra transport activation. `Units/AutomatedOrders`
composes the real `UnitTactics` and `UnitOrderExecution` children, retaining the
captured actor and full-Goto bypass. Session `AiUnitPassOperation` routes
private child decisions and cooperative yields; interaction windows are retained
per pending decision. U04 reads the captured unit’s live type capacity: only
zero selects the partially moved Goto bypass; all nonzero byte values reach
tactics. F04 and generated desktop composition remain open.

`Units/ActiveUnitCycle` drives actual order execution and automated continuation
with a captured execution actor and live selection/phase/bound/human gates. It
retains real child decisions, distinguishes those dialogs from a player-input
wait, and exhausts the captured actor after more than twenty automated passes.
Its explicit input boundary lets a host process ordered commands; native blink,
music and tutorial presentation remain host policy. `Session/ActiveUnitCycleHost`
pins the world and lends one command segment at a time. A segment finishes at an
input boundary, allowing an actual player command before the next segment; it
routes nested decisions privately and releases ownership at completion or disposal.
Cancellation/timeout finishes the child's default reply/tail before stopping.
`ActiveUnitInputState` captures the original actor, pool bound, iteration, cumulative
automation count, input observer, stop flag and presentation diagnostics at a
player-input yield. `RestoreInput` resumes after that yield, skipping completed
order work. The captured actor/bound may differ from the live selection/pool after
an intervening command; restoration must preserve that difference.
`HumanMovementPhase` composes selection/focus and this active cycle under F04's
human-phase rules. It tracks actual input waiting separately from idle scheduling,
applies Always Wait and city-window resets, reselects after bound changes, and
preserves the session-stop early return before common phase cleanup.
Its input snapshot retains the previous pool bound, iteration, view, waited/stop
flags, diagnostics and optional nested active-unit state. Restoring idle or active
input skips the already executed focus/selection prefix and city-window reset;
it consumes the next handled-input reply before checking the original tail.
Capture excludes nested movement/contact/dialog continuations and active host
segments. Diagnostics retain messages, not exception types or stacks.
`Session/HumanMovementPhaseHost` pins the world across private child decisions and
input segments, allowing real commands between segments. The host supplies current
cursor/selected-city facts; blink/music/tutorial procedures remain presentation
policy. General native admission and full civilization/global scheduling remain open.

`HumanTurnNotices` owns F04's council invitation schedule/selection and ordered
tutorial reminders, including retained last-city updates. `CouncilSummary` is a
pure owned snapshot for P09-permitted stock advice; it does not implement the
original opinion-keyed chapter parser. `HumanTurnNoticesOperation` routes private
invitation/report/tutorial interactions. The authored desktop turn invokes it
after upkeep/autosave and before unit activation. Single-player and hotseat round
hosts supply the shared council child after an accepted invitation. Its explicit
notice phases and `HumanTurnNoticesOperation.State` retain invitation, council and
tutorial boundaries. `NativeScenarioOwnerStateCodec.TurnNotices` embeds this state
in the ordinary/native/hotseat round owner. Restore resumes before movement and
timer startup, without repeating upkeep, selection or centering; deferred tutorial
last-city updates remain attached to their acknowledgement. See the
[turn-notice format](content/native-turn-notice-state-format.md).

`Core/CouncilOpinions` prepares P09 §2 opinion identities for all five advisors
and captures the P06 technology era. Military, Science and Foreign inspect live
facts; Economic retains ordered C03 trade distribution and C08 upkeep quotes,
including city-aware calculation replacements. Domestic consumes the shared mood
refresh request and performs the required C03 calculations. These are explicit
preparation operations, never painting queries.

`Formats/Content/NativeCouncilContent` admits all 102 era/advisor opinions, the
anarchy chapter, acyclic reachable dialogue graphs and declared video references.
`CouncilDialogue.Select` consumes an explicit presentation-random context and
operation identity, retaining exact ten-outcome choices and the three-chapter
limit. Its owned chapter list is suitable for rendering or media skipping without
rerunning choices. `NativeCouncilCatalog` retains selected locale/source receipts;
content archives retain its source and media bytes. `content validate-council`
reports admission without installing a session or claiming media playback support.

`Formats/Classic/ClassicCouncilContent` reads P09 sections through F03 fallback
and compiles cursor/acceptance paths into native response/chance edges. It tracks
possible opinions and heard responders during conversion so unreachable branches
and content after the third chapter are not decoded. It preserves decimal suffix
and F03 frame arithmetic, trimmed captions, suppressed responses and constant
random gates. `ContentConversions.Council` admits a complete three-file output
against declared video identities and returns source/dependency hashes.
`content convert-council` writes a separate new component only after admission.
It does not infer an ANARCHY text file or media dependency.
`ClassicCouncilResources.Prepare` admits a complete captured catalog for sessions,
with a hash of the compiled document and separate `ClassicCouncilFrames` operands.
`DesktopClassicGameplayContent` lazily caches this catalog for both live and restored
owners. Legacy uncaptured input or observed absence retains stock advice; present
malformed/incomplete authored input reports failure. No live text reads, video bytes
or placeholder media resources are introduced. The desktop binds video separately through `ClassicCouncilVideos`.

`Session/CouncilOperation` owns the private `council.open` interaction and the F04
invitation child. Native scenario composition supplies its archived catalog;
without an authored provider it retains the stock summary. It prepares all five
opinions once, retains category selections and their presentation draws, and
disables category selection in anarchy. Cancellation preserves completed opinion
effects. Current actor checks, ordinary private replies and stale-reply rejection
remain on the session lane. The desktop High Council button uses this command.
Chapters preserve media references/ranges, but this interaction currently shows
captions only. `HotseatGame.CloseExpiredCouncil` withdraws an unanswered explicit
council after the human phase ends. The desktop timer calls it immediately and
after pumping an already accepted reply; it preserves queue order and prepared
effects, refreshes the private dialog without advancing gameplay, and leaves a
normal saveable cancellation. F04 invitations remain outside this player-command
path and precede timer startup. `CouncilOperation.State` retains prepared advice and selected graph
node identities; `LocalCouncilState` joins explicit-command checkpoints to ordinary,
native scenario and hotseat owners. `NativeScenarioOwnerStateCodec.Council` stores
the bounded inert component; restore validates its graph paths against archived
content without draws or preparation. See the [format](content/native-council-state-format.md).
See the [video profile](content/video-profile.md) for playback and fallback.

`Units/UnitDisband` joins accepted shield credit, the actual C06 build snapshot,
U01 cargo-aware deletion and retained V01/V06 decisions. Its local cheat branch
joins C01 city removal and the captured owner's elimination check.
`UnitDisbandOperation` routes private confirmations and nested decisions. The
desktop `unit.disband` caller uses these services and handles last-settler defeat
through the existing outcome reports before closing gameplay. General editor
and network admission remain separate.

`Core/TechnologyEditor` owns S03 §3's individual and all-knowledge edits.
Additions compose retained V03 grants with source zero; removals change only the
specified local/global stores and counts. Bulk grants yield between all 100
advances and retain their chosen branch/cursor, including after FutureTechs
changes. `TechnologyEditState` includes the current grant child and presentation
failures, restored against matching world/process/RNG. `TechnologyEditorOperation`
routes actual child decisions through the shared private grant interaction
adapter. `WorldEditorHost.Technology` admits owned revision-bound drafts only
through `SinglePlayerGame.Editor`, then runs them under the actual gameplay
presentation scope. The command definition is absent from player/scenario
registries, including developer player bindings. Execution and private replies
share the existing cooperative lane. Replay v10 retains admission inputs;
terminal native owners retain the command and effects.
`SinglePlayerTechnologyState` and the OC2OWN06/OC2ONE03 extensions retain queued
edits, cooperative bulk cursors, actual V03 children, prepared prompts and accepted
replies. Validation binds those values to the frontend, request and command call;
restore neither repeats completed grants nor issues editor command authority.
`App/TechnologyEditorPanel` holds owned civilization/advance drafts and their
revision. Explicit individual/bulk actions submit through the trusted editor port,
then `SinglePlayerView` follows the command in `SessionPanel`. Existing game dialogs
handle real child decisions. Terminal receipts refresh choices after retirement;
ordinary repainting does not replace stale drafts. The owned inspection includes
FutureTechs for the bulk label. Closing clears the draft without cancelling an
admitted operation. Native attach follows the saved pending command through the
same dialog path.

`Core/WorldDestructionEditor` composes S03 §3 destruction through the actual
U01 whole-stack, C01 city-removal and V01 elimination continuations. Civilization
destruction clears human membership, retains a descending city bound and only
then invokes the final check with the live local human. It adds no independent
unit purge or retirement behavior. `WorldDestructionEditorOperation` routes
private lifecycle choices and retains accepted effects across cancel/timeout.
`WorldEditorHost.Destruction` now admits revision-bound requests through the
host-only `IWorldEditor.SubmitDestruction` port and binds the actual owning
lifecycle graph. It is absent from player/developer/scenario command catalogs.
Queued cancellation is pure, and execution rechecks editing mode and selected
civilization availability. Completed commands restore in native owners; replay
v19 retains accepted and rejected submissions and actual private replies.
`SinglePlayerDestructionState` and OC2ONE09/OC2OWN12 retain queued commands,
private waiting/accepted replies and source-free Proceed inputs for bounded
recreation searches. Restoration installs the actual graph without replaying
accepted effects; the recreation restorer bypasses its original entry callback.
`App/DestructionEditorPanel` supplies explicit cursor-stack and alive-civilization
confirmation drafts. Changing sections, closing or reloading discards unsubmitted
confirmation; accepted commands remain with Session. Stale revisions reject.
The panel follows private decisions, disables repeat admission and refreshes the
owner picker after completion.

`Core/UnitCreationEditor` owns S03 §4's obsolete/prerequisite filtering and accepted
U01 creation continuation. The picker offers barbarian zero and alive civilizations;
retained backed owners are not silently invalidated by that picker filter. Creation
adds no S02 placement or city-production gates and preserves U01 home selection.
The actual revelation/contact child finishes before Veteran is applied. A stale
created token cannot receive that post-child write. `UnitCreationEditorOperation`
uses the shared private contact interactions and validates/restores the prepared
prompt without running report preparation again. Cancellation before creation
has no effects; later cancellation follows the accepted child's semantics. The
trusted `WorldEditorHost.UnitCreation` binds this operation to the actual U01
lifecycle graph. Its owned inspection supplies local-human identity, alive owner
choices and filtered type names. Admission requires enabled, settled single-player
editing and a current revision. It deliberately adds no placement/domain gate.
The command stays absent from player/scenario catalogs. Terminal results restore
in native owners; replay v18 records submissions and follows real contact replies.
`SinglePlayerUnitCreationState` now retains the sole pending command at queued,
waiting and accepted-reply boundaries. OC2ONE08/OC2OWN11 append shared rate holds
and the validated command, with a bounded native U01/contact child and the exact
prepared prompt. Restoration installs holds, private deliveries and the accepted
input without executing them; desktop attachment can follow PendingPlayerCommand.
Player/scenario clients receive no new command authority. `App/UnitCreationEditorPanel`
owns the desktop owner/type draft and retained Veteran/filter preferences. It
submits through the trusted port and follows the accepted command in SessionPanel;
the ordinary interaction view handles private contact decisions. Closing the
panel preserves accepted work. Terminal feedback distinguishes creation, capacity
failure and retained partial effects; stale drafts require reload.

`Core/TerrainEditor` owns S03 §4 accepted irrigation-chain preparation, feature
editing and full terrain replacement. It validates the complete request before
publication, safely rejects cyclic/out-of-range custom chains and accepts units
on the tile while rejecting city owners. Feature edits alone update pollution
and visible civilizations' remembered layers. Full replacement uses neighboring
medium-specific region minima without recalculating regions or moving occupants.
`WorldEditorHost.Terrain` gates trusted settled single-player authority and clears
opaque terrain metadata through the existing format adapter. `TerrainEditorPanel`
keeps draft/last-feature preferences locally and sends explicit revision-bound
requests. Replay v17 audits world and classic file state; ordinary/scenario native
owner records already preserve the accepted map and metadata.

`Core/ScenarioEventEditor` owns S03 §§8–11 live event editing. Immutable typed
trigger/action drafts publish only after complete validation and logical resource
admission. The host supplies current civilization/unit names and CITY-file name
membership; unknown city names need explicit draft confirmation. Limits count
records and UTF-16 units plus terminators per present field, including retained
payload and text after holes; they do not emulate a native allocation pool.
Cancel restores S02 logical backup copies into the original event handles and
retires IDs allocated by cancelled additions. Disposing an open session cancels;
Finish acknowledges pending clamps before exporting, and ends the session even
when that export throws, retaining accepted edits. Loaded is never changed.
The host must exclusively own events and stop gameplay during the session.
Trusted admission, replay, native media catalog rebinding and desktop controls
are subsequent integration work; this Core API is not player/script authority.

`Core/ScenarioParameterEditor` owns S03 §7's signed numeric parameters, name,
victory/special-rule flags and direct owner/reveal/cover map publications.
`Contracts/ScenarioWorldEditor` defines owned inspections and revision-bound
requests. `Session/WorldEditorHost.Scenario` checks trusted editor admission,
queries the configured objective scorer and publishes accepted edits once.
`App/ScenarioEditorPanel` holds Apply/Cancel drafts; entry and Reload explicitly
refresh the calendar, while inspection and painting remain read-only. Replay v14
records accepted/rejected requests, receipts and resulting world hashes. Existing
native owner and classic adapters retain the edited fields. These operations do
not synthesize contact, region rebuilds or immediate dependent simulation.
`SinglePlayerGame.ExportScenario` admits settled, enabled single-player editing
and reuses the actual F06 writer with scenario-export semantics. Replay v15
retains that save kind, output status and attempted-byte digest. The desktop
launcher supplies native storage; `AvaloniaScenarioExport` only selects a path.
`SinglePlayerView` suspends pumping and controls during selection, checks the
captured revision again and ignores completion after owner disposal. The world
editor shows cancellation, success and failure outcomes. `DesktopReplaySaves`
routes recorded external exports into bounded, isolated outputs; ordinary replay
storage retains its existing root restrictions. Event editing remains separate.

`Contracts/ScenarioModeEditor` is a separate trusted owner capability. Session
owns S03 §7 confirmation, retained cheat preparation, case-sensitive directory
comparison, folder validation and ordered F06 output. `App/ScenarioModePanel`
keeps confirmation/folder drafts separate from accepted changes. Cancel discards
only the draft. `DesktopScenarioFolders` binds explicit native services;
`ClassicStorage.Directories` resolves ASCII case aliases, requires existing
parents and creates new output without replacing an existing file. Replay v16
records nullable filesystem outcomes and exact world/file metadata hashes.
`ScenarioModeReplay` reproduces those outcomes using bounded isolated output;
no recorded directory or file path reaches the filesystem. Existing native owner
records retain the accepted state without a checkpoint version change.

`Core/CivilizationEditor` owns S03 §§3,6's direct treasury, treaty, contact,
attitude, reputation, research-store, knowledge-copy, gender and turn/date edits.
Treaties retain V04 cascades and final unilateral Vendetta/Embassy stores;
knowledge copies recount ordinary advances without grant effects or global history
updates. Gender also changes the live tribe's rule value.
`Session/WorldEditorHost.Civilizations` provides owned inspections and validates
the captured revision at settled human input through `IWorldEditor.ApplyCivilization`.
`App/CivilizationEditorPanel` stages values and treaty checkboxes under the shared
world editor's mode controls. Replay v8 audits exact world and native process
bytes; native owner saves preserve both. Name editing explicitly prepares local
custom names and generic tribe titles before staging three accepted text values.
Cancel retains this preparation; replay v9 adds the optional name payload.
Research choice, grants and other gameplay workflows remain separate work.

`Core/WorldControlEditor` owns S03 §§2–3's accepted human-control and map-view
mutations. Set Human revalidates alive nonbarbarian slots and changes the player,
turn and local identities without initializing a turn; No Human clears only
human membership and player-active state. Civilization views admit all eight
slots and change local control without changing turn ownership. All/Normal view
and the separate reveal shortcut preserve exploration and remembered layers.
`Session/WorldEditorHost.Control` revalidates trusted revision-bound choices,
revokes outdated player clients and issues a new frontend without restarting the
round. Recipients resolve the current participant. Control inputs resume the
existing movement boundary on the next pump; view-only edits do not consume it.
Sole-human single-player input follows the local human even when the round owner
is unchanged; multiple-human hosts and hotseat retain turn-owner admission.
`IWorldEditor.ObserveMap` alone uses authorized actual map/entity information
when reveal is enabled. Ordinary clients remain observer-filtered. Replay v20
and OC2OWN13/OC2ONE10 preserve changes, including former-civilization history
and private dialogs for the new human. `App/ControlEditorPanel` supplies explicit
revision-bound drafts. `SinglePlayerView` rebinds the current frontend, preserves
the cursor and renders the trusted map separately from its ordinary SessionPanel.
No Human's cleared active flag permits the next desktop advance. The automation
control-change hook releases only the revoked player task; independent scenario
tasks survive and fresh player execution requires Start. Native desktop attachment
restores the saved observer and reveal display without initializing a turn.
`WorldEditorStatus.ControlAvailable` additionally admits control/view edits and
the editing-mode toggle at a completed F04 round, with no queued or pending work.
Other editors still require human input. The desktop pause request drains accepted
work, leaves private questions to the player and holds automatic advances and
script ticks while the editor is open. Completed-round control edits do not latch
human input; F04 starts the next round normally on close. Replay includes these
edits; native saving requires the next supported input/continuation boundary.

`Core/WorldObjectEditor` owns S03 §5's accepted direct unit/city edits. Selections
retain world lifetime, entity token and captured owner; Apply rejects replacements
or ownership changes before mutation. Unit home choices use live owned cities,
and fortification/cargo availability reads current rules. Numeric values retain
their specified byte/short conversions. City building copies preserve the
destination Palace; wonder removal changes only locations. These edits do not
implicitly invoke normal growth, movement, economic or destruction mechanics.
`Session/WorldEditorHost` joins it to the trusted `SinglePlayerGame.Editor` port,
separate from player/scenario bindings. Its owned inspections require enabled
editing, and acceptance revalidates tokens/owners at settled human input before
publishing a revision and invalidating prepared reports. `App/WorldEditorView`
owns drafts, explicit Apply/Cancel, tile object selection and named source/cargo
choices. The desktop host obtains this port; no player command grants it.
`SinglePlayerGame.Editor` records accepted/rejected inputs and exact resulting
world hashes through replay v7. Native owners retain edited state with ordinary
player authority. Other S03/S04 editors and multiplayer mode toggling remain open.

`Units/UnitPlayerOrders` owns U04 Fortify/Sleep/Home/Wait, starting settlement
automation and exhausting local units at End Player Turn. It uses actual stack,
U01 sleep, U04 recovery and retained selection services. Cosmetic failures do not
undo accepted orders or prevent later refreshes. Desktop Wait/Sleep and on-city
Home use the service; Fortify and the existing end-phase caller share it too.
The authored save profile now admits sleeping land units. Off-city Home/Goto,
Skip's full movement finish and general automated native execution remain open.

`TerrainWorkOrders` owns W04 player eligibility and all seven work executions.
It uses actual stacks, movement exhaustion, map mutations, remembered features
and C03 refresh for an eligible nearby city selection. It preserves per-unit
progress and first-donor transfer; it does not rebuild regions or fertility.
`UnitFortification` owns U04 fortification and U01's signed home-slot gate.
The desktop publishes scoped work options and resumes queued jobs while selecting
a manual unit. Its current authored Pioneer domain is before the first city;
A03 workers and U04 execution now have owning services; full tactical and
generated-game callers remain open.

`CityTerrainGoals` owns the A03 §3 pollution scan, retained job priority and road
link planning. It uses A01 goal insertion and the U03 uniform path workspace.
The desktop city turn enables C02 job collection during its second C03
calculation, publishes goals after research and upkeep, and runs A08 score
adjustments before assessment. `CityAnalysis` supplies the resolved F04 arithmetic
at those stage boundaries; general generated-game orchestration remains open.

`IPlayerClient.ObserveNotices` returns an owned snapshot of the observer's recent
informational notices. Trusted operations publish through `OperationContext.Notify`
to an explicit civilization, independently of command ownership. Each civilization
has a 64-entry history and an omitted count; same-seat controllers do not consume
each other's view. Session replacement clears it. `SessionPanel` discards notices
when rebinding or losing access, and the desktop shows a recent-notices panel.
`SinglePlayerResearchPresentation` binds actual V03 announcements, advice,
reference facts, tutorials and government notices to this feed. Local-viewer
announcements remain distinct from explicitly owner-addressed notices; retained
operations still own all required decisions. Desktop science uses this adapter.
`SinglePlayerEmissaryPresentation` supplies V05 reception notices through the same
feed, using installed attitude names and captured ruler/nuclear/vendetta inputs.
It updates only the receiver's map center and publishes textual leader context;
there is no separate portrait window. Desktop research binds it, while generated
desktop gameplay composition remains open. `DiplomaticReports` performs the full
A08 contact appraisal once per admitted report preparation, then captures embassy
facts into immutable models. `SinglePlayerResearch.Reports` shares the existing
stance/government graph. `SinglePlayerIntelligence` prepares private V05/V06
intelligence windows and publishes completed appraisal effects; the owning
retained interaction caches each window, and
its text renderer reads only the prepared model. Explicit refresh prepares anew.
`DiplomaticReports.ForeignContactCandidates` implements P07 admission using the
live signed `ShowHumanStarts` word, both Human bits, Chieftain, directed Contact
and the captured all-contacts gate. `PrepareForeignMinister` appraises admitted
slots in order and captures treasury/military disclosure. F06 preserves the
full signed word on import/export. `ForeignMinisterOperation` binds
`civilization.foreign` to the desktop Foreign Minister button. It retains the
prepared chooser and private embassy text, including exact civilization choices,
and only repeats appraisal on opening or explicit refresh. Back navigation reads
the retained chooser. Embassy entry/refresh rechecks live embassy, score-lock and
target survival with the chooser's captured wonder permission. Unavailable
intelligence produces a private explanation without appraisal. Pending commands
use the ordinary busy/save gate. The chooser's attitude actions retain the selected
civilization and current category, commit P07's nine exact directed values, then
prepare a fresh report. Cancelling a draft does not store an attitude. Embassy
advance navigation retains its prepared identities/classification and exposes
the existing identified Civilopedia link; help/back navigation never appraises.
`ForeignContactOperation` runs P07's loaded-event S02 Negotiation check before
publishing bilateral Contact. It retains actual event decisions, captures the
permission before actions and preserves accepted effects when contact is denied.
A veto shows its private explanation and exits the report. Allowed local human
actors enter the shared V05 audience, including its separate entry check and
retained conversation, gifts, research and intelligence decisions. Hotseat uses
this local branch without reversed Negotiation matching or RecentContact writes.
Participant survival is checked before the initial event and again after its
actions.
The operation now has owned capture/restore state for every report view and the
actual Contact child. `ForeignMinisterOperationState` retains the prepared chooser,
embassy facts, advance links, attitude draft and preparation counter.
`ForeignContactOperationState` retains captured permission, event text, denial or
the actual audience; `DiplomaticAudienceOperationState` retains its private prompt.
Restoration validates the selected identities and child decision, rebinds recipients
and does not appraise or repeat effects. `NativeScenarioOwnerStateCodec` exposes
the inert [OC2FOR01 component](content/native-foreign-minister-state-format.md),
using additive OC2CON01 roots 6/7 for audience/permission state. `LocalForeignState`
joins ordinary and native-scenario single-player owner saves through OC2ONE11 and
OC2OWN15, retaining command identity, accepted input, player automation and the
actual action tail. Restoration binds the report actor and nested observer to the
owner and resumes queued input once. OC2HOT10 joins the same command to the
hotseat normal-input owner, retained roster, player cursors and scenario authority.
Restoration requires the original seat's authentication before exposing its
retained report or consuming input; nested prompts remain bound to that seat.
`HotseatForeignOwnerCases` covers navigation, accepted replies, queued cancellation,
vetoes, actual gifts and later handoffs. The desktop advisor probe authenticates,
follows and resaves retained hotseat decisions through the native save port.
`SinglePlayerDiplomacyPresentation.Effects` binds the complete V04/V05 diplomacy
graph's informational ports. Explicit recipients take precedence over command
ownership; Core-gated observer announcements use the host's current viewer.
Attack permission remains distinct from war declaration. Names, signed amounts,
technology/wonder identities and supplied city/third-party context remain visible.
The authored turn's war effects also publish scoped notices and retain legacy
command effects only when their recipient is the initiating civilization.
`SinglePlayerLifecyclePresentation` binds creation guides, spy outcomes,
destruction, spaceship loss, civil war and espionage incidents. Spy outcomes and
incidents use their owner/actor; observer announcements use the host viewer.
Repaint hooks publish existing state. Legacy revelation/contact and network
synchronization entry points reject missing owning services rather than silently
substituting presentation. `Effects` and `Deletion` supply the general gameplay
factory; the authored turn also uses scoped lifecycle notices.

`SinglePlayerCombatPresentation` supplies the U05/U06/U07/C09 informational and
publication ports. Explicit recipients keep combat, promotion and nuclear notices
private; locally gated capture/paradrop focus moves the viewer's map, not the
actor's. History uses live civilization names and a required content color query.
The host must also supply actual paradrop targeting; this adapter does not answer
retained combat/capture decisions. Cosmetic audio and animation are omitted.
The generated desktop host still needs to assemble these ports and content.

`SinglePlayerMissionPresentation` binds V06 mission information to scoped notices.
Visit notices address the victim; theft/damage/refusal notices address the actor.
The unit-bribery refusal callback carries its actor explicitly. Desertion uses
the local former-owner viewer, not the unit's already-transferred owner. Required
city/intelligence visits and mission choices stay in their retained operations;
the generated host must still provide the actual P06/P07 windows. Repaints publish
existing state, and cosmetic sound/animation/delays are omitted.

`SinglePlayerMovementPresentation` supplies the movement graph's information and
publication ports together with U04 selection focus. Core retains activation,
relocation, visibility, rewards and decisions. Focus changes the host viewer's
map; notices use their supplied recipients and captured names. Cosmetic effects
are omitted, and input-flush callbacks do not discard admitted session commands.
The generated desktop caller still needs to bind the general movement inputs.

`SinglePlayerGameplayPresentation` assembles these adapters into the complete
`SinglePlayerGameplayEffects` record. It also supplies V02 government, C08 upgrade,
C06 wonder-production and U05 AI-airlift notices. Government information retains
the old ruler title; Leonardo addresses the owner, while the other announcements
use the host viewer under Core's gates. The host must supply content history colors,
paradrop targeting and the scenario wonder-presentation request. Its `Research`
adapter is also available to retained research choices/completion. This bundle
does not supply the generated host's scheduler, command admission or report windows.

`ClassicGameplayContent` binds selected classic CITY/CITYPREF and GAME option
resources to `SinglePlayerGameplayContent`. Naming is an owned scenario/home
snapshot; preferences update the supplied per-game state with F03 retention.
Mission/revolt options are read only when their retained operation requests them,
using the current selected directories and language. Each read closes its stream.
The caller supplies resolved labels, media, scenario text expansion, starts,
gameplay values and the existing map compatibility object; the binding does not
replace imported map metadata or guess label indices. Rebind after replacing
world/rules. `IProductionAdviceText` is the P06 informational fragment port:
`ClassicProductionAdviceText` uses selected ADVICE heading/name/wonder/default
sections; `NativeProductionAdviceText` validates the selected native catalog's
references and binds its `name` parameter. `PlayerProductionOperation` runs A02
once and publishes these fragments as private military/domestic notices. Native
single-player and hotseat compositions select the native provider. Painting,
querying and restoring notices do not invoke the chooser. Full native text
catalog coverage remains separate work.

`NativeScenarioBinding.Gameplay` selects native city names and production
preferences for single-player/hotseat entry, native restoration and replay. It
validates complete base starting lists, resolves improvement IDs, and applies the
preference update to a private copy of the host's incoming preference state.
New scenario admission diagnoses preference names that cannot round-trip through
classic text; a retained native owner continues to use the admitted IDs after
improvement renaming. Classic export keeps its own conversion checks. Desktop
native composition skips the classic CITY/CITYPREF reads before this binding.
C01 still selects the live leader's pooled plural label, not S03's separate custom
civilization display name. Other native catalog consumers and original-file-free
startup remain separate work.

`SinglePlayerUnitExecution` composes U03 paths/Goto, W04 work/pillage, C01
founding, W06 barbarian orders/ransom, the A03–A07 unit-tactics graph and U04
order/active execution around one `SinglePlayerGameplay`. Combat
preparation/strength, missions, movement, contact and lifecycle services come
from that shared graph. It exposes the F04 human movement phase and A01 two-pass
AI unit scan. The host still supplies authored ransom text and semantic
presentation, then admits phase inputs. U04 derives its bypass from live
carrying capacity. It does not construct the full civilization turn.

`SinglePlayerUnitExecutionPresentation` supplies that graph's informational and
view effects. Work rejections use installed rule names and address the unit owner;
founding and landing notices retain their explicit recipients. Founding/landing
focus follows the local viewer, while ransom focus follows the human victim.
The host supplies its current visible city and actual focus/close callbacks.
Required naming, ransom and city visits remain retained operations. The founding
Session wrapper reports accumulated cosmetic failures after the final city visit,
without undoing the city or settler deletion.

`IPlayerClient.TakeCityProductionEvents` exposes settled C06 completions to
automation bindings in the authored game. The command runtime scopes each
publication to the actor's participant and verifies the city's current owner
and token. Each lease drains its own bounded queue in publication order.
The optional Lua adapter exposes completion events and owned production choices.
It keeps parsed requests and admission receipts for replay and supports pausing
between cooperative ticks. The next-production example exercises the ordinary
player command, with a matching manual and replay run in the automation suite.

`OpenCiv2.Desktop.Automation` is the opt-in launcher and owns the script file,
task and binding lifetime. The regular desktop host drives the optional task
on its existing game tick, and the view model follows the task's visible
commands so ordinary dialogs and replies still apply. The launcher retains
script results until the task finishes and revokes its auxiliary lease when
the task ends or the game reloads. `IScriptMachine` separates interpreter resumes
from owner-lane game dispatch. The desktop `IsolatedLuaMachine` owns one
heap-limited worker process and asynchronous, deadline-bounded pipe exchanges;
`LuaWorker` implements the private protocol. The worker receives no session
reference. The default `LuaMachine` remains portable and runs inline.

`Contracts/PlayerDialog` validates the versioned authored-content schema using a
generated JSON serializer. `Session/PlayerDialogOperation` registers the opt-in
`ui.dialog` command, enforces the creating automation lease and host's seat
admission, and produces ordinary private interactions and typed results. Session
pumps its host clock while waiting, records timeout decisions, and withdraws an
unanswered authored prompt when its creating binding is revoked. Accepted inputs
remain committed to the queue. Automation controllers cannot answer authored
prompts; frontend and headless recipient controllers use ordinary replies.
`ScriptTask.WaitingForDialog` suspends interpreter resumes until the retained
result becomes terminal. The worker has no pending exchange during a human wait.
`choose-plan.lua` is exercised by shared Lua tests and the native desktop driver.

`SinglePlayerGame.Replay` attaches a full-session journal before the first command
or auxiliary binding. `RuntimeState.RecordReplay` feeds existing Alder Valley
recording and the separate `SinglePlayerReplayRecorder`. The latter records the
actual controller identity, binding/revocation, stop and attempted-save events.
`ReplayAudit` hashes exact command fields and generated RNG logical positions;
it never reconstructs prior random draws on the live lane. `ReplaySaveStorage`
observes the existing output calls. `SinglePlayerReplay.Run` drives a separately
reconstructed owner with supplied isolated services and a fixed dialog clock.
The immutable tape and initialization records live in Contracts; Formats owns
`SinglePlayerReplayCodec` and its bounded [binary formats](replay-format.md).
Version 2 retains pre-input host view snapshots; `SinglePlayerDesktopGame` attaches
its actual `SinglePlayerDesktopPresentation` capture/restore port. This is owner
metadata, not a player/script capability. Missing or incorrectly restored context
fails replay before the affected input; failed capture leaves play running and
invalidates export. Tapes without view data retain version 1.

`HotseatGame.BeginReplayRecording` attaches the shared bounded recorder to an
authenticated native scenario owner. `HotseatReplay` records whole owner advances,
private access, normal handoffs and update delivery, suppressing nested runtime
records during owner work. Its scenario audit also includes world/process and
hotseat authority state. `HotseatReplayCodec` binds the initial owner to version-33
inputs; the runner requires isolated restoration, authentication and approved
scenario bindings. Passwords are supplied again by the host and are never copied
into input frames. Unsupported owner work invalidates export without stopping
play. See [the wire profile and current exclusions](replay-format.md#version-33-native-hotseat-owner-inputs).

The single-player journal binds a canonical initialization manifest. `DesktopReplayRecording` captures the
`desktop-generated/1` preset and `desktop-loaded/1` ordinary-save profiles in a
bounded binary capsule for the optional launcher. `DesktopGameStorage` permits injection into the actual generated factory;
`ReplayGameStorage` freezes reads, forwards recording writes and supplies entirely
in-memory replay storage. Capture observes the owner's pre-disposal event after
tasks stop. Private text materialization uses only fixed allowlisted leaves, and
replay never opens recorded storage paths. The loaded profile materializes home
and save-relative text under its own root, injects storage into `LoadedGame.Start`,
and records actual F06 completion. It rejects scenario status/events and alternative
selection until their complete resource capture exists. `DesktopSetupReplay`
records bounded exact wizard replies and pattern-clock inputs, verifies regenerated
question digests, and supplies `GeneratedGameSetup` during graphical random/custom/
premade replay. Failed/cancelled candidate snapshots are released before retries.
Scenario and replacement recording remain open. The journal is not a general world-state
serialization or durable task checkpoint.

Desktop owners enable compact cooperative advances. `SinglePlayerReplayRecorder`
retains one bounded run for adjacent advances with equal pre-input views, using
`SinglePlayerReplayCodec.AdvanceAudit` to chain every original receipt and boundary.
The codec bounds both retained frames and expanded execution; the replay runner
restores views and drains updates on every actual advance. Current owners write
version 4 or 5, adding the selected/installed rule fingerprint before the initial
boundary. Missing or mismatched rule identity rejects before replay attachment;
historical versions 1–3 remain available for codec inspection. Compression retains
all inputs and intermediate execution audits.

The optional launcher can record local inputs as a separate replay journal.
`LocalReplayRecorder` observes the existing command and file boundaries.
`LocalReplayCodec` owns the bounded, versioned representation: text replies use
version 2, timeout decisions use version 3, and journals containing only older
input types retain their older format.
`LocalReplay.Run` drives a fresh authored game through the recorded inputs and
checks receipts and save digests before returning the result.

`BuildingAvailability` owns C06 nonunit eligibility with actual knowledge,
stored facilities and active wonder effects. C06's NoNewWonders/AllowManhattan
effects read the live S01 WonderObjectives/HistoricalAi flags. They are not
separate content inputs. The active Scenario status and separate RevealMap value
gate the restriction; ObjectiveVictory and WholeMapReveal do not gate it.
`ProductionOrders.Options` lists units, facilities and wonders in contract order,
using retained stock/turn forecasts and an expiration marker.

`PlayerProduction` owns local C06 player purchase/sale/change quotes and confirmed
mutations. It uses actual C03 cached/full calculation and C06 snapshot refresh;
purchase fills shields without completing an item. Sales enforce the Palace and
once-per-turn rules with the reveal-map/scenario exception. Pending decisions
retain target tokens and quoted prices; terminal failures cannot repeat payment.
`LocalPlayCommands` exposes these transactions through correlated interactions, the desktop city
window and console. The city-turn entry clears the sale flag; classic save/load
retains it between turns. Ordinary production changes clear automation flags,
retain the opening snapshot across the penalty decision and update counters
directly without AI wonder notices. Acceptance and rejection both recalculate.
General production dialogs/advice/automatic/cheat actions and network busy/deferred
execution remain separate work.

`Research.Cost` owns the full V03 cost formula and `Research.Options` its offered
technology identities. `ResearchGrants` composes shared storage, actual C08
Leonardo/ownership and recursive Great Library grants, including first-discovery,
Barracks, announcement and emissary boundaries. `ResearchGovernmentPrompts` calls
actual V02 transitions for accepted research prompts. `ResearchFlow` composes
those children with C06 production reset and C03 mood queries for general
completion and accumulation, including free advances.
`ResearchGrants.Begin` retains acquisition state across actual V05 emissary and
V02 government decisions, including recursive Great Library grants.
`ResearchGrantOperation` routes those choices privately and declines on cancel or
timeout. The retained constructor requires both child services and rejects the
synchronous `Grant` entry. `Begin` also accepts explicitly supplied synchronous
adapters during migration. Captured technology, theft, huts and research completion
use the continuation. Civilization catch-up retains each grant before the next
advance test, alive-bit restoration, counter reset or placement. Creation is
disposable; elimination and civil war own and release their creation children.
`LifecycleDecision` carries actual espionage pretexts, research decisions and
placement contact through loss, combat, city missions and movement. Creation
retains U01 revelation before capital assignment, extra-unit admission and final
exploration. Lifecycle parents use full `ResearchReply` values so nested technology
help does not become a selection; scalar entry points remain compatibility wrappers.
Session adapters route the concrete recipient and cancellation semantics.
`CivilizationCreationOperation` exposes the same private choices for an admitted standalone creation.
`ResearchOperation` is disposable and returns selection or acquisition decisions.
`ResearchFlow.Completion` additionally captures its initial, ordinary selection,
grant, final selection/government and terminal boundaries as
`ResearchCompletionState`. Restoration rebuilds the actual children against the
saved world/process/RNG, retaining the completed identity and presentation failure
messages without replaying accepted effects. Advancing callbacks cannot capture
or recursively resume the parent. This core record does not contain session
prompts, authority or a native owner envelope.
`ResearchCompletionOperation` wraps source-zero completion for the trusted editor
recipient. Its checkpoint pairs the core state with that recipient and the actual
prepared private prompt; restoration does not rebuild Help text or intelligence
reports. Ordinary choice excludes None and cancellation; nested goal and grant
decisions retain their own reply semantics. Completion returns the captured
advance, records its terminal effect once and reports retained child presentation
failures. The adapter itself grants no command authority or native owner envelope.
`WorldEditorHost.ResearchCompletion` admits the separate trusted completion action
at settled input, rechecks the civilization and editor mode at execution, and
scopes actual V03/C06 effects through the owner's current context. Its command is
absent from client registries. Replay v12 records accepted/rejected admission and
reuses existing private reply and execution audits. Terminal ordinary/scenario
owner restoration resolves the private definition explicitly.
`SinglePlayerResearchCompletionState` and `NativeScenarioOwnerStateCodec.ResearchCompletion`
retain pending completion in OC2ONE05/OC2OWN08, including exact frontend cursors,
player/scenario authority, delivery queues and accepted private replies. Selection
uses the frozen research-choice value encoding; grants and government use their
existing recursive encodings. Restoration binds the actual completion graph and
prepared prompt without executing it. The desktop technology panel invokes the
trusted completion action and follows these same restored private decisions.
Completion retains its grant and final government prompt; accumulation waits for
completion before its free-advance check. Darwin retains both sequential completions
before its production tail. `ResearchFlowOperation` and the desktop turn route the
shared decisions and dispose their nested operations on exit.
`ResearchSelection.State` captures the initial, choice, direct encyclopedia and
actual nested goal boundaries, retaining the original recommendation and offered
values. Restore uses matching world/process/RNG and performs no recommendation or
presentation work. `ResearchSelectionOperation` adapts forced S03 research choice
to the supplied editor participant, including for an AI civilization; explicit
None stores absent research, while leaving goal/Help returns to the choice. Its
checkpoint keeps prepared reference text and validates prompt/child consistency.
`WorldEditorHost.Research` admits revision-bound alive-civilization requests through
`IWorldEditor.SubmitResearchChoice`, queues the unregistered command and executes
it under the owner's actual research presentation scope. It routes even AI
choices to the initiating frontend. Replay v11 retains admissions and rejections;
terminal native records resolve the private definition explicitly without
registering client authority. `SinglePlayerResearchChoiceState` and
`NativeScenarioOwnerStateCodec.Research` retain pending choices in OC2ONE04 and
OC2OWN07, including queued cancellation, actual goal children, prepared text and
accepted replies. Restoration validates the frontend authority and exact cursor
and resumes against saved world/process/RNG without rerolling.
`App/TechnologyEditorPanel` exposes Choose research and Complete current research
for its selected civilization. Both use the trusted port and follow private
choices and Help/goal pages through `SessionPanel`. Forced choice offers explicit
None; normal completion uses the initial/next selector, grant and government
children. Terminal receipts refresh knowledge, research and beakers. Closing the
editor clears the draft while the admitted command remains live. Native attachment
follows the same retained private dialog.

`ResearchSelection` suspends for an accepted choice and retains its recommendation;
`ResearchGoals` owns informational goal/advice data. `Begin` retains goal lists,
Help operands, rule-reference requests and path acknowledgments;
`ResearchSelection.ResumeDecision` carries them through science without rerolling
the recommendation. Captured technology carries the same decisions through
capture, diplomacy, theft and their enclosing lifecycle/movement operations.
Session's `ResearchGoalInteraction` routes private replies and displays reference
facts from installed rules through `ResearchReference`. Full authored Civilopedia
prose remains a content-host concern. Synchronous compatibility entries drive
the same state machines with their supplied presentation callbacks.
The desktop city pass waits
on this flow before maintenance. `LocalResearch` retains only authored-profile
eligibility/cost queries. Darwin now invokes two sequential completions from
`CityProduction`. `CivilizationCreationServices.CatchupResearch` supplies the
actual grant service for V01's nonzero-turn reset, using self source and completing
nested effects before the next advance. Turn-zero-only generated setup may omit
it after the real new-game reset. Full F04 and generated-game callers
remain open.

`GenerationConnectivity.UniformDirection` shares the U03 reverse flood used by
W02 connectivity and F05 accelerated roads. `GameState.Paths` retains this
workspace within a world. `TerritoryQueries.PeaceOwner` supplies the directed
peace/alliance radius gate. `RoadConnections` checks the chosen uniform route
for C03 road/rail links, including retained cache and owner/airport interactions.
The same engine now supports ordinary local queries through `LocalPathfinding`;
coarse waypoint selection, general movement and unit goto remain separate work.

`OpenCiv2.MapRendering` is an optional repository-local library over Base,
Contracts, Formats and SkiaSharp. It has no Avalonia or Session dependency;
Formats still brings Core transitively for its existing content/codec ownership.
App uses its public scene, camera, display, timeline and drawing APIs. Texture,
atlas, cache and GPU experiment types remain internal, with friend access for
MapProbe and MapBrowser acceptance. App retains inspection text, gallery fixtures,
settings/persistence and Avalonia controls. MapProbe remains a native integration
host over both projects. MapBrowser links the production browser entry point and
the shared matrix, with read-only result and fresh frame exports. Its performance-only exports
install the shared `ScopedMapPerformanceWorld` fixture; real gallery input then
drives production scoped projection, scene binding and drawing. BrowserContent
supplies asynchronous HTTP streams to Formats' pinned graphics/font readers.

`IO/Documents` owns asynchronous byte-storage/transfer contracts, the bounded
private document envelope and file-library lifecycle. `IO.Native/NativeByteStore`
implements atomic application-value replacement; it does not change
`ClassicStorage` partial-write semantics. `App/AvaloniaFileTransfer` owns native
picker handles and streams. Browser-only IndexedDB/file-input/download interop
is in `BrowserStorage` and `wwwroot/storage.js`. `App/FileLibraryView` and
`ShellPreferences` provide the real caller. Base owns explicit clock and silent
media contracts; the host composes them into the shell/session timer.

The host owns each painter's lifetime and lends a current Skia canvas/context to
`MapRendererSession.Draw` inside its drawing lease. Observer replacement, render
epochs, fallback/retry and cache disposal retain their existing ownership. The
library never creates an Avalonia context or loads a gameplay session.

The two desktop renderer options share `MapRendererOptions`; the native host
owns preference I/O in `RendererPreferences`. `MapRendererSession` owns per-window
fallback/retry and context replacement. `MapGpuComposition` owns the shared
context cache policy without owning Avalonia's context. The GPU implementation is in `OpenCiv2.MapRendering/MapGpuComposition.cs`.
`MapPainter` remains the common selector/drawing implementation. The
[prototype report](validation/m2-gpu-composition-prototype.md) records its
historical environment switches, matched benchmarks and correctness limits.
Desktop and browser retain CPU composition by default. GPU composition is opt-in;
browser terrain-offload promotion remains blocked by validation failures.
The [follow-up experiments](validation/m2-gpu-experiments.md) add sprite batching,
deferred GPU preparation, retained pictures, instrumented GL replay and native
input-to-window-image measurements. `GpuUploadChecks` verifies CPU raster updates
through actual GPU readback, covering the aliased-worker snapshot invalidation.
The [staged optimization report](validation/m2-gpu-optimization.md) covers
`MapForegroundCommands` (ordered per-frame commands), shared atlas masks,
`MapObservationDelta` (disclosed snapshot changes), and the experimental
`MapPainter.GpuRegions` / ground topology caches. Ordered commands are now
included in the opt-in GPU renderer after the
[browser measurements](validation/m2-browser-performance.md). The remaining
prototypes stay feature-gated; failed visual or performance experiments do not
change their supported defaults.

Ground atlas batching runs serially in WASM and on the existing workers natively.
Packing is independent of worker availability; the same bounded scratch batches
and unpacked fresh reference are retained. See the
[browser stall investigation](validation/m2-browser-stalls.md). The
[browser default validation](validation/m2-browser-gpu-default.md) records
shared native/WASM GPU history checks and the remaining browser failures.
`GpuPixelChecks` owns the common readback/comparison code; `GpuOptimizationChecks`
borrows a live host context and never owns or retains it.

`ViewModels/ShellActions` derives stable action identities, shortcuts, availability
and checked states from owned observations and local display preferences.
`App/ShellMenu` projects those actions to the in-window menu and macOS NativeMenu.
`SeamView.Actions` routes selections and shortcuts through the same command path
as the drawn order button. `InteractionDialogModel` owns the correlated reply
latch; `InteractionDialogView` supplies focus containment and custom painted
button regions with standard Avalonia automation peers. See the
[menus and dialogs record](validation/m2-menus-dialogs.md) for executed hosts and
the remaining real-platform checks.

`Session/LocalGame` composes the authored Alder Valley profile and owns staged
classic replacement. `LocalPlayCommands` admits movement, city and research
decisions and retains the F04 continuation through upkeep. `Core/Units/LandMovement`,
`Core/Units/LocalVisibility`, `Core/City/LocalCityEconomy` and the remaining
`Core/LocalResearch` queries own their bounded mechanics. The desktop passes owned
observations through
`SessionPanel` to the existing map renderer and dialog. The loaded CLI and
optional SQLite exporter consume a revision-stamped `LocalPlayerSnapshot`.

## Adding behavior

### Readable implementation and documentation

Production C# uses braces for control-flow bodies and puts each statement on its
own line. Keep short, pure forwarding members and simple computed properties as
expressions when they are easy to scan. Give mutations, validation sequences and
resource handling ordinary blocks. Use blank lines to separate steps with distinct
purposes rather than compressing several steps onto one line.

Aim for lines no longer than 120 characters. Wrap long parameter lists and calls
with one item per line; break conditions at logical operators and keep related
arithmetic together. Prefer a named intermediate value when it explains a concept,
but preserve evaluation order, checked/wrapping arithmetic and short-circuiting.
Long literal data, URLs and format definitions may justify an exception.
`.editorconfig` enforces braces and separate statements in `src/`; its line-length
setting is an editor guide, not a wrapping guarantee from `dotnet format`.

Use XML summaries on types and operations to explain their role and contract.
Document ownership, mutation, lifetime, failure behavior and meaningful return
values, especially at public boundaries. Add parameter/return details when the
names and types do not convey them. Private helpers benefit from documentation
when they encode a policy or invariant; avoid comments that just repeat a name.
Implementation comments explain why ordering, bounds checks, retained state or
apparently unusual arithmetic are required. Preserve specification references and
state the implemented scope without implying that a whole subsystem is complete.

### Implementation checklist

1. Choose the owning subsystem inside Core, Formats, Network or Session. Keep
   portable algorithms independent of filesystem, UI, database and Lua packages.
2. Put player-visible values and command descriptors in Contracts. Session owns
   authority, continuations and effects; ViewModels, Console and Automation receive
   scoped `IPlayerClient` bindings. Composition roots alone construct mutable worlds.
3. Add meaningful boundary/failure cases to FoundationCases when portable. Register
   them in `FoundationSuite`; native xUnit and browser hosts execute the same cases.
   Keep OS I/O tests in Base.Tests and optional interpreter/database tests separate.
4. Update `docs/testing/coverage.json` and the owning contract. For new X02 behavior,
   follow [conformance registration](conformance/README.md#updating-an-operation).
5. Run affected builds/tests and project-boundary checks from [the build guide](BUILDING.md).
   Rebuild after source/specification edits before accepting an identity-bound report.

Use explicit constructors, small service interfaces and C# XML documentation for
nonobvious ownership, mutation, failure and lifetime rules. Preserve explicit
integer wrapping and sampling laws rather than replacing them based on names.
No reflection-driven command dispatcher, global mutable service locator or generic
ECS is required. Avoid per-frame world copies and one UI control per map tile.

Game/runtime native interop is limited to the optional SQLite API.
Lua automation uses the managed Lua-CSharp package.
The independent Linux map GPU test probe additionally uses system EGL/OpenGL to
create its test context; production hosts continue to use Avalonia's context. Keep
protected native calls, safe-handle lifetimes and resource budgets intact. Tools
under `tools/dotnet/` build dependencies, execute hosts and verify evidence; root
Python tools validate specification/content data independently of the application.

Renderer integration and its Linux-only validation are recorded in
[the renderer-options report](validation/m2-renderer-options.md).

The P10 WAV service boundary uses `Base/PcmAudio`, `Formats/WaveAudio`,
`Platform.Native/NativeAudio` and `Browser/BrowserAudio` with `wwwroot/audio.js`.
`native/audio/oc2_audio.c` is the opaque miniaudio bridge;
`tools/dotnet/build_audio.py` owns its pinned build and receipt.

`Platform.Native/NativeVideoDecoder` owns independent AVI admission and streaming
BGRA output with optional range-trimmed PCM. Its trusted caller supplies absolute
FFmpeg/ffprobe executable paths and awaited preparation/frame callbacks. It does
not own clocks, devices, simulation or resource selection. See the
[video profile](content/video-profile.md) for limits, tool provenance and remaining
media qualification. `tools/dotnet/build_video.py` owns the pinned
Linux FFmpeg build and receipt. Desktop build/publish copies its verified tools,
source and rebuild material; `publish_notices.py` includes and rechecks that
dependency. Other platforms remain deferred.

`Base/IPresentationVideo` separates presentation from simulation.
`Platform.Native/NativeVideoPlayer` owns pacing, PCM lifetime and replacement
serialization. `Session/CouncilPresentation` exposes only the current retained
private chapter selection through the ordinary/hotseat owners, including the F04
invited child. `App/CouncilVideoView` renders owned BGRA frames and handles
skip/replay without answering the council; generation checks reject late frames
after reply, concealment or detach. The Linux executable binds the packaged
provider. Classic authored chapter clips use the captured era resources described below.


`CivilizationRates` owns V02 rate preparation, balancing, city previews and
accepted effects. `RateDraft` holds an opening cap/preferences and staged choices;
`Preview` and `Report` are explicit preparation operations, not draw callbacks.
The local `civilization.rates` command joins accepted rates to full C03 city
calculation and preference output. Desktop supplies `ClassicPreferenceWriter`;
headless sessions default to `BufferedPreferenceWriter` with owned encoded bytes.
`LocalPlayCommands.RateEditor` owns staged rate decisions and previews behind
`civilization.rates.edit`. Holds live with the local game and survive reload;
city-preview effects and accepted normalization survive cancellation. Owned,
labelled interaction options let the desktop present these choices without
duplicating their gameplay arithmetic. Checkpoint encoding retains optional
labels; the editor itself does not yet have a resumable checkpoint codec.
`PlayRates` is a pure, owned observation and the sidebar only renders it.

`GovernmentTurn` owns V02's resumable calendar/revolution prefix; its caller
acknowledges each completed government child before continuing. Opaque Reserved40
clearing stays in the F06 adapter. `DiplomacyTurn` then performs V04's entry draws,
request aging, directed relation scan and ordered AI policy calls. It retains
recent-peace values in `DiplomacyWorkspace`; `IDiplomacyTurnEffects` names the
unfinished A08/V04 children rather than supplying default behavior.
`AiAdvanceExchange` supplies A08 §6's actual candidate valuation, primary draws,
ordered V03 grants and bilateral tribute. The retained `DiplomacyTurn.Begin`
composition uses it for both periodic and stale-contact exchanges, forwarding
real research decisions and diagnostics before proceeding with later relations.
Its synchronous adapter remains for callers without retained exchanges. Other
AI policy/audience children still require their owning implementations.
`WarAllyRequests` supplies A08 §9's paid/unpaid requests with real V05 reception,
V03 grants and V04 treaties/war. The retained diplomacy turn invokes it after
relation review and military aid. `DiplomacyTurnDecision` distinguishes research
and war-ally children; `DiplomacyTurnOperation` routes their private choices,
including nested research, and reports cosmetic diagnostics after completion.
`GovernmentSelectionOperation` supplies restricted or unrestricted V02 selection
for an explicit civilization and private recipient, joining actual government/city
recalculation and rate editing. It captures offered identities once and retains
accepted government effects when the rate draft is cancelled. The legacy player
command keeps its phase admission and delegates to this shared selector.
`CivilizationPoliticsOperation` joins the actual government prefix to retained
V04/A08 diplomacy, clearing imported Reserved40 metadata and waiting for all
selection/rate children before diplomacy starts. The authored desktop end-turn
path uses it before assessment. AI announcements and recursive human Library
decisions use the same operation; full generated desktop service composition
remains open. Preference-output failures preserve gameplay and are reported after
the diplomacy continuation finishes.

V02 treasury and population queries live in `CivilizationFinances`; its resumable
notice sequence keeps funds gates after the population acknowledgment.
`CivilizationFinanceOperation` supplies session decisions and delegates to
`CivilizationRateDecision`, also used by sidebar and government commands.
An explicit civilization/recipient pair lets trusted parent workflows edit rates
without substituting the command actor. The legacy constructor keeps player-phase
admission. Completion and failures are terminal; a cached result cannot save twice.
`RateDecisionPreferences` retains rate holds for that session. The local F04
adapter captures normalized start gold before upkeep and runs the notice sequence
once after civilization assessment, retaining accepted effects across decisions.
The finance operation's explicit civilization/recipient-resolver pair supports
trusted upkeep for other civilizations, including silent AI milestone updates. It rechecks the
actual funds gates after population acknowledgment without requiring the command
actor to be the affected human; the legacy entry retains phase admission.
`CivilizationPostCityOperation` joins actual government/diplomacy, retained
assessment and financial notices in F04 order. It carries the first output failure
through later gameplay, routes each child privately and owns their disposal.
The authored desktop turn uses it after the city pass. This is steps 5–7 of
civilization upkeep; spaceship presentation and full scheduling remain separate
integration work.

`Session/ClassicAutosave` owns F04 §9 naming, rotation and scenario/home scope.
It calls the ordinary F06 writer on the trusted command lane after upkeep clears
civilization processing and before movement. Manual saves still require settled
commands and pin the world. `IO.Native/ClassicStorage.Rename` preserves an existing
destination when rotation fails. The authored desktop host saves in its configured
storage directory; headless play/replay uses in-memory files with the same writer
mutations. `LocalGame` initializes the human ruler's saved name during setup, as
ordinary F06 load restores that name from the civilization record. Shared hosts
supply the localized label and scenario directory; the authored desktop profile
uses English `Auto` and its own storage directory. This does not complete the
general civilization scheduler.

`Core/SpaceshipUpkeep` captures all six presentation counts before treasury/healing
and checks the F04 sum difference after finances. The local turn waits for
`SpaceshipPresentationOperation` before clearing civilization processing, saving
and activating movement. The retained window-result interface supports an active
window or an unavailable graphical presentation; the latter runs the real text
status with human membership read after the window request.
`SpaceshipReport` prepares V07 support-inclusive performance and raw report values.
`SpaceshipStatusOperation` retains its report and launch confirmation, samples live
shared success at confirmation, and invokes the actual V07 launch exactly once
without a second eligibility check. `SpaceshipSelectionOperation` lists all Exists
ships in civilization order. The desktop `spaceship.view` advisor uses this text
path and real launch logic; graphical artwork/media and general construction
selection remain separate work.

V08 arithmetic and report preparation live in `CivilizationScore`. `ScoreWorkspace`
is world-owned scratch; `ScoreReport` is an owned presentation snapshot. Direct
score queries use stored moods, while explicit ordinary report preparation calls
actual C03 for every owned city before actual V07 calculation and rating.
`CivilizationScoreOperation` owns the desktop report lifetime and prevents repaint
from triggering calculation. Outcome dispatch and fame-title resources remain
separate work.

P09 `ThroneProgress` uses actual V08 score for old-turn progress, retaining signed
threshold/count arithmetic and one award per check. `ThroneUpgrade` captures the
piece/overlay mode, revalidates the local actor and current eligibility, and
commits one semantic selection. Its owned view report performs no score or game
updates. `ThroneProgressOperation` privately routes the choice and retains the
progress award across cancellation. General F04/desktop dispatch and authored
throne presentation remain separate integration work.

F06 Hall of Fame bytes are owned by `ClassicHallOfFame`; numeric rows retain their
full name-field bytes. `HallOfFame` in Session owns V08 preparation, sparse I/O,
ranking and display decoding. `HallOfFameOperation` owns the insertion/clear modal
loop and its captured current entry. Ordinary desktop viewing passes no entry.
Desktop uses `ClassicStorage` beside CIV2.DAT; headless sessions use
`BufferedHallStorage` with the same record-transfer behavior. Outcome dispatch
must explicitly invoke insertion after real score/rating reports.

P07 power-history preparation lives in `PowerHistory`, with owned contract values
in `PowerHistoryReport`. `PowerHistoryView` renders those values and their exact
table. `EndGameReports` owns history/Scored/score/rating/Hall sequencing; the
end-game score child explicitly leaves rating to `CivilizationRatingOperation`.
`RetireGameOperation` implements the single-player explicit command, closes the
game even after a retained Hall output failure, and leaves outcome flags alone.
`LocalPlayObservation.GameActive` controls the stopped desktop view; loading a
valid saved game starts a fresh active session. Scheduled retirement and the
pending-outcome caller remain separate work.

`Core/SpaceshipArrival` owns F04's one-ship arrival publication.
`Session/OutcomeOperations` joins arrival notices, V08 scheduled retirement,
semantic ending pages and pending outcomes to the actual `EndGameReports`.
The local turn calls this boundary before upkeep and processes a pending defeat
after completed movement; the outcome child returns Quit and the caller closes
play. Generated-game orchestration and authored ending resources remain open.

`Core/DiplomaticWar` owns local V04 declaration, forced war, alliance obligations
and cancellation with real C01 destinations and U01 cargo/stack expulsion.
`BorderIntrusions` owns the mutating first-tile measurement and retained warning
flags; its current summaries live in `DiplomacyWorkspace`. Presentation effects
receive identities and names, not treaty-policy callbacks. V04 contact/audience,
A08 relation review, full V06 mission callers and network publication remain open.

`Core/Ai/DiplomaticStance` implements A08's ordered evaluation and alliance
willingness, plus V05's shared-attitude patience query. It composes V07 race, C08
wonders, U01 nearest units, V04 treaty primitives and actual A08/V02 government
choice. Evaluation fields belong to `DiplomacyWorkspace`; evaluating does not
select its attitude pair, declare a war, sign a treaty or reset an entire audience.
Its A08 security query combines directed human threats, nuclear strength, third-party
relations and regional strength without changing the workspace. `Core/Ai/MilitaryAid`
preserves A08’s contradictory coordinate gates and performs no transfers on a stable
map. `DiplomacyTurn` calls this implementation directly after relation review.

`Core/EspionageIncidents` owns V06's local treaty response and senate consequences,
with actual war, stance and government services. Its operation retains the human
victim's pretext across a decision; `GameState.Espionage.LastMission` is the live
city-mission domain. `SpyEscape.Resolve` returns the required incident after
actual unit loss. `CivilizationElimination.BeginEscape` adds the same resumable
nested last-settler/incident execution used by elimination; `Session/SpyEscapeOperation`
now uses that path. The owning mission must admit the action and supply victim
participant routing. `Units/SpyEscape.State` now retains the accepted escape
prefix, actual checkpointable U01 loss and captured owner/type/identity for the
caught notice. Its existing callers share this operation through the iterator
adapter. `EspionageIncidents.State` restores the exact prepared pretext and reads
the subsequent incident/senate inputs live. Typed restoration does not repeat
escape draws, removal or prior notices. Mission-level checkpoints,
native owner-file integration and network responses remain open.

`CivilizationElimination.Operation` and `.Check` now share explicit frames between
the synchronous adapter and retained callers. `CivilizationElimination.State`
captures the root-to-leaf checks, descending scan cursors, basic/stack/cargo/city
losses, escape/incident pairs and actual recreation. Restore validates adjacent
frame bindings and requires a separate recreation restorer, so the original
restart-entry callback is not repeated. The synchronous path still delegates its
nested checks/incidents to configured effects. Native owner files retain pending destruction, and the desktop editor follows
its private choices.

`Core/UnitEspionage` owns V06 unit bribery and sabotage. It captures the price and
old owner, applies the actual counter/owner/home/visibility transfer, and consumes
the actual HP query and resumable escape for sabotage. `EspionageCosts` supplies
the capped Palace step-distance query shared with future city incitement.
`Session/UnitEspionageOperation` presents the mission menu, cached payment offer
and any nested incident. `UnitEspionage.State` retains initial/menu/bribe/escape
and completed checkpoints, including displayed subjects, quoted affordability,
price, old owner and the actual lifecycle child. Restore forwards recreation
without rerunning menu admission, sabotage damage or escape sampling; transfer
still reads the live target type and notices use the retained old owner. Faults,
disposal and callback reentry/capture are rejected. Enclosing land-entry, native
codecs and desktop pending-save admission remain open.

`Core/CityEspionageDamage` implements the V06 city sabotage and poison helpers
against their owning controller's captured `CityMissionContext`. It uses actual
building storage, city memory and resumable capture/escape. `BeginCaught` retains
the captured unit identity through nested destruction before reporting capture.
`Session/CityEspionageDamageOperation` routes mission questions to the actor and
any nested incident to its victim. The ordinary city menu/fallback controller,
other city missions and movement/desktop callers remain open.

`Core/CapturedTechnology` owns V03's resumable captured-advance choice, retaining
best valuation across actual research-goal help and composing A08 valuation,
ordinary grants and C06 production reset. `Core/CityTechnologyTheft` uses it for
targeted theft and the actual grant service for ordinary theft. It composes V07
race queries, U01 defender traversal, real capture/escape and victim incidents.
Both paths retain nested government/emissary choices before completing the grant,
resetting AI production or applying their ordered escape/theft-flag consequences.
Capture, revolt, paradrop, combat and movement adapters forward these decisions
and their intelligence-window adapter to the actual recipient.
`Session/CityTechnologyTheftOperation` routes actor choices and victim responses;
the owning city controller must execute any returned Embassy/Sabotage fallback.
General controller, movement and desktop joins remain open.
`CityTechnologyTheft.State` retains the cyclic candidate, prepared question and
accepted ordinary/targeted branch with actual captured-selection, grant and loss
children. Restore forwards recreation services without replaying admission, draws
or acquisition. Ordinary theft writes its flag before escape; targeted theft
writes it after escape/incident completion. Enclosing city missions, movement,
native codecs and desktop pending-save admission remain open.

`Core/CityEspionageVisits` implements V06 embassy and investigation costs and
notices, retaining the controller's Spy/type captures. Its required visit request
belongs to the P07 intelligence or P06 city presentation adapter. The session
`CityEspionageVisitOperation` routes that window to the actor once and resumes
after closure; it does not provide a substitute report renderer. `BeginDelete`
and `BeginDestroy` run actual U01 plain or cargo-aware loss through the resumable
V01 lifecycle. The owning city controller still dispatches an existing embassy's
Investigate fallback and supplies full presentation/movement integration.
`CityEspionageVisits.State` retains initial, required-visit, actual-loss and
completed checkpoints. The captured mission/Spy classification and human branch
survive later control/type changes. Restore retains displayed city information,
forwards recreation services and does not repeat embassy acquisition, sound,
movement charges or losses. Investigation flags and victim-notice inputs remain
live after the window/child completes. Enclosing city missions, land-entry,
native codecs and desktop pending-save admission remain open.

`Core/NuclearEffects` owns U07's local SDI/action and independent blast. Its action
uses actual U01 stacks and `CivilizationElimination.BeginEraseStack`, so nested
V01/espionage decisions finish before population/terrain damage. W05's shared
`PollutionPlacement` remembers features through W03 without exploring the tile.
`Session/NuclearActionOperation` routes nested incidents; admission and missile
consumption remain with movement/combat/device callers. P10 semantic presentation
is a required adapter, and network batching remains outside this local service.
Nuclear notice/animation/redraw failures are retained as diagnostics while the
action/blast completes. Required gameplay failures still preserve their prefix.
Combat delivery, foreign-city movement and planted devices retain those child
diagnostics after completing their own continuation. `NuclearEffects.State` keeps
the unit-pass index, selected stack and actual lifecycle/recreation child. Inert
restore does not repeat notice, SDI, animation, diplomacy or earlier deletion;
later neighbors and the final blast still read live state. These core checkpoints
do not yet admit enclosing movement/combat operations to native files.

`Core/City/CityPollution` consumes the current C03 pollution workspace and runs
W05's one-candidate risk process followed by reactor checks. It uses actual
`PollutionPlacement`, Fusion Power/facility queries and direct `NuclearEffects.Blast`.
Meltdowns preserve garrisons and diplomacy, remove the reactor after the blast,
and retain presentation diagnostics. F04 owns prior mood/research processing and
human-city admission; general desktop composition remains open.

`Core/GlobalWarming` owns W05 local pressure updates and deterministic terrain
transformation. It counts actual Solar Plants, retains signed counters and old
event severity, and uses the twenty specified ocean visits rather than a city
radius. Coastal memory refresh and dry redraw have distinct observer gates.
Notices/redraw failures are diagnostics. F04 still owns its nonzero incoming-turn
admission and general desktop integration; network execution is not admitted.

`Core/PlantedNuclearDevice` owns V06's local device body after city admission.
It composes actual capture and U07 operations, preserving nested incidents before
post-blast identification and V04 bilateral War setters. The session
`PlantedNuclearDeviceOperation` routes the initial actor confirmation and each
nested victim separately. City-controller prerequisite/menu gates and full
desktop presentation remain with those owners.

`Core/CivilWar` owns V01's local schism selection, actual creation, region/fallback
partition, unit reassignment and capitals. `City/CityTransfer` supplies C01's
elementary transfer without capture policy; `City/CityCaptureQueries` owns C09's
shared treasury share and central-city queries. `ScenarioPermissions.AllowSchism`
and local `AllowNegotiation` run S02 predicates with a required authored-action
dispatcher. Negotiation captures the first matching record's permission before
actions, using stored-selector control classes without binding Anybody.
`ScenarioActions.Execute` supplies synchronous live-flag action ordering and late
one-shot consumption; every enabled child remains required. `ChangeMoney` supplies
the actual S02 treasury mutation. Retained authored actions and participant
decisions belong to `ScenarioDispatcher`, described below. Formats converts only the exact
stored negotiation value4096 to semantic `DenyNegotiation`, exporting4096 or0.
`Session/CivilWarOperation` publishes bounded progress.
`CivilWar.Operation` owns explicit permission, creation and fallback-transfer
phases. `CivilWar.State` captures the actual S02/creation children, pre-creation
region sums and selected capital, plus the original target and accepted fallback
population. Restore never calls the ordinary creation-entry callback: a pending
creation requires an inert restore factory whose captured state must match.
Candidate-search budgets remain per-call inputs. Enclosing movement checkpoints
and native file/desktop save admission remain separate.

`City/CapturePopulationLoss` owns C09's signed population/exceptional preservation
helper and composes actual C01 deletion. `CityRemoval` shares supported-unit
traversal with C09's old-owner-filtered path, while its existing synchronous entry
retains its callback contract. `CivilizationElimination.BeginRemoveCity` and
`BeginSupportedLoss` run the nested checks through real resumable V01/espionage
operations. `Session/CapturePopulationOperation` routes those victims; the C09
parent now supplies its mode/restoration gate and takeover. `CapturePopulationLoss.State`
retains entry, the actual deletion child and completion without repeating the
accepted population change or conditional draw. RemainingCity becomes None only
after the C01 tail finishes; state restoration does not run that tail.

`City/CaptureProduction` continues actual supported-unit loss through disorder,
C06 eligibility/production and a required P06 city-window decision. Its session
adapter routes nested incidents independently and closes the window on reply,
cancel or timeout. `CaptureProduction.State` retains entry, the actual support-loss
lifecycle, the captured city visit and completion. Restore rebinds the existing
child without running effects; capture is forbidden during execution or after
failure/disposal. The enclosing movement states and native file codecs
are separate work. `City/CapturePartisans` composes actual U01 creation/W03
revelation with C09 count, placement and veteran rules. `MapKnowledge.MarkUnitSeen`
changes only the returned unit's seen set. The ordered capture parent composes
these helpers; movement/mission admission and the desktop adapter remain separate.
`CapturePartisans.State` retains the computed count/threshold, current attempt,
selected coordinates, prior successes and most recent allocation result, actual
U01/W03 child and completed cosmetic failures. Restoring a later contact preserves
earlier fortification, draws and sound; subsequent placement scans remain live.
These child states do not yet grant enclosing movement or native file admission.

`City/CityCapture` owns C09's local ordered parent and incited-transfer wrapper.
Its `Operation` partial composes actual war, civil war, population/deletion,
research theft, supported-unit/production and elimination/partisan children.
The `State` partial retains exactly one pending child, the Palace choice and
captured presentation operands. Restore binds children without repeating accepted
effects; later gameplay reads remain live. The notice partial separates Palace
selection from its payment reply and owns semantic wonder/capture announcements.
The retained constructor uses actual S02 CityTaken matching/actions when events
are loaded; the synchronous constructor retains its required dispatcher.
`Session/CityCaptureOperation` routes each Palace, technology, nested
incident and required P06 window to its own participant. The V06 revolt mission
now dispatches this operation through the local city controller. Retaining the
session's prepared P06 window, enclosing movement, native codecs and desktop
suspended-capture save admission remains separate work.

`Core/CityIncitement` owns V06's revolt body after city admission: price/offer,
payment, actual resumable escape, explicit incident and actual C09 incited
transfer. The local city controller consumes its returned theft fallback. The
`Formats/Classic/ClassicRevoltOptions` adapter reads all four authored lines with
the existing classic reader; its caller supplies the filename/search context.
`Session/CityIncitementOperation` routes the offer and nested incidents, then
reuses capture presentation for Palace, technology and P06 decisions. An
unaffordable offer has only a presentation close action in the session. Full
content/dialog binding and desktop city-controller integration remain open.

`Core/CityMissions` owns the local V06 city entry, menu availability, ordered
AI/nonlocal/autoplay selection and repeated fallback dispatch. It captures the
mission context once, publishes `Espionage.LastMission` before each actual child,
and composes visits, theft, sabotage/poison, planted devices and incitement.
`Formats/Classic/ClassicCityMissionOptions` reads all seven ordinary authored
options; the caller supplies the Spy annotation and filename/search context.
`Session/CityMissionOperation` routes menu/body/incident/capture decisions and
requires actual P06/P07 presentation adapters. Movement admission, full desktop
content binding and network chat interception remain separate work.

`Units/MovementCharge` owns U02's ordinary charge and ordered AI gates after
entry/mission/combat checks. `UnitMovement.StepCost` distinguishes captured domain
and terrain from live features, abilities and costs. The city-aware
`SpatialControl.AdjacentNonalliedCivilization` query can bridge terrain media as
it scans cities. `LandMovement.Step` and the desktop player command now use this
charge service, preserving partial-movement failures and actual relocation.
The full directional dispatcher still owns admission, publication, arrival,
common finish and cleanup; these are not supplied by the charge helper.

`Units/TransportMovement` owns local U05 landfall selection, boarding, unload,
port arrival and exploration wakeup, using actual cargo/stack and U04 selection
children. Unload applies the known-selectable U04 initial-focus branch internally;
its adapter supplies cursor/status/visibility presentation. `MovementContinuation`
carries U02's unit/bound/answer/origin and shared finish values across those operations.
Its `State` partial snapshots those operands without replacing the original bound
with the live entity count. `Units/SpecialMovementFinish` owns
basing/fuel and Coast-bound loss, preserving basic versus cargo-aware deletion.
`CivilizationElimination.BeginEraseCargo` exposes that latter U01 child with
resumable nested checks, without adding the destroy/redraw wrapper.
`SpecialMovementFinish.Operation` retains the actual loss child after the fuel or
coast decision. Its `State` partial captures the loss slot/type, shared movement
values and completed cosmetic failures. Restore requires an equal reconstructed
movement object and binds the child without rerunning accepted effects. The
post-loss notice still uses the live type name, observer and local-human flag.
`Session/LandfallOperation` and `SpecialMovementOperation` route decisions;
the owning directional dispatcher still consumes restart/stop and shared state.
`TransportMovement.State` retains the accepted landfall passenger and ship prompt,
shared movement and restart result. Restore does not rescan after later eligibility
changes or clear the captured bound again. Enclosing dispatcher/native admission
and full desktop movement binding remain open.

`Units/PlayerAirlift` owns U05 local player destination selection, retained threat
count and direct transfer/interception, composing actual single-unit placement
and resumable basic deletion. `Session/PlayerAirliftOperation` routes destination,
fighter warning and nested victim choices. Player and AI production airlifts
retain their distinct treaty directions, order handling and sampling laws. P05
desktop command binding and general generated-game movement remain pending.

`AttackConfirmation` owns V04 senate permission and protected-treaty warnings,
using retained diplomacy random and active wonders without declaring war.
Its state retains the accepted warning and party text; restoration is inert and
affirmative replies still use the live senate/government and notice inputs.
`Units/Paradrop` composes that actual decision, cargo lift, stack visibility and
placement, C09 capture and W03 revelation. It reloads the moving actor after
capture; `Session/ParadropOperation` routes attack and capture decisions, requiring
the real city-window adapter. U05 documents safe presentation handling for
unwritten observer values and missing city/approach data. P01/P05 map-click and
desktop command binding and full AI/turn orchestration remain pending.
`Paradrop.State` retains actual attack/capture/revelation children, captured
owner/origin/range/target-city operands and original versus continuing actors.
Restore forwards C09 recreation state without repeating admission, approach draws,
landing or accepted child effects. Only capture completion reloads the actor;
later revelation uses that retained unit even if shared moving-unit changes.
Enclosing combat/movement, native codecs and desktop pending-save admission remain
separate work.

`Units/CombatPreparation` owns U06 attack/defense primitives, validated defender
selection and common preparation/preview. `CombatWorkspace` carries terrain/city
cache, defense factor and notice arrays; `PreparedCombat` retains captured
strengths/firepowers and operands for the later execution stages. Submarine
preview calls actual A01 standing-goal operations. Preparation with execute=true
scales strengths and sets city notices; it does not charge movement, declare war
or resolve combat. U06 execution and U02/A04/desktop callers remain pending.

`Units/CombatRounds` owns U06 primary sampling, finite batches of damage rounds,
byte-wrapped hits and promotion bookkeeping. The continuation retains exact
choice ordinals and damage across yields; a null yield is not a combat result.
`CombatWorkspace` also carries viewer/explosion state. Local presentation uses
`ICombatRoundEffects`; promotion emits an owner-addressed notice. The future
combat parent must retain its exclusive lane through yields, run result
presentation before promotion, then call real casualty/event/lifecycle chains.
These helpers do not delete a loser or provide a complete player attack command.
`CombatWorkspace.State` captures all shared cache/notice/viewer/animation fields,
including array entry zero. `CombatRounds.State` binds an equal workspace and
retains initialization, the finite batch budget, next choice ordinal and result.
Restore runs no HP query, random draw or animation; later rounds keep captured
strengths/firepowers while consulting live HP and normal-combat rules. Other
combat children, the execution parent and native save admission remain open.

`State/CasualtyHistory` owns fresh-world casualty rings; `Units/CombatHistory`
(in `CombatCasualties.cs`) writes fields in U06 order and reloads owner/index after
content queries. Logical names follow F02/X01; classic byte widths belong to the
format boundary. `CombatCasualties` composes history, required S02 UnitKilled
dispatch and actual basic deletion through `CivilizationElimination`, preserving
captured raw stack links and nested decisions. `Session/CombatCasualtyOperation`
routes those decisions privately. Result presentation, loser-group selection,
city consequences and the full combat command remain separate pending joins.
`CombatCasualties.State` retains the current/raw-next slots, casualty ordinal,
accepted history prefix and actual UnitKilled or basic-deletion child, bound to
an equal combat workspace. Restore forwards recreation state without replaying
history, counters or event actions. Current-slot deletion remains unconditional
after event replacement, and the between-loss yield keeps the raw next slot.
Enclosing combat parents, native codecs and desktop save admission remain open.

`Units/CombatResolution` owns U06's post-round composition: result presentation,
promotion, cargo-aware loser grouping, actual casualties and defender-city
population/removal consequences. It uses C06 production reset with the real A02
chooser and A05 `Ai/ExposedCityTransports` for human exposed-city retasking,
including the retained city slot after deletion. Nested lifecycle decisions
propagate through its continuation. This stage returns captured winner/loser,
ransom eligibility and city information; final effects, surviving-attacker
handling and the full movement/AI/desktop combat parent remain pending.
`CombatResolution.State` retains the actual casualty/removal/elimination child,
ransom eligibility and the city selected after casualties finish. Restore binds
an equal shared workspace and forwards recreation state without repeating result
presentation, promotion, population decrement or cleanup. The retained city stays
separate from later shared-cache changes. Survivor and execution parents,
native codecs and desktop pending-save admission remain separate work.

`Units/CombatEntry` owns U06's charge/confirmation/treaty/government/difficulty
prefix. It returns a cancelled early result or adjusted prepared operands plus
the retained V04 force-war result; it does not run viewer/animation or damage
rounds. It composes real `AttackConfirmation`, `DiplomaticWar` and A08
`GovernmentPolicy`/V02 children. `CombatPreparation` initializes aggregate
notice and explosion inputs along with the existing per-civilization arrays. U06
derives scenario combat visibility from Scenario status together with
WholeMapReveal, independently of ScenarioExport. `CombatEntry.State` retains
the captured preparation, movement options, prior charge and actual pending V04
warning. Restore binds an equal combat workspace without charging or admitting
again; the reply still uses live alliance, treaty/government and difficulty data.

`Units/CombatOpening` now owns local viewer filtering, actual single-unit
visibility publication, cargo lift and whole-group restoration. It prepares
immutable observer-addressed notices with classic substitutions and sound cues,
using C01's nearest-city query and live installed names. P10 permits a single
batched presentation: adapters own focus, repainting, delays and animation.
Renderer exceptions become diagnostic results and do not abort combat; restoration
also runs after content preparation failures. The caller must retain/report that
diagnostic and supply incoming argument-zero text. Local viewer eligibility still
requires an alive human local observer; scenario visibility adds no network spectator.
`CombatSound` covers opening and result resource IDs; nullable sound arguments
represent absence without a sentinel. Full combat/desktop orchestration remains open.

`LocalPathfinding` supplies U03's ordinary reverse flood, direction selection and
bounded distance query. `GenerationConnectivity.UniformDirection` now uses that
same engine with its declared uniform/absent-owner domain. `GameState.Paths`
retains costs across generation, roads and ordinary queries; owner/rule/map/mode
changes do not invalidate a matching goal's cache. Absent-owner queries use the
documented U03 safe scratch initialization.
`CoarsePathfinding` supplies graph snapping and bounded waypoint BFS, retaining
byte distances, queue behavior and deterministic ties. `Units/UnitGoto` joins
local/coarse queries to the actual greedy fallback, with adjacent/wrapped targets,
live rule estimates and conditional order cancellation/exhaustion. These selectors
do not execute movement themselves. `Units/UnitOrderExecution` composes them with
actual fortification, terrain work and retained movement, including pending
decisions and conditional arrival/exhaustion writes. `UnitOrderOperation` shares
private `MovementInteraction` routing with direct movement and advances cooperative
yields through the runtime queue. Local A01 scheduling uses the same executor; full
F04 and desktop wiring remain open.

`Units/UnitTurnReset` owns local presence rebuilding and the live global reset
scan, including actual V06 escape/lifecycle/incident handling at mission expiry.
Its ordinary reset retains Moved/Paradropped for `CivilizationRecovery`, which
uses actual C01/C08 queries for healing, wake-up and moved-air attrition. The
unsupported-domain facility selector is explicit when no preceding supported
unit supplied it. `UnitTurnResetOperation` routes private victim decisions.
The authored desktop uses the shared ordinary reset and recovery; its restricted
save profile rejects mission flags rather than erasing them. General F04/desktop
composition must use the full retained reset operation.

`Units/UnitRecovery` implements U04 GoHome with actual city/carrier selection,
raw-region and fuel-reach rules, without changing home affiliation or moving.
`Ai/UnitTacticsContext` captures the on-map A04 state after parent admission,
including the AI colonist clear before effective-role selection. `GroundRecovery`
runs the damage, rest and return-home branches with actual stack/spatial queries
and returns the required next phase. It can install orders consumed by the real
U04 executor; the complete chooser composes these routes below.

`Ai/GroundGuard` supplies the scenario/ferry gate, foreign-fortress routing and
city guard phases around specialized unit dispatch. It uses actual combat
defender selection, shared goals and the U01 reserve-defender aggregate, keeping
temporary Fortified orders visible to those queries. Its route results preserve
the parent's specialized/partisan boundaries. Missing captured home backing stops
at the specified read; no fallback city is supplied.

`Ai/GroundOrders` handles retained Goto, defender-fortification reasons and the
shared direction/finish path. It produces real orders for U04 execution, preserving
transport retries, goal clearing, air movement wrapping and naval arrival rules.
`PartisanFortress` changes only the retained fortress decision after actual
counter and second-city tests. `GroundPartisans` selects actual `Units/Pillage`
children and nonmilitary/road targets, retaining the city selector, first unit
and last direction rules. `Pillage` performs confirmation, synchronized feature
removal, memory, diplomatic flags, shared goals and movement exhaustion. The
session `PillageOperation` retains private attack warnings. `PillageCommand`
adds player eligibility, retained improvement choices, actual V04 declaration
and a fresh core child; `PillageCommandOperation` routes its private menu and
nested warnings. Desktop command registration still awaits the wider gameplay
composition. `GroundMovementPlanner` supplies the complete ordinary eight-direction
scan, actual U01 aggregates/U06 preview/V06 bribery, independent scaled/unscaled
scores and retained-order decision. Its session adapter routes nested private
mission decisions; the chooser still owns applying the result through
`GroundOrders`. `GroundTacticsEntry.EnterOrdinary` now runs work/off-map bypasses,
directed trespass response, adjacent empty-city forcing and real recovery with
early Hold/Finish completion. It retains the adjacent foreign civilization in
the context; civilization zero requires the separate W06 chooser.
`Ai/UnitTactics` now composes barbarian dispatch, ordinary entry/recovery,
specialized/site/paratrooper choices, fortress/city guards, the retryable
transport/work loop and the ordinary planner. All dependencies are concrete
owning services. It retains one context and transport state, honors direct
returns, reloads position after nuclear staging and applies direction/finish
through `GroundOrders`. `Session/UnitTacticsOperation` routes real child
choices privately and retains bounded continuation. Selected orders are tested
through actual U04 execution; A01/F04 scheduling and desktop composition remain
open. `Ai/NavalTargets` supplies
A05's landing direction and near-shore Goto helpers using actual W01 queries
and U04 order writes. Landing scoring retains later ties and directed hostile
city bonuses; coastal targeting retains first matches, raw regions and original
target fallback. Neither helper executes relocation or cargo unloading. `NavalCargo.Scan`
uses the desired-defender quota retained by `GroundGuard` to reserve or release
actual Land members across the complete stack, returning role slots and both
counts. `UnitOrders.WakeByRole` uses the same modulo-32 role set and changes only
full Sleep orders. `NavalTransportContext.ForChooser` implements A05's X01
production initializer: no defender reservation, no landing match or cargo
demand and ordinary port priority until actual producers replace them. The
context retains cargo and port/landing state across retries. Explicit unresolved
inputs remain available only to isolated helper diagnostics. `NavalPorts.Select` uses
actual connectivity, regional quota, stack counts, Goto and current-goal services
for strict port selection and fallback recruitment. Its Hold result belongs to
A04's shared completion path; fallback can replace the shared nearest distance
with the actual home settler count. `NavalTransport.Choose` composes real port
selection, first-settler relocation and `NavalUnload` around NoMoves/retry and
reinforcement gates. Unloading uses actual landing scores, goals, exhaustion
and role wakeup; it selects orders without relocating passengers. The format
adapter now carries TransportRequested and the upper relationship bits consumed
by A05's absent-unit-owner hostility query. Hut settlement still tests only
the regional low-seven components. `NavalGoals` supplies ordered war, trade,
other-port and exploration destinations with actual connectivity, retained
civilization state and F01 sampling. `NavalSeaTactics` composes cargo, standing
goal cleanup, transport and destination policies; its distinct ReturnOne route
bypasses common Finish for exhausted ships. Continue returns to A04 even after
a Goto publication. The complete chooser now owns the actual retry; A01/F04
and desktop composition remain open.

`Ai/SpecialUnitDestinations` supplies A07 caravan and diplomat/spy destination
policies. It keeps captured context, ordered scoring, retained orders and actual
V07 race queries; no-target destruction uses real U01/V01/V06 children.
`SpecialUnitDestinationOperation` routes their private lifecycle decisions and
bounded continuation. A destination does not execute trade or espionage. The
shared chooser now composes these destination policies. `ParatrooperTactics` implements the
proactive A07 drop policy using that parent's retained city selector, actual
U05 execution and C09 capture. Landing scores survive cancelled searches; a
selected drop returns zero directly even on refusal. Its session adapter routes
actual capture decisions. `SettlementTactics.Site` now produces the A03 selector;
its actual A07 consumer is tested across a later nearest-city change and through
the complete chooser.

`Ai/NuclearTargets` implements A06 nuclear selection with actual SDI, stack,
movement-allowance and diplomatic services. It stages the actor before returning
an attack direction; A04 must reload working position before applying it.
Staging itself does not consume movement or execute the blast. Tests join the
result through actual A04/U04/U03/U02/U07, including nearby SDI interception.
The shared chooser now reloads the staged position before direction application;
A01/F04 and desktop composition remain open.

`Ai/AirTactics` supplies A06 fuel recovery, expended attacks, superiority,
strike/basing and city raids. It uses actual GoHome, stack aggregates, staging
relocation and Goto publication, returning a route to A04. Captured A04 context
and live rules remain distinct; pure nearest-city query scratch stays local
because no subsequent gameplay consumer uses its last candidate identity.
Recovery-order tests execute the selected Goto through U04/U03/U02. The shared
chooser now owns air routing; outer AI and desktop turn composition remain open.

`Ai/AttackResponse` implements A04's immediate response using that local query
and real `Paradrop`. Its operation exposes the child's actual pending decision
and ends after the first eligible paratrooper even on refusal. Otherwise it
retasks eligible owned/allied AI ground units, preserving U03 modes and A04's
direction-zero exception. It assigns Goto but does not execute it. Full combat
and tactical-planner callers remain pending.
`AttackResponse.State` retains entry, the selected original paratrooper, actual
pending drop, ground-retasking count and terminal diagnostics. Restore forwards
recreation state without selecting again, running paths or issuing orders. The
parent's selected unit remains separate from the child's post-capture actor.
Enclosing combat/movement, native codecs and desktop pending-save admission remain
separate work.


`Units/UnitSelection` composes U04 next-unit search/publication with actual W03
revelation and retained V04 contact. It consumes the shared combat-loss flag after
search, clears timers only for qualifying orders and preserves the captured
selected slot through diplomacy. Contact completion precedes the live simultaneous
input-flush gate and missing-selection presentation. `Session/UnitSelectionOperation`
routes nested decisions privately and reports cosmetic failures after completion.
`Units/UnitFocus` captures original selectability after entering Move-units,
retains activation/contact, then validates the current shared active unit.
`Session/UnitFocusOperation` routes the nested private decisions. The authored
`unit.select` command clears the requested unit's orders, runs focus and reveals
the originally selected slot when unmoved. Its reactive map supplies presentation;
foreign contact remains outside that profile. `Units/UnitStackSelection` owns the
complete local stack-entry gates, validated nine-row chooser, immediate wake
mutations and final original-slot revelation after focus. `BeginSelected` supplies
the same accepted-selection path to the authored command. Its Session adapter
exposes separate wake and activate choices while preserving cancellation effects
and private nested contact. General desktop chooser admission, human-phase
scheduling and general desktop contact admission remain caller work.

`Units/CombatContinuation` owns U06's surviving-attacker and nuclear-delivery
branches. Survive captures the current moving unit, exhausts eligible aircraft,
uses actual resumable basic deletion for consumed units, preserves signed wrapped
fuel comparisons and invokes real A04 response. Nuclear uses U07's actual SDI,
stack loss and blast operation; interception deletes the original attacker,
while detonation resets captured-owner aggression before any AI response.
Nested lifecycle and paradrop/capture decisions are exposed by the operation and
routed privately by `Session/CombatContinuationOperation`.
`CombatContinuation.State` retains initial, nuclear, deletion, response and
completed phases, captured survivor actor/AI-city eligibility, equal shared
workspace and actual child state. Restore forwards recreation without repeating
exhaustion, fuel increments, losses, blast or response selection. Nuclear response
eligibility remains a live query after detonation. Child and cosmetic redraw
failures remain available as diagnostics for the owning command, including
previously omitted deletion-child diagnostics. Enclosing execution/movement,
native continuation codecs and desktop pending-save admission remain open.


`Core/EmissaryReception` implements V05 reception, greeting and meeting reset.
It uses actual A08 stance and C08 wonders, retains shared response/asked state,
and exposes reception and intelligence-report decisions. Semantic notice data
contains live names, gender, attitude category, greeting variant and nuclear
information; localized wording and leader rendering belong to adapters.
`Core/AllyHelp` composes that reception with regional threat/payment, actual V04
mediated war and cancellation/expulsion. It captures the local recipient while
retaining offered payments across decisions. Session adapters route all choices
privately and require an intelligence-window provider. Camera, leader and status
failures are diagnostic results; callers must report them. Full audience,
exchange, research/contact and combat/desktop callers remain separate work.


`Units/CombatAftermath` owns U06 publication, multiple-casualty notices, barbarian
leader reward, real V04 ally activation, treaty/ally notices and real V05 help.
`CombatAftermath.State` retains the actual help child after the one-time
publication/reward/activation prefix, with captured operands, equal shared combat
workspace and diagnostics. Restore preserves the child's accepted recipient,
intelligence visit and cached payment without repeating prior effects. The final
advisor refresh follows child completion, including refusal. Survivor/execution
parents, native codecs and desktop save admission remain open.
`Units/CombatExecution` composes preparation, entry, opening, nuclear delivery or
bounded rounds, resolution, aftermath and survivor handling. Its result retains
U06's movement meanings (999 no target, 1 cancellation/ordinary survival, 0 loss,
consumption/nuclear/AI continuation). U02 still supplies movement admission and
the incoming moving unit. Zero captured firepower on both sides skips rounds but
runs normal loss/promotion/aftermath. `Session/CombatOperation` routes all nested
choices privately through shared interaction helpers; repeated yields do not
replay accepted effects. Required S02 and presentation adapters,
U02 movement dispatch and desktop command composition remain owning joins.
`CombatExecution.State` retains the admitted input, prepared combat, force-war
and outcome values, equal shared workspace and exactly one actual entry, rounds,
resolution, aftermath or survivor/nuclear child. Restore does not repeat charge,
opening presentation, combat draws, losses or rewards, and forwards recreation
services through nested children. Initial and terminal checkpoints are inert;
finite round yields retain their next draw ordinal. Enclosing movement parents,
native continuation codecs and desktop pending-save admission remain open.

`Units/ForeignUnitMovement` owns U02's foreign-unit phase after land/boarding
admission. It evaluates the ordered gates, runs actual `UnitExpulsion`, retains
fatigue decisions and invokes `CombatExecution`. Its result distinguishes stop
from common finish and returns the captured destination required by that route.
The outer dispatcher still owns finish and cleanup; this phase does not charge
ordinary terrain movement. `UnitExpulsion` composes actual nearest-city/Palace,
cargo lift/return, placement, visibility, attitude and spaceship-race queries.
Each admitted expulsion initializes its choice to Expel after eligibility checks;
a real EXPEL reply replaces it and survives suspension. Autoplay uses that default,
never an earlier landfall answer or supplied scratch value. It still refuses an
undefined absent-city read after a target role change. `UnitExpulsion.State`
retains entry, the accepted offer/choice and completion, including diagnostics.
Restore binds equal shared movement without rerunning admission or text capture;
reply effects still use live role, cities, human/autoplay and race inputs.
`ForeignUnitMovement.State` now retains initial, expulsion, fatigue, combat and
completed checkpoints, including the displayed fatigue offer and actual child.
Restore binds equal shared movement and forwards recreation services. Accepted
U06 actor/options remain separate from live U02 operands used when combat
returns; no admission, garrison clearing, charge or earlier child effects repeat.
Enclosing movement, native codecs and desktop pending-save admission remain open.
`ForeignUnitOperation`
routes expulsion, fatigue and nested combat decisions through the private session
interaction boundary. Presentation adapters report cosmetic failures separately
from required semantic notice failures. Neither service admits remote authority.

`Units/ForeignCityMovement` handles the separate post-landfall city phase. Captured
domain and live range/attack select occupation denial, nuclear preview/delivery or
treaty admission. It uses actual V04 permission without declaring war and actual
U07 SDI/blast action; interception uses cargo-aware U01/V01 loss, unlike the U06
delivery continuation's basic deletion. Its result tells the outer dispatcher
whether to continue ordinary movement. `ForeignCityOperation` privately routes
attack warnings and nested elimination incidents. The dispatcher still owns
land checks, movement charge, arrival, common finish and cleanup.
`ForeignCityMovement.State` retains the original mover, equal shared movement,
captured victim and actual attack/nuclear/intercepted-loss child. Restore binds
the child without repeating admission; detonation clears the captured pair
after the blast, while interception completes cargo loss before the origin redraw.
Enclosing movement, prepared Session reports and native save admission remain open.

`City/CaravanTrade` composes C07 local city entry, wonder donation and full
delivery. It retains the signed-home menu rules, actual U03 connection/V03 cost
queries, ordered payment arithmetic and three-draw reciprocal selection.
Payment/food and visible U01/V01 deletion precede actual route insertion; nested
incidents suspend before routes and do not replay payment. Food calls C03 cached
mode and consumes the existing shared food-row factor. Missing reciprocal names
require explicit backing after the earlier changes. `Session/CaravanOperation`
routes entry menus and deletion incidents privately.
`CaravanTrade.State` retains initial/menu, donation/deletion, delivery/deletion
and terminal boundaries. The actual lifecycle child and recreation restorer
preserve accepted payment, food, shields and losses. Delivery retains payment,
home, cargo, actor/victim and pre-deletion unit type; route selection still reads
live supplies/demands after the child completes. Restoration preserves menu text
without rechecking its eligibility and retains cosmetic diagnostics. Land-entry
and mission parents, native codecs and desktop pending-save admission remain open.

`Units/LandEntry` composes the captured-Land U02 checks with actual W03 adjacent
revelation, C07 caravan entry, V06 city/unit missions and C08 allied repair. It
returns the stop decision and retained destination owner; only a zero unit
mission reloads that owner. Trade and diplomatic city entry use the captured
foreign destination owner and live HumanPlayers membership. Their actual
lift/single-unit return changes stack order before the mission, even with
autoplay, suppressed frames or cancellation. `Session/LandEntryOperation` shares
private prompts and reply decoding with the existing caravan and mission
adapters, including cached visit/capture windows. The outer movement dispatcher
still owns boarding, ordinary arrival and cleanup.

`Units/MovementCompletion` retains ordinary arrival and common finish through
actual capture, revelation, aircraft/coast loss, hut and long-move children.
Its state preserves the finishing unit separately from shared movement, so the
capture-selected actor is still reloaded after capture. Restore binds equal shared
operands without replaying landing counts, visibility, rewards or timers. Cleanup
still uses the original slot bound and returns its full result. This core parent
checkpoint does not yet retain the outer dispatcher or prepared Session reports,
or admit pending movement to native files and desktop saving.

`Units/LongMove` supplies U04's retained long-move warning and signed timer/reversal
arithmetic; `Session/LongMoveOperation` privately routes continue/stop and defaults
cancellation to continue. U02 must call it before storing last direction.
`LongMove.State` retains entry, the accepted warning and completion. Restore
preserves the prompt's actor/token while its reply uses the retained slot's live
orders and timer. Enclosing movement and native file admission remain separate.
`Units/MovementCleanup` applies local bound-sensitive cleanup, captured-owner AI
orders/timer and live transport state, returning the full result. Dispatcher
lifetime and the deferred network authority path remain outside this helper.

`HutEntry` implements W06's local entry and six outcomes with real `CityCreation`,
`UnitCreation` and `ResearchGrants`. U02 supplies its already retained hut result
and mutable local-human context; the helper does not retest or consume the hut.
Redirects yield bounded work, including the permitted repeating scroll/nomad
cycle. `Session/HutOperation` routes created-city visits and scroll-grant choices
privately. U02 finish forwards the grant decision before its direction/cleanup tail;
the complete local dispatcher is tested through relocation, grant and cleanup.
Mercenary, nomad, barbarian and city rewards await retained U01/C01 creation.
`HutEntry.Operation.ResumeDecision` carries full contact replies; `HutOperation`
and U02 finish forward the resulting private decisions before home clearing,
late-city awards, redraw and movement cleanup. Cosmetic failures are reported
after committed gameplay completes, without duplicating rewards on polling.
`HutEntry.State` retains the entrant and point, outcome/redirect index, actual
city/unit/grant child, accepted city visit and completed diagnostics. Restore
binds equal shared movement operands without replaying notices or random choices.
Later city awards, home changes and barbarian scan reads still follow their
children. Enclosing movement and native save admission remain separate.
The low-seven regional presence check includes `SettlementRestrictions`, whose
two independent values are translated by F06; the unrelated high bit remains
opaque. Out-of-catalog Armor prerequisites require explicit discovery backing.
`BarbarianSpawning` implements local periodic raids/uprisings using actual unit
creation, sleep, stack relocation/deletion, treasury and same-medium control
queries. Search retries retain the nearest-city replacement; final creation
failure suppresses the notice without suppressing human-city redraw. Its
operation routes real nested lifecycle decisions and records cosmetic failures.
`GameRules.ExpandedBarbarianTypes` carries the specified base-rules bit through
F06 and setup. `BarbarianRansom` retains the chooser's nearest-city size before
replacing its city, then composes actual stack deletion and nested lifecycle
decisions after payment. `Formats/ClassicRansomText` reads CITY/BARBARIANS with
the shared scenario/install reader; missing selected message content fails with
a P04 diagnostic. `Session/BarbarianRansomOperation` routes payment privately to
the victim, then any nested decision to its own recipient. `BarbarianOrders` owns
W06's capacity-first transport/landing branch and land/leader neighbor scoring.
It composes actual deletion, pathfinding, coastal routing, ransom and pillage;
selected AiGoto orders remain for U04 execution. Landing wakes cargo and consumes
the ship's movement without relocating units. `Session/BarbarianOrderOperation`
shares private ransom/lifecycle routing and forwards pillage confirmation.
The shared chooser now invokes this operation; full A01/F04 scheduling remains
separate work.

`Units/MovementCompletion` composes U02 ordinary arrival, common finish and local
cleanup. It calls actual C09 capture, W03 revelation, U05 special/transport finish,
W06 huts and U04 long move in specification order, then applies bound-sensitive
cleanup. Capture reloads the shared moving actor; the resulting finishing unit is
retained through later children. `Session/MovementCompletionOperation` shares
capture/long-move prompt logic and privately routes nested loss incidents and hut
city visits. Cosmetic pause/refresh failures are diagnostics. U05 special finish
also collects cosmetic failures; boarding returns redraw diagnostics after required
state publication. Outer movement admission remains separate.

`Units/MovementRelocation` performs U02 local viewer/knowledge publication,
landing alert and early regional count, then actual U01 cargo lift, whole-group
visibility reset and relocation. Its result retains the hut presence from before
placement and the local viewer state for completion. Shift is a cosmetic input;
saved autoplay membership remains an explicit real input when consumed. U02's
supported repair gives absent/zero observers no viewer or animation state and
keeps hut presence independent. An unowned landing has no treaty partner; it
retains the early count and continues the ordinary notice/arrival gates. Required notices/publications retain
failure prefixes; cosmetic failures do not strand the lifted group. The outer
dispatcher and network authority paths remain separate.

`Units/MovementDispatcher` owns the local U02 movement guard and per-iteration
captures. It composes land checks, signed spare-holds admission, foreign-unit
combat, landfall restarts, foreign-city admission, charge, relocation and common
finish. Restarts retain the selected reply/options and reset only iteration
state; completion, failures and disposal release the guard without undoing prior
effects. `Session/MovementOperation` routes actual nested choices using shared
interaction helpers. Land entry derives its selectors from captured ownership
and live human membership; a finish without relocation publication skips the
optional enemy pause. Desktop player-command composition remains open; this
service does not silently broaden the existing `LandMovement` command.

`MovementDispatcher.ArrivalState` retains an ordinary land arrival paused at
its hut scroll's government choice or a surviving capture's required city report.
`PlayerMovementCommands.ArrivalState` keeps the exact displayed interaction;
`LocalArrivalMoveState` restores the accepted frontend command without replaying
admission. `NativeScenarioOwnerStateCodec.ArrivalMove` encodes the actual
finish/hut/grant chain in OC2ONE15 and the finish/capture/production chain in
OC2ONE16. OC2OWN19 reuses the capture extension for native scenarios, retaining
completed event state and scenario-command history. Both owners use the same
arrival-world validation and carry the command through desktop attachment. Capture restoration keeps the prepared city report
without rerunning P06 preparation. Other movement and espionage branches remain
explicitly excluded from pending saves.

`MovementOperation` signals `OperationStep.ReadyToContinue` when a bounded child
yields without a decision. `CommandRuntime` queues exactly one subsequent Proceed
behind admitted inputs, so the desktop's existing AdvanceOne timer can resume it.
Plain Pending remains an external wait. Interaction pauses, explicit input ordering,
effect publication and single disposal keep their existing command contracts.

`Ai/SettlementTactics` owns A03 §4 city-site selection and §5 fortress
classification. It retains effective/actual settler flags, nearest-city region,
strict radius ties, signed timer arithmetic and the independent advanced-human
founding tail. Actual C01 founding supplies the child result while A03 retains
its direct return-one contract. The four-line fortress scan includes both
coordinate parities and publishes actual A01 standing goals.
`TerrainWorkerTactics` supplies the following settler and role-21 work choices,
including retained GotoCity, separate recommendation/threshold policies, rotated
movement and actual standing/current goals. `SettlerPopulationReturn` composes
crowded-region return or city growth with actual cargo-aware destruction and
nested lifecycle checks. The shared chooser now owns this work loop; A01/F04
and desktop composition remain open.

`GlobalTurn` owns F04 §4 local global advancement. Concrete W06 spawning, W05
warming, A01 power and P09 throne operations observe the incoming nonzero turn;
calendar/peace advancement precedes the actual U04 reset, V04 reputation, history
deadline and V07 arrival. The retained operation forwards lifecycle and throne
decisions, historian acknowledgement and landing acknowledgement without replay.
`GlobalTurnOperation` routes private recipients using shared lifecycle/throne
interaction helpers. Its completion does not dispatch game-over presentation or
another arrival scan. `HistorianReport` prepares an immutable wealth ranking with
P07 ties and disclosure, without exposing treasury amounts or adding game RNG.
Full civilization/city sequencing and generated desktop command composition remain
open. The authored local profile now composes the shared global operation before
its restricted civilization/city path. `TurnOpeningOperation` presents retirement
and pending outcomes after global advancement; it never scans arrivals again.

`SinglePlayerTurnEntryOperation` composes F04 §3's human-wonder snapshot, optional
global advancement, retirement/outcome handling and four ordered S02 passes.
The event gate reads the current runtime resume values after outcomes, then
admits all four passes; each turn argument is read when its pass starts. Nested
choices keep their actual recipient. Quit skips events, required failures stop
the entry, and presentation diagnostics are returned after semantic completion.
Turn-entry checkpoints retain the admitted pass, call/acceleration inputs, prior
failure and terminal quit state. Global/outcome choices and nested mechanic
checkpoints remain unsupported. Scenario Session adapters separately retain
whether their completion effect was already published, so restoring a terminal
adapter does not publish it again. These APIs do not capture prompt authority.
Runtime `Multiplayer.ResumeEvent` remains separate from the F06 saved word.
The authored desktop end-turn command uses this entry and clears both resume
pairs after movement; its existing profile still excludes loaded scenario events.
The caller owns civilization/AI scheduling and subsequent resume clearing.

`Core/Ai/RelationReview` implements A08 §7 with actual border measurement, retained
emissary/warning/violation decisions, city knowledge, U01 relocation, V02 Anarchy
and V04 war/attitude effects. Each review initializes its signed working delta to
zero before border processing under A08/X01. Reached border assignments replace
that base; suspension retains it and later modifiers use the resulting live state.
The final no-contact overwrite still occurs after the complete modifier sequence.
There is no original-local input or missing-delta failure in production.
The full retained `DiplomacyTurn` composition invokes this child before actual
military aid and war-ally requests. Session routes review choices to the intruder.
Generated desktop human/AI game acceptance remains open.

`Core/DiplomaticTechnology` implements V05 §3's survey, cached-price sale and
repeated exchange controller. Shared best/second/wanted choices live in
`DiplomacyWorkspace`; survey counts and scores belong to each iteration. Actual
A08 valuation, V05 reception, V03 grants and captured-technology selection supply
the gameplay children. `Session/DiplomaticTechnologyOperation` routes offers,
research/government and intelligence choices privately. Full audience/menu callers
remain open.

`Core/DiplomaticGifts` owns V05 §4's gift menu and gold attitude valuation. It
composes the technology survey, retained grants, nearest-city query and stack
transfer. The meeting gift counter belongs to `DiplomacyWorkspace`; the future
audience entry owns its reset. `Session/DiplomaticGiftOperation` routes gift and
nested research choices privately. Full audience callers remain open.

`Core/DiplomaticFavors` owns V05 §4's favor controller and war price/distrust
queries. It composes actual technology negotiation, A08 patience, retained grants,
W03 `Units/NegotiatedMaps` and V04 alliance cancellation. Mercenary treaty changes
remain distinct from generic war declaration. `Session/DiplomaticFavorOperation`
shares technology interaction handling with direct exchanges. Full audience and
treaty-negotiation callers remain open.

`Core/NegotiatedTreaties` owns V04 §5's negotiated alliance, peace and ceasefire
wrappers, including actual stance evaluation. `Core/TreatyNegotiation` owns V05
§5's willingness, payment and solidarity stages and composes real grants, war and
treaty effects. `Session/TreatyNegotiationOperation` routes actor choices and nested
recipient research decisions. The local audience composes these services; production
movement/turn and desktop callers remain open.

`Core/DiplomaticDemands` owns V05 §5 aid, tribute, withdrawal and provocation;
`DiplomaticProposals` supplies proposal options and response dispatch through real
treaty/demand children. Its cancellation branch runs actual stance and expulsion.
`DiplomacyWorkspace.HadCeasefire` is the retained meeting input whose capture belongs
to `DiplomaticAudience` entry. `Session/DiplomaticProposalOperation` routes private
nested choices; treaty interactions are shared with direct negotiation. The
audience entry/opening is composed by `DiplomaticAudience`.

`Core/DiplomaticConversation` owns V05 §6 main conversation and common cleanup,
consuming explicit opening outcomes. It joins actual emissary reception, senate
queries, border measurement, treaty/demand responses, favors and gifts. Forced
treaties use bare V04 primitives; cleanup retains bounded request increments,
post-reset intelligence/tutorial reads and the separate AI-meeting-active flag.
`Session/DiplomaticConversationOperation` privately routes actor menus, nested
recipient choices and intelligence. Direct and conversation callers share the
gift, favor, proposal and conversation interaction adapters. The full local
audience and local contact compose this continuation; production movement/turn
and desktop composition remain open.

`Core/OpeningTreaties` owns V05 §6's opening alliance, ceasefire and peace offers,
separately from player-initiated bargaining. Explicit opening inputs carry paid,
declared-war, no-contact and hostile outcomes. The operation joins actual emissary,
senate, war, research-grant and negotiated-treaty services; its result carries
treaty-made, concession, senate-blocked and audience-termination outcomes to the
enclosing controller. Concessions retain live technology and grovel inputs versus
cached cash amounts. `Session/OpeningTreatyOperation` supplies private choices with
the specified zero-accepts treaty replies and decline-on-cancel behavior. Audience
entry and earlier demands/threats are composed by `DiplomaticAudience`.

`Core/DiplomaticAudience` owns V05 §6 local audience entry, S02 negotiation
permission, A08 opening evaluation, opening war/tribute/technology requests and
threats. It composes the real mode-one exchange, grants, war/alliance changes,
opening treaties and conversation/cleanup. Scenario action execution is a required
owning adapter, not an assumed-success default. Replies retain live demand and
technology reads; required failures preserve committed effects and cosmetic
failures remain diagnostics. `Session/DiplomaticAudienceOperation` forwards private
emissary, exchange, grant, treaty and conversation choices, sharing their existing
interaction adapters. V04 local contact dispatch now composes this audience;
production movement/turn/desktop callers remain open.

`Core/DiplomaticContact` owns V04 §10 local contact dispatch, using actual S02
permission checks and V05 audiences before common Contact/RecentContact writes.
Its AI continuation composes A08 security and ordered advance exchange, V03 grants,
V04 ally-war obligations and V05 ally help. AI peace/alliance/war paths retain their
own notice, observer, directed flag and reputation behavior. NATO city information
uses the actual C01 nearest query; absent city information is semantic absence.
`Session/DiplomaticContactOperation` privately forwards audience, research and ally
help decisions through shared interaction adapters. `DiplomacyTurn` can compose
the actual contact child before stale-contact cleanup and later relation work;
`DiplomacyTurnOperation` forwards full replies and private child choices. Production
desktop contact callers remain open; movement/revelation now composes the contact
continuation below. Network forwarding and
two-human network parley belong to the network session.

`UnitRevelation.Begin` retains the ordered W03 scan through actual diplomatic
contact. Cached entry and neighbor values survive private choices; later goals
and outer visibility read their specified live inputs. The synchronous entry
rejects a contact-capable graph when contact is allowed, before mutations.
`MovementCompletion` composes this continuation after arrival and before special
finish/cleanup. Direct and parent movement Session adapters route its private
choices and report cosmetic failures after completed gameplay. The desktop
composition root still needs the full service graph and audience presentation.

`UnitCreation.Begin` retains actual revelation/contact between initialization and
creation tutorials, returning the originally allocated slot. `ScenarioUnitActions`
uses it for S02 CreateUnit, then applies live veteran and home operands. It also
owns MoveUnit order assignment, including the classic unit-slot selector and signed
checks. `ScenarioUnitCreationOperation` forwards private contact choices and reports
cosmetic failures after the action completes. The retained dispatcher uses this
path; other creation callers still need it before general desktop composition.


`CivilizationRemoval` implements V01 forced removal separately from last-city
checks. Inline unit and city changes preserve the specified stack links, dead
records and radius-claim behavior; actual lifecycle spy escapes and recreation
can retain private decisions. `ScenarioDestruction` resolves the S02 recipient,
publishes local defeat when required, and waits for this removal before returning.
The matching Session adapters retain full replies and completion diagnostics.
The remaining caller hooks and desktop composition remain open.

`ScenarioTerrain` owns the S02 two-pass terrain action and cityless-civilization
reset loop. It retains actual C01/U01 deletion and V01 creation decisions;
`ScenarioTerrainOperation` routes them through the private Session interaction
path. `ScenarioTerrainEncoding` in Formats replaces the whole terrain encoding,
including retained file flags, through allocation-bound `MapCompatibility`.
W01 rectangular lookup aliases noncanonical parity; it does not select fallback
for parity alone. The remaining caller hooks and desktop composition remain open.

`ScenarioCivilizationActions` owns S02 MakeAggression and GiveTechnology
admission. Forced war invokes the actual synchronous V04 child; technology uses
the retained V03 grant with source zero. `ScenarioTechnologyOperation` routes
Library and emissary decisions privately and preserves diagnostic completion.
The retained dispatcher now composes both actions.

`ScenarioDispatcher` composes all eleven S02 action types with actual gameplay
children, live flags and final-only one-shot consumption. It retains complete
research replies through creation/contact and lifecycle chains. Dispatch and ordinary
trigger scans use explicit progress fields. `Capture`/`Restore` retain entry, prepared
text acknowledgments and completion against a matching event/world image, including
call identity, wildcard receiver progress, live city slots and diagnostic messages.
Creation/contact and technology children now have core checkpoint forms; terrain,
destruction and arbitrary city-name callbacks still reject capture. Text and
technology checkpoints join turn-entry/round adapters and native owner files.
Creation presentation and native codecs remain separate work and reject admission.
`ScenarioEventOperation`
uses the shared private decision routing, including local scenario text acknowledgements.
`ScenarioPermissionActions` performs first-match negotiation and all-match NoSchism
execution through this dispatcher. Retained constructors on `DiplomaticContact`,
`DiplomaticAudience` and `CivilWar` use it before their later effects; explicit
synchronous constructors remain for bounded authored callers. The typed dispatcher
factory closes the event/contact/creation dependency cycle.

`ScenarioPresentationActions` owns S02 wave-search and CD-selection policy, collects
all present text lines and applies the autoplay gate after required preparation.
Its media port owns platform playback; its text preparation delegate accepts
`ClassicScenarioText.Prepare`, which captures the current process's number/string
parameters once and applies P04's adopted substitution grammar. Its suppression
delegate publishes the S01 request. Native media adapters, the setup caller's
suppression consumption and broader presentation integration remain required. Remaining caller hooks,
general desktop composition and pending-operation persistence remain open.

`DiplomaticCities` owns V05 §8's offered-city list and local cession. It resolves
live IDs descending for every item, including duplicates, then composes actual
S02 CityTaken, U01 cargo deletion/V01 lifecycle checks, C06 production eligibility
and C08 Leonardo upgrades. Its current city can change after a garrison transfer;
later support, production and capture fields use that replacement. A missing
nearest result stops at the next required city read, preserving completed effects.
`DiplomaticCitiesOperation` routes nested choices privately. Negotiation admission,
the enclosing offer's final destruction checks and desktop UI remain caller work.
`City/TransferredCityProduction` shares C09/V05's first-eligible-defender repair;
it preserves signed cost/defense arithmetic and the zero-cost failure boundary.

`Formats/Classic/ClassicTextExpansion` preserves classic token spelling, selector
meaning and fixed cursor advancement, including STRING/NUMBER suffix behavior.
It uses owned inputs, does not rescan inserted text and preserves Unicode semantic
parameter values. Missing selectors, truncated tokens and unsafe HEX padding widths
receive explicit diagnostics. `ClassicScenarioText` captures fresh parameters for
each action and follows process parameter-object replacement; retained prompts keep
their already prepared content. `ClassicDialogResource` decodes P04 dialog sections
with captured substitutions, authored option values, edit constraints, buttons and
layout hints. The desktop scenario briefing is its first consumer; other dialog
families and complete presentation remain open.

`Formats/Classic/ClassicEventParser` reads classic EVENTS through the shared F03
reader into the same S02 event records. It preserves ordered append, shared
recognition flags, numeric gates/wrap, repeated action payloads and partial helper
failures. Name lookup uses live civilization/rule names and an explicit comparison
profile. Direct `Read` retains earlier records/fields on a grammar failure;
`ReadCatalog` supplies `LoadDialogServices.LoadEvents` and rejects a failed catalog
before installation. The parser does not execute actions. Actual retained trigger
and accepted-load cases execute parsed actions through the existing dispatcher.
Bare THEN without IF is explicitly rejected; original DEBUG traces are not
reproduced. Native scenario admission/error notices and media adapters remain open.

`Formats/Classic/ClassicEventWriter.Encode` produces S03 §12's event text in
Windows-1252 with CRLF records and flag-ordered actions. Saved payload names remain
distinct from destruction/gift recipients resolved against supplied civilization
names. Text stops at its first absent slot, and Consumed emits HASTRIGGERED even
though parsing it does not restore that flag. The optional readable-backup image
retains its preamble and trailer bytes; missing markers reject. Encoding is pure
and does not claim a runtime-state round trip. `ClassicEventFile.Write` prepares
the chosen language file before invoking `IBackupFileStorage`. Native
`ClassicStorage.ReadAll/ReplaceWithBackup` retains the old file as EVENTS.BAK and
publishes a flushed, closed staging file using X01's atomic safe-failure policy.
Failures propagate; accepted event edits and Loaded do not change. This port is
separate from F06's existing partial-write `Replace`. Trusted editor admission
and desktop controls remain unfinished joins.

`Formats/Content/NativeEventContent.Load` admits `openciv2-events/1` from the
resolved content pack and binds installed rule IDs and current civilization names
into the same S02 records. It stages the complete catalog before installation;
saved event continuations must not be replaced with these fresh definitions.
`NativeEventDefinition` retains the exact resolved sound resource and its owner
alongside the classic-compatible path payload. `Session/NativeScenarioEvents`
installs fresh definitions into one candidate and binds media to those actual
event objects. Its media wrapper supplies exact resolved resources and positive
logical music tracks to the host; it preserves classic path/CD behavior for
classic records. A removed native event or mismatched sound binding fails without
filename fallback. `LoadDialogServices.NativeEvents` explicitly selects this
source only when a scenario has no saved event state. The retained F06 wrapper
keeps its music gate and executes ScenarioLoaded before later cleanup. Hosts
compose the bound media wrapper into the gameplay graph before dispatch.
`NativeScenarioEvents.Capture/Restore` separately snapshots runtime records and
rebinds their actual objects to archived native sources after checking source and
ordered event identities. `Formats/NativeEventSnapshotCodec` preserves canonical
scalar state and all nullable UTF-8 strings, without refreshing stored names or
resetting Consumed/wildcards. Restore requires an empty candidate event collection.
`NativeScenarioEvents.AcceptEditorChanges` reconciles a completed S03 edit under
exclusive host ownership. Surviving handles retain native IDs; new handles get
collision-free editor IDs. Every current event supplies an explicit declared
sound resource or classic wave fallback. Preparation validates the entire list;
accepted bindings survive later file errors. Edited snapshots use OC2EVT02 and
exact owners use OC2OWN14/OC2HOT09, retaining source receipts, event payload and
logical media choices. Legacy snapshots keep the exact original-catalog contract.
Trusted editor admission/replay and graphical controls still need to compose this
service with the Core editor lifecycle.
`SinglePlayerGame.NativeScenario` now composes declared world/gameplay/events/media
with host-supplied rules/text and S01 presentation. `ScenarioContinuationCodec`
binds the current F06 world, exact content archive and native snapshot;
`ScenarioContinuationStorage` captures event state on the owner lane before
external replacement. `ClassicGameFiles.SaveWithoutEvents` omits only the encoded
classic event block, preserving live records and native Unicode. Native autosaves
retain F04 rotation with `.oc2save` names. Load checks installed rule identity and
restores event bindings before F06 completion. For standalone rules and text, playback, pending operations and replay see
the [integrated desktop results](m5-acceptance.md).

`Contracts/ScenarioClient` and `Session/ScenarioClient` define the initial host
scenario capability. `SinglePlayerGame.BindScenario` ties it to the selected native
owner. Independent read/operation/recipient grants return owned bounded pages and
queue S02 treasury/private-dialog operations without a player actor. Shared
`AuthoredDialogOperation` owns typed choices/timeouts; `CommandRuntime` routes only
the granted recipient's prompt and withholds scenario results/effects from player
bindings. Revocation preserves an already accepted reply. The owner guards saves,
autosaves and replay against missing scenario task/grant persistence.
`Automation/ScriptTask.Scenario` joins bounded Lua observations, granted commands
and explicit private choices to the common task loop. `LuaMachine` and the desktop
worker select the prelude profile before source execution; host dispatch separately
enforces capability boundaries. `Formats/Content/ScenarioScripts` validates declared
source catalogs; `BindDeclaredScenarioScript` issues once-per-owner leases after
explicit setup activation. `Desktop.Automation/DesktopScenarioScripts` schedules
isolated tasks, keeps logs/errors private and follows only granted frontend prompts.
`SessionPanel` clears withdrawn results so private choices cannot remain stale.
Durable task composition remains open; see [the profile](scenario-client.md).

`Session/ScenarioCommandState` captures owned scenario leases, submission cursors,
retained command results/effects and ready inputs. Restoration requires a fresh
matching candidate and independent approval of the saved identities/grants.
Explicit dialog locals resume without Begin; accepted replies stay queued and
withdrawn prompts do not reappear. Remaining timeout durations move to the new
clock. `ScenarioCommandStateCodec` persists this component as bounded
[OC2CMD01](content/scenario-command-state-format.md), checking authority references,
command lifecycle, ready inputs and private dialog semantics before exposing
decoded data. World/RNG/round/task and player delivery state remain separate
integration inputs; this does not enable full-owner saves.

`Session/ScenarioPlayerSetup.Select` owns the S01 single-player phase after a
complete F06 load. It requires an inactive candidate so old player leases cannot
survive human selection. It resets the specified live options, prepares the
associated/generic briefing with F04 dates and eligible sprite, offers every
alive civilization 1–7, and applies human/resume fields before the separate
difficulty/gender/name retry loop. Accepted effects survive a reload result or
later failure; both title columns reset from installed government defaults.
Its explicit input domain is nominal difficulty/gender and names of at most 23
Unicode characters without NUL. This phase is not hotseat setup.

`Session/ScenarioBriefingSetup.Show` now shares that post-load preference and
briefing phase with `ScenarioLocalSetup.Prepare`. The latter implements S01's
local difficulty, multiplayer options and actual N03 timer retries. It leaves
mode assignment and player count to N04. `ScenarioLocalSetup.SelectHumans` then
selects existing alive civilizations, retaining name/resource/gender retry effects
and the distinction between the first resume seat and last stored player.
Both stages require an inactive candidate. `HotseatGame.StartScenario` owns the
classic load/reload loop; desktop scenario installation remains open. The callable e-mail timer skip does
not enable an e-mail transport.

`SinglePlayerGame.StartScenario` composes that phase with actual F06 loading and
the full gameplay graph for classic single-player scenarios. The candidate lane
asks for a file, selects its alternative, completes private load decisions/title/
cleanup, then runs setup. A reload retains both RNG streams and preferences while
using a distinct choice scope. It revokes the temporary load observer, clears
inactive command definitions, and rebuilds the graph for the selected human.
The returned owner is ready for F04 without having executed an ordinary round.
Ordinary `LoadClassic` shares graph composition and keeps its prior behavior.
Both owner entry paths reject fresh native event sources until their packaged
source/media continuation exists. Native scenario/rule continuation, native
briefing identity mapping, hotseat entry and desktop prompts remain open.

`ScenarioTriggers` owns ordinary S02 matching for Turn, TurnInterval, RandomTurn,
ScenarioLoaded, UnitKilled, CityTaken and ReceivedTechnology. It preserves live
traversal, persistent wildcard binding and polling, and invokes the real retained
dispatcher. `ScenarioTriggerOperation` routes its private choices. Capture and
casualty constructors use these triggers at their specified ownership/deletion
boundaries; their Session adapters report retained child presentation failures
after semantic completion. Broader enclosing diagnostic propagation remains open.
F06 post-load uses the retained workflow below. The F04 turn passes and V05 cession
still need integration; the Foreign Minister now runs the retained permission
child before contact publication. Direct trigger calls do not add other callers' gates.

`Session/ClassicLoadDialog.Begin` retains the accepted-file workflow around the
actual core loader. Its typed child factory runs after content/world installation
so map-bound services refer to loaded storage. ScenarioLoaded decisions precede
music/title and cleanup. `ClassicLoadedUnitCleanup` repairs the live unit scan and
uses actual retained lifecycle deletion for invalid coordinates, including restart
research choices. The load operation preserves its world pin until completion,
failure or disposal and publishes at yields. `Load` keeps the synchronous
compatibility path. A trusted host must own the cooperative mutation lane and
route pending decisions to their participants; desktop UI composition is pending.

The optional desktop automation launcher also attaches `DesktopScript` to a full
`SinglePlayerGame`. `SeamApp.SinglePlayer` owns task replacement, and
`SinglePlayerView` pumps it and preserves its retained command results.
`ObserveProductionChoices` uses the pure C06 eligibility list shared with the
actual production menu; calculation/advice and switching confirmation remain
inside the production command.

`ScriptTask.Observations` and `ScriptTask.Reports` implement bounded Lua projections
of the admitted Contracts values. They cannot prepare reports or access gameplay
state. Page revisions, map fact states, nullable report fields and exact IDs stay
explicit. `ReplyBuilder.Field` accounts for metadata added to paged objects under
the same payload budget as their rows.


## M4a ordinary-game rule behaviors and hooks

`Core/Rules/RuleBehaviors` declares finite sites and immutable unbound/bound
conditions; `RuleBehaviorEvaluation` reads reached live facts in order and returns
typed operands or configured rejection identities. `Formats/Content/RuleBehaviorContent`
admits the complete behavior document, binds explicit canonical/native IDs and
checks per-site inputs. `GameplayContent` maps v1 to classic behaviors and loads
an explicit v2 behavior descriptor. `RuleHookContent` admits explicit Lua source
closures and binds declared facts; nonempty hooks require a host-supplied compiler. The
Contracts rejection model contains no hidden observed values. The data and its
six-specification provenance ledger are checked by `tools/check_rule_behaviors.py`.
`tools/generate_rule_behaviors.py` produces Core's immutable `ClassicRuleBehaviors`
from that data and the explicit binding profile. Unselected low-level tables use
this default; selected ordinary owners replace it with their bound definitions.
The validator detects stale generated data and the shared suite checks equality
with the content binder. `BuildingAvailability` evaluates its selected location,
dependency and plant conditions after the prerequisite/no-city/presence gates;
its existing player, production-menu, A02 and transfer consumers share the result.

`SinglePlayerRules` binds the selected bundle before actual generated/loaded rule
installation. Each owner publishes an immutable `GameRuleIdentity`; the format-4
replay tape pins its canonical fingerprint and rejects a missing/mismatched
selection before execution. Candidate failures preserve the previous owner.
`GameplayArchive` retains exact selected sources. `RuleContinuationCodec` and
Session's `SaveContinuation`/`LoadContinuation` preserve them with the effective
identity outside classic bytes, reject installed-rule mismatches before gameplay,
and retain F06 preparation/failure behavior. Custom F04 autosaves use `.oc2save`
names and ordinary current/backup rotation. Replay version 5 distinguishes these
capsule saves from explicit classic exports. Loading remains an F06 continuation
with host-selected fresh RNG seeds, not a full-engine checkpoint.
Desktop selection/capture is implemented. `TerrainWorkOrders` evaluates bound
player requirements and live road/farmland completion policy. The corresponding
AI terrain callers consume the same definitions without acquiring player gates.
`TerrainWorkChoices` exposes owned live availability; `RuleRejectionPresentation`
resolves configured references using installed names for menus/results/notices.
`BuildingAvailability.CheckImprovement` supplies ordered C06 rejection details;
`ProductionOrders` optionally collects them in its existing list walk, and
`PlayerProductionOperation` retains that evaluation for rejected commands.
`CityProductionChoices.Unavailable` exposes reasons only for owned live cities;
the desktop city Production tab displays them with current configured names.
`CityEconomy.Trade` and `CityHappiness` read named content operands independently;
`BuildingMaintenance` retains its ordered upkeep/payment pass while evaluating
the two Barracks operands. `UnitMovement.Allowance` applies the nuclear operand
in road-movement units before wonder and damage arithmetic. Its detached input
uses `RuleBehaviorContext.SubjectType`; slot-backed terrain checks still read
their unit when reached. AI consumers retain their own cached/full calculation
and allowance paths. `Contracts/RuleHooks` defines the owned primitive invocation
boundary. Optional `Automation/LuaRuleHook` is a numeric runtime pilot with fresh
module/environment state, declared read-only inputs and sanitized errors. Its
compiled prototype stays private. `LuaRuleHookAllocationBudget` charges table/closure
creation and table writes before pinned runtime instructions execute; the numeric
profile 2 caps positive integral table indices to prevent exponential array growth. `AutomationCases/RuleHookCases` supplies shared
native/WASM isolation and resource cases; `RuleHookPilot` and
`tools/dotnet/measure_rule_hooks.py` compare primitive runtime calls in ordinary
and managed-heap-limited processes. `tests/OpenCiv2.RuleHookWorkloads` composes native
setup/load, presentation, observation and turn services with retained owner access
for measurements. It references the desktop assembly for bootstrap/storage/media
and includes that assembly in its source-identity receipt;
`tools/dotnet/measure_rule_workloads.py` authors equivalent data/Lua definitions and
binds interleaved full-game measurements to source, artifact and fixture identities.
It times no rendering and replaces no mechanics or AI policies.
`RuleHookBindings` installs executable programs
separately from published snapshots and replaces reached named data operands.
`SinglePlayerRules` receives the optional compiler from generated/loaded services;
game-rule identity format 2 pins resolved hook declarations and provider identity,
while data-only identity remains format 1. The shared `RuleHookGameplayCases` run
actual mechanic and owner continuations with a test provider in the Lua-free suite
and real Lua in the optional native/WASM suite. The optional desktop launcher supplies
the compiler in manual `--human` and player-script modes, including setup/replacement
and captured replay. `CommandRuntime` preserves sanitized hook/site diagnostics on
admission and continuation failures. `SessionPanel` clears failed observations;
`SinglePlayerView` disables affected choices and closes failed city calculations
without automatic retries. `RuleHookFailureCases` exercises actual sale/turn
failure prefixes and replay with both providers. Numeric profile 2 uses the
qualified in-process model and deterministic limits in the
[resource policy](performance/rule-hooks.md). `check_rule_hook_budgets.py` verifies
the scoped reference game/AI/UI and primitive budgets without introducing timing
into gameplay. The [acceptance audit](m4a-acceptance.md) records desktop completion;
[the work record](m4a-desktop.md) retains the historical evidence and platform limits.


### Native desktop package selection and briefings

`DesktopNativeScenario` mounts explicit content manifests, asks for missing pinned
parents, captures exact sources and offers complete locale/scenario choices.
`ScenarioBriefingContent` consumes the selected documents/text association and
validates the selected message against S01's registered parameter/choice signature.
It preserves literal Unicode and source receipts; it does not validate the entire
native text surface. `DesktopScenarioSetup` renders that owned message and maps
continue/reselect by identity. Classic setup keeps its existing resource decoder.

`DesktopRuleSelection` recognizes ordinary and native scenario capsule magic;
`LoadedGame` routes the latter to `LoadScenarioContinuation`. Native package owners
save capsules even when their gameplay bundle uses classic mode. `ClassicGameMedia`
accepts bound native wave bytes without filename search and uses skip for unavailable
logical tracks. Hybrid starts use an explicit classic folder. Standalone package rules and the
[bundled English profile](content/bundled-classic.md) support source-free play.
`LoadedGame` reconnects eligible standalone scenario autosaves to
`DesktopPackageWorkspace.AttachWorldExport`. See the [replay profiles](replay-format.md)
for qualified roots.

`Automation/ScenarioStepTask` runs source as explicit pure continuation steps,
then admits one returned command on the existing scenario lease. It shares
`ScriptTask.ScenarioObservation`, descriptors, interpreter limits and worker
transport. `ScenarioStepCheckpointCodec` persists bounded explicit metadata, while
`IScenarioClient.SubmissionCursor` fences competing submissions. Full native owner
restoration and package activation of this profile remain separate joins; the
metadata codec does not weaken current save guards.


`Automation/PlayerStepTask` provides the corresponding explicit-state player
profile over an exclusive ordinary automation lease. It reuses the scoped
`ScriptTask.Observe` adapter and shared `StepValues` validation, while keeping
scenario authority unavailable. `IPlayerClient.SubmissionCursor` fences newer
submissions on the same live lease, including rejected admission; other bindings
do not change it. `PlayerStepCheckpointCodec` binds source/API/state identity,
phase/data, limits and retained command IDs. Capture/restore requires all those
records, and never reconstructs a submitted command from text. Desktop owner
persistence, step-task handoff and subscription restoration remain separate joins.

### Native retained workspaces

`Formats/NativeWorkspaceCodec` owns the [versioned workspace component](content/native-workspaces-format.md).
It retains stack/deletion flags and replies, human/turn runtime fields, unit totals,
city calculation/mood arrays, wonder summaries, production notices, diplomacy,
espionage, score, spaceship work and complete U03 path costs/queue/cursors.
`GenerationPathWorkspace.Capture/Restore` supplies an owned path snapshot without
exposing its mutable backing. The codec uses explicit fields, not CLR layout.
Decode stages complete checked data; `NativeWorldWorkspaces.Apply` copies into a
matching world without mechanic callbacks or shared arrays. Applying twice to
different targets produces independent workspace state. The owning native-save
format still must bind entities/map, process/rules, RNG, events, commands and turn
continuations and install a complete candidate atomically.


`Formats/NativeEntityCodec` retains all unit/city backing and scan bounds under
[OC2ENT01](content/native-entities-format.md), including unoccupied and unscanned
payload. It preserves tokens without renewal, full coordinates, separate carrier
and destination fields, nullable slots, independent specialists and UTF-16 city
names. `NativeEntities.Apply` performs only value copies and scan installation.
`Formats/NativeMapCodec` uses [OC2MAP01](content/native-map-format.md) for geometry,
allocation state, logical tiles, player remembered layers, nullable coarse grids,
region summaries and independent barbarian backing. `MapStorage.Capture` returns
owned immutable storage; `Restore` validates and stages before swapping, preserving
the destination process fallback binding and invalidating old spatial identities.
These components require enclosing world/process/authority binding before play.

`Formats/NativeWorldRecordCodec` owns [OC2REC01–04](content/native-world-records-format.md):
logical globals/civilizations, names, setup, multiplayer, scenario parameters,
layout/views and power/elimination/casualty histories. It preserves independent
semantic flags, saved/runtime resume fields, counters and every fixed backing slot.
`NativeWorldRecords.Apply` performs value copies only, sharing immutable strings
and owned string lists but no mutable backing. It leaves entity/map/workspace,
events, process state and lifetime unchanged. Full native continuation must bind
all components and install a validated candidate under restored session authority.

`Formats/NativeProcessCodec` restores [OC2PRC01](content/native-process-format.md)
into a fresh `ProcessContext`: tokens, preferences, text parameters, fallback tile,
mutable rule tables and behavior trees, label backing, live leader names/titles
and naming cursors. Saved loaded/double-movement markers remain independent of
actual table contents. Optional executable hooks/calculations require matching
provider/definition fingerprints and explicitly supplied fresh bindings; decode
never invokes them. Construct the candidate world with the returned process,
then restore the other components and install the complete owner atomically.

`Core/State/EventCollection.Capture/Restore` retains monotonic runtime IDs and
shared mutable-string topology using an owned, first-use-ordered text pool.
Restore validates and stages allocation before replacing any collection backing.
`Formats/NativeEventStateCodec` supplies the exact [OC2EST01](content/native-event-state-format.md)
layout, independently of quiescent OC2EVT01 package snapshots. `NativeWorldCodec`
joins process, world records, entities, map, workspaces and events under
[OC2WLD01](content/native-world-format.md), constructing the candidate world against
its decoded process fallback. It returns only a complete staged pair. Session
identity/authority, RNG, content/media and pending continuations still belong to
the enclosing owner and are not inferred by this decoder.


`Session/NativeScenarioOwnerState` joins these components into an owned in-memory
engine checkpoint at settled human input or a supported turn-entry event text
acknowledgment. `SinglePlayerGame` stages a fresh
runtime, restores exact world/process/RNG and round state, rebinds packaged event
media to existing event identities, then restores scenario authority and player
history, private delivery queues, notices and report caches. Live prompt deadlines
are rebased in both command state and queued frontend updates. Restoration skips
F06 loading and S01 setup; failure disposes the candidate. `ClassicFileSnapshot`
and `Formats/RecordCompatibilityState` rebind opaque imported records and map/event
bytes to the new world lifetimes without converting semantic state through F06.
The original event-binding rules/names are retained separately from mutable live
tables. Capture permits only the single frontend at a supported input boundary;
other owner workflows and player bindings must finish or detach first. At a
turn-entry event, the owner retains its scoped command/round segment, exact
interaction identity and optional queued choice/cancel. The separate scenario
command component contains only scenario-owned work. Accepted replies retain
their original controller provenance even if that controller has since detached.


`Session/NativeScenarioOwnerStateCodec` persists that complete engine checkpoint
as [OC2OWN01/OC2OWN02/OC2OWN03/OC2OWN04/OC2OWN05](content/native-owner-state-format.md). Version 1 retains
its exact encoding for settled human input; version 2 replaces the input state
with an explicit pending round command. Version 3 adds GiveTechnology state and
the prepared private interaction, including nested Library choices. Version 5
adds turn-event creation/contact state and its cached private prompt, with optional
player bindings. Restoring it
does not repeat grant effects, report preparation or random draws. The extension schema names every field
and its order. Explicit metadata fields retain
player delivery, reports, round locals and classic adapter data, including raw
UTF-16 text. The closed schema lists field order and polymorphic tags; production
uses no reflection or arbitrary type activation. Original event-binding rules use
`NativeProcessCodec.EncodeDefinitions/DecodeDefinitions`, sharing bounded process
rule encoding in a canonical definitions-only carrier. Decode remains inert;
complete world/binding validation and independent authority approval occur when
staging the fresh owner. Task checkpoints and desktop installation remain separate.
Version 4's `PlayerOwnerState` and codec extension preserve explicitly authorized
ordinary automation leases, their submission/delivery cursors and production
queues, plus one private authored player dialog before display, while waiting or
after input acceptance. Restore returns scoped player clients for explicit task
reconciliation, without starting Lua. Default capture/restore still excludes
these bindings; pending gameplay mechanics and player-task replay remain guarded.


`Desktop.Automation/DeclaredScenarioTasks` is the trusted engine/task composition
owner; the Lua library still depends only on Contracts and the descriptor parser.
Catalogs select coroutine execution by default or explicitly select steps plus a
state version. The adapter retains one step interpreter until its transition,
then rotates to the next task. Terminal step metadata and leases stay retained
until disposal. `DeclaredScenarioCheckpointCodec` joins the exact native engine
and every step checkpoint under [OC2TASK1](content/declared-scenario-checkpoint-format.md).
Restore validates declared/activated tasks, scheduler, grants, hashes and schemas,
then reconciles commands against the returned engine leases without creating Lua.
The same host source is linked into shared automation cases so native and WASM
maintenance checks exercise the production composition. Desktop save/load and
presentation installation are still guarded and remain the next integration.

`Desktop.Automation/DesktopScenarioPersistence` now supplies the optional desktop
continuation port. Its OC2DSK01 envelope adds owned desktop inputs to OC2TASK1;
`LoadedGame.StartSelected` handles approval and stages the exact engine before
restoring tasks and presentation. `SinglePlayerDesktopGame` owns persistence and
disposes it before the engine. `SinglePlayerView` uses that owner's save admission
and retains cursor/unit/city inputs in `SinglePlayerDesktopPresentation`, keeping
file actions accessible during a checkpointable private choice. The base desktop
does not reference Lua. `NativeProcessCodec` optionally binds pure executables
against fully decoded rule definitions, then verifies the stored fingerprints;
`RestoreNativeScenarioOwner` supplies the archived source declarations and compiler.
The [desktop image contract](content/desktop-scenario-checkpoint-format.md) records
the admitted boundary and the remaining classic-content dependency.

`Session/NativeScenarioReplay` starts a bounded journal at a supported owned engine
checkpoint. `NativeScenarioReplayCodec` wraps that checkpoint and a version 6 input
tape in OC2NRP01; `SinglePlayerReplayCodec.Scenario` owns scenario input encoding.
The runner verifies owner/environment identity and explicit initial and subsequent
authority approval before replaying on a staged owner. Declared task activation uses
the normal package admission path, but never starts its producer interpreter.
`ReplayAudit.Scenario` hashes authority, activation and accepted-input queues beside
the existing RNG/command audit. Recording disposal detaches only its journal;
failed replay disposes the candidate. Pending final decisions are supported, but
the result has no inferred Lua checkpoint. Desktop resource capture and controls use the native envelope below; the ordinary
desktop replay guard remains enabled.

`Platform.Native/ClassicTextCapture` freezes actual native text lookups, including
absence and current storage working-directory context. `ClassicTextSnapshot`
reopens only declared owned resources and never touches disk. Its OC2TXT01 codec
checks canonical ordering, bounded UTF-16 identities, byte limits and integrity.
Captured streams share `ClassicTextFiles`' text implementation with a seekable
owned byte source; offsets beyond EOF retain native End behavior. This is the
external text component consumed by the desktop native scenario recorder.


`DesktopNativeReplay` joins first supported owner capture to frozen classic text,
classic wave lookups, initial memory storage and desktop view. Its OC2DNR01 and
OC2ENV01 codecs bind the finished resource collection and final world hash.
`DesktopReplaySegment` selects this profile for native packages/checkpoints;
`DesktopReplayRecording` retains mixed accepted-owner sequences. The optional
launcher exposes `--human --record` and replays to an OC2WLD01 world image without
producer tasks. `ExecutionBoundary` runs before task attachment and around engine
pumping; capture during a native journal remains non-mutating. Native continuation
saves still record status and attempted output digests through the shared save path.

### Declared scenario rule inputs

`Core/State/ScenarioVariables` owns typed per-world values.
`Formats/Content/RuleBehaviorContent` binds version 2 declarations and facts through
the existing evaluator and hook/calculation inputs. `Session/ScenarioClient` owns
the separately granted pages and set commands; `Formats/NativeScenarioVariableCodec`
and native process/world version 2 retain declarations and current values. The
[contract](content/scenario-variables.md) defines bounds, identity, revision,
checkpoint and replay semantics. The Foundation and shared Lua scenario-variable
cases cover real mechanics, queued writes, private decisions, step restoration
and producer-free replay. For integrated editor, event and hotseat coverage see
the [M5 audit](m5-acceptance.md).

### Scenario unit orders

`Session/ScenarioUnitCommand` owns the independently granted `scenario.order-unit`
command, with live token/expected-owner checks at admission and execution.
`Core/ScenarioUnitActions.Order` shares the classic MoveUnit eligibility and
assignment helpers. The classic event retains its rectangle/quantity/slot scan;
the native command names one tokenized target. The command-state codec retains
queued requests and validates the exact one-effect result without introducing a
new continuation or wire tag. The scenario script catalog explicitly lists the
new grant; ordinary player/developer clients cannot acquire it.

### Hotseat handoff prerequisite

`Core/HotseatHandoff` retains N01 password retries and N04's outgoing-cursor,
introduction and actor transition over a matching world. Its decisions contain no
password value. State capture retains only phase, recipient and accepted-result
facts; restoration executes no gameplay or cursor read. The parent must conceal
views and revoke outgoing input before beginning, route host-only prompts, and
apply a returned center/cursor intent within the same handoff boundary before
exposing an incoming frontend. Password cancellation still commits the prescribed
handoff fields while retaining an inactive loop; it grants no frontend authority.
The round owner, roster/setup, timers, participant binding, task concealment and
desktop UI are separate required joins, not implemented by this core operation.

`MultiplayerValues.Introduced` retains F06 signed words. `StateAuxConversion`
preserves them through classic blocks; the native world-record component selects
version 2 for non-0/1 values. Existing version-1 bytes keep their encoding and
meaning. N04's exact-one test belongs to the handoff, not the file decoder.

`Session/HotseatTurnEntryOperation` owns N04's opening phase before civilization
scanning. It calls actual global advancement with reset selector -1, then local
retirement, `HotseatOutcomeOperation`, the all-humans-dead notice and S02's four
ordered passes. The outcome wrapper captures human count before V08 reports and
uses the live actor/membership afterward; it returns the enclosing loop's exit
decision without changing session-active or participant-roster fields. Retirement
and Hall presentation admit both single-player and hotseat; network transport is
not part of these local adapters. Pending operations retain their children in
memory, but do not yet expose native checkpoint state. The round scheduler below
consumes them; desktop bindings and native continuation remain separate work.

`Session/HotseatRoundHost` composes the actual N04 civilization scan with those
opening/outcome services, `HotseatHandoff`, local civilization upkeep, start
notices and human/AI movement. A command segment completes at each hotseat
transition; after disposal, the trusted host drives `ResumeHandoff` using its
current boundary object. Stale objects cannot answer later prompts. The required
`ConcealAndRevoke` callback runs before any incoming password/view work and failures
abort the owner. The host applies the result without granting an incoming binding
on password cancellation. Cosmetic round ports retain diagnostics independently.
The scheduler preserves roster narrowing/restoration, saved actor production,
unsigned resume eligibility, selected timer cleanup and normal finish. It omits
N04's excluded sentinel casualty notification/write, with no ninth casualty log or
private deferred-drawing state in production.

`HotseatRoundHost.SubmitSegment` queues that retained segment on the runtime lane
without a player actor or controller. `SegmentResult` is a trusted-owner API;
the private `host.hotseat-round` descriptor is never registered as a player command.
The owner supplies a local participant for otherwise unaddressed notices; explicit
mechanic recipients take priority. Only that recipient's current bindings see a
pending interaction, with no round effects or result. Rebinding restores the
waiting choice. Participant removal/reassignment cancels an already shown choice;
changing the default recipient before publication rejects the step. Pending engine
work excludes new player commands. Single-player owners and their existing replay
profiles cannot run this lane. Full hotseat checkpoint/replay remains separate.

`SessionRuntime.PrepareHotseatHandoff` revokes every outgoing participant binding
and cancels only accepted local commands whose continuation has not started.
Started commands, peer work and queued outgoing replies must settle first; no
accepted effect is rolled back. Scenario commands/authority and waiting private
scenario or host-round prompts survive the barrier. The incoming frontend must be bound by the
outer owner only after the handoff permits disclosure. This explicit barrier does
not alter ordinary `Revoke`'s accepted-work/rebinding behavior. Desktop caches,
automation handoffs and HOT I/O join through their owners below; durable task
metadata and replay remain separate integrations.

`ScriptTask.SuspendForHandoff` joins that revocation boundary without retaining
an active player lease. It stops interpreter polling while preserving the private
VM, pause state and command IDs. `RebindAfterHandoff` checks the complete original
player/session/access scope before using a new lease; prior receipts remain
queryable and cached targets still pass ordinary command admission. The runtime
owns queue detachment and pending-command settlement. The desktop join below owns
private task adapters; durable task save/resume remains separate work.

The desktop join uses `IHotseatDesktopAutomation` and `DesktopHotseatScripts`.
`HotseatDesktopGame` detaches the adapter after session revocation, clears the
private view, then reattaches it only after authentication. The optional host
retains separate task/output records per participant and acquires a fresh script
binding only at an admitted input boundary. `Retains` protects command records
across concealed seats; terminal cleanup revokes bindings and retries retirement.
`SeamApp` owns replacement/disposal, and native capture checks all live tasks,
including suspended ones. The launcher selects the same explicitly supplied
source for independently started per-seat workers. Durable tasks and hotseat
replay remain separate work.
`HotseatGame.HasHumanParticipant` exposes retained roster/liveness to this host;
`StopDeparted` cancels unreachable tasks without confusing temporary active-human
masks with departed seats. Native saving can therefore recover after departure.

`HotseatSession` composes that scheduler with the shared gameplay graph and player
commands. An accepted password/view handoff enables the current civilization's
input admission; concealment clears it before the outgoing barrier. Player
`turn.advance` and `turn.end` request the next engine step. The trusted owner calls
`SubmitRound` after player commands/replies settle, then pumps the runtime and
reads `RoundResult`. Engine steps borrow the same presentation scope and traversal
guard as player steps, without a player actor. Explicit research notices retain
their civilization recipient. Hotseat pending outcomes remain with N04 after the
movement phase; player action wrappers do not run the single-player close-game tail.

The existing `ObserveSinglePlayer`/`SinglePlayerObservation` names are retained for
API compatibility and now serve the current local gameplay owner. Facts stay
observer-filtered and command availability uses the hotseat admission boundary.
Only `SinglePlayerSession` attaches the single-player checkpoint/replay owner.
`HotseatDepartureOperation` owns V08/N04 Quit/Retire: confirmation, actual ending
reports, participant-mask exposure, V01 forced removal, the departure latch and
live-mode restoration. A remaining participant keeps the loop; only the final
human's display-close child stops it. Retained removal decisions keep their own
recipient. `HotseatSession` requests round cleanup after accepted departure, even
when a report or redraw failed. Native world-record v3 preserves the latch.
Configured-world construction is not N01 setup, native hotseat persistence or a
desktop hotseat launch path.

`HotseatOptionsSetup` implements N01's local game-option wizard separately from
F05's player wizard. `IGameOptionsInteraction` shares only the common choices;
N01 owns its different Back transitions, standard-rule reset on every Rules
attempt, advanced-rule cancellation, retained pick-opponent/acceleration locals,
and multiplayer settings. Chat and simultaneous movement are forced off for
hotseat while their remembered defaults retain the accepted checks.
`SetupTurnTimer` supplies N03's actual setup timer chooser, including custom text,
autoplay controls, retries and preference semantics. Neither helper creates
participants, starts the game, writes preferences or sends network messages.
N04's outer world entry and desktop launch remain separate.

`HotseatRosterSetup` owns N04's player-count choices, preceding-player retry loop
and opponent selection. `HotseatTribeSetup` supplies the local N01 new-tribe child:
availability, gender/identity publication, password checking, ordinary/custom
names, titles, city style and cancellation cleanup. Count selection preserves
its full returned scalar and narrowed preference; the complete roster admits
two through seven backed player slots. Opponent cancellation leaves accepted
choices and allows the caller to continue world creation. Default-name cleanup
uses N04's specified tribe-row indices, independently of each civilization's
chosen tribe. `LocalPasswordCheck` shares the case-sensitive check with
`HotseatHandoff`. These helpers do not create a world, bind player controllers,
write preferences or implement network claims.

`HotseatWorldEntry` composes the random, premade and custom N04 startup actions
with those actual option/roster children, W02 generation, F05 initialization,
start balancing and optional acceleration. One owner establishes X01 fresh-game
isolation and pins the candidate across outer-menu retries. A declined chooser
retains prior accepted effects; cancellation/failure closes the owner without
rollback. Success releases the candidate for separate session admission and
retains capacity notices. `ClassicHotseatWorldEntry` resets file scratch once,
restores home rule lookup on each new-world attempt, and attaches imported map
compatibility and start hints. Neither owner binds controllers or implements the
scenario/load branches. Local starting research, compensation and acceleration
admit single-player and hotseat turn zero; email/network startup remains outside
these entry services.

`HotseatSession` applies N01's session-begin effects after the configured world's
last rules installation and before round scheduling or frontend binding. F03
double movement uses the live saved option and the installed-table latch; the
first player snapshot sees the resulting table without invoking a player-scoped
presentation callback. Beginning the session activates the loop. ShowHumanStarts
or Chieftain shares explored tiles only at turn zero with no live resume; it
establishes contact between all human pairs at any turn/resume state, including
self-pairs and human membership outside the alive set. Tile sharing uses the
actual W01 primitive and leaves remembered features, city knowledge and unit
visibility alone. Neither effect repeats on ordinary N04 seat changes.


`Session/HotseatGame` owns the generated/premade candidate, N01 session beginning,
N04 pumping, classic autosaves and manual HOT output. Setup retries stay inside
one fresh candidate. Only the owner issues/revokes player bindings; the required
host conceal callback runs after all outgoing controllers are revoked and before
any incoming binding is issued. View preparation must succeed before normal
handoff can expose the incoming seat. `Bind` supplies additional controllers
only at authenticated human input, and `RequestStop` releases pending operations
and all controllers, including when an access/handoff prompt is open.

Private decisions can interrupt global/AI work or a retained player operation.
The owner exposes only the addressed player's filtered update after a separate
`HotseatPrivateAccess` gate. This gate reuses password comparison without changing
N04's simulation actors, loop flag or saved views. Declining keeps the view
concealed; expiry withdraws the old prompt. A foreign decision preserves its
initiating operation while cancelling unstarted outgoing commands. Accepted
replies run before the responding controller is revoked; return to the interrupted
seat requires another access gate. These owner APIs are trusted host services,
not script commands. The desktop must render private access/decision presentation
and clear its map, dialog, console and automation caches; the headless owner alone
does not implement those graphical surfaces, task resumption or native checkpoints.


`App/IDesktopGame` supplies common trusted execution, lifetime and save ports to
the existing desktop shell and controls. `SinglePlayerDesktopGame` retains its
typed owner, replay/continuation attachment and execution-boundary events behind
that interface. This permits a later hotseat wrapper without duplicating gameplay
controls or exposing the mutable runtime to presentation models.

`SinglePlayerView.Conceal` requires the outgoing capability to be revoked and
any task adapter to be detached. It clears panel observations, report/production
models, pending view actions, selections, console drafts/completions, task status,
dialog fields and map scenes/draw receipts. Private text editors disable undo;
old city controls carry their rendered generation, and dialog callbacks retain
interaction identity. `BindPlayer` requires concealment before a new owner-issued
capability can populate the view. The host must capture N04's required outgoing
cursor before clearing presentation inputs. `DetachAutomation` transfers the
adapter to its owner without ticking or disposing it; seat task suspension,
authentication, timer scheduling and restoration remain separate integration work.

`Session/TurnTimer` owns N03 §10's countdown and logical registration on the
serialized host lane. `TurnTimerServices` supplies clock, scheduling, ordered
window closure, display and notification ports. Start resets seconds/blink;
Stop preserves them; Resume preserves them and requires a shown nonzero timer.
Expiry clears `PlayerPhaseActive` without issuing End Turn or changing unit
orders. `HotseatSession` consumes the retained input boundary after admitted
commands/replies finish, allowing the owner to advance to the next seat.
`App/DesktopTurnTimer` supplies the F01 clock conversion and one-shot Avalonia
dispatcher registration. Window closure must use the owning operation's replies;
the adapter does not invent modal cancellation or implement authentication.
The hotseat wrapper preserves N03's limit-zero early return: consuming an already
scheduled disabled callback does not publish a world revision or invalidate
prepared reports. Enabled countdown callbacks retain normal publication.
Native persistence of timer state remains separate work. The graphical hotseat
new-world integration below supplies the current host bindings.

`Desktop/GeneratedHotseatGame` composes selected classic content with the real
N04 new-world owner. `GeneratedGameSetup` supplies N01 options, timer and roster
questions through the same desktop setup adapter. `App/HotseatDesktopGame`
owns the runtime-facing presentation, timer and HOT save ports, while
`HotseatGate` renders only public handoff/access information and masked password
entry. It captures the outgoing cursor before `SinglePlayerView.Conceal` and
binds the incoming scoped client only after the owner has accepted the gate.
Host/private decisions are explicitly followed by the shared session panel.
The wrapper tracks actual retained intelligence specifications for timer closure;
it never guesses a window type from rendered text or cancels unrelated choices.
`MapControl.Activate` restores a retained view's binding after another candidate
has used the shared renderer. New-game setup suspends/resumes an existing
hotseat countdown. Per-seat automation, native hotseat persistence and saved-game
entry use the [separate hotseat profiles](content/desktop-hotseat-save-format.md).

`SinglePlayerView.Options` edits local F03 preferences through `ILocalOptions`.
The live movement mode belongs to the session. `MapControl` resolves the
P01 directional zone and owns pointer capture. `SinglePlayerView` rechecks the
active player and unit before submitting the ordinary movement command.
The same view handles unconsumed Enter on `CityManagementView` through the
close action. `SinglePlayerDesktopPresentation` passes disposable U02 slide
timing to the map timeline. The [corrective review](m5-desktop.md#desktop-corrective-review)
lists the desktop probes for these paths.

`Core/LocalPasswordChange` owns N01 §9's old/new password and notice phases,
accepted edits and final flag refresh. `HotseatGame.BeginPasswordChange` requires
settled authenticated input and blocks gameplay admission, pumping, saving and
new controller binding until the exact current prompt is answered. Password text
never becomes a player command, observation or replay record. The host stops the
timer on entry and resumes it on normal completion, including cancellation and
old-password mismatch. `HotseatGate` masks inputs, disables undo and clears input
on reply, prompt replacement and visual detachment. Network/e-mail Ensure Password
and native persistence of a pending change remain separate work.

`HotseatGame.LoadClassic` reuses F06 local content ports through
`LoadedHotseatServices`. Generated and loaded games share gameplay composition;
the loaded session first queues a private `host.hotseat-load` continuation, using
the same host authority and recipient filtering as round work. F06 load events
and invalid-unit cleanup finish before N01 session-start effects, preference
publication, final rule identity and `Ready`. A private decision authenticates its
recipient before binding; it cannot admit gameplay or saving. N04 then resumes
the saved civilization through the normal handoff. Failed host work closes the
candidate promptly without closing the previous owner. Desktop integration below
owns candidate presentation; native continuation remains open.

`Desktop/LoadedHotseatGame` supplies selected classic storage, rule/text/event
lookup, media lifetime and `Loaded.HOT` output to that owner.
`HotseatDesktopGame.Load` shares the new-world host bindings, reports actual
readiness and prevents normal round pumping until `MarkInstalled`. The existing
candidate shell can therefore authenticate load messages and cancel them while
preserving the paused game. Load cancellation visibility is updated even when
no private player is bound. Native hotseat continuation remains a separate integration.

`HotseatGame.StartScenario` owns the classic N04/S01 candidate loop. A load-only
`HotseatSession` shares the real F06 gameplay children and authenticated private
access without publishing preferences or running N01 startup. Temporary seats
cover possible load recipients, including civilization zero; no player can admit
normal commands. The graph and leases end before S01 setup, then a fresh graph
owns the chosen roster. File/briefing retries keep both random streams and menu
preferences; outer count/selection retries also reset the movie-suppression
request and scenario directory. Only successful selection saves preferences and
applies N01 startup. Native continuation remains open.

`LoadedHotseatGame` also supplies the classic resources for
`HotseatDesktopGame.StartScenario`. `DesktopScenarioSetup` maps authenticated load
access to masked setup fields, retains authored/fallback briefing arguments and
offers S01's six local options and existing human-civilization choices. The actual
N03 timer and N04 count choosers are shared with generated games. Empty available
civilization lists disable acceptance while preserving cancellation and file retry.
Retries release old media and private presentation caches; normal handoff effects
belong to the final graph. Built-in scenarios save to `Scenario.HOT`; explicitly
selected custom rules use `Hotseat-Scenario.oc2save` as the primary save. The selected
bundle binds before F06 effects and again on retries. Rule-bound autosaves retain
the Classic event records and source archive; native saves retain exact world/RNG,
private state and captured resources. Both profiles accept Classic scenario events
without admitting native-package variables or scenario authority.

`SessionRuntime.CaptureHotseatInput` captures the N04 scheduler's settled F04
human-input continuation, including completed-input and explicit-advance latches.
`HotseatSession` can receive that state while constructing a fresh graph over
separately restored world/process/RNG state. This path skips N01 startup, turn
entry, upkeep, handoff and timer callbacks. The round retains its scan position,
saved actor byte and timed-human flag so the next segment runs the correct tail.
Player/host commands must settle first; queued/accepted replies, password changes
and handoffs are not this capture boundary. Scenario commands are separate state.
The primitive supplies no participant authentication, owner queues, timer deadline,
file format or task restoration; those remain the enclosing native owner's work.

`HotseatGame.CaptureNativeOwner` joins that input state with exact native
world/process/RNG data, the gameplay source archive, the full participant roster,
terminal player/host commands, private update/effect cursors, notices/reports,
classic file scratch and the retained call scope. Capture requires one active
frontend and excludes extra pins, scenario authority and unfinished owner work.
`RestoreNativeOwner` stages a fresh graph without F06/S01/N01, preserving participant
and future identity allocation even while the simulation human set contains only
one actor. The saved frontend grant starts inactive. A private access prompt checks
any saved password before activation; it preserves the saved observation revision
and prepared reports. The host restores external view/timer state first, and the
accepted access resumes only a still-active timed phase. Source and candidate stay
independent. Desktop installation and scenario/player task integration remain
separate work.

`NativeHotseatOwnerStateCodec` supplies the engine owner's durable OC2HOT01
component. Its bounded world/RNG/gameplay/metadata envelope and explicit field
order are defined in [the hotseat owner format](content/native-hotseat-owner-format.md).
The internal hotseat bridge reuses frozen OC2OWN01 value encodings for commands,
reports and classic scratch, with separate roster-aware validation. Existing
single-player envelopes retain their field order. Decode is inert and has no
filesystem or execution authority; restoration still stages live-rule bindings
and requires private frontend authentication. The enclosing durable desktop
resource/save transaction and task profiles remain separate work.

OC2HOT06 adds pending host-owned turn-entry events. `HotseatSessionEventState`
retains session admission around `HotseatRoundEventState`; `PendingHotseatRoundCommand`
retains the notice recipient, descriptor, update and accepted input without a
player actor. `NativeHotseatRoundState` separately keeps normal/temporary private
access. The owner restores the scoped segment and command behind authentication,
without session startup, command admission, timer restart or replaying event work.
`NativeScenarioOwnerStateCodec.HotseatRound.cs` owns its explicit encoding, and
the hotseat validator joins it to participants, delivery and optional task authority.
`NativeHotseatRoundCases` covers all passes, nested contact and joint authority;
the desktop file probe covers waiting and accepted event files.
`run_hotseat_desktop.py --turn-event initial|next-round` exercises graphical text
event saves through source removal, cold authentication, exact owner restoration
and subsequent normal handoffs. Adding `--scenario-scripts` exercises an archived
Ready or paused scenario task, cancelled approval, private cold restoration and
separate task effects through the same event. Graphical nested-event choices,
simultaneous player tasks and other pending hotseat mechanics remain separate work.

`HotseatRuntimeState.RateHolds` retains the shared V02 dialog preferences across
native reload, independently of the active seat. OC2HOT07 selects optional native
content, scenario authority and pending host events through explicit flags, then
appends three signed hold values to metadata. Zero holds continue to use existing
profiles. Restoration installs them before continuations and private activation.
`NativeHotseatRateHoldCases` exercises actual cancelled dialogs, balancing after
reload, two handoffs, automation, scenario authority, host events and malformed
wire inputs. Pending ordinary rate decisions remain a separate owner boundary.

OC2HOT08 adds ordinary rate commands at queued, waiting and accepted-input
boundaries. `LocalRateEditState` captures the actual `Scoped` / `PlayerActionTail`
rate child and restores its normal input-completion tail. The frozen government
rate-child encoding is shared without changing older layouts. The hotseat owner
joins pending command history, private delivery, shared holds and task references.
Frontend decisions need no task archive; automation-owned decisions still do.
`NativeHotseatRateDialogCases` covers every submenu, cancellation, queued startup,
changed live rates, scenario authority, player automation and later handoff.
Desktop file checks cover authentication and native resaving in each submenu;
shared automation image checks cover a frontend decision beside paused scenario
steps without inventing a player task archive.

`HotseatDesktopState` now joins the engine image with `SinglePlayerDesktopState`
and `TurnTimerState` at authenticated settled input. `HotseatDesktopGame.RestoreNative`
stages a candidate which reports `Ready = false` until the saved player accepts
private access. Attaching the view still clears all controls and presentation
inputs; the retained private state is installed only after authentication.
`Synchronize` then binds the restored frontend. This preserves the existing
setup cancellation/replacement boundary rather than installing an unauthenticated
candidate. The enclosing durable desktop envelope and resource capture remain open.

The native timer checkpoint retains seconds, blink, elapsed 60 Hz ticks, visibility,
logical registration and whether a callback is still pending. The desktop captures
its remaining scheduler delay (0–500 ms). Restoration rebases elapsed ticks to the
new clock epoch, excluding offline/authentication time, and schedules only that
pending delay. It does not invoke Start/Resume window closures, broadcast or reset
the turn limit. Expiry retains an inert logical registration until the normal
outer Stop, matching N03 without replaying expiry. Ordinary start/stop/resume
semantics remain unchanged. All calls stay on the serialized desktop owner lane.

`ClassicGameplayResources` in Platform.Native owns the future external reads
needed by the classic local gameplay adapter: both F03 city/preference/mission
text layers and S02 scenario/home wave alternatives. It records absence as well
as bytes, delegates filename conversion to the actual reader, and validates
event lookup coverage without playing media. `ClassicCouncilResources` additionally
binds all three captured council text files to the F03/P09 compiler. Both text
layers and missing files are retained for future opinions and eras; older or
partial archives report unavailable capture. `ClassicCouncilVideos` selects the
three era files from the scenario/install VIDEO locations, retains bytes or
absence and provides immutable video resources to those chapter ranges.
`ClassicGameplayResourcesCodec` stores these bounded inert components as
[OC2GRC01/02/03/04](content/classic-gameplay-resource-format.md); the separate OC2CVD01
component distinguishes legacy uncaptured movies from observed missing files.
Wave/graphics edits preserve this original council set. Ordinary/native replay
archives retain it without reopening saved paths. Playback still belongs to the
independent `NativeVideoPlayer` and private `CouncilVideoView`.
It must be selected before composing live gameplay and reused by the restored
graph; capturing only historical replay lookups is insufficient. Tests bind the
actual gameplay text and S02 consumers after source deletion.

`DesktopClassicGameplayContent` now binds that set to the actual generated/classic-loaded/
scenario desktop hotseat graphs. `DesktopHotseatSaveCodec` combines resources,
engine, private presentation and timer as [OC2DHT01](content/desktop-hotseat-save-format.md).
`DesktopHotseatPersistence` encodes before atomic replacement and stages native
loading without F06/S01/N01. `HotseatDesktopGame.ConfigureNativeSave` supplies the
host write callback; classic-mode games retain HOT saving plus **Save native game**.
Native-loaded and custom games use native saving as their primary action. Event coverage and
selected-rule matching precede installation; saved-player authentication remains
mandatory. Setup readers remain separate from frozen gameplay inputs. Custom
scenarios, suspended mechanics, tasks, native packages and replay remain open.

Ordinary custom hotseat now uses `SinglePlayerRules` for binding and rule-bound
F04 HOT autosaves. `HotseatGame.LoadContinuation` admits the owned rule capsule,
preflights installed identity using `DoubleMovement.Preview`, then follows actual
F06 completion and N04 handoffs. The preview shares the real movement transform
and does not alter the candidate. `LoadedHotseatGame` dispatches owned input bytes
by magic: rule capsules require content and a valid seed, while OC2DHT01 restores
exact native state. `NewGameRequest.SeedValid` retains UI validation until that
format-specific admission. Generated/loaded custom games use native manual saving;
Classic scenario custom rules share these bindings and save profiles. Native
scenario packages and scenario authority remain separate integrations.


`Desktop.Automation/PlayerScenarioTasks` composes one explicitly started ordinary
`PlayerStepTask` with the enabled declared scenario set. Its scheduler completes
an active step before switching profiles. `PlayerScenarioCheckpointCodec` archives
source, schema, player state, scenario state and one complete native owner under
[OC2PLAY1](content/player-scenario-checkpoint-format.md). Restore reconciles exact
lease cursors and retained commands without running Lua. Ready/paused/terminal
states persist; ordinary and scenario controls remain distinct. The production
composition sources are linked into native/WASM Lua maintenance tests.
`DesktopPlayerScenarioScripts` exposes independent player/scenario controls through
`IDesktopCombinedAutomation`, sharing one Tick and lifetime. `DesktopScenarioPersistence`
wraps the complete image and view inputs as OC2DSK02, approves saved authority,
reconciles both returned client sets and installs the continuation atomically.
The launcher selects player steps with `--script PATH --steps VERSION`; `--human`
can resume an archived source. Ordinary games use OC2PLY01 with OC2DSP01 as
described below; hotseat step tasks use the per-seat suspension adapter, while
durable hotseat task files and player-step recording remain guarded.

`NativeSinglePlayerOwnerState` and `NativeSinglePlayerOwnerStateCodec` add the
ordinary single-player engine component (`OC2ONE01`, or `OC2ONE02` for pending
turn-event creation). Generated/loaded owners
retain their gameplay archive independently of a native scenario package. The
codec shares frozen value encodings and ordinary owner validation with OC2OWN,
including supported event choices and authored player dialogs, and always saves
the exact frontend cursor even with zero automation leases. Restore approves
explicit player identities before staging exact world/RNG and live rules, without
classic load/setup or turn-entry repetition. `DesktopSinglePlayerPersistence`
composes this engine with frozen
`DesktopClassicGameplayContent` resources, the desktop view and optional OC2PLY01
player task/source metadata. The same resource set serves live and restored play.
`SinglePlayerDesktopGame` exposes native saving alongside classic export or as the
primary save for custom/native-loaded/step-task games. `LoadedGame` dispatches
OC2DSP01 before constructing classic file services or reading preferences. The
optional host approves archived sources and restores `PlayerScenarioTasks` against
the returned ordinary leases; Ready, pause, accepted replies and terminal state
retain their exact meaning. Recording native ordinary checkpoints stays guarded.


`PlayerStepTask.SuspendForHandoff/RebindAfterHandoff` join the existing Session
revocation and private command-receipt boundary. An unfinished pure interpreter
is discarded while committed phase/data and spent budgets survive; a returning
fresh same-seat lease reconciles earlier receipts without resubmission. OC2PST02
adds inherited submission cursors while retaining canonical version 1 images for
non-rebound tasks. `DesktopHotseatScripts` selects either the coroutine or step
runtime behind its existing per-seat concealment, pause, departure and replacement
logic. Suspended step metadata still needs the complete hotseat native owner join.


`HotseatRuntimeState` retains a nullable frontend submission cursor to distinguish
legacy `OC2HOT01` metadata from exact new `OC2HOT02` captures. The codec appends and
validates the version 2 u64; restoration installs it before private authentication.
Legacy decoding preserves its original bytes and recovers only retained command
IDs when creating a lease. Rejected/retired submission history needs version 2.


`NativeHotseatOwnerState` also exposes inert player authorizations and a pending
player-dialog correlation. `HotseatGame.CanCaptureNativeOwnerWithPlayers` joins
an exhaustive current-seat automation list at settled input or an authored dialog.
OC2HOT03 reuses the explicit player queue/dialog encoding and validates it against
the hotseat roster. Native restoration requires exact host approval, stages all
leases inactive and permits `RestorePlayerBinding` only after the saved frontend
authenticates. The host claims each lease once and reconciles its task before
pumping. Authentication rebases pending dialog deadlines without replaying input.
OC2DHT01 remains game-only and rejects such task owners until a task envelope joins
source and explicit state for every active or suspended seat.


`HotseatPlayerCheckpointCodec` in Desktop.Automation owns the inert OC2HPT01
source/per-seat archive. It joins task metadata to `NativeHotseatOwnerState`
through `ValidatePlayerTask`, including active grant/cursor equality and private
retained command references. `PlayerStepTask.CaptureSuspended` and
`RestoreSuspended` preserve absent-seat explicit state without a client or Lua
machine. Authentication and fresh-lease rebinding remain mandatory. Shared
`HotseatPlayerImageCases` exercise native engine round trips and later return;
the enclosing OC2DHT02 desktop file uses `IDesktopHotseatPersistence` and
`IHotseatDesktopContinuation`. `DesktopHotseatTaskPersistence` validates and
approves archived source before candidate creation, then attaches the task host
only after private authentication. Task retirement remains owned until drained;
no callback reenters the engine while the handoff barrier is active.

### Native hotseat package owners

`HotseatGame.StartNativeScenario` shares the S01/N04 candidate loop with Classic
entry, while supplying the declared starting world and `NativeScenarioEvents`.
`NativeScenarioBinding` now serves both local owners: it binds literal event text,
archived media and the F04 scenario capsule writer. Hotseat setup admits both
local world modes and issues its final roster only after authenticated load
decisions, briefing, options and selection. Retry keeps the selected package;
adjacent Classic event/script files are not inputs.

`NativeHotseatOwnerState` optionally retains the native package and event-binding
identity. `OC2HOT04` persists that metadata and exact sources alongside the
existing world/RNG/private owner state. Restore validates identities and rebinds
the saved event objects before composing gameplay, then requires the saved seat's
authentication. Scenario-variable schemas initialize at native setup and survive
exact restoration. The existing player-task authority extension also fits this
version; scenario authority does not.

`LoadedHotseatGame` joins native selection/localized briefings to this owner.
`DesktopClassicGameplayContent` captures only the remaining Classic resources
and plays native audio from declared bytes; package events bypass Classic wave
lookup and substitutions. OC2DHT01/02 retain their enclosing layouts. The separate
OC2SCN02 autosave capsule resumes through F06 with fresh seeds and explicit Classic
content, retaining native event records and package sources. Single-player and
hotseat capsule loaders reject the other mode. Desktop selection remains recovery-only
until its scenario task host and complete authority continuation are integrated.

`HotseatGame.BindDeclaredScenarioScript` activates the selected package's declared
source/grants once, at settled authenticated input. Recipient identities come from
the complete `seats` roster. `SessionRuntime.BindScenario` admits both local modes;
scenario leases remain separate from the player leases revoked by handoff.
The existing private-decision owner handles authentication, timeout, withdrawal
and return to the interrupted view. Enabled task profiles cannot use OC2HOT04
capture, including before activation or after revocation. The explicit OC2HOT05
profile in `NativeHotseatOwnerStateCodec` adds activated identities, scenario
command bytes and interrupted/displayed seat separation. `HotseatAuthority`
validation checks package grants and cross-component ownership. Restore installs
scenario history first, then player/host history, withholding task claims until
authentication. `ActivateRestoredHotseatFrontend` rebases private deadlines and
queued deliveries; `restoredTemporaryAccess` retains the return to normal input.
`NativeHotseatAuthorityCases` and the shared Lua `hotseat-scenario-owner` group
exercise exact continuation. OC2DHT01/02 explicitly reject this profile; the
OC2DHT03 host below supplies the complete task archive.

`HotseatScenarioTasks` hosts the declared task set on the desktop owner lane;
`HotseatScenarioCheckpointCodec` validates the inert OC2HST01 task/engine join.
`DesktopHotseatScenarioScripts` schedules that set with optional per-seat player
tasks, uses the existing combined controls, and follows only recipient-visible
prompts. `DesktopHotseatScenarioPersistence` owns approval, authenticated task claims
and joint capture. `HotseatDesktopGame.CaptureNativeScenario` includes the private
view and timer; OC2DHT03 adds complete task metadata to the existing atomic desktop
file transaction. Earlier envelope meanings and the recovery path remain intact.


`LocalGameplaySession.Scenario` connects explicitly granted scenario aggression
to the existing `SinglePlayerLifecycle.ScenarioCivilizations`/V04 war graph. It
provides the owning presentation context without borrowing player authority or
marking player input handled. `ScenarioAggressionCases` covers native full-owner
queue/terminal restoration, live admission, hotseat and replay; the shared Lua
case exercises coroutine and explicit-step failure after an applied zero-result
force-war action. The command codec validates invocation separately from result.


`ScenarioTechnologyCommand` uses the shared resolved S02 grant entry and owning
`SinglePlayerResearch.Grants` service. Its continuation scopes every V03 resume and retains the
prepared prompt; `ScenarioCommandStateCodec.Technology` validates OC2CMD02's
resolved child, invocation prefix and accepted private input. Grant/prompt value
encoding is shared with the existing native-owner codec, without a second grant
algorithm or synthetic event. Foundation and shared Lua cases exercise full-owner
and explicit-step restoration, Library/government order, emissary replies,
revocation, failure prefixes and producer-free replay.


`DesktopScenarioResourcesCodec` wraps the optional launcher's OC2DSK01/OC2DSK02
checkpoints in OC2DSK03 with the complete remaining classic gameplay resource
set. `LoadedGame` captures those inputs before composing native scenario content;
`DesktopScenarioResources` restores directly from the archive before considering
classic paths or seed validation. The automation persistence provider retains its
inner format and receives the host's resource-envelope encoder for atomic saves.
`DesktopNativeReplay` uses the same captured resources after restoration.


`Core/ScenarioUnitActions` now accepts immutable `ScenarioUnitCreation` operands
as well as live classic events, through the same S02 selection and U01 child.
`SinglePlayerLifecycle.ScenarioUnits` is shared by event dispatch and native
scenario commands. `Session/ScenarioCreationCommand` owns bounded argument
parsing, presentation scope, private contact prompts and the invocation/result
join. `UnitCreation.Operation.Created` captures the allocated lifetime identity
before revelation callbacks. The native command codec retains queued/terminal
creation records and OC2CMD03 decisions with actual nested contact state.
`ContactCheckpointInteraction` walks saved children to validate the pending
recipient and choices without evaluating rules or recreating reports. Prepared
prompts and accepted replies restore through the owning graph, preserving one
allocation and invocation receipt. Turn-entry event creation uses the
OC2OWN05/OC2ONE02 owner extensions; decision-free scheduler boundaries remain
guarded and graphical qualification is separate.

`UnitCreation.Operation` now retains initialization, the allocated slot/identity
and its revelation child directly. `UnitRevelation.Operation` owns explicit
terrain/adjacent/contact/outer scan stages, entry-cached values and the current
neighbor cursor. It finishes that neighbor after its contact child and then
reads the next neighbor live. Neither outer operation retains an enumerator.
Contact, audience and outer creation/revelation now supply checkpoint forms.
Event/engine continuation codecs still need to join the complete native graph.

`ScenarioPermissionActions` retains the selected permission, ordered event cursor
and actual dispatcher child. `ScenarioPermissionState` captures entry, supported
text/technology/creation dispatch or completion; restore resolves the current event's
identity in the matching world without rechecking the predicate. `DiplomaticContact`
now owns explicit permission, first/second audience, relation publication,
exchange and war/help stages. `DiplomaticContactState` currently supports entry,
pending scenario permission, first/second audience, AI exchange, ally-help children
and completion. Native command creation now composes these states through
OC2CMD03; turn-entry event owners use OC2OWN05/OC2ONE02. Neither API replays effects
or captures compiler iterator state.


`DiplomaticAudience.Operation` owns the explicit V05 entry, request, threat,
treaty and conversation stages. `DiplomaticAudienceState` retains local flags,
prepared offers, diagnostics and actual scenario permission, emissary or research
children at supported boundaries. Restore does not rerun evaluation, permission,
random selection or grant prefixes. Offer presentation stays captured while
accepted replies read the specified live demand, war target and technology.
`DiplomaticContactState` embeds that state for either ordered audience, preserving
the later live admission of the second audience. Native creation command
capture is admitted at private choices; turn-entry event creation is admitted through OC2OWN05/OC2ONE02.


`ResearchGoalState` retains the informational category and prepared list, Help,
encyclopedia or path decision. `CapturedTechnologyState` embeds the actual goal
or grant child and keeps interactive admission, best identity/value and selected
advance. Restore does not rebuild a prepared choice or repeat a grant. Help
completion still rebuilds live options with the earlier best-value threshold.

`DiplomaticTechnology.Operation` owns explicit V05 sale/exchange stages. Its
checkpoint retains the entry alliance, per-round survey, cached attitude benefit,
prepared offers and actual emissary, sale, grant and captured-technology children.
A sale retains its price while acceptance reads live gold and wanted technology.
Embedded sale diagnostics remain visible while its grant is pending. Repeated
exchange resumes after the captured chooser before applying its one-time tail.
`DiplomaticAudienceState.Exchange` carries the complete child through contact;
native owner codecs and engine/event continuation integration remain separate.

`OpeningTreaties.Operation` owns explicit alliance, ceasefire, concession and peace
stages. `OpeningTreatyState` retains prepared offers, accumulated outcomes, actual
emissary/research children and the next advance in a grovel scan. Restore performs
no evaluation, RNG draw or payment. Cash uses the retained offer, while accepted
solidarity, technology and grovel replies read their specified live operands.
The enclosing audience/contact embeds the same child; full native owner codecs
and graphical mid-contact saving remain guarded until the remaining graph closes.

`DiplomaticGifts.Operation` retains explicit menu, technology, gold, city, unit and
actual grant stages. Its validated state preserves prepared labels/options, the
source and captured destination cities and the cached technology benefit. Reply
handling retains live technology/treasury/unit inputs and destination coordinates.
Military breakthrough grants resume after the committed transfer without repeating
refreshes, benefit or acceptance.

`DiplomaticConversation.Operation` retains entry, greeting, round, child, cleanup,
request-count continuation, reset, intelligence and tutorial stages. Its state
captures actual emissary/gift/favor/proposal children, prepared menus, round and ended locals and
diagnostics. Cleanup-count replacement resumes after the bilateral flag/request
prefix; intelligence resumes after reset and embassy publication. The audience
and local contact embed supported states. Engine/event continuation integration
and native owner serialization are required before full mid-contact saving.

`DiplomaticFavors.Operation` retains explicit menu/target/offer stages and actual
mode-zero exchange and ordered grant children. `DiplomaticFavorState` keeps the
menu iteration, prepared labels/options, selected target, cached offer price and
diagnostics. Repetition resumes after the completed exchange; the second payment
advance is read live after the first grant. Restoring either grant does not repeat
payment or publish war early. Conversation, audience and contact carry this state;
native owner codecs and graphical mid-contact saving remain separate.

`TreatyNegotiation.Operation` retains prepared technology/gold/solidarity offers,
willingness reasons, paid/ended flags and the actual research grant. Payment uses
the captured gold offer; technology valuation and solidarity targets remain live
at their specified post-reply points. Wonder-based peace willingness survives
rejected payments and later world changes.

`DiplomaticDemands.Operation` retains the actual exchange or grant child after
request replacement, withdrawal and attitude adjustment. The exchange mode embeds
the original request-count decision. Grant completion clears the live wanted
technology and applies the current peace/ceasefire tail. `DiplomaticProposalState`
composes either child without repeating blink cleanup or dispatch. Conversation,
audience and contact snapshots carry the complete proposal branch. Native owner
codecs and graphical mid-contact saving remain separate gates.

`AiAdvanceExchangeState` retains the complete ordered selection list, next grant,
result and actual research child. Its restore does not rerun valuation/draws or
one-sided tribute publication. The second advance stays selected across the first
grant and any nested Library or government choice.

`AllyHelp.Operation` owns explicit admission, emissary, demand, bonus and completion
stages. Its checkpoint keeps the captured local recipient, prepared offers and
actual emissary child. Threat is calculated after the demand reply, while a bonus
retains its amount against later treasury changes. Reset follows the admitted
operation once; admission failure does not reset. `DiplomaticContactState` embeds
both AI exchange and ally-help, including the selected ally/enemy pair needed by
the later contact notice and war tail. Every contact stage can embed its supported
child checkpoint; engine/event continuation integration and native owner
serialization remain separate work.

`UnitRevelationState` retains cached entry inputs and the current adjacent neighbor,
including its original owner/type/slot, direction, position and origin-publication
flag. Restoring the actual contact resumes at the neighbor tail, then reads later
neighbors live. It does not rerun terrain/city disclosure or waking orders.
`UnitCreationState` carries the original request and allocated lifetime identity,
even when that identity is zero or stale, with the actual revelation child.
Completion still uses original type/owner arguments and live tutorial rules.

`ScenarioUnitCreationState` binds either immutable native operands or a classic
event identity. Restore resolves that identity in the matching collection; the
captured owner survives contact while veteran/home remain live classic event
reads. Denied placement, capacity refusal, actual allocation and completion retain
distinct invocation/results. OC2CMD03 joins these core continuations to native
command saves; OC2OWN05/OC2ONE02 join turn-entry events. Graphical pending-creation
qualification remains separate.

`ScenarioDispatchState.Creation` now embeds that child. Restore advances beyond
CreateUnit without repeating entry consumption checks or prior media. Later action
flags, operands and final JustOnce remain live. Ordinary trigger and permission
states retain this boundary, including wildcard polling and nested negotiation
contact. Session event/trigger adapters retain prepared contact prompts through
`ScenarioCheckpointInteraction`; turn-entry owner images use OC2OWN05/OC2ONE02.


`NativeContactStateCodec` owns the independent OC2CON01 component for contact,
unit creation, scenario creation, elimination and destruction-editor roots.
Its explicit value schema includes
actual research, treaty, conversation, proposal and permission/event children.
The generator reads the declared schema only; runtime serialization uses typed
code without reflection. Structural budgets precede semantic validation, and
decoding is inert. OC2CMD03 joins prepared private prompts and Session
authority/accepted inputs for native creation commands. OC2OWN05/OC2ONE02 add
turn-entry event owners; graphical pending-save qualification remains separate. See the
[format contract](content/native-contact-state-format.md).

`WorldDestructionEditor.State` retains S03's captured descending city scan and
actual lifecycle child. `WorldDestructionEditorOperation` retains its prepared
private prompt, including intelligence reports, with recipient validation through
`ContactCheckpointInteraction`. Restoring uses an inert recreation binder and
does not re-clear human membership or repeat accepted removal. The native owner
extension joins these components to request/command authority, queued input and
private deliveries. Desktop controls submit through the same trusted command.

`GovernmentSelectionOperation.State` retains V02's prepared government choices and
its actual `CivilizationRateDecision` child for S03's unrestricted selector.
`CivilizationRateDecision.State` retains the normalized live-rate baseline,
`RateDraftState` preferred/selected values, holds, report, submenu and prepared
prompt. Restoration reuses those values without setter, preview or preference
output; the caller restores shared hold preferences explicitly before binding the
continuation. Selection still skips AI civilizations. Capture rejects advancing,
faulted, disposed or completed operations. These records do not themselves provide
editor authority, native owner persistence or desktop force-government controls.

`WorldEditorHost.Government` admits revision-bound force-government selection
through `IWorldEditor.SubmitGovernmentSelection`. It invokes the actual unrestricted
`GovernmentSelectionOperation` under the local owner's context, preference writer
and shared rate holds. The command is absent from player/scenario registries;
execution rechecks the live civilization and editor mode. Replay v13 records its
admission as tag 15 and follows ordinary private replies/effects. Terminal native
restoration resolves the private command definition. Pending owner persistence,
shared hold-preference restoration and desktop controls remain separate work.


`SinglePlayerGovernmentSelectionState` captures the one private force-government
command at queued, waiting or accepted-input boundaries. `SinglePlayerOwnerState`
also owns shared `RateHolds`, restoring them before binding the actual child.
`NativeScenarioOwnerStateCodec.Government` defines OC2OWN09/OC2ONE06's explicit
extension; it preserves existing pending-operation layouts when nonzero holds
outlive the editor command. Default-hold owners without pending government work
keep older formats. No decoder registers an editor capability on player clients.


`CivilizationEditorPanel` exposes the trusted force-government action in the
civilization scope. Owned `EditorCivilization` observations include government
text and human membership; unknown government bytes remain visibly unknown.
`WorldEditorView.Refresh` routes cached terminal receipts into this panel so
successful selection, cancellation, AI no-op and preference-output failure retain
truthful feedback after command retirement. Closing clears the panel draft without
cancelling its live command. Native attachment follows the saved command through
the existing private dialog controls.


### Single-player rate-command persistence

`SinglePlayerOwnerState` admits the shared `LocalRateEditState` continuation at
ordinary and native-scenario human input, alongside explicitly captured player
leases and terminal scenario authority. `NativeScenarioOwnerStateCodec.RateEdit`
owns the common command encoding/validation; OC2ONE07 and OC2OWN10 add shared
holds and that required command. Restoration installs holds before rebuilding
the actual scoped player action, committed prefix and accepted input. The public
pending-command identity lets desktop attachment follow its retained interaction.
A rate action already waiting in its end-game outcome tail remains outside this
profile. `SinglePlayerRateDialogNativeCases`, `DesktopSinglePlayerFileChecks` and
`PlayerStepOwnerCases` cover the owner, real desktop file/control and Lua task joins.

`Contracts/ScenarioEventEdits` owns immutable S03 event drafts;
`Core/ScenarioEventEditor` validates and applies them to the live collection.
`SinglePlayerGame.EventEditor` is a separately trusted host port. Begin pins a
settled human-input world and holds gameplay, other editors and saving until
Finish or Cancel. Host handles share the active session and its services; the
persisted revision supplies monotonic session identities. Inspections own their
values, including all ten stored creation-location pairs and the separate count.
CITY membership comes from an explicit pure host query, not live city records.
Native audio selections resolve declared resource IDs without classic filename
normalization. Finish preflights native bindings, publishes them and exports
EVENTS; output failure closes the session while retaining accepted changes.

`SinglePlayerReplayCodec.Events` encodes version 21 event edits, receipts, CITY
answers, previous file bytes and publication outcomes. `EventEditorReplay` feeds
those observations through the same trusted port without file access. Each input
audits the world and native media bindings, including the active session's draft
choices. Desktop event controls are described below.

`App/EventEditorPanel` supplies S03 trigger/action forms, explicit deletion drafts,
Cancel/Finish and output feedback inside `WorldEditorView`. `SeamApp` reads the explicitly configured
`SinglePlayerDesktopGame.EventEditor` port. `DesktopEventEditor` captures
the trusted inspection's immutable file context on Begin, uses the F03 reader for
CITY membership and roots atomic EVENTS/BAK writes in the scenario directory.
No shared process working directory or player/scenario capability is changed.
See [the desktop event workflow](event-editor.md). The shared F03 reader keeps a
null section distinct from empty memory, so whole-file CITY reads do not scan for
an empty header. `ClassicSourceFallback` covers that distinction and reuse.

`ClassicGameplayResources.CaptureAdditionalWaves` prepares immutable additions
without recapturing prior bytes/text. `DesktopEventEditor` prepares before Finish
and publishes after the accepted session closes. `DesktopClassicGameplayContent`
owns the replaceable archive used by live media, while ordinary and scenario
save callbacks read its current value. Native recording observes each publication
and retains the union of accepted lookup identities for earlier replay frames.
`DesktopReplayWaves.RetainInputs` freezes each path's first bytes or absence at
the first supported checkpoint, then adds new paths without overwriting earlier
inputs. Later resource replacements cannot retroactively alter the initial replay
environment. The retained union obeys the wave count/byte limits; overflow
invalidates replay export without rejecting an already accepted live operation.
No additional session replay wire format or browser editor is introduced.

`IScenarioModeEditor.PreviewFolder` shares mutation admission and path validation,
then returns owned active classic sound names without file access. The desktop
mode port prepares a bounded archive for that path before calling the mutation
port. It publishes media whenever the owner's directory changes, including
S03's retained-directory failure path. `SinglePlayerDesktopGame.ScenarioModeEditor`
binds the correct media lifetime; `SeamApp` no longer constructs this port from a
global game-only factory. Direct desktop media uses current owner/file directory
providers, and native replay reads the same retained file state dynamically.

`Session/ThronePresentation` exposes an owned P09 room snapshot for the normal
authenticated player only. `ThroneProgress.ReadRoom` reads persistent state without
score dependencies; it does not award progress. `App/ThroneView` paints those
values, while `SinglePlayerView.Throne` owns revision/observer invalidation and
joins the existing hotseat concealment, native timer and information-pump boundary.
Upgrade choices and mutation remain in the existing throne operation.

`Formats/Classic/ThroneText` owns P09's two mode-1 game-message sections.
`SinglePlayerGameplayContent.Throne` supplies deferred immutable fragments;
`GameReportServices` carries that provider to F04 entry. `GlobalTurnOperation`
and `ThroneProgressOperation` read it once per upgrade and `ThroneInteraction`
combines the fragments with live eligible choices. Its explicit decline choice
maps to no selection, preserving progress and continuing normal turn execution.
Classic gameplay captures already retain the selected file, so this adds no
filesystem reads during restore and no save-envelope version.

`ClassicGameplayResources.WithoutClassicFiles` builds the complete classic lookup
closure as explicit absences without filesystem reads. `LoadedGame` and
`LoadedHotseatGame` select it when the content directory is omitted and the native
scenario (or archived capsule) selects package rules. The ordinary native resource
envelope retains these absences for owned hotseat/task restoration; F06 scenario
capsules reconstruct the no-folder resource selection on reload. Supplied folders
retain their existing classic capture behavior. `NewGameView` defers the package
rule-source check to the selected candidate; it still requires a valid entry seed.

`ResolvedScenario.RuleSource` distinguishes explicit package rule installation
from the backward-compatible host loader. `NativeScenarioBinding.LoadContent`
selects the complete native rules before existing F03 installation/behavior
binding in both local entry and F06 capsule reload paths. The archived scenario
row retains selection; saved live definitions still bypass normalization.
Malformed package content never falls back to host rules. Between hotseat seats,
`SinglePlayerLifecyclePresentation` queues public destruction/ship-loss/civil-war
news for human seats instead of treating absent viewer -1 as a recipient.

`Formats/Content/NativeCalendarText` supplies the selected locale's annual or
monthly labels to the existing P04 `CalendarText` formatter. S01 desktop setup
uses it through `ScenarioBriefingContent`; shared local advisor preparation uses
`SinglePlayerGameplayContent.FormatCalendar`. F04 still converts turns, and
retained reports preserve their captured heading. No live classic label table is
changed. `LiteralLabels` shares strict consumed-label admission with the espionage
reader; unrelated payloads remain opaque and every label ID remains unique.

`Formats/Content/NativeRansomText` implements W06's selected native ransom variants.
The optional `barbarianRansom` catalog field is required only when its consumer
runs: null ends the chooser, an empty list continues ordinary neighbor processing,
and nonempty message IDs use the actual city-coordinate selector. The fragments
cannot introduce parameters, choices or executable behavior. `NativeScenarioBinding`
supplies it through `SinglePlayerGameplayContent.Ransom`; `LocalGameplaySession`
uses that provider ahead of the host's ordinary classic source. Owner restoration
and replay reconstruct it from the existing archived locale, with no new checkpoint
state. W06 retains demand, private ownership, payment and stack deletion.

`Formats/Content/NativeEspionageText` supplies the selected locale's literal city
mission and revolt option labels through `NativeScenarioBinding.Gameplay`. The
mission reader requires all eight labels after Contact publication; the separate
revolt reader requires its four labels only at the affordable human offer. Core
retains availability, ordering, costs and effects. Missing selected text fails at
that boundary with no classic fallback; this binding adds no pending-save domain.

`Formats/Content/NativeThroneContent` binds the registered introduction/selection
messages from a native package's selected locale through `NativeScenarioBinding`.
Its informational-fragment validator is shared with production advice in
`TextFragments`; callers declare required IDs and admitted parameters, while
unused message payloads stay opaque. The native throne provider cannot add
upgrade choices and never falls back to the host's classic text. Captured prompt
restoration does not reload either provider.

`GlobalTurnThroneState` and `GlobalTurnOperationState` retain the P09 selector
inside actual F04 entry. The restored operation starts at the post-throne suffix;
it does not replay the old-turn prefix. `SinglePlayerTurnEntryState.Global`
and the round host bind this continuation to its existing command. The shared
`NativeScenarioOwnerStateCodec.Throne` component and OC2ONE14/OC2OWN18 owner
versions preserve prepared text, exact delivery/cursors and queued input.
Desktop attachment follows the pending command through its existing dialog path.

`ScenarioContinuationCodec` selects OC2SCN05 after F06 produces a local world
with both scenario flags clear. Its options byte retains optional live definitions
and tribes; versions 1–4 keep their prior validation. Native package identity and
event bindings live on the owner, independently of S03's mutable gameplay flags.
Exact single-player/hotseat restoration and the authorized scenario-command
component preserve this distinction without adding or revoking capabilities.

## Free stock media

`Formats/Content/StockMedia` admits the embedded `docs/content/media.json` pins.
`tools/stage_media.py` stages only approved data/notices; desktop builds verify
and distribute them. `Platform.Native/NativeVideoDecoder.Audio` provides bounded
Vorbis decoding through the pinned FFmpeg provider; `App/WebpVideoPlayer` owns
Skia composition, timestamps and synchronized sidecar PCM. `MediaLibraryView`
is the actual stock/imported-media caller. `DesktopStockMedia` fills only newly
captured missing home sound paths and writes standard PCM into existing media
archives; saved absences and explicit original/scenario overrides remain intact.
`DesktopMusicPlayback` owns native scenario track cancellation/replacement.
The [free media profile](content/free-media.md) separates this scope from still
missing automatic gameplay callers and other-platform delivery.

### Desktop hotseat operation replay

`DesktopHotseatReplay` closes native owner replay over OC2GRC01 resources, captured
storage and desktop view inputs. `HotseatDesktopGame` exposes the same installation,
execution-boundary and pre-disposal lifecycle as the single-player owner; capture
precedes task teardown. `DesktopReplayRecording.StartHotseat` loads an OC2DHT03
candidate through existing task approval and authentication, and records accepted
owners in the existing multi-owner sequence. `DesktopHotseatReplayCodec` owns
OC2DHR01/02; its services hash and build identity are checked before replay restoration.
`ReplayGameStorage.CaptureNative` is shared by both native desktop recorders.

Replay reconstructs presentation and untimed N04 effects over isolated services,
asks for passwords again and requires explicit initial/new scenario authority
approval. It uses the actual `TurnTimer` start/stop/resume behavior with inert
scheduling only under the disabled-timer profile. Enabled timers use
`DesktopReplayTimer` and `DesktopReplayTimerCodec`: exact initial timer state,
registration IDs, clock/schedule/cancel calls and per-input state checks. Live
callbacks and outer suspend/resume controls run inside an audited owner frame;
replay recreates registrations and delivers recorded callbacks without a native
scheduler. Countdown-only callbacks preserve world revisions and prepared reports;
expiry publishes the human-phase transition. `TurnTimer.RestoreReplay` preserves
the recorded clock epoch without changing native save restoration. Teardown cannot
mask a prior replay divergence. The CLI takes credentials in prompt order and
rejects unused entries. See [the format and exclusions](replay-format.md#desktop-native-hotseat-replay-oc2dhr01).

The trusted hotseat task host supplies its exact active `PlayerAuthorizations`
when the journal captures an initial owner; suspended tasks have no live lease.
Replay separately approves those saved identities through `ApprovePlayers`, then
claims them after private authentication. Saved command deliveries and cursors
remain part of the initial audit. The launcher requires `--approve-player-commands`
for such owners. No player interpreter executes during operation replay.


### Desktop wonder completion media

`SinglePlayerDesktopPresentation` binds the C06 wonder callback to an ephemeral
observer-tagged queue with live rule names and the P10 help request. The
`SinglePlayerView.Wonders` partial opens `WonderMovieView`, holds desktop pumping
while the completion information is visible, and releases through Continue and
Civilopedia close. Real interactions, control changes, detach and the existing
hotseat timer cleanup revoke playback; asynchronous frames check their generation.
Playback has no game-command or RNG capability. Core remains unchanged.

`ClassicWonderVideos` retains all 28 scenario/home selections, including missing
and present-empty inputs, in OC2WVD01. `ClassicGameplayResourcesCodec` joins it in
OC2GRC04. `DesktopStockMedia` applies the pinned Pyramids video/audio fallback
only on acquisition. Desktop owner providers read these inert bytes; native
saves and ordinary/native replay retain them, with OC2ENV05 for native replay.
Old uncaptured archives remain readable without filesystem fallback. A new
scenario folder may explicitly recapture movie selections.

### Desktop diplomatic heralds

`Session/HeraldPresentation` reads V05's existing retained meeting for the exact
current command, interaction, recipient and authenticated observer. It does not
prepare diplomacy or publish intelligence caches. Single-player and hotseat owner
facades preserve current authority and concealment; no Core checkpoint is added.
`DesktopEncyclopedia.Attach` binds the archived movie provider alongside other
read-only media. `InteractionDialogView` embeds `HeraldVideoView`, giving council
media precedence. The view plays greeting and one idle range; Skip/Replay never
answer the diplomatic choice. Detach, dialog replacement and timer cleanup cancel
playback and revoke late frames. Timer suppression lasts until the seat rebinds.

`ClassicHeraldVideos` captures all 21 scenario/home identities and original P10
frame ranges. `DesktopStockMedia` applies the pinned Russian replacement and its
own ranges only to absent selections. OC2HVD01/OC2GRC05 and replay OC2ENV06 retain
video, optional soundtrack, ranges and explicit absences. Only explicit acquisition
or scenario-folder reselection consults the filesystem or stock catalog.

### Captured classic ending narratives

`Formats/Classic/EndingText` reads the P10 ARCHAEOLOGISTS, CENTAURI,
CENTAURI_BEATEN and SLAM captions from selected GAME-language resources. Missing
sections are skipped; present-empty sections remain selected. It retains caption
lines so ordinary space-joined substitution, CENTAURI3 per-line substitution,
ARCHAEOLOGISTS3 uppercase and literal SLAM remain distinct. Explicit @ termination
and a total text budget prevent silently accepting truncated or excessive input.

`ClassicGameplayContent` supplies that reader through `GameReportServices` to
`OutcomePresentationOperation`. The operation captures owned P04 parameters and
calendar labels once, renders meaningful outcome information plus the narrative,
and never changes victory/scoring itself. Missing defeat advance backing or
conquest tail history fails the authored child safely. A failed child still
follows V08's history/scoring/continuation tail and reports its failure. Supported
native saves already retain the selected classic file; restoration never opens
its old path. Pending outcomes retain their existing save rejection.

`Formats/Content/EndingTextContent` owns the native ending registry and typed
`EndingTextValues`. Contracts owns the semantic `EndingKind` shared by both
content adapters and the private outcome notice.
`NativeScenarioBinding` selects native messages and calendar formatting through
`GameReportServices`; it disables the classic caption provider. The native reader
validates the reached fragment, retains Unicode/literal tokens, and refuses
interactive controls or missing semantic values. The outcome captures text once,
including the selected native dates in its summary, and handles `ContentException`
through the same V08 failure tail. Settled native archives and replay already
retain the package; this adds no archive version or pending-save domain.
Movie binding is described below; ending artwork and the classic no-video
CENTAURI adapter remain separate.


### Private ending movies

`EndingPresentation` reads only the exact current ending notice for the local
participant/observer, behind owner and hotseat privacy guards. It exposes optional
native video resources without classic fallback. The desktop resource adapter
otherwise selects `ClassicEndingVideos`, captured from the installation home and
carried by OC2EVD01/OC2GRC06 plus replay OC2ENV07. Explicit absence is preserved
through resource publications, save/restore and replay; no ending stock movie is
invented. Competing-arrival and conquest notices do not select an AVI.

`DialogMovieView` shares revocable frame delivery, decoder diagnostics and purely
cosmetic Skip/Replay between heralds and endings. `HeraldVideoView` supplies the
first two authored ranges; `EndingVideoView` plays the complete file from frame
zero. The dialog cancels media on accepted replies, changed identities, conceal,
timer expiry or detachment. The existing Continue action alone drives V08's
history and arrival Keep playing or defeat Quit tail. Pending outcomes remain
unsupported by native checkpoint codecs; the ending identity must not be dropped
from an otherwise encodable interaction. Original ending artwork/portraits and
the classic no-video CENTAURI prompt adapter remain separate consumers.


`ClassicEndingText.ReadArrivalNotice` reads the distinct P04 `CENTAURI` dialog
with supplied text parameters, preserving its title/prose and captured source
policy. `ClassicGameplayContent.ArrivalText` exposes the reader, and native
binding clears it. Its automatic outcome parameter mapping remains pending the
P10 numeric-year clarification recorded in the M5 work record. `DialogMovieView`
can show prepared unavailable-media text on absent input/provider or decoding
failure; retry and revocation clear that text with the rest of the movie state.


`SpaceshipStatusOperation` retains accepted launch confirmation until its private
launch presentation is acknowledged. `InteractionSpec.SpaceshipLaunch` identifies
the selected civilization; it is explicitly rejected by pending-save codecs.
`Session/LaunchPresentation` reads only the current observer's matching command
and interaction, with the same hotseat authentication/concealment gates as other
private media. Native selection uses `spaceship.launch-video`; classic selection
uses `Platform.Native/ClassicLaunchVideos` and its archived home `VIDEO/LAUNCH.AVI`.
`DesktopEncyclopedia.Attach` binds the selected media to ordinary/native/hotseat
owners. `App/LaunchVideoView` uses the revocable `DialogMovieView`; Skip/Replay and
late frames cannot submit the game response. Continue runs V07 exactly once.
OC2GRC07 and OC2ENV08 retain the launch input through saves and replay; source
removal and later graphics/wave replacements cannot change that selection.


`SinglePlayerGame.ExportMap` is the trusted settled-editor F06 raw-map writer.
It captures starts, topology, seed and compatible tile bytes under a world pin
before opening output, without scenario-save preparation. The shared desktop
export picker flow suspends pumping and rejects stale selection; map outputs
join Save replay inputs through v35 and `DesktopReplaySaves` isolates destinations.


`Formats/Content/NativeSpaceshipText` owns the 30 V07 report/launch fragments and
selected calendar formatting of already-converted arrival years. The local
content/context binding supplies it to `SpaceshipSelectionOperation` and
`SpaceshipStatusOperation`; both keep existing response identities and calculation
ownership. The report is captured once; confirmation reads live shared success.
The Session helper bounds the composed native report. Existing launch media
identity, owner privacy and pending-save rejection remain unchanged.


### Bundled standalone content and plain native-package saves

`Formats/Content/ClassicContent` composes embedded English presentation with
`ClassicRulesContent`'s four approved stock sources. Its complete-profile admission
uses the registered native readers before startup. The authored files and provenance
live under `data/content/classic-en`; `tools/stage_bundled_content.py` materializes
an equivalent external pack with notices. The stock source branch's excluded
Civilopedia content is never an input.

`DesktopNativeScenario.Bundled` joins empty-folder new-game requests to the existing
F05 single-player/hotseat hosts. `DesktopNativeContentSaveCodec` owns OC2DNC01 for
plain native content; `DesktopNativeContentPersistence` restores the existing
OC2OWN checkpoint directly and binds captured resources, private view and pending
command. `SinglePlayerDesktopGame` selects its capture predicate/save delegate,
with task-aware continuations retaining precedence. `RequiresTaskState` and the
unscripted owner predicate prevent this path from bypassing script metadata and
approval. This changes desktop composition only, not Core checkpoint coverage.

### Classic report and Civilopedia menu routes

Classic information-menu routes retain P05 Appendix B command identity alongside
the existing base control. `DesktopMenuActions` maps report/category operands;
`SinglePlayerView.Menus` captures those operands only from decoded classic menu
entries and invokes the existing preparation/open handlers after the ordinary
client, target, generation and availability checks. Native authored menu IDs are
not interpreted as classic commands. `EncyclopediaView.Open` accepts an optional
category; refresh retains that filter and explicit subject links retain their
target. The native action registry and archived content formats do not change.

Classic EDITOR IDs 802–809 carry a `DesktopEditorSection` into the existing world
editor. `WorldEditorView` resolves each optional panel and checks current editing,
scenario and unequal home/scenario directory state. The menu repeats this
admission at click time in addition to its client/target/generation checks.
Opening selects the panel without beginning a content session or changing the
world. S04 Begin/Finish still owns content holds, validation and file publication.
The supplemental general editor remains available for scenario preparation and
other world edits.

Classic CHEAT IDs and Scenario toggle carry a `DesktopWorldEditorAction` into
`WorldEditorView.Classic`. They select the intended existing draft or explicitly
begin mode confirmation/export. Menu admission requires a single-player owner,
the live editor boundary, applicable capabilities and cursor objects. Toggle and
control/view actions also admit the established completed-round boundary;
ordinary world edits still require an idle player. Password-blocked toggles show
the existing notice without attempting confirmation. Civilization defaults use
the live local slot without substituting another civilization. Draft selection
does not grant authority or change world state; accepted controls keep their existing
host revision/identity checks, command ownership and cancellation semantics.

Casualty history is prepared in `AdvisorReports.Casualties.cs` from the actor-owned
U06 ring. `CasualtyReport` owns captured row identities and positions;
`NativeScenarioOwnerStateCodec.Casualties.cs` persists the report cache using
advisor tag 10. `SinglePlayerView.Advisors.cs` admits location navigation against
the current private report before centering the existing map view.

### Desktop scenario package authoring

`App/ScenarioPackageEditorView` owns an offline manifest draft, explicit parent
paths and locale, with a revision/cancellation boundary for reads, validation,
file pickers and export. `IScenarioPackageWorkspace` carries only source text and
immutable archive/resolver results; it has no session or script authority.
`NewGameView` opens/closes the editor without creating or installing a candidate
game and rejects stale start requests while it is open.

`DesktopPackageWorkspace` mounts only explicit contained filesystem sources or
owned archive keys, captures selected resources with the normal content resolver,
and stages exact `.oc2pack` output. Archive edits may use captured references;
missing references reject rather than reopening historical source identities.
`DesktopNativeScenario` shares these mounts, accepts archives and retains ordinary
parent/language/profile/script consent. `Program` configures the port only for the
desktop launcher. No Core checkpoint or Lua interpreter behavior changes.

`DesktopPackageEditorChecks` exercises the actual setup/editor controls, selected
custom behavior and task descriptors, invalid drafts/resources, late validation,
exact captured export and safe failures. Its workspace checks cover pinned
inheritance, locale changes, archive edits, source deletion and damage. A separate
process uses actual setup controls to start the exported package in explicitly
chosen script-disabled recovery, bind its selected behavior and reach player
input. The [M5 record](m5-desktop.md#desktop-package-authoring-and-archive-startup)
distinguishes that evidence from enabled-task continuation/replay and live-world
export, which this fixture does not qualify.

`ScenarioPackageExport` builds a source-only child overlay from the session's
current F06 scenario image and captured native archive. `SinglePlayerGame.ExportScenarioPackage`
admits the bounded idle authoring profile and uses the existing journaled scenario
writer. `DesktopPackageWorkspace.AttachWorldExport` supplies the standalone desktop
resource capture through `DesktopPackageMedia`. `NativeRuleEdits` verifies edited
rule tables after conversion. `NativeEventExport` encodes fresh native definitions.
`ScenarioPackageDefaults` rebinds declared starting values for offline editing
and world export. `SinglePlayerView` connects the actual scenario-panel control,
revision-checked chooser and atomic archive publication. `DesktopWorldPackageChecks`
checks cancellations, stale requests, a fresh start, restored editing and restart
of the revised world. See the
[current-world contract](content/content-archive-format.md#exporting-a-current-desktop-world)
for fresh-start semantics and rejected profiles.

`DesktopPackageEditorChecks.Steps` supplies the versioned step variant for
`--package-editor-step-checks`. `tools/dotnet/run_edited_package_desktop.py` composes
that real editor/export fixture with the production Lua desktop launcher, X11
controls, cold pending/accepted saves and producer-free replay. It checks one
prefix credit and one chosen reward, cancellation isolation, exact retained
components except the sampled command clock, captured identities and absent source
paths. No test-only command or game-state injection is added to the application.
`write_identity.expected_inputs` follows the build's complete gameplay JSON glob;
Formats also includes the bundled English catalog/provenance inputs in its
compiled receipt. `test_identity.py` checks that catalog changes invalidate those
expected inputs. See the [edited-package task evidence](m5-desktop.md#edited-package-task-continuation-and-replay).

`DesktopMusicPlayback` owns the desktop game's single cosmetic music stream and
serializes cancellation/replacement. `IDesktopMusic` exposes only activation, mute,
next and status to `MusicControls`; `SinglePlayerView` silences it across detach,
private concealment and active foreground media. Captured gameplay content binds
the live F03 Music option and the same controller used by explicit scenario track
requests. Generated/load/native restore factories attach it to both local owners;
replay never activates a view. `DesktopMusicChecks` verifies cancellation races,
actual game controls, restored hotseat authentication, pure gameplay state and
pinned Ogg decoding. See the [M5 music record](m5-desktop.md#automatic-desktop-gameplay-music).
