# Implementation coverage

Current bounded APIs, specification ownership and test mapping. This inventory is not execution or whole-game compatibility evidence.

Run `python3 tools/dotnet/check_coverage.py` from the root to check all source/test paths and all registered shared groups. Optional native I/O, Lua and SQLite tests have their own hosts. The inventory checks ownership and registration; [validation](../validation/README.md) records execution.

| Family | Contract and current surface | Status | Sources and tests |
| --- | --- | --- | --- |
| encyclopedia-owner-context | P08/N04/W03/V03: immutable content/current rules and own knowledge behind the normal authenticated desktop seat | partial | [EncyclopediaContext.cs](../../src/OpenCiv2.Session/EncyclopediaContext.cs); [EncyclopediaContextCases.cs](../../tests/OpenCiv2.FoundationCases/EncyclopediaContextCases.cs); [DesktopHotseatOwnerChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopHotseatOwnerChecks.cs) |
| encyclopedia-rule-facts | P08/V03: numeric rule facts, terrain comparisons, stable relationships and bounded technology graphs; private research Help | partial | [EncyclopediaRuleFacts.cs](../../src/OpenCiv2.Query/EncyclopediaRuleFacts.cs); [EncyclopediaRuleFactsCases.cs](../../tests/OpenCiv2.FoundationCases/EncyclopediaRuleFactsCases.cs); [ResearchReference.cs](../../src/OpenCiv2.Session/ResearchReference.cs) |
| desktop-encyclopedia-resource-capture | P08/F03/F06/S03: captured text and presence rules, legacy envelopes, accepted directory changes and first-input retention through desktop saves/replay | partial | [ClassicEncyclopediaResources.cs](../../src/OpenCiv2.Platform.Native/ClassicEncyclopediaResources.cs); [ClassicEncyclopediaResourceTests.cs](../../tests/OpenCiv2.Base.Tests/ClassicEncyclopediaResourceTests.cs); [DesktopEventMediaChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopEventMediaChecks.cs); [DesktopOrdinaryReplayChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopOrdinaryReplayChecks.cs) |
| classic-encyclopedia-content | P08/F03: DESCRIBE associations/prose and distinct PEDIA fact grammars, fallback and safe malformed-input handling; desktop integration remains open | partial | [EncyclopediaContent.cs](../../src/OpenCiv2.Formats/Classic/EncyclopediaContent.cs); [ClassicEncyclopediaCases.cs](../../tests/OpenCiv2.FoundationCases/ClassicEncyclopediaCases.cs) |
| native-encyclopedia-catalog | P08/data-format §7: semantic subjects, complete eligible coverage, literal/unavailable prose, links, policies, selected locale/archive and CLI validation; classic facts/navigation remain open | partial | [EncyclopediaContent.cs](../../src/OpenCiv2.Formats/Content/EncyclopediaContent.cs); [NativeEncyclopediaCases.cs](../../tests/OpenCiv2.FoundationCases/NativeEncyclopediaCases.cs); [rules_cli.py](../../tests/rules_cli.py) |
| desktop-ordinary-replay-media | F03/F05/F06 frozen startup and S02/S04 media through generated/loaded/setup version-3 profiles; exact source-free output and malformed input checks | partial | [DesktopReplaySegment.cs](../../src/OpenCiv2.Desktop/DesktopReplaySegment.cs); [DesktopReplayStartup.cs](../../src/OpenCiv2.Desktop/DesktopReplayStartup.cs); [DesktopOrdinaryReplayChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopOrdinaryReplayChecks.cs) |
| desktop-unit-sound-media | S04 independent WAV output, native alias preflight, live/save retention, cold restore and ordered native replay; staged-role controls, cancellable previews and explicit replacement | partial | [DesktopUnitSoundEditor.cs](../../src/OpenCiv2.Desktop/DesktopUnitSoundEditor.cs); [ClassicGameplayResources.cs](../../src/OpenCiv2.Platform.Native/ClassicGameplayResources.cs); [DesktopUnitSoundChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopUnitSoundChecks.cs) |
| desktop-native-scenario-replay | Owned checkpoints and isolated desktop replay; first wave bytes/absences retained across resource publications with cumulative limits; OC2ENV02 records ordered sound aliases | partial | [DesktopNativeReplay.cs](../../src/OpenCiv2.Desktop/DesktopNativeReplay.cs); [DesktopReplayWaves.cs](../../src/OpenCiv2.Desktop/DesktopReplayWaves.cs); [DesktopReplayWaveChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopReplayWaveChecks.cs) |
| unit-sound-host | S04 §12 child authority, parent holds, immediate WAV publication and replay v28; desktop media/UI remain | partial | [UnitSoundEditorHost.cs](../../src/OpenCiv2.Session/UnitSoundEditorHost.cs); [SinglePlayerReplayCodec.UnitSound.cs](../../src/OpenCiv2.Formats/SinglePlayerReplayCodec.UnitSound.cs); [UnitSoundHostCases.cs](../../tests/OpenCiv2.FoundationCases/UnitSoundHostCases.cs) |
| unit-sound-editing | S04 §12 staged routing and independent WAV replacement; P10 §18 names; host covered separately, desktop UI remains | partial | [UnitRuleSounds.cs](../../src/OpenCiv2.Core/Units/UnitRuleSounds.cs); [UnitSoundFile.cs](../../src/OpenCiv2.Formats/Classic/UnitSoundFile.cs); [UnitSoundEditorCases.cs](../../tests/OpenCiv2.FoundationCases/UnitSoundEditorCases.cs); [NativeUnitSoundFileTests.cs](../../tests/OpenCiv2.Base.Tests/NativeUnitSoundFileTests.cs) |
| generated-content-home | F03/F05 content home independent of autosaves; native continuation and replay | implemented | [SinglePlayerGame.cs](../../src/OpenCiv2.Session/SinglePlayerGame.cs); [GeneratedContentHomeCases.cs](../../tests/OpenCiv2.FoundationCases/GeneratedContentHomeCases.cs) |
| desktop-cosmic-rule-editor | S04 §§7–8 resource defaults, staging and native export without live publication | partial | [CosmicRuleEditorPanel.cs](../../src/OpenCiv2.App/CosmicRuleEditorPanel.cs); [DesktopCosmicRuleEditorChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopCosmicRuleEditorChecks.cs) |
| base | F01 §§1–6; X02 controlled choices; architecture ownership: Arithmetic/WrappingI32; cancellation; content hashes and names; identity counters; generated/controlled random contexts, samples, traces and restore | implemented | [Arithmetic.cs](../../src/OpenCiv2.Base/Arithmetic.cs); [BuildIdentity.cs](../../src/OpenCiv2.Base/BuildIdentity.cs); [ChoiceCases.cs](../../tests/OpenCiv2.FoundationCases/ChoiceCases.cs); [FoundationSuite.cs](../../tests/OpenCiv2.FoundationCases/FoundationSuite.cs) |
| io | F03/F06 byte storage contracts: ByteReader/Writer; explicit endian fields; CoreInput/Output Close/Item/Byte; IFileStorage read/replace/remove | implemented | [Bytes.cs](../../src/OpenCiv2.IO/Bytes.cs); [Storage.cs](../../src/OpenCiv2.IO/Storage.cs); [IoContractCases.cs](../../tests/OpenCiv2.FoundationCases/IoContractCases.cs) |
| contracts | M1 command/session contracts; F05 accepted choices: Player identities, command schemas and typed values, closed choices, own-unit/city observations, setup/provider interfaces | implemented | [Clients.cs](../../src/OpenCiv2.Contracts/Clients.cs); [Commands.cs](../../src/OpenCiv2.Contracts/Commands.cs); [BoundaryTests.cs](../../tests/OpenCiv2.Base.Tests/BoundaryTests.cs); [IoContractCases.cs](../../tests/OpenCiv2.FoundationCases/IoContractCases.cs) |
| configuration | F03 §8; N03 §11; F06 CIV2.DAT: Accepted game/graphics/message options; double movement; multiplayer option continuation begin/poll/cancel/dispose and proposal | implemented | [Configuration.cs](../../src/OpenCiv2.Contracts/Configuration.cs); [DoubleMovement.cs](../../src/OpenCiv2.Core/Rules/DoubleMovement.cs); [ConfigurationCases.cs](../../tests/OpenCiv2.FoundationCases/ConfigurationCases.cs); [MultiplayerOptionCases.cs](../../tests/OpenCiv2.FoundationCases/MultiplayerOptionCases.cs) |
| entity-state | F02 §§2–4; F05/F06 lifetime boundaries: Stable unit/city pools, reservations/deletion/reset/renewal, tokens, retained scan bounds, cached city workspace | implemented | [Entities.cs](../../src/OpenCiv2.Core/State/Entities.cs); [EntityAllocation.cs](../../src/OpenCiv2.Core/State/EntityAllocation.cs); [EntityCases.cs](../../tests/OpenCiv2.FoundationCases/EntityCases.cs) |
| world-state | F02 ownership; X01 fresh-world/text repair; F05/F06 retained values: ProcessContext/GameState, world lifetime, history/layout/scenario/setup/text state, owned rule and label text | implemented | [RuleState.cs](../../src/OpenCiv2.Core/Rules/RuleState.cs); [GameState.cs](../../src/OpenCiv2.Core/State/GameState.cs); [EntityCases.cs](../../tests/OpenCiv2.FoundationCases/EntityCases.cs); [RuleCases.cs](../../tests/OpenCiv2.FoundationCases/RuleCases.cs) |
| civilizations | F02 civilization fields; V03 knowledge; F06 census/post-load: Civilization/global records; knowledge sentinels; loaded-unit counts and real post-load cleanup | implemented | [Calendar.cs](../../src/OpenCiv2.Core/Calendar.cs); [Civilizations.cs](../../src/OpenCiv2.Core/State/Civilizations.cs); [CalendarCases.cs](../../tests/OpenCiv2.FoundationCases/CalendarCases.cs); [CivilizationCases.cs](../../tests/OpenCiv2.FoundationCases/CivilizationCases.cs) |
| events | F02/S02 §2; F06 event block: Event presence/aliases, append/copy/compact/install; stored events and live output | implemented | [Events.cs](../../src/OpenCiv2.Core/State/Events.cs); [ClassicLive.cs](../../src/OpenCiv2.Formats/ClassicLive.cs); [EventCases.cs](../../tests/OpenCiv2.FoundationCases/EventCases.cs); [LiveWriterCases.cs](../../tests/OpenCiv2.FoundationCases/LiveWriterCases.cs) |
| classic-event-parser | S02 §§3–6; F03 reader; parsed actions through retained S02/F06 load and trigger execution | partial | [EventParser.cs](../../src/OpenCiv2.Formats/Classic/EventParser.cs); [ClassicEventParserCases.cs](../../tests/OpenCiv2.FoundationCases/ClassicEventParserCases.cs) |
| classic-event-writer | S03 §12; complete classic trigger/action text and retained file envelope; replacement is in classic-event-file, editor integration remains | partial | [EventWriter.cs](../../src/OpenCiv2.Formats/Classic/EventWriter.cs); [ClassicEventWriterCases.cs](../../tests/OpenCiv2.FoundationCases/ClassicEventWriterCases.cs) |
| classic-event-file | S03 §12 / X01; prepared event text, atomic native replacement and backups; editor integration remains | partial | [EventFile.cs](../../src/OpenCiv2.Formats/Classic/EventFile.cs); [ClassicStorage.Backups.cs](../../src/OpenCiv2.IO.Native/ClassicStorage.Backups.cs); [ClassicEventFileCases.cs](../../tests/OpenCiv2.FoundationCases/ClassicEventFileCases.cs); [NativeEventFileTests.cs](../../tests/OpenCiv2.Base.Tests/NativeEventFileTests.cs) |
| scenario-mode-editor | S03 §7 trusted folder preparation, desktop media-directory save/restore/replay and archive preflight; original-game interchange remains | partial | [ScenarioModeEditor.cs](../../src/OpenCiv2.Session/ScenarioModeEditor.cs); [DesktopScenarioMediaChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopScenarioMediaChecks.cs) |
| desktop-event-editor | S03 desktop event forms, CITY lookup, EVENTS/BAK and edited media save/restore/replay; original-game interchange remains | partial | [EventEditorPanel.cs](../../src/OpenCiv2.App/EventEditorPanel.cs); [DesktopEventEditorChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopEventEditorChecks.cs) |
| scenario-event-editor-host | S03 trusted event sessions, native persistence and replay v21; desktop controls covered separately | partial | [EventWorldEditor.cs](../../src/OpenCiv2.Session/EventWorldEditor.cs); [EventWorldEditorCases.cs](../../tests/OpenCiv2.FoundationCases/EventWorldEditorCases.cs) |
| scenario-event-editor | S03 §§8–11; live accepted drafts, cancellation, limits and export lifecycle; host/UI integration covered separately | partial | [ScenarioEventEditor.cs](../../src/OpenCiv2.Core/ScenarioEventEditor.cs); [ScenarioEventEditorCases.cs](../../tests/OpenCiv2.FoundationCases/ScenarioEventEditorCases.cs) |
| native-edited-event-bindings | S03 accepted graph edits and explicit native resource choices, OC2EVT02/OC2OWN14/OC2HOT09; host/UI integration covered separately | partial | [NativeScenarioEvents.cs](../../src/OpenCiv2.Session/NativeScenarioEvents.cs); [NativeEventEditorBindingCases.cs](../../tests/OpenCiv2.FoundationCases/NativeEventEditorBindingCases.cs) |
| classic-text-expansion | P04 adopted substitution grammar; S02 text preparation through retained parsed actions and private interactions | partial | [TextExpansion.cs](../../src/OpenCiv2.Formats/Classic/TextExpansion.cs); [ClassicTextExpansionCases.cs](../../tests/OpenCiv2.FoundationCases/ClassicTextExpansionCases.cs) |
| retained-unit-selection | U04 next-unit activation through actual W03 revelation/V04 contact and private Session replies | partial | [UnitSelection.cs](../../src/OpenCiv2.Core/Units/UnitSelection.cs); [UnitSelectionOperation.cs](../../src/OpenCiv2.Session/UnitSelectionOperation.cs); [UnitSelectionCases.cs](../../tests/OpenCiv2.FoundationCases/UnitSelectionCases.cs) |
| scenario-permissions-actions | S02 §§7–9 local negotiation, synchronous live action dispatch and money; retained action/caller integration in scenario-retained-dispatch | partial | [ScenarioPermissions.cs](../../src/OpenCiv2.Core/ScenarioPermissions.cs), [ScenarioActions.cs](../../src/OpenCiv2.Core/ScenarioActions.cs), [ScenarioPermissionCases.cs](../../tests/OpenCiv2.FoundationCases/ScenarioPermissionCases.cs) |
| preferences | F03 §8; F06 CIV2.DAT: Ordinary/multiplayer preference values/defaults, stored codecs/live conversions, load/save/default staging | implemented | [Preferences.cs](../../src/OpenCiv2.Core/State/Preferences.cs); [ClassicPreferences.cs](../../src/OpenCiv2.Formats/ClassicPreferences.cs); [BinaryPreferenceCases.cs](../../tests/OpenCiv2.FoundationCases/BinaryPreferenceCases.cs); [PreferenceFileCases.cs](../../tests/OpenCiv2.FoundationCases/PreferenceFileCases.cs) |
| multiplayer-state | F06 §§6,9: Saved/live multiplayer values, password encode/decode/reset/flags and loaded-mode adaptation | implemented | [Multiplayer.cs](../../src/OpenCiv2.Core/State/Multiplayer.cs); [ClassicLive.cs](../../src/OpenCiv2.Formats/ClassicLive.cs); [AuxStateCases.cs](../../tests/OpenCiv2.FoundationCases/AuxStateCases.cs); [LiveWriterCases.cs](../../tests/OpenCiv2.FoundationCases/LiveWriterCases.cs) |
| map | W01 geometry/spatial state; F06 map input: Geometry indices/canonical coordinates/wrap/distance/neighbors/regions; MapStorage allocate/release/swap/layers/lookup/features/mutate/sync; staged MapInput install | implemented | [Geometry.cs](../../src/OpenCiv2.Core/Geometry.cs); [MapInput.cs](../../src/OpenCiv2.Core/MapInput.cs); [MapCases.cs](../../tests/OpenCiv2.FoundationCases/MapCases.cs); [QueryCases.cs](../../tests/OpenCiv2.FoundationCases/QueryCases.cs) |
| map-generation | W02 phases/finalization, W01 region labeling, U03 uniform-cost connectivity and F05 production entry | implemented | [Contract and evidence limits](../map-generation.md); [MapGeneration.cs](../../src/OpenCiv2.Core/MapGeneration.cs); [MapGenerationCases.cs](../../tests/OpenCiv2.FoundationCases/MapGenerationCases.cs) |
| rules | F03 §§2–7; X01 semantic names: Typed rule operands/tables, all normalization helpers, ordered per-table installation and reload/name retention | implemented | [RuleInstaller.cs](../../src/OpenCiv2.Core/Rules/RuleInstaller.cs); [RuleNormalization.cs](../../src/OpenCiv2.Core/Rules/RuleNormalization.cs); [RuleCases.cs](../../tests/OpenCiv2.FoundationCases/RuleCases.cs) |
| city-content | C01 §2; F03 §8: Layered name catalog selection and city preference admission/apply; classic/native readers | implemented | [Content.cs](../../src/OpenCiv2.Core/City/Content.cs); [CityContent.cs](../../src/OpenCiv2.Formats/Classic/CityContent.cs); [CityContentCases.cs](../../tests/OpenCiv2.FoundationCases/CityContentCases.cs); [ClassicCityCases.cs](../../tests/OpenCiv2.FoundationCases/ClassicCityCases.cs) |
| city-names | C01 §2; X01 text repair: Default city-name selection over native/classic catalogs and owned rule names | implemented | [Names.cs](../../src/OpenCiv2.Core/City/Names.cs); [CityNamingCases.cs](../../tests/OpenCiv2.FoundationCases/CityNamingCases.cs) |
| goals | A01 shared goals; F01 arithmetic; U04 supplied movement queries: Priority negate/lookup, standing reset, add current/standing, refresh, clear nearby goals | implemented | [SharedGoals.cs](../../src/OpenCiv2.Core/Ai/SharedGoals.cs); [GoalCases.cs](../../tests/OpenCiv2.FoundationCases/GoalCases.cs) |
| classic-rule-file-export | S04 §8 home/scenario RULES/BAK selection and prepared publication; desktop covered separately; asset editing remains | partial | [RuleFile.cs](../../src/OpenCiv2.Formats/Classic/RuleFile.cs); [ClassicStorage.Backups.cs](../../src/OpenCiv2.IO.Native/ClassicStorage.Backups.cs); [ClassicRuleFileCases.cs](../../tests/OpenCiv2.FoundationCases/ClassicRuleFileCases.cs); [NativeRuleFileTests.cs](../../tests/OpenCiv2.Base.Tests/NativeRuleFileTests.cs) |
| live-rule-continuation | Exact edited definitions in F06 capsules, repeated/native restore, autosaves, provider admission and hotseat movement | partial | [RuleContinuationCodec.cs](../../src/OpenCiv2.Formats/RuleContinuationCodec.cs); [LiveRuleContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/LiveRuleContinuationCases.cs) |
| tribe-rule-editor-host | Trusted tribe drafts, ordered CITY/RULES outcomes, native/F06 retention and replay v26; desktop controls remain | partial | [TribeRuleEditorHost.cs](../../src/OpenCiv2.Session/TribeRuleEditorHost.cs); [TribeRuleHostCases.cs](../../tests/OpenCiv2.FoundationCases/TribeRuleHostCases.cs) |
| tribe-rule-continuation | Signed installed tribe parameters in ordinary/scenario F06 capsules, scalar-only autosaves, native resaves and hotseat; command/replay covered separately, UI remains | partial | [TribeRuleState.cs](../../src/OpenCiv2.Core/Rules/TribeRuleState.cs); [TribeRuleStateCodec.cs](../../src/OpenCiv2.Formats/TribeRuleStateCodec.cs); [TribeRuleContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/TribeRuleContinuationCases.cs) |
| tribe-rule-editor | S04 tribe/government/commodity drafts and CITY prefix rewriting, accepted failure ordering and native process retention; host covered separately, UI remains | partial | [TribeRuleEditor.cs](../../src/OpenCiv2.Core/TribeRuleEditor.cs); [CityNameFile.cs](../../src/OpenCiv2.Formats/Classic/CityNameFile.cs); [TribeRuleEditorCases.cs](../../tests/OpenCiv2.FoundationCases/TribeRuleEditorCases.cs) |
| tribe-rule-output | S04 GOVERNMENTS/LEADERS/CARAVAN encoding, source gender/title tails, ordered replacement and owned RULES/BAK output; drafts/CITY/host covered separately, UI remains | partial | [RuleWriter.Tribes.cs](../../src/OpenCiv2.Formats/Classic/RuleWriter.Tribes.cs); [TribeRuleOutputCases.cs](../../tests/OpenCiv2.FoundationCases/TribeRuleOutputCases.cs) |
| desktop-terrain-rule-editor | S04 terrain fields/names, omitted-row mapping, retained hidden/imported values, exclusive desktop drafts and native RULES/BAK output; nested assets remain | partial | [TerrainRuleEditorPanel.cs](../../src/OpenCiv2.App/TerrainRuleEditorPanel.cs); [DesktopTerrainRuleEditorChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopTerrainRuleEditorChecks.cs) |
| desktop-tribe-rule-editor | S04 §§2,7–8; X01 desktop presentation and staged publication: Desktop tribe styles/personalities, government/title/commodity names, retained imports, exclusive session holds and independent native CITY/RULES outcomes | partial | [SeamApp.SinglePlayer.cs](../../src/OpenCiv2.App/SeamApp.SinglePlayer.cs); [SinglePlayerDesktopGame.cs](../../src/OpenCiv2.App/SinglePlayerDesktopGame.cs); [SinglePlayerView.cs](../../src/OpenCiv2.App/SinglePlayerView.cs); [TribeRuleEditorPanel.cs](../../src/OpenCiv2.App/TribeRuleEditorPanel.cs); [WorldEditorView.cs](../../src/OpenCiv2.App/WorldEditorView.cs); [TribeRuleEditing.cs](../../src/OpenCiv2.Contracts/TribeRuleEditing.cs); [DesktopScenarioResources.cs](../../src/OpenCiv2.Desktop/DesktopScenarioResources.cs); [DesktopSinglePlayerPersistence.cs](../../src/OpenCiv2.Desktop/DesktopSinglePlayerPersistence.cs); [DesktopTribeRuleEditor.cs](../../src/OpenCiv2.Desktop/DesktopTribeRuleEditor.cs); [GeneratedGame.cs](../../src/OpenCiv2.Desktop/GeneratedGame.cs); [LoadedGame.cs](../../src/OpenCiv2.Desktop/LoadedGame.cs); [TribeRuleEditorHost.cs](../../src/OpenCiv2.Session/TribeRuleEditorHost.cs); [DesktopTribeRuleEditorChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopTribeRuleEditorChecks.cs) |
| cosmic-rule-output | S04 §§7–8; F03 text-mode input; X01 prepared file replacement: ClassicRuleWriter.EncodeCosmic/ReplaceCosmic; ClassicRuleFile.PrepareCosmic | partial | [RuleFile.cs](../../src/OpenCiv2.Formats/Classic/RuleFile.cs); [RuleWriter.Cosmic.cs](../../src/OpenCiv2.Formats/Classic/RuleWriter.Cosmic.cs); [RuleWriter.cs](../../src/OpenCiv2.Formats/Classic/RuleWriter.cs); [CosmicConversion.cs](../../src/OpenCiv2.Formats/CosmicConversion.cs); [CosmicRuleOutputCases.cs](../../tests/OpenCiv2.FoundationCases/CosmicRuleOutputCases.cs) |
| cosmic-rule-drafts | S04 §7; F03 resource selection, normalization and retained reader boundaries; X01 owned drafts: CosmicRuleParameter; Core.CosmicRuleEditor; CosmicConversion.Parameters; ClassicCosmicDraft.Load | partial | [CosmicRuleEditing.cs](../../src/OpenCiv2.Contracts/CosmicRuleEditing.cs); [CosmicRuleEditor.cs](../../src/OpenCiv2.Core/CosmicRuleEditor.cs); [CosmicDraft.cs](../../src/OpenCiv2.Formats/Classic/CosmicDraft.cs); [CosmicConversion.cs](../../src/OpenCiv2.Formats/CosmicConversion.cs); [CosmicRuleDraftCases.cs](../../tests/OpenCiv2.FoundationCases/CosmicRuleDraftCases.cs) |
| cosmic-rule-editor-host | S04 §7; F03 resource reads; X01 trusted editing holds; replay v27/tag28: SinglePlayerGame.CosmicRuleEditor; ICosmicRuleEditor; CosmicRules replay; captured RULES/DEBUG reads and RULES output | partial | [CosmicRuleEditing.cs](../../src/OpenCiv2.Contracts/CosmicRuleEditing.cs); [SinglePlayerReplay.cs](../../src/OpenCiv2.Contracts/SinglePlayerReplay.cs); [SinglePlayerReplayCodec.AdvanceRules.cs](../../src/OpenCiv2.Formats/SinglePlayerReplayCodec.AdvanceRules.cs); [SinglePlayerReplayCodec.CosmicRules.cs](../../src/OpenCiv2.Formats/SinglePlayerReplayCodec.CosmicRules.cs); [SinglePlayerReplayCodec.cs](../../src/OpenCiv2.Formats/SinglePlayerReplayCodec.cs); [CosmicRuleEditorHost.cs](../../src/OpenCiv2.Session/CosmicRuleEditorHost.cs); [RuleEditorStorage.cs](../../src/OpenCiv2.Session/RuleEditorStorage.cs); [SinglePlayerGame.cs](../../src/OpenCiv2.Session/SinglePlayerGame.cs); [SinglePlayerReplay.cs](../../src/OpenCiv2.Session/SinglePlayerReplay.cs); [SinglePlayerReplayRecorder.cs](../../src/OpenCiv2.Session/SinglePlayerReplayRecorder.cs); [CosmicRuleHostCases.cs](../../tests/OpenCiv2.FoundationCases/CosmicRuleHostCases.cs) |
| terrain-rule-editor-host | S04 trusted terrain drafts, signed retention, base/resource publication, native/F06 restoration and replay v25; desktop controls covered separately | partial | [TerrainRuleEditorHost.cs](../../src/OpenCiv2.Session/TerrainRuleEditorHost.cs); [TerrainRuleHostCases.cs](../../tests/OpenCiv2.FoundationCases/TerrainRuleHostCases.cs) |
| terrain-rule-editor | S04 terrain drafts, omitted-row mapping, base/resource Apply, signed TERRAIN output and F03 re-import; host/desktop covered separately; assets remain | partial | [TerrainRuleEditor.cs](../../src/OpenCiv2.Core/TerrainRuleEditor.cs); [TerrainRuleEditorCases.cs](../../tests/OpenCiv2.FoundationCases/TerrainRuleEditorCases.cs) |
| desktop-unit-rule-editor | S04 unit fields/names/abilities, exclusive desktop drafts, independent RULES/EVENTS output and renamed media persistence; nested assets remain | partial | [UnitRuleEditorPanel.cs](../../src/OpenCiv2.App/UnitRuleEditorPanel.cs); [DesktopUnitRuleEditorChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopUnitRuleEditorChecks.cs) |
| unit-rule-editor-host | S04 exclusive unit drafts, ordered event/rule publication, native media reconciliation, save retention and replay v24; desktop controls covered separately | partial | [UnitRuleEditorHost.cs](../../src/OpenCiv2.Session/UnitRuleEditorHost.cs); [UnitRuleHostCases.cs](../../tests/OpenCiv2.FoundationCases/UnitRuleHostCases.cs) |
| unit-rule-metadata | S04 live flag metadata, fresh lifetimes, native process/definition carriers, F06 continuation/autosaves and existing replay; unit-edit host covered separately; UI covered separately; assets remain | partial | [RuleCompatibility.cs](../../src/OpenCiv2.Formats/RuleCompatibility.cs); [UnitRuleMetadataCases.cs](../../tests/OpenCiv2.FoundationCases/UnitRuleMetadataCases.cs) |
| unit-rule-editor | S04 unit drafts, abilities acceptance, ordered Apply and retained output failures; metadata persistence covered separately; host covered separately; desktop covered separately; assets remain | partial | [UnitRuleEditor.cs](../../src/OpenCiv2.Formats/Classic/UnitRuleEditor.cs); [UnitRuleEditorCases.cs](../../tests/OpenCiv2.FoundationCases/UnitRuleEditorCases.cs) |
| unit-rule-output | S04 ordered aliased event-name propagation, exact UNITS rows/reimport and prepared RULES/BAK output; drafts covered separately; host covered separately; desktop covered separately; assets remain | partial | [ScenarioEventUnitNames.cs](../../src/OpenCiv2.Core/ScenarioEventUnitNames.cs); [UnitRuleOutputCases.cs](../../tests/OpenCiv2.FoundationCases/UnitRuleOutputCases.cs) |
| desktop-improvement-rule-editor | S04 improvement/wonder controls, expiry distinctions, staged names/fields, session holds and native RULES/BAK outcomes; assets remain | partial | [ImprovementRuleEditorPanel.cs](../../src/OpenCiv2.App/ImprovementRuleEditorPanel.cs); [DesktopImprovementRuleEditorChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopImprovementRuleEditorChecks.cs) |
| improvement-rule-editor-host | S04 trusted session, mutual editor/gameplay/save holds, exact native/F06 continuation and replay v23; desktop covered separately; assets remain | partial | [ImprovementRuleEditorHost.cs](../../src/OpenCiv2.Session/ImprovementRuleEditorHost.cs); [ImprovementRuleHostCases.cs](../../tests/OpenCiv2.FoundationCases/ImprovementRuleHostCases.cs) |
| improvement-rule-editor | S04 §§2,4,8 improvement/wonder drafts, preserved first-wonder expiry, IMPROVE/ENDWONDER output and ordered replacement; host/desktop covered separately; assets remain | partial | [ImprovementRuleEditor.cs](../../src/OpenCiv2.Core/ImprovementRuleEditor.cs); [ImprovementRuleEditorCases.cs](../../tests/OpenCiv2.FoundationCases/ImprovementRuleEditorCases.cs) |
| desktop-advance-rule-editor | S04 technology controls, staged names/fields, live usage, correction/cycle repair and native RULES/BAK outcomes | partial | [AdvanceRuleEditorPanel.cs](../../src/OpenCiv2.App/AdvanceRuleEditorPanel.cs); [DesktopAdvanceRuleEditorChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopAdvanceRuleEditorChecks.cs) |
| advance-rule-editor-host | S04 trusted session, exact native restoration and isolated replay v22; desktop covered separately; asset editing remains | partial | [AdvanceRuleEditorHost.cs](../../src/OpenCiv2.Session/AdvanceRuleEditorHost.cs); [AdvanceRuleHostCases.cs](../../tests/OpenCiv2.FoundationCases/AdvanceRuleHostCases.cs) |
| advance-rule-editor | S04 §§2–3,8 technology-rule drafts/publication, live usage and CIVILIZE output/reimport; host/native/replay covered separately; desktop covered separately; asset editing remains | partial | [AdvanceRuleEditor.cs](../../src/OpenCiv2.Core/AdvanceRuleEditor.cs); [RuleWriter.cs](../../src/OpenCiv2.Formats/Classic/RuleWriter.cs); [AdvanceRuleEditorCases.cs](../../tests/OpenCiv2.FoundationCases/AdvanceRuleEditorCases.cs) |
| calendar | F04 calendar; V03 knowledge: CalendarYear over classic/custom profiles and scenario/launch adjustments | implemented | [Calendar.cs](../../src/OpenCiv2.Core/Calendar.cs); [CalendarCases.cs](../../tests/OpenCiv2.FoundationCases/CalendarCases.cs) |
| unit-stacks | U01 §§2–4,6; W01 spatial inputs: Stack traversal/repair, detach/attach/front/bottom/relocate and whole-stack ordering | implemented | [StackOperations.cs](../../src/OpenCiv2.Core/Units/StackOperations.cs); [Stacks.cs](../../src/OpenCiv2.Core/Units/Stacks.cs); [StackCases.cs](../../tests/OpenCiv2.FoundationCases/StackCases.cs) |
| unit-deletion | U01 §9 bounded basic deletion: UnitDeletion erase and supplied order/production/elimination effects | implemented | [Deletion.cs](../../src/OpenCiv2.Core/Units/Deletion.cs); [DeletionCases.cs](../../tests/OpenCiv2.FoundationCases/DeletionCases.cs) |
| unit-operation | U01 §§2–4,6,9; M1 command contract: Bounded local/remote primitive and whole-stack operation poll/cancel/result; command composition | implemented | [UnitOperation.cs](../../src/OpenCiv2.Session/UnitOperation.cs); [UnitOperationCases.cs](../../tests/OpenCiv2.FoundationCases/UnitOperationCases.cs) |
| stored-records | F06 explicit byte records: Fixed text and unit/city/tile/region/global record codecs, raw field inventory, stored/live compatibility metadata | implemented | [ClassicRecords.cs](../../src/OpenCiv2.Formats/ClassicRecords.cs); [ClassicText.cs](../../src/OpenCiv2.Formats/ClassicText.cs); [AuxStateCases.cs](../../tests/OpenCiv2.FoundationCases/AuxStateCases.cs); [BinaryPreferenceCases.cs](../../tests/OpenCiv2.FoundationCases/BinaryPreferenceCases.cs) |
| stored-save | F06 stored save/map streams: Classify/decode/encode admitted saves and raw maps; exact stream/header order and optional blocks | implemented | [ClassicFiles.cs](../../src/OpenCiv2.Formats/ClassicFiles.cs); [FixedCodecs.cs](../../src/OpenCiv2.Formats/FixedCodecs.cs); [SaveCases.cs](../../tests/OpenCiv2.FoundationCases/SaveCases.cs) |
| live-codecs | F06 stored/live adapters and output sections: Entity/global/leader/history/layout/scenario/multiplayer conversions; owned GameInput and live section writers | implemented | [GameInput.cs](../../src/OpenCiv2.Core/State/GameInput.cs); [ClassicLive.cs](../../src/OpenCiv2.Formats/ClassicLive.cs); [AuxStateCases.cs](../../tests/OpenCiv2.FoundationCases/AuxStateCases.cs); [CivilizationCases.cs](../../tests/OpenCiv2.FoundationCases/CivilizationCases.cs) |
| classic-text | F03 classic byte-text readers: Owned read windows, physical seek, token/number/section/indexed search and selected/home fallback | implemented | [TextReader.cs](../../src/OpenCiv2.Formats/Classic/TextReader.cs); [ClassicTextCases.cs](../../tests/OpenCiv2.FoundationCases/ClassicTextCases.cs) |
| classic-rules | F03 §§2–7: Classic rule section decoding to typed operands; semantic rule validation | implemented | [RuleLoader.cs](../../src/OpenCiv2.Formats/Classic/RuleLoader.cs); [RuleContent.cs](../../src/OpenCiv2.Formats/Content/RuleContent.cs); [ClassicRuleCases.cs](../../tests/OpenCiv2.FoundationCases/ClassicRuleCases.cs); [RuleCases.cs](../../tests/OpenCiv2.FoundationCases/RuleCases.cs) |
| labels | P04 §2; F02 logical text: Label catalog decode/load/install; popup defaults; language/cache initialization | implemented | [LabelCatalog.cs](../../src/OpenCiv2.Core/Rules/LabelCatalog.cs); [RuleState.cs](../../src/OpenCiv2.Core/Rules/RuleState.cs); [LabelCases.cs](../../tests/OpenCiv2.FoundationCases/LabelCases.cs) |
| content | Content data/gameplay format; F03 native operands: Strict JSON values/integers, trusted gameplay definitions, explicit source identities and descriptor admission | implemented | [GameplayValues.cs](../../src/OpenCiv2.Core/GameplayValues.cs); [ContentJson.cs](../../src/OpenCiv2.Formats/Content/ContentJson.cs); [ContentCases.cs](../../tests/OpenCiv2.FoundationCases/ContentCases.cs) |
| packs | Content pack contract: Ordered mount/parent/locale resolution, pinned content receipts and budgets | implemented | [ContentPack.cs](../../src/OpenCiv2.Formats/Content/ContentPack.cs); [PackCases.cs](../../tests/OpenCiv2.FoundationCases/PackCases.cs) |
| conversion | M1 content conversion; F03/C01 classic inputs: Classic rules/names/preferences to versioned native components and receipts | implemented | [ContentConversion.cs](../../src/OpenCiv2.Formats/Content/ContentConversion.cs); [RuleConversion.cs](../../src/OpenCiv2.Formats/Content/RuleConversion.cs); [ConversionCases.cs](../../tests/OpenCiv2.FoundationCases/ConversionCases.cs) |
| query | M1 inspection and command contracts: Owned stored record projections/selectors/validation/diff/JSON/TSV; own-unit/city live projection | implemented | [LiveProjection.cs](../../src/OpenCiv2.Query/LiveProjection.cs); [Output.cs](../../src/OpenCiv2.Query/Output.cs); [LiveQueryCases.cs](../../tests/OpenCiv2.FoundationCases/LiveQueryCases.cs); [QueryCases.cs](../../tests/OpenCiv2.FoundationCases/QueryCases.cs) |
| network-messages | N02 envelopes; N05 datagrams: Classic message encode/decode, fragment headers, datagram payloads | implemented | [Messages.cs](../../src/OpenCiv2.Network/Messages.cs); [NetworkCases.cs](../../tests/OpenCiv2.FoundationCases/NetworkCases.cs); [SectionCases.cs](../../tests/OpenCiv2.FoundationCases/SectionCases.cs) |
| network-stream | N05 stream framing and send queues: FrameReceiver and SendQueue admission/feed/poll/cancel/drain | implemented | [SendQueue.cs](../../src/OpenCiv2.Network/SendQueue.cs); [Stream.cs](../../src/OpenCiv2.Network/Stream.cs); [NetworkCases.cs](../../tests/OpenCiv2.FoundationCases/NetworkCases.cs) |
| network-compression | N02 bounded compression: Byte/word run codecs, full/byte image compression/expansion and receipt selection | implemented | [Compression.cs](../../src/OpenCiv2.Network/Compression.cs); [CompressionCases.cs](../../tests/OpenCiv2.FoundationCases/CompressionCases.cs); [SectionCases.cs](../../tests/OpenCiv2.FoundationCases/SectionCases.cs) |
| network-sections | N02 section images; F06 stored records: Classic section keys, scatter/gather and checksum byte images | implemented | [Sections.cs](../../src/OpenCiv2.Network/Sections.cs); [SectionCases.cs](../../tests/OpenCiv2.FoundationCases/SectionCases.cs) |
| session | M1 session and command contracts: Session/participant/controller leases, owned queries/updates, command registration/admission/continuation/interaction, peer routes and retirement | implemented | [CommandRuntime.cs](../../src/OpenCiv2.Session/CommandRuntime.cs); [Operations.cs](../../src/OpenCiv2.Session/Operations.cs); [CommandCases.cs](../../tests/OpenCiv2.FoundationCases/CommandCases.cs); [CommandPeerCases.cs](../../tests/OpenCiv2.FoundationCases/CommandPeerCases.cs) |
| fresh-world | X01 fresh isolation; F05 §§4–5: PrepareNewGame and bounded inner initialization | implemented | [FreshGame.cs](../../src/OpenCiv2.Session/FreshGame.cs); [NewGameInitialization.cs](../../src/OpenCiv2.Session/NewGameInitialization.cs); [FreshGameCases.cs](../../tests/OpenCiv2.FoundationCases/FreshGameCases.cs); [NewGameCases.cs](../../tests/OpenCiv2.FoundationCases/NewGameCases.cs) |
| restoration | F06 restoration and core load: GameInput validate/install, leader-name restoration/scenario marker prep, core load | implemented | [ClassicGameFiles.cs](../../src/OpenCiv2.Session/ClassicGameFiles.cs); [GameInstallation.cs](../../src/OpenCiv2.Session/GameInstallation.cs); [GameFileCases.cs](../../tests/OpenCiv2.FoundationCases/GameFileCases.cs); [GameInstallationCases.cs](../../tests/OpenCiv2.FoundationCases/GameInstallationCases.cs) |
| game-files | F06 core files: Guarded load/save over selected classic storage, scenario/raw modes and file scratch | implemented | [ClassicGameFiles.cs](../../src/OpenCiv2.Session/ClassicGameFiles.cs); [CalendarCases.cs](../../tests/OpenCiv2.FoundationCases/CalendarCases.cs); [GameFileCases.cs](../../tests/OpenCiv2.FoundationCases/GameFileCases.cs) |
| load-dialog | F06 accepted-file load; S01/S02; U01: Accepted input selection/admission, scenario alternatives/events/options/music/title, cleanup | implemented | [ClassicLoadDialog.cs](../../src/OpenCiv2.Session/ClassicLoadDialog.cs); [ClassicLoadedUnits.cs](../../src/OpenCiv2.Session/ClassicLoadedUnits.cs); [LoadDialogCases.cs](../../tests/OpenCiv2.FoundationCases/LoadDialogCases.cs) |
| save-menu | F06 file choice/save menu; M1 ownership: Semantic file types/extension/validation and async save choice/poll/cancel/dispose | implemented | [ClassicFileChoice.cs](../../src/OpenCiv2.Session/ClassicFileChoice.cs); [ClassicSaveMenu.cs](../../src/OpenCiv2.Session/ClassicSaveMenu.cs); [SaveMenuCases.cs](../../tests/OpenCiv2.FoundationCases/SaveMenuCases.cs) |
| rule-context | F03 selected/home rule loading: Owned selected/home input composition and parser/provider lifetime | implemented | [ClassicRuleContext.cs](../../src/OpenCiv2.Session/ClassicRuleContext.cs); [RuleContextCases.cs](../../tests/OpenCiv2.FoundationCases/RuleContextCases.cs) |
| world-setup | F05 §2; F04 acceleration-year labels: World-size choice/retry, random/custom parameters and acceleration label preparation | implemented | [SetupCalendar.cs](../../src/OpenCiv2.Session/SetupCalendar.cs); [WorldSetupOperations.cs](../../src/OpenCiv2.Session/WorldSetupOperations.cs); [WorldSetupCases.cs](../../tests/OpenCiv2.FoundationCases/WorldSetupCases.cs) |
| premade-world | F05 §2; F06 raw map; W01: Load/prepare selected premade world and parameter dispatch | implemented | [ClassicPremadeWorldSource.cs](../../src/OpenCiv2.Session/ClassicPremadeWorldSource.cs); [PremadeWorld.cs](../../src/OpenCiv2.Session/PremadeWorld.cs); [PremadeWorldCases.cs](../../tests/OpenCiv2.FoundationCases/PremadeWorldCases.cs) |
| player-setup | F05 §2: Player wizard with advanced rules, roster, names/title/portrait choices | implemented | [PlayerSetup.cs](../../src/OpenCiv2.Session/PlayerSetup.cs); [PlayerSetupCases.cs](../../tests/OpenCiv2.FoundationCases/PlayerSetupCases.cs) |
| world-entry | F05 §§2,4–5; X01 fresh boundary: Starting-advance list and composed fresh rules/setup/source/inner entry | implemented | [ClassicWorldEntry.cs](../../src/OpenCiv2.Session/ClassicWorldEntry.cs); [WorldEntry.cs](../../src/OpenCiv2.Session/WorldEntry.cs); [WorldEntryCases.cs](../../tests/OpenCiv2.FoundationCases/WorldEntryCases.cs) |
| checkpoints | F01 new PCG policy; M1 checkpoint profile: Logical random codec and bounded local session/continuation checkpoint capture/restore | implemented | [LocalCheckpoint.cs](../../src/OpenCiv2.Formats/LocalCheckpoint.cs); [LocalCheckpointCodec.cs](../../src/OpenCiv2.Formats/LocalCheckpointCodec.cs); [LocalCheckpointCodecCases.cs](../../tests/OpenCiv2.FoundationCases/LocalCheckpointCodecCases.cs); [RandomCheckpointCases.cs](../../tests/OpenCiv2.FoundationCases/RandomCheckpointCases.cs) |
| native-io | Native I/O/content and F03/F06 storage contracts: Read-only mounts/containment/hashes, classic file/text storage, new-output atomic publication and stdout | implemented | [ClassicStorage.cs](../../src/OpenCiv2.IO.Native/ClassicStorage.cs); [ContentDirectory.cs](../../src/OpenCiv2.IO.Native/ContentDirectory.cs); [NativeClassicTests.cs](../../tests/OpenCiv2.Base.Tests/NativeClassicTests.cs); [NativeFilesTests.cs](../../tests/OpenCiv2.Base.Tests/NativeFilesTests.cs) |
| sqlite | M1 inspection SQLite schema and publication: Optional native SQLite export over owned query values | implemented | [Program.cs](../../src/OpenCiv2.Cli.Sqlite/Program.cs); [NativeSqlite.cs](../../src/OpenCiv2.Export.Sqlite/NativeSqlite.cs); [ExportTests.cs](../../tests/OpenCiv2.Sqlite.Tests/ExportTests.cs); [sqlite_cli.py](../../tests/sqlite_cli.py) |
| cli | M1 inspection/content/conversion CLI contracts: inspect/validate/diff; content validate/resolve/validate-rules/validate-names/validate-preferences/convert-rules/convert-names/convert-preferences; optional export | implemented | [ContentCli.cs](../../src/OpenCiv2.Cli/ContentCli.cs); [ContentConvert.cs](../../src/OpenCiv2.Cli/ContentConvert.cs); [content_cli.py](../../tests/content_cli.py); [content_pack_cli.py](../../tests/content_pack_cli.py) |
| helpers | F03/F06/N02/N05; helper-coverage.md: Five actual helper executables: stored save/map/wire/preferences and live load-edit-save | implemented | [Program.cs](../../tests/OpenCiv2.LiveSave/Program.cs); [Program.cs](../../tests/OpenCiv2.MapRoundTrip/Program.cs); [inspection_cli.py](../../tests/inspection_cli.py); [live_save_cli.py](../../tests/live_save_cli.py) |
| conformance | X02; M1 closeout 15 operations/57 fixtures: Source-identified native/browser adapter, controlled choices and operation observations | implemented | [Adapter.cs](../../tests/OpenCiv2.Conformance/Adapter.cs); [FreshGame.cs](../../tests/OpenCiv2.Conformance/FreshGame.cs); [compare_conformance.py](../../tools/dotnet/compare_conformance.py); [run_conformance.py](../../tools/dotnet/run_conformance.py) |
| test-support | Authored test providers, not production API: Fake files, callbacks, clocks and owned channel/service fixtures | implemented | [GameFileCases.cs](../../tests/OpenCiv2.FoundationCases/GameFileCases.cs); [LoadDialogCases.cs](../../tests/OpenCiv2.FoundationCases/LoadDialogCases.cs); [GameFileCases.cs](../../tests/OpenCiv2.FoundationCases/GameFileCases.cs); [LoadDialogCases.cs](../../tests/OpenCiv2.FoundationCases/LoadDialogCases.cs) |
| m2-shell | P01–P05, W01/W03 and F03. Observer map, pinned atlas and fonts, batched map and local stack interaction | partial | [MapProjection.cs](../../src/OpenCiv2.Query/MapProjection.cs), [MapPainter.cs](../../src/OpenCiv2.MapRendering/MapPainter.cs), [GraphicsCases.cs](../../tests/OpenCiv2.FoundationCases/GraphicsCases.cs), [MapObservationCases.cs](../../tests/OpenCiv2.FoundationCases/MapObservationCases.cs), [MapProbe](../../tests/OpenCiv2.MapProbe/Program.cs) |
| python-validation | Repository validation tools and CLI contracts: Independent Python CLI drivers, conformance/schema/gameplay validation, legacy build/source checks | implemented | [check_graph.py](../../tools/dotnet/check_graph.py); [write_identity.py](../../tools/dotnet/write_identity.py); [test_conformance_runner.py](../../tests/test_conformance_runner.py); [test_conformance_script.py](../../tests/test_conformance_script.py) |
| application-clients | Scoped Session commands and application contract: LocalUnitCommands.StackBottom; SessionPanel; CommandText | implemented | [CommandText.cs](../../src/OpenCiv2.Console/CommandText.cs); [LocalUnitCommands.cs](../../src/OpenCiv2.Session/LocalUnitCommands.cs); [ClientModelCases.cs](../../tests/OpenCiv2.FoundationCases/ClientModelCases.cs); [LocalUnitCommandCases.cs](../../tests/OpenCiv2.FoundationCases/LocalUnitCommandCases.cs) |
| m3-linux-local-play | First F04/F06, U/W and C/V joins through the Alder Valley session, console, desktop, loaded CLI and SQLite | partial | [Linux profile and evidence](../validation/m3-linux-playable.md), [LocalGame.cs](../../src/OpenCiv2.Session/LocalGame.cs), [LocalPlayCases.cs](../../tests/OpenCiv2.FoundationCases/LocalPlayCases.cs), [Native input driver](../../tools/dotnet/run_local_play_native.py) |
| starting-sites | F05 §§7–8; V01 §2; U01/C01 nearest queries: incremental search, late hints, captured start scores and generated-world join | partial | [StartingSites.cs](../../src/OpenCiv2.Core/StartingSites.cs), [StartingPositionOperation.cs](../../src/OpenCiv2.Session/StartingPositionOperation.cs), [StartingSiteCases.cs](../../tests/OpenCiv2.FoundationCases/StartingSiteCases.cs) |
| research-policy | V03 recommendation/starting grants, A08 §2 advance valuation and C08 building/wonder queries | partial | [Research.cs](../../src/OpenCiv2.Core/Research.cs), [AdvanceValuation.cs](../../src/OpenCiv2.Core/Ai/AdvanceValuation.cs), [ResearchPolicyCases.cs](../../tests/OpenCiv2.FoundationCases/ResearchPolicyCases.cs) |
| movement-selection | U02 allowance/HP/exhaustion and U04 predicates/three-pass selection, integrated with local gameplay | partial | [UnitMovement.cs](../../src/OpenCiv2.Core/Units/UnitMovement.cs), [UnitActivation.cs](../../src/OpenCiv2.Core/Units/UnitActivation.cs), [UnitMovementCases.cs](../../tests/OpenCiv2.FoundationCases/UnitMovementCases.cs) |
| unit-creation-revelation | U01 creation and stack publication, C01 exact lookup, W03 local knowledge/surroundings and U04 contact orders | partial | [UnitCreation.cs](../../src/OpenCiv2.Core/Units/UnitCreation.cs), [UnitRevelation.cs](../../src/OpenCiv2.Core/Units/UnitRevelation.cs), [RevelationCases.cs](../../tests/OpenCiv2.FoundationCases/RevelationCases.cs), [UnitCreationCases.cs](../../tests/OpenCiv2.FoundationCases/UnitCreationCases.cs) |
| civilization-starting-setup | V01 local reset/leader/admission/placement, C06 unit eligibility and actual F05 initialization/compensation | partial | [CivilizationCreation.cs](../../src/OpenCiv2.Core/CivilizationCreation.cs), [GeneratedGameInitialization.cs](../../src/OpenCiv2.Session/GeneratedGameInitialization.cs), [CivilizationCreationCases.cs](../../tests/OpenCiv2.FoundationCases/CivilizationCreationCases.cs), [GeneratedInitializationCases.cs](../../tests/OpenCiv2.FoundationCases/GeneratedInitializationCases.cs) |
| city-creation-commodities | C01 local creation/radius/spatial queries and C07 survey, score, ranking and suppression; retained first-AI-defender contact through founding | partial | [CityCreation.cs](../../src/OpenCiv2.Core/City/CityCreation.cs), [Commodities.cs](../../src/OpenCiv2.Core/City/Commodities.cs), [CityCreationCases.cs](../../tests/OpenCiv2.FoundationCases/CityCreationCases.cs), [CityCreationContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/CityCreationContinuationCases.cs), [CommodityCases.cs](../../tests/OpenCiv2.FoundationCases/CommodityCases.cs) |
| accelerated-starts | F05 packages/development/roads, turn-zero V03 grants, retained U03 uniform flood and complete generated WorldEntry joins with fixed classic identities | partial | [AcceleratedStarts.cs](../../src/OpenCiv2.Core/AcceleratedStarts.cs), [GeneratedGameAcceleration.cs](../../src/OpenCiv2.Session/GeneratedGameAcceleration.cs), [AccelerationCases.cs](../../tests/OpenCiv2.FoundationCases/AccelerationCases.cs) |
| city-workers | C02 availability/yields/allocation/specialists with real W04/W05 children and the local desktop worker caller | partial | [CityWorking.Tiles.cs](../../src/OpenCiv2.Core/City/CityWorking.Tiles.cs), [CityWorking.Assignment.cs](../../src/OpenCiv2.Core/City/CityWorking.Assignment.cs), [CityWorkingCases.cs](../../tests/OpenCiv2.FoundationCases/CityWorkingCases.cs) |
| city-recalculation | C03 full local parent, C04 stages, C05 support, U03 road/rail and W05 intensity; generated-city and desktop caller integration | partial | [CityEconomy.cs](../../src/OpenCiv2.Core/City/CityEconomy.cs), [CityHappiness.cs](../../src/OpenCiv2.Core/City/CityHappiness.cs), [CitySupport.cs](../../src/OpenCiv2.Core/City/CitySupport.cs), [CityDistributionCases.cs](../../tests/OpenCiv2.FoundationCases/CityDistributionCases.cs) |
| unit-cargo-loss | U01 ships-first, cargo grouping/lifting and actual stack/cargo-aware deletion | partial | [UnitCargo.cs](../../src/OpenCiv2.Core/Units/UnitCargo.cs), [UnitLoss.cs](../../src/OpenCiv2.Core/Units/UnitLoss.cs), [CargoCases.cs](../../tests/OpenCiv2.FoundationCases/CargoCases.cs) |
| city-route-mutation | C07 directional route mutations and replacement with actual U03/commodity children | partial | [TradeRoutes.cs](../../src/OpenCiv2.Core/City/TradeRoutes.cs), [TradeRouteCases.cs](../../tests/OpenCiv2.FoundationCases/TradeRouteCases.cs) |
| city-unit-retirement | C05 shortage/affordable retirement, retained U01/V01 loss, private decisions and desktop turn caller | partial | [CityRetirement.cs](../../src/OpenCiv2.Core/City/CityRetirement.cs), [CityRetirementCases.cs](../../tests/OpenCiv2.FoundationCases/CityRetirementCases.cs), [CityRetirementContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/CityRetirementContinuationCases.cs), [LocalPlayCases.cs](../../tests/OpenCiv2.FoundationCases/LocalPlayCases.cs) |
| city-removal | C01 local city deletion, supported units, routes/wonders and spatial repair | partial | [CityRemoval.cs](../../src/OpenCiv2.Core/City/CityRemoval.cs), [CityRemovalCases.cs](../../tests/OpenCiv2.FoundationCases/CityRemovalCases.cs) |
| city-food-turn | C05 starvation, growth/refill and accumulation with retained C01/U01/V01 loss and private choices; bounded desktop caller, required C06 callback | partial | [CityFood.cs](../../src/OpenCiv2.Core/City/CityFood.cs), [CityFoodCases.cs](../../tests/OpenCiv2.FoundationCases/CityFoodCases.cs), [CityFoodContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/CityFoodContinuationCases.cs), [LocalPlayCases.cs](../../tests/OpenCiv2.FoundationCases/LocalPlayCases.cs) |
| civilization-elimination | Local V01 last-city check with real U01/V06/V07/recreation and C05 integration; resumable nested deletion/spy incidents and victim routing; general gameplay callers/outcomes pending, actual catch-up covered separately | partial | [CivilizationElimination.cs](../../src/OpenCiv2.Core/CivilizationElimination.cs), [SpyEscape.cs](../../src/OpenCiv2.Core/Units/SpyEscape.cs), [EliminationCases.cs](../../tests/OpenCiv2.FoundationCases/EliminationCases.cs) |
| government-city-mood | Local V02 queries/transitions and C04 disorder/tax/celebration with actual C03/C05 children and desktop mood phase; selector/rates, C06 AI policy and full turns pending | partial | [GovernmentChanges.cs](../../src/OpenCiv2.Core/GovernmentChanges.cs), [CityMoodTurn.cs](../../src/OpenCiv2.Core/City/CityMoodTurn.cs), [GovernmentMoodCases.cs](../../tests/OpenCiv2.FoundationCases/GovernmentMoodCases.cs) |
| city-unit-production | C06 unit completion with retained abandonment/U01/C01/V01 decisions and actual AI purchase tail; desktop caller and retained C07 cargo; general turns pending | partial | [CityUnitProduction.cs](../../src/OpenCiv2.Core/City/CityUnitProduction.cs), [CityUnitProductionCases.cs](../../tests/OpenCiv2.FoundationCases/CityUnitProductionCases.cs), [UnitProductionContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/UnitProductionContinuationCases.cs), [LocalPlayCases.cs](../../tests/OpenCiv2.FoundationCases/LocalPlayCases.cs) |
| cargo-selection | C07 AI/human cargo, private commodity reports and retained C06 parent/session; general native cargo admission pending | partial | [CargoSelection.cs](../../src/OpenCiv2.Core/City/CargoSelection.cs), [CommodityReport.cs](../../src/OpenCiv2.Core/City/CommodityReport.cs), [CargoSelectionCases.cs](../../tests/OpenCiv2.FoundationCases/CargoSelectionCases.cs) |
| commodity-search | C07 Trade gate, private reports and non-mutating desktop advisor search/reload; general generated-game admission pending | partial | [CommoditySearch.cs](../../src/OpenCiv2.Core/City/CommoditySearch.cs), [CommoditySearchOperation.cs](../../src/OpenCiv2.Session/CommoditySearchOperation.cs), [CommoditySearchCases.cs](../../tests/OpenCiv2.FoundationCases/CommoditySearchCases.cs) |
| ai-production-purchase | C06 AI spending, F04 retained human wonder extrema and V07 capacity/race/arrival predicates; A02 choice and full ship/turn operations pending | partial | [AiProductionPurchase.cs](../../src/OpenCiv2.Core/City/AiProductionPurchase.cs), [HumanWonderRanges.cs](../../src/OpenCiv2.Core/HumanWonderRanges.cs), [SpaceshipQueries.cs](../../src/OpenCiv2.Core/SpaceshipQueries.cs), [ProductionPurchaseCases.cs](../../tests/OpenCiv2.FoundationCases/ProductionPurchaseCases.cs) |
| spaceship-construction | V07 capacities/performance/group choice, retained assembly/private C06 decisions and local launch with actual calendar/V04; general production admission pending | partial | [SpaceshipPerformance.cs](../../src/OpenCiv2.Core/SpaceshipPerformance.cs), [SpaceshipConstruction.cs](../../src/OpenCiv2.Core/SpaceshipConstruction.cs), [DiplomaticRelations.cs](../../src/OpenCiv2.Core/DiplomaticRelations.cs), [SpaceshipConstructionCases.cs](../../tests/OpenCiv2.FoundationCases/SpaceshipConstructionCases.cs) |
| building-effects-reputation | C08 maintenance/Eiffel/Leonardo, V04 attitude/global reputation and local W03 Apollo; desktop maintenance/decay joined; complete acquisition/research/turn callers pending | partial | [BuildingMaintenance.cs](../../src/OpenCiv2.Core/City/BuildingMaintenance.cs), [WonderEffects.cs](../../src/OpenCiv2.Core/City/WonderEffects.cs), [DiplomaticAttitudes.cs](../../src/OpenCiv2.Core/DiplomaticAttitudes.cs), [ApolloRevelation.cs](../../src/OpenCiv2.Core/Units/ApolloRevelation.cs), [BuildingEffectsCases.cs](../../tests/OpenCiv2.FoundationCases/BuildingEffectsCases.cs) |
| production-orders | C06 snapshots/penalties/forecasts, setter/counters, AI wonder-change continuation and reset; desktop command joined; A02 policy and full research/production callers pending | partial | [ProductionOrders.cs](../../src/OpenCiv2.Core/City/ProductionOrders.cs), [ProductionOrdersCases.cs](../../tests/OpenCiv2.FoundationCases/ProductionOrdersCases.cs), [LocalPlayCases.cs](../../tests/OpenCiv2.FoundationCases/LocalPlayCases.cs) |
| research-grants | V03 full cost/options/local grants with actual C08/V02 children; retained government/emissary choices, recursive Library grants, private session routing and retained desktop research composition; full generated-game presentation pending | partial | [Research.cs](../../src/OpenCiv2.Core/Research.cs), [ResearchGrants.cs](../../src/OpenCiv2.Core/ResearchGrants.cs), [SinglePlayerResearch.cs](../../src/OpenCiv2.Session/SinglePlayerResearch.cs), [ResearchGovernmentPrompts.cs](../../src/OpenCiv2.Core/ResearchGovernmentPrompts.cs), [ResearchGrantCases.cs](../../tests/OpenCiv2.FoundationCases/ResearchGrantCases.cs), [ResearchGrantContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/ResearchGrantContinuationCases.cs) |
| research-editor-host | S03 trusted revision-bound forced research choice, private human/AI decisions, terminal native owners and replay v11; pending native and desktop coverage is separate | partial | [WorldEditorHost.Research.cs](../../src/OpenCiv2.Session/WorldEditorHost.Research.cs), [ResearchEditorHostCases.cs](../../tests/OpenCiv2.FoundationCases/ResearchEditorHostCases.cs) |
| government-selection-checkpoint | V02 retained restricted/all selectors, actual rate/hold children and independent world/process/RNG restoration | partial | [GovernmentSelectionOperation.State.cs](../../src/OpenCiv2.Session/GovernmentSelectionOperation.State.cs), [GovernmentSelectionCheckpointCases.cs](../../tests/OpenCiv2.FoundationCases/GovernmentSelectionCheckpointCases.cs) |
| government-editor-desktop | S03 civilization-scope government action, actual private rate dialogs, terminal feedback and ordinary/scenario native attachment | partial | [CivilizationEditorPanel.cs](../../src/OpenCiv2.App/CivilizationEditorPanel.cs), [DesktopEditorGovernmentChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopEditorGovernmentChecks.cs) |
| government-editor-native | S03 pending government/rate choices, shared holds, OC2ONE06/OC2OWN09 and replay from pending decisions; desktop controls have separate coverage | partial | [NativeScenarioOwnerStateCodec.Government.cs](../../src/OpenCiv2.Session/NativeScenarioOwnerStateCodec.Government.cs), [GovernmentEditorNativeCases.cs](../../tests/OpenCiv2.FoundationCases/GovernmentEditorNativeCases.cs) |
| government-editor-host | S03 trusted force-government command, actual setter/rate effects, terminal native owners and replay v13; pending owners and desktop controls have separate coverage | partial | [WorldEditorHost.Government.cs](../../src/OpenCiv2.Session/WorldEditorHost.Government.cs), [GovernmentEditorHostCases.cs](../../tests/OpenCiv2.FoundationCases/GovernmentEditorHostCases.cs) |
| research-completion-desktop | S03 normal completion controls, private initial/next/Help/grant/government dialogs, native attachment and refreshed editor results | partial | [TechnologyEditorPanel.cs](../../src/OpenCiv2.App/TechnologyEditorPanel.cs), [DesktopEditorCompletionChecks.cs](../../tests/OpenCiv2.MapProbe/DesktopEditorCompletionChecks.cs) |
| research-completion-native | S03 normal completion through OC2ONE05/OC2OWN08 pending owner saves and replay, with actual private children; desktop coverage is separate | partial | [NativeScenarioOwnerStateCodec.ResearchCompletion.cs](../../src/OpenCiv2.Session/NativeScenarioOwnerStateCodec.ResearchCompletion.cs), [ResearchCompletionNativeCases.cs](../../tests/OpenCiv2.FoundationCases/ResearchCompletionNativeCases.cs) |
| research-completion-host | S03 trusted normal completion, actual owner V03/C06 graph, terminal native owners and replay v12; desktop coverage is separate | partial | [WorldEditorHost.ResearchCompletion.cs](../../src/OpenCiv2.Session/WorldEditorHost.ResearchCompletion.cs), [ResearchCompletionHostCases.cs](../../tests/OpenCiv2.FoundationCases/ResearchCompletionHostCases.cs) |
| research-completion-session | S03 normal V03 completion with retained private selection/grant/government pages; desktop coverage is separate | partial | [ResearchCompletionOperation.cs](../../src/OpenCiv2.Session/ResearchCompletionOperation.cs), [ResearchCompletionSessionCases.cs](../../tests/OpenCiv2.FoundationCases/ResearchCompletionSessionCases.cs) |
| research-selection-checkpoint | V03 retained recommendation/choice/goal state and S03 forced private selection adapter; production editor/native/replay/desktop joins pending | partial | [ResearchSelection.State.cs](../../src/OpenCiv2.Core/ResearchSelection.State.cs), [ResearchSelectionOperation.cs](../../src/OpenCiv2.Session/ResearchSelectionOperation.cs), [ResearchSelectionCheckpointCases.cs](../../tests/OpenCiv2.FoundationCases/ResearchSelectionCheckpointCases.cs) |
| research-flow | V03 resumable choice/completion/accumulation, advice and informational goals; actual production/government children and desktop upkeep boundary; general callers/presentation pending | partial | [ResearchSelection.cs](../../src/OpenCiv2.Core/ResearchSelection.cs), [ResearchFlow.cs](../../src/OpenCiv2.Core/ResearchFlow.cs), [ResearchFlowCases.cs](../../tests/OpenCiv2.FoundationCases/ResearchFlowCases.cs) |
| single-player-diplomacy-composition | V04/V05/A08/V03/S02 shared retained diplomacy graph, private exchange and scenario creation/contact cycle; native movement caller pending | partial | [SinglePlayerDiplomacy.cs](../../src/OpenCiv2.Session/SinglePlayerDiplomacy.cs), [SinglePlayerDiplomacyCases.cs](../../tests/OpenCiv2.FoundationCases/SinglePlayerDiplomacyCases.cs) |
| city-production | C06 local unit/nonunit parent with real C08/V03/V07/W03 children and desktop Temple/Library build/load; scenario eligibility binding, A02 and generated callers pending | partial | [CityProduction.cs](../../src/OpenCiv2.Core/City/CityProduction.cs), [CityProductionCases.cs](../../tests/OpenCiv2.FoundationCases/CityProductionCases.cs), [LocalPlayCases.cs](../../tests/OpenCiv2.FoundationCases/LocalPlayCases.cs) |
| player-production | C06 local player buying/selling/ordinary changes with real calculation, retained penalties and desktop callers; full dialogs and network deferral pending | partial | [PlayerProduction.cs](../../src/OpenCiv2.Core/City/PlayerProduction.cs), [PlayerProductionCases.cs](../../tests/OpenCiv2.FoundationCases/PlayerProductionCases.cs), [LocalPlayCases.cs](../../tests/OpenCiv2.FoundationCases/LocalPlayCases.cs) |
| building-eligibility | C06 facility/wonder eligibility and ordered stock/turn choices; explicit scenario restriction inputs, original-file binding and full dialog callers pending | partial | [BuildingAvailability.cs](../../src/OpenCiv2.Core/City/BuildingAvailability.cs), [BuildingAvailabilityCases.cs](../../tests/OpenCiv2.FoundationCases/BuildingAvailabilityCases.cs) |
| ai-city-production | Ordered A02 scoring and mutating surveys, actual A03 recommendation/U05 AI airlift/U02 control, desktop automatic production; outer movement/general turns and UI pending | partial | [CityProductionChoice.cs](../../src/OpenCiv2.Core/Ai/CityProductionChoice.cs), [AiProductionCases.cs](../../tests/OpenCiv2.FoundationCases/AiProductionCases.cs), [LocalPlayCases.cs](../../tests/OpenCiv2.FoundationCases/LocalPlayCases.cs) |
| ai-civilization-assessment | A01 census/strategy, power and goals with real A02/A08/V01 children; desktop power/assessment; outer movement, full F04 and remaining tactics pending | partial | [CivilizationAssessment.cs](../../src/OpenCiv2.Core/Ai/CivilizationAssessment.cs), [AssessmentCases.cs](../../tests/OpenCiv2.FoundationCases/AssessmentCases.cs) |
| terrain-work-orders | W04 work commands/execution, U01/U04 fortification, desktop queued jobs and save/resume; pillage, general workers and remaining order execution pending | partial | [TerrainWorkOrders.cs](../../src/OpenCiv2.Core/Units/TerrainWorkOrders.cs), [TerrainWorkCases.cs](../../tests/OpenCiv2.FoundationCases/TerrainWorkCases.cs) |
| city-terrain-goals | A03 city terrain goals and road planning, desktop city calculation and government score pass | partial | [CityTerrainGoals.cs](../../src/OpenCiv2.Core/Ai/CityTerrainGoals.cs), [CityTerrainGoalCases.cs](../../tests/OpenCiv2.FoundationCases/CityTerrainGoalCases.cs) |
| local-production-automation-events | Own-city completion feed for automation bindings and ordinary production choice equivalence | partial | [CityProductionEventCases.cs](../../tests/OpenCiv2.FoundationCases/CityProductionEventCases.cs) |
| local-automation-input-replay | Versioned local input journal, rejection checks and script-free desktop replay | partial | [LocalReplayCases.cs](../../tests/OpenCiv2.FoundationCases/LocalReplayCases.cs) |
| desktop-turn-outcomes | F04 arrival and desktop turn gates; V08 scheduled retirement, pending outcomes and continuation; semantic ending pages | partial | [OutcomeOperations.cs](../../src/OpenCiv2.Session/OutcomeOperations.cs), [OutcomeCases.cs](../../tests/OpenCiv2.FoundationCases/OutcomeCases.cs) |
| diplomatic-war-and-borders | V04 senate/attack permission, expulsion, declarations, alliance obligations and mutating border counts with actual C01/U01 children | partial | [DiplomaticWar.cs](../../src/OpenCiv2.Core/DiplomaticWar.cs), [BorderIntrusions.cs](../../src/OpenCiv2.Core/BorderIntrusions.cs), [DiplomaticWarCases.cs](../../tests/OpenCiv2.FoundationCases/DiplomaticWarCases.cs), [AttackConfirmation.cs](../../src/OpenCiv2.Core/AttackConfirmation.cs), [AttackConfirmationCases.cs](../../tests/OpenCiv2.FoundationCases/AttackConfirmationCases.cs) |
| diplomatic-stance-and-alliance-policy | A08 ordered stance and willingness, V05 patience, real race/wonder/spatial/government children | partial | [DiplomaticStance.cs](../../src/OpenCiv2.Core/Ai/DiplomaticStance.cs), [DiplomaticStanceCases.cs](../../tests/OpenCiv2.FoundationCases/DiplomaticStanceCases.cs) |
| espionage-incidents | V06 local incident and resumable actual escape/loss, human pretext, war/stance/government children and senate consequences; mission callers pending | partial | [EspionageIncidents.cs](../../src/OpenCiv2.Core/EspionageIncidents.cs), [SpyEscapeOperation.cs](../../src/OpenCiv2.Session/SpyEscapeOperation.cs), [EspionageIncidentCases.cs](../../tests/OpenCiv2.FoundationCases/EspionageIncidentCases.cs) |
| civilization-restart-research | V01 catch-up and elimination restart with actual V03 grants, nested Library/Leonardo/V02 effects and retained failure prefixes | partial | [CivilizationCreation.cs](../../src/OpenCiv2.Core/CivilizationCreation.cs), [RestartResearchCases.cs](../../tests/OpenCiv2.FoundationCases/RestartResearchCases.cs) |
| unit-espionage | V06 unit bribery/sabotage with actual transfer, HP, resumable escape and nested elimination; movement/desktop callers pending | partial | [UnitEspionage.cs](../../src/OpenCiv2.Core/UnitEspionage.cs), [UnitEspionageOperation.cs](../../src/OpenCiv2.Session/UnitEspionageOperation.cs), [UnitEspionageCases.cs](../../tests/OpenCiv2.FoundationCases/UnitEspionageCases.cs) |
| city-espionage-damage | V06 city sabotage/poison, real building/memory effects and resumable capture/escape; controller/movement/desktop callers pending | partial | [CityEspionageDamage.cs](../../src/OpenCiv2.Core/CityEspionageDamage.cs), [CityEspionageDamageCases.cs](../../tests/OpenCiv2.FoundationCases/CityEspionageDamageCases.cs) |
| captured-technology | V03 captured choices and retained grants, actual A08 valuation/goal help/C06 reset; capture/theft decisions joined; general diplomacy/desktop callers pending | partial | [CapturedTechnology.cs](../../src/OpenCiv2.Core/CapturedTechnology.cs), [TechnologyTheftCases.cs](../../tests/OpenCiv2.FoundationCases/TechnologyTheftCases.cs) |
| city-technology-theft | V06 ordinary/targeted theft, actual race/detection/retained grants/capture/escape and private decisions; desktop composition pending | partial | [CityTechnologyTheft.cs](../../src/OpenCiv2.Core/CityTechnologyTheft.cs), [CityTechnologyTheftOperation.cs](../../src/OpenCiv2.Session/CityTechnologyTheftOperation.cs) |
| city-espionage-visits | V06 embassy/investigation with actual deletion, cargo loss and escape; required P07/P06 presentation boundary | partial | [CityEspionageVisits.cs](../../src/OpenCiv2.Core/CityEspionageVisits.cs), [CityEspionageVisitCases.cs](../../tests/OpenCiv2.FoundationCases/CityEspionageVisitCases.cs) |
| nuclear-effects | U07 local attack/blast, actual nested stack loss and W05 pollution placement; general delivery/meltdown/desktop callers pending | partial | [NuclearEffects.cs](../../src/OpenCiv2.Core/NuclearEffects.cs), [PollutionPlacement.cs](../../src/OpenCiv2.Core/PollutionPlacement.cs), [NuclearCases.cs](../../tests/OpenCiv2.FoundationCases/NuclearCases.cs) |
| planted-nuclear-device | V06 device mission with real capture, U07 blast and identification; city admission/desktop callers pending | partial | [PlantedNuclearDevice.cs](../../src/OpenCiv2.Core/PlantedNuclearDevice.cs), [PlantedDeviceCases.cs](../../tests/OpenCiv2.FoundationCases/PlantedDeviceCases.cs) |
| civil-war | V01 actual creation/partition/units/capitals, C01 transfer and C09 shared queries; scenario action and movement/desktop callers pending | partial | [CivilWar.cs](../../src/OpenCiv2.Core/CivilWar.cs), [CityTransfer.cs](../../src/OpenCiv2.Core/City/CityTransfer.cs), [CivilWarCases.cs](../../tests/OpenCiv2.FoundationCases/CivilWarCases.cs) |
| capture-loss | C09 population/support loss with resumable C01 deletion and actual nested V01 incidents; movement/mission parent dispatch pending | partial | [CapturePopulationLoss.cs](../../src/OpenCiv2.Core/City/CapturePopulationLoss.cs), [CityRemoval.cs](../../src/OpenCiv2.Core/City/CityRemoval.cs), [CaptureLossCases.cs](../../tests/OpenCiv2.FoundationCases/CaptureLossCases.cs) |
| capture-continuation | C09 production repair and retained partisan creation through actual U01/W03/V04/S02 contact; private capture join; full desktop movement pending | partial | [CaptureProduction.cs](../../src/OpenCiv2.Core/City/CaptureProduction.cs), [CapturePartisans.cs](../../src/OpenCiv2.Core/City/CapturePartisans.cs), [CaptureContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/CaptureContinuationCases.cs), [PartisanContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/PartisanContinuationCases.cs) |
| city-capture | C09 ordered capture/incitement with actual gameplay children; required CityTaken/P06 dispatch and movement/mission admission remain open | partial | [CityCapture.cs](../../src/OpenCiv2.Core/City/CityCapture.cs), [CityCaptureOperation.cs](../../src/OpenCiv2.Session/CityCaptureOperation.cs), [CityCaptureCases.cs](../../tests/OpenCiv2.FoundationCases/CityCaptureCases.cs) |
| city-incitement | V06 revolt pricing/payment with real text reading, escape, incidents and C09 transfer; desktop movement/content dispatch pending | partial | [CityIncitement.cs](../../src/OpenCiv2.Core/CityIncitement.cs), [RevoltOptions.cs](../../src/OpenCiv2.Formats/Classic/RevoltOptions.cs), [IncitementCases.cs](../../tests/OpenCiv2.FoundationCases/IncitementCases.cs) |
| city-mission-dispatch | V06 local menu/fallback controller, actual mission services, classic option text and session routing; movement/desktop integration pending | partial | [CityMissions.cs](../../src/OpenCiv2.Core/CityMissions.cs), [CityMissionCases.cs](../../tests/OpenCiv2.FoundationCases/CityMissionCases.cs) |
| movement-charge | U02 city-aware control, actual cost/lottery and AI charge gates used by the desktop land-step command; full movement dispatcher pending | partial | [MovementCharge.cs](../../src/OpenCiv2.Core/Units/MovementCharge.cs), [MovementChargeCases.cs](../../tests/OpenCiv2.FoundationCases/MovementChargeCases.cs) |
| transport-and-special-finish | U05 local transport/wakeup, aircraft/coast loss, player airlift and paradrop with actual capture/revelation/placement/cargo, retained private contact and resumable lifecycle children; directional/desktop integration pending | partial | [TransportMovement.cs](../../src/OpenCiv2.Core/Units/TransportMovement.cs), [SpecialMovementFinish.cs](../../src/OpenCiv2.Core/Units/SpecialMovementFinish.cs), [TransportMovementCases.cs](../../tests/OpenCiv2.FoundationCases/TransportMovementCases.cs), [SpecialMovementCases.cs](../../tests/OpenCiv2.FoundationCases/SpecialMovementCases.cs), [PlayerAirlift.cs](../../src/OpenCiv2.Core/Units/PlayerAirlift.cs), [PlayerAirliftCases.cs](../../tests/OpenCiv2.FoundationCases/PlayerAirliftCases.cs), [Paradrop.cs](../../src/OpenCiv2.Core/Units/Paradrop.cs), [ParadropCases.cs](../../tests/OpenCiv2.FoundationCases/ParadropCases.cs), [ParadropContactCases.cs](../../tests/OpenCiv2.FoundationCases/ParadropContactCases.cs) |
| combat-preparation | U06 strengths, defender selection, preparation/preview, charge/diplomacy entry, viewer/opening presentation, bounded damage rounds, promotion, casualty history/lifecycle, post-round city consequences and nuclear/survivor continuations, final effects and the local execution parent with actual stacks, movement, buildings and AI goals; U02/desktop joins pending | partial | [CombatPreparation.cs](../../src/OpenCiv2.Core/Units/CombatPreparation.cs), [CombatPreparationCases.cs](../../tests/OpenCiv2.FoundationCases/CombatPreparationCases.cs), [CombatRounds.cs](../../src/OpenCiv2.Core/Units/CombatRounds.cs), [CombatRoundCases.cs](../../tests/OpenCiv2.FoundationCases/CombatRoundCases.cs), [CombatCasualties.cs](../../src/OpenCiv2.Core/Units/CombatCasualties.cs), [CombatCasualtyOperation.cs](../../src/OpenCiv2.Session/CombatCasualtyOperation.cs), [CombatCasualtyCases.cs](../../tests/OpenCiv2.FoundationCases/CombatCasualtyCases.cs), [CombatResolution.cs](../../src/OpenCiv2.Core/Units/CombatResolution.cs), [ExposedCityTransports.cs](../../src/OpenCiv2.Core/Ai/ExposedCityTransports.cs), [CombatResolutionCases.cs](../../tests/OpenCiv2.FoundationCases/CombatResolutionCases.cs), [CombatEntry.cs](../../src/OpenCiv2.Core/Units/CombatEntry.cs), [CombatEntryCases.cs](../../tests/OpenCiv2.FoundationCases/CombatEntryCases.cs), [CombatOpening.cs](../../src/OpenCiv2.Core/Units/CombatOpening.cs), [CombatOpeningCases.cs](../../tests/OpenCiv2.FoundationCases/CombatOpeningCases.cs), [CombatContinuation.cs](../../src/OpenCiv2.Core/Units/CombatContinuation.cs), [CombatContinuationOperation.cs](../../src/OpenCiv2.Session/CombatContinuationOperation.cs), [CombatContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/CombatContinuationCases.cs), [CombatAftermath.cs](../../src/OpenCiv2.Core/Units/CombatAftermath.cs), [CombatExecution.cs](../../src/OpenCiv2.Core/Units/CombatExecution.cs), [CombatOperation.cs](../../src/OpenCiv2.Session/CombatOperation.cs), [CombatExecutionCases.cs](../../tests/OpenCiv2.FoundationCases/CombatExecutionCases.cs) |
| city-pass | F04 city-pass reset/traversal/summaries with actual A08 completion and desktop caller; city-analysis formula gaps remain open | partial | [CityPass.cs](../../src/OpenCiv2.Core/City/CityPass.cs), [CityPassCases.cs](../../tests/OpenCiv2.FoundationCases/CityPassCases.cs) |
| ai-advance-exchange | A08 ordered exchange with actual valuation/V03 grants and retained V04 turn callers; other diplomacy policies remain open | partial | [AiAdvanceExchange.cs](../../src/OpenCiv2.Core/Ai/AiAdvanceExchange.cs), [DiplomacyTurn.cs](../../src/OpenCiv2.Core/DiplomacyTurn.cs), [AiAdvanceExchangeCases.cs](../../tests/OpenCiv2.FoundationCases/AiAdvanceExchangeCases.cs) |
| war-ally-requests | A08 paid/unpaid war-ally requests with actual V05/V03/V04 children and private diplomacy-turn Session decisions; other AI diplomacy policies remain open | partial | [WarAllyRequests.cs](../../src/OpenCiv2.Core/Ai/WarAllyRequests.cs), [DiplomacyTurnOperation.cs](../../src/OpenCiv2.Session/DiplomacyTurnOperation.cs), [WarAllyCases.cs](../../tests/OpenCiv2.FoundationCases/WarAllyCases.cs) |
| ai-security-and-military-aid | A08 directed security assessment and original no-transfer military aid with actual V04 caller | partial | [DiplomaticStance.cs](../../src/OpenCiv2.Core/Ai/DiplomaticStance.cs), [MilitaryAid.cs](../../src/OpenCiv2.Core/Ai/MilitaryAid.cs), [DiplomaticSecurityCases.cs](../../tests/OpenCiv2.FoundationCases/DiplomaticSecurityCases.cs) |
| ai-relation-review | A08 retained border incidents and attitude review with real children and private V04/Session decisions; missing incoming delta remains explicit | partial | [RelationReview.cs](../../src/OpenCiv2.Core/Ai/RelationReview.cs), [RelationReviewCases.cs](../../tests/OpenCiv2.FoundationCases/RelationReviewCases.cs) |
| diplomatic-technology | V05 survey, sales and retained exchange with actual grants/captured chooser and private Session decisions | partial | [DiplomaticTechnology.cs](../../src/OpenCiv2.Core/DiplomaticTechnology.cs), [DiplomaticTechnologyOperation.cs](../../src/OpenCiv2.Session/DiplomaticTechnologyOperation.cs), [DiplomaticTechnologyCases.cs](../../tests/OpenCiv2.FoundationCases/DiplomaticTechnologyCases.cs) |
| diplomatic-gifts | V05 gold/technology/military gifts with actual grants, stack transfer, breakthrough and private Session decisions | partial | [DiplomaticGifts.cs](../../src/OpenCiv2.Core/DiplomaticGifts.cs), [DiplomaticGiftOperation.cs](../../src/OpenCiv2.Session/DiplomaticGiftOperation.cs), [DiplomaticGiftCases.cs](../../tests/OpenCiv2.FoundationCases/DiplomaticGiftCases.cs) |
| diplomatic-favors-maps | V05 favors, war pricing/payment/execution and W03 accepted map exchange with actual children and private decisions | partial | [DiplomaticFavors.cs](../../src/OpenCiv2.Core/DiplomaticFavors.cs), [NegotiatedMaps.cs](../../src/OpenCiv2.Core/Units/NegotiatedMaps.cs), [DiplomaticFavorCases.cs](../../tests/OpenCiv2.FoundationCases/DiplomaticFavorCases.cs) |
| treaty-negotiation | V04 negotiated wrappers and V05 alliance/peace bargaining with actual stance, grants, war and private decisions | partial | [NegotiatedTreaties.cs](../../src/OpenCiv2.Core/NegotiatedTreaties.cs), [TreatyNegotiation.cs](../../src/OpenCiv2.Core/TreatyNegotiation.cs), [TreatyNegotiationCases.cs](../../tests/OpenCiv2.FoundationCases/TreatyNegotiationCases.cs) |
| diplomatic-demands-proposals | V05 aid/tribute/withdrawal and proposal responses with actual children, expulsion and private decisions | partial | [DiplomaticDemands.cs](../../src/OpenCiv2.Core/DiplomaticDemands.cs), [DiplomaticProposals.cs](../../src/OpenCiv2.Core/DiplomaticProposals.cs), [DiplomaticDemandCases.cs](../../tests/OpenCiv2.FoundationCases/DiplomaticDemandCases.cs) |
| diplomatic-conversation | V05 main conversation and cleanup with real menus, senate/borders, retained grants and private decisions; local audience composed; general contact and desktop composition pending | partial | [DiplomaticConversation.cs](../../src/OpenCiv2.Core/DiplomaticConversation.cs), [DiplomaticConversationOperation.cs](../../src/OpenCiv2.Session/DiplomaticConversationOperation.cs), [DiplomaticConversationCases.cs](../../tests/OpenCiv2.FoundationCases/DiplomaticConversationCases.cs) |
| opening-treaties | V05 opening alliance/ceasefire/peace offers, concessions and senate intervention with actual grants, war and treaty services | partial | [OpeningTreaties.cs](../../src/OpenCiv2.Core/OpeningTreaties.cs), [OpeningTreatyOperation.cs](../../src/OpenCiv2.Session/OpeningTreatyOperation.cs), [OpeningTreatyCases.cs](../../tests/OpenCiv2.FoundationCases/OpeningTreatyCases.cs) |
| diplomatic-audience | V05 local entry, requests/threats and complete treaty/conversation sequence with actual children and private Session decisions; supported permission/emissary/offer/grant/exchange checkpoints compose into contact; remaining child/native-owner checkpoints and graphical integration pending | partial | [DiplomaticAudience.cs](../../src/OpenCiv2.Core/DiplomaticAudience.cs), [DiplomaticAudienceOperation.cs](../../src/OpenCiv2.Session/DiplomaticAudienceOperation.cs), [DiplomaticAudienceCases.cs](../../tests/OpenCiv2.FoundationCases/DiplomaticAudienceCases.cs) |
| diplomatic-contact | V04 local contact dispatch, AI peace/alliance/war transitions and actual retained audiences, grants, ally help, turn and movement contact; desktop callers pending | partial | [DiplomaticContact.cs](../../src/OpenCiv2.Core/DiplomaticContact.cs), [DiplomaticContactOperation.cs](../../src/OpenCiv2.Session/DiplomaticContactOperation.cs), [DiplomaticContactCases.cs](../../tests/OpenCiv2.FoundationCases/DiplomaticContactCases.cs) |
| revelation-contact | W03 retained actual contact and U02 movement completion, private choices and failure/disposal prefixes; desktop composition pending | partial | [UnitRevelation.cs](../../src/OpenCiv2.Core/Units/UnitRevelation.cs), [MovementCompletion.cs](../../src/OpenCiv2.Core/Units/MovementCompletion.cs), [RevelationContactCases.cs](../../tests/OpenCiv2.FoundationCases/RevelationContactCases.cs) |
| scenario-unit-actions | U01 retained creation; S02 actual CreateUnit and classic slot-selected MoveUnit with private contact decisions; joined by scenario-retained-dispatch | partial | [UnitCreation.cs](../../src/OpenCiv2.Core/Units/UnitCreation.cs), [ScenarioUnitActions.cs](../../src/OpenCiv2.Core/ScenarioUnitActions.cs), [ScenarioUnitActionCases.cs](../../tests/OpenCiv2.FoundationCases/ScenarioUnitActionCases.cs) |

| local-pathfinding | U03 ordinary/uniform local FIFO search, shared retained cache and actual occupancy/treaty/stack costs; coarse waypoints and full goto pending | partial | [LocalPathfinding.cs](../../src/OpenCiv2.Core/LocalPathfinding.cs), [LocalPathCases.cs](../../tests/OpenCiv2.FoundationCases/LocalPathCases.cs) |
| ai-attack-response | A04 immediate response using actual U03 directions and resumable U05 paradrop, joined by U06 survivor/nuclear continuations; full combat/desktop caller pending | partial | [AttackResponse.cs](../../src/OpenCiv2.Core/Ai/AttackResponse.cs), [AttackResponseCases.cs](../../tests/OpenCiv2.FoundationCases/AttackResponseCases.cs) |

| emissary-and-ally-help | V05 reception, nuclear greeting, intelligence decisions and ally help with actual stance/wonders/war/expulsion; joined by U06 final notices; full audience and desktop callers pending | partial | [EmissaryReception.cs](../../src/OpenCiv2.Core/EmissaryReception.cs), [AllyHelp.cs](../../src/OpenCiv2.Core/AllyHelp.cs), [EmissaryOperation.cs](../../src/OpenCiv2.Session/EmissaryOperation.cs), [AllyHelpOperation.cs](../../src/OpenCiv2.Session/AllyHelpOperation.cs), [AllyHelpCases.cs](../../tests/OpenCiv2.FoundationCases/AllyHelpCases.cs) |

The [JSON inventory](coverage.json) contains the complete file lists, review notes and shared test IDs. Keep admitted domains and failure/resume paths explicit when extending it. A partial host row does not claim complete map rendering, menus or gameplay. See the [M4 desktop work record](../m4-desktop.md) for the remaining parent integrations and platform deferrals.

V01 creation now retains actual placement contact before capital assignment,
additional starting units and final exploration. Last-city restart and all lifecycle
reply forwarding preserve research-help values; private Session cases cover
recipient isolation, cancellation, timeout and diagnostic completion. See
[CreationContactCases.cs](../../tests/OpenCiv2.FoundationCases/CreationContactCases.cs).
Full generated desktop composition and graphical acceptance remain open.

V01 forced removal now has its own retained service and S02 destruction wrapper,
with inline stack/city/radius semantics and real spy/recreation children. See
[RemovalCases.cs](../../tests/OpenCiv2.FoundationCases/RemovalCases.cs). Retained
action dispatch is covered below; general desktop integration and graphical
acceptance remain pending.

S02 ChangeTerrain now has a retained operation and actual C01/U01/V01 children.
The `scenario-terrain` family covers rectangle aliases and ordering, complete
terrain-byte replacement, cityless resets, private nested choices and failure
prefixes. Retained action dispatch is covered below; desktop integration remains open.

The `scenario-civilization-actions` family joins S02 MakeAggression to actual
V04 force-war/expulsion and GiveTechnology to retained V03 grants. Library and
emissary decisions use the private Session path, with real city recalculation
and failure/cancellation coverage. Retained action dispatch is covered below.

The `scenario-retained-dispatch` family covers [action composition](../../src/OpenCiv2.Core/ScenarioDispatcher.cs),
[retained permissions](../../src/OpenCiv2.Core/ScenarioPermissionActions.cs), media/text
policy and actual diplomacy/civil-war callers. [Integration cases](../../tests/OpenCiv2.FoundationCases/ScenarioDispatchCases.cs)
exercise nested real choices, final-only consumption, re-entry, private replies,
cancellation and failure prefixes. Desktop media/P04/S01 adapters, remaining caller hooks and complete-game
acceptance remain open.

The `scenario-trigger-callers` family covers [ordinary matching](../../src/OpenCiv2.Core/ScenarioTriggers.cs)
and actual capture/casualty event boundaries. [Trigger cases](../../tests/OpenCiv2.FoundationCases/ScenarioTriggerCases.cs)
exercise live traversal and names, persistent wildcard binding, random and
technology polling, real nested Library/emissary decisions and private Session
completion. Remaining foreign-minister/UI hooks and full desktop composition
remain open.

The `retained-load-workflow` family covers [F06 post-load composition](../../src/OpenCiv2.Session/ClassicLoadDialog.cs)
and [actual lifecycle cleanup](../../src/OpenCiv2.Session/ClassicLoadedUnitCleanup.cs).
[Integration cases](../../tests/OpenCiv2.FoundationCases/RetainedLoadCases.cs) verify
real loaded state, retained scenario/restart choices, world-pin release and
failure/disposal prefixes. Desktop participant UI and complete load acceptance
remain pending.

The `single-player-turn-entry` family covers [F04 entry composition](../../src/OpenCiv2.Session/SinglePlayerTurnEntryOperation.cs)
with actual global, outcome and scenario children. [Entry cases](../../tests/OpenCiv2.FoundationCases/TurnEntryCases.cs)
check runtime/saved resume separation, one-time event admission, fresh turn
arguments, quit ordering, private Library choices and required/cosmetic failure
prefixes. The authored desktop command now uses this entry; complete civilization
and AI scheduling, general scenario composition and graphical acceptance remain open.

The `diplomatic-city-transfer` family covers [V05 cession](../../src/OpenCiv2.Core/DiplomaticCities.cs)
and its [private Session adapter](../../src/OpenCiv2.Session/DiplomaticCitiesOperation.cs).
[City-transfer cases](../../tests/OpenCiv2.FoundationCases/DiplomaticCityCases.cs)
exercise actual scenario/lifecycle/production/wonder children, live ID lookup,
current-city replacement, ordered partial effects, private choices and failure
boundaries. The enclosing offer executor and desktop negotiation UI remain open.

The `civilization-politics-composition` family covers the [F04 government/diplomacy join](../../src/OpenCiv2.Session/CivilizationPoliticsOperation.cs),
[shared government selection](../../src/OpenCiv2.Session/GovernmentSelectionOperation.cs)
and explicit civilization/recipient rate editing. [Integration cases](../../tests/OpenCiv2.FoundationCases/PoliticsOperationCases.cs)
exercise actual human and AI children, private handoffs, imported flag clearing,
captured choices, persistence and failure/disposal boundaries. The desktop turn
uses the shared composition; complete civilization scheduling remains open.

The `ai-civilization-assessment` family also covers [retained assignment lifecycle children](../../src/OpenCiv2.Core/Ai/CivilizationAssessment.Operation.cs)
and their [private Session adapter](../../src/OpenCiv2.Session/CivilizationAssessmentOperation.cs).
The desktop turn waits for this assessment before its financial notices. Actual
nested incidents, recreation, disposal and failure boundaries supplement the
existing census/assignment cases; they do not establish full generated-game play.

The `post-city-upkeep-composition` family covers [F04 steps 5–7](../../src/OpenCiv2.Session/CivilizationPostCityOperation.cs)
through actual government/diplomacy, assessment and finance children. Its
[integration cases](../../tests/OpenCiv2.FoundationCases/PostCityCases.cs) verify
private human choices during another civilization's work, sequential census/funds
gates, retained Library/elimination decisions and failure/disposal boundaries.
The shared composition runs in the authored desktop turn; complete upkeep and
generated-game acceptance remain open.

The `single-player-round-scheduler` family covers the [retained F04 loop](../../src/OpenCiv2.Session/SinglePlayerRoundHost.cs)
over actual global/outcome/events, complete civilization upkeep and human/AI unit
execution. Its [joined cases](../../tests/OpenCiv2.FoundationCases/SinglePlayerRoundCases.cs)
exercise repeated rounds, resume modes, live eligibility, private notices, real
commands between input segments, casualty snapshots and stop/failure/disposal
boundaries. A pinned world survives command completion at input and round
boundaries. General desktop presentation/command binding and complete generated
human/AI games remain open; these checks do not establish original-game parity.

The `single-player-city-presentation` family covers [scoped city-turn information](../../src/OpenCiv2.Session/SinglePlayerCityPresentation.cs)
and [actual service cases](../../tests/OpenCiv2.FoundationCases/CityTurnPresentationCases.cs).
Private owner notices, public wonder announcements, retained part choices,
famine/removal, failed upkeep notices and completed-unit facts after city deletion
are checked separately from desktop graphical acceptance. Foreign production
does not expose its private entity identities in the initiator's command effects.

The `single-player-turn-presentation` family binds [shared turn information](../../src/OpenCiv2.Session/SinglePlayerTurnPresentation.cs)
to recipient-scoped notices and required host view/timer/history ports. Actual
warming, uprising, border withdrawal, diplomacy and round cases check disclosure,
custom names, failure prefixes and AI upkeep after a failed casualty history view.
See [TurnPresentationCases.cs](../../tests/OpenCiv2.FoundationCases/TurnPresentationCases.cs).
General desktop binding and complete generated games remain open.

The `single-player-session` family covers [shared session ownership](../../src/OpenCiv2.Session/SinglePlayerSession.cs)
and actual player commands over the complete gameplay service graph. Tests cover
retained private decisions, multiple rounds, execution-time admission, context
lifetimes, failed autosave prefixes, and U01 budget replenishment across commands
and retained replies while preserving uninterrupted traversal limits. See
[SinglePlayerSessionCases.cs](../../tests/OpenCiv2.FoundationCases/SinglePlayerSessionCases.cs).
Additional commands, general desktop wiring and generated-game acceptance remain open.

The `single-player-session-orders` family binds [ordinary unit commands](../../src/OpenCiv2.Session/LocalGameplaySession.Units.cs)
to the actual Core services and retained interactions. Cases cover order-field
preservation, work across full round boundaries, Goto/Skip, private naming,
pillage, disband credit and the last-settler defeat/report tail. See
[SinglePlayerSessionOrderCases.cs](../../tests/OpenCiv2.FoundationCases/SinglePlayerSessionOrderCases.cs).
General desktop integration, remaining commands and generated-game acceptance remain open.

The `session-report-content` family runs selected scoring and calendar operands
through actual shared-session command and round outcomes. It covers custom
history/conquest dates, totals/ratings, retained report reads, last-settler defeat,
retirement equality/continuation gates and failed Hall output. See
[SessionReportContentCases.cs](../../tests/OpenCiv2.FoundationCases/SessionReportContentCases.cs).
General report command/menu binding, desktop generated games and replay remain open.

The `session-air-transport` family composes U05 unload, airlift and player
paradrop through the shared session's actual services. It covers exhausted actor
admission, stack traversal, private airport/fighter choices, real interception
loss, player/target refusals, ordinary landing and treaty/capture windows. See
[SessionAirTransportCases.cs](../../tests/OpenCiv2.FoundationCases/SessionAirTransportCases.cs).
Desktop targeting/menu binding and generated-game acceptance remain open.

The `civilization-autosave-boundary` family covers [F04 autosave](../../src/OpenCiv2.Session/ClassicAutosave.cs)
through the ordinary F06 writer. [Shared cases](../../tests/OpenCiv2.FoundationCases/AutosaveCases.cs)
exercise rotation, byte names, local gating, failure prefixes, command ownership,
retained decisions and replay. [Native storage cases](../../tests/OpenCiv2.Base.Tests/NativeClassicTests.cs)
verify real turn saves, backups and failed replacement. The authored desktop turn
uses this boundary before movement; full scheduling and graphical acceptance
remain open.

The `spaceship-report-and-upkeep` family covers [status and launch decisions](../../src/OpenCiv2.Session/SpaceshipStatusOperation.cs),
[window/selector composition](../../src/OpenCiv2.Session/SpaceshipPresentationOperation.cs)
and the [F04 part-sum boundary](../../src/OpenCiv2.Core/SpaceshipUpkeep.cs).
[Shared cases](../../tests/OpenCiv2.FoundationCases/SpaceshipReportCases.cs) compose
actual construction, private launch and ordinary save, plus desktop command/replay
checks. The native input driver includes the advisor flow. Graphical ship media,
general construction choices and complete generated turns remain open.

U04 focus cases retain actual activation/contact, distinguish initial focus from
later selection, and validate the live shared active unit after contact. Private
reply, failure and disposal cases preserve accepted prefixes. The authored
selection command uses this path; direct/console cases compare saves and replay
when the requested unit is exhausted, with and without another eligible unit.
General native chooser admission and human-phase scheduling remain open.

U04 stack-selection cases cover entry gates, complete stack validation with nine
captured rows, immediate raw wake followed by cancellation, and actual retained
focus/contact plus the originally selected slot's final revelation. Session cases
keep wake and activation separate, reject private/stale replies and retain wake
changes on cancel/timeout. The authored explicit selection command uses the same
accepted path; its direct/console save/replay cases remain part of the coverage.
General native stack-chooser admission and human-phase scheduling remain open.

The active-unit cycle family uses actual U04 work/movement and automated children.
Cases distinguish handled orders and child dialogs from player-input waits, retain
the execution actor across live selection changes, and check the twenty-first
automated pass through real zero-cost rail movement. An intervening input wait
does not reset the counter. Session cases release the command lane for actual
fortification, preserve private/stale reply rules, block world replacement while
held and release pins on completion/disposal. General native admission and the
explicit hold producer remain unresolved; these are not complete human-turn runs.

The F04 human movement phase family composes actual U04 selection/focus and the
active-unit cycle. Cases check entry selection, idle versus actual input waits,
Always Wait, city-window resets, creation-triggered reselection, private contact
and movement retention, and distinct phase/session exit cleanup. A Session case
runs actual fortification between phase segments and completes without advancing
the global turn. Pins, cancellation, failure and disposal are covered. Native
blink/music pumping is replaced by cooperative scheduling; it cannot manufacture
the waited flag. Full native admission, U04 hold production and complete generated
human/AI turns remain open. Browser/cross-platform execution is deferred.

F04 human turn notices now run through retained council invitations, stock council
summaries and tutorial reminders. Shared cases verify signed/Palace scoring and
first ties, live tutorial scheduling, one-city versus expansion behavior, delayed
last-city writes, privacy and failure/disposal. Direct/console and native cases
exercise turn 51, the council report, save/reload and turn 52. The stock P09 report
uses current own-civilization facts without triggering unrelated game work;
original opinion-keyed content parsing is not claimed.

The U04 player-order family covers shared Fortify/Sleep/Home/Wait mutations,
settler automation entry and local-unit exhaustion. It uses actual validated
stacks, sleep mutation, recovery search and contact-capable activation, with
custom-domain and failure cases. Desktop menus/console admit Wait, Sleep and
on-city Home; direct/native complete saves and resumed turns are compared.
Off-city Home execution, Skip's full service graph and general automated
native play remain open.

The Disband family joins U04 confirmation and live shield credit to actual C06
snapshots, U01 cargo loss, C01 removal and V01/V06 retained decisions. Direct and
console save/replay cases cover city credit and last-settler defeat, while native
menus exercise the same outcomes. General editor/network admission is not claimed.

The single-player lifecycle composition family joins retained research and
diplomacy to unit/city loss, recreation, incidents, civil war and scenario
execution. Its [shared cases](../../tests/OpenCiv2.FoundationCases/SinglePlayerLifecycleCases.cs)
verify private recursive decisions and contextual recreation keys, including
failure/disposal prefixes. General desktop movement/combat admission and
generated-game acceptance remain open.

The `single-player-combat-composition` family joins the production lifecycle,
research and diplomacy bundles to actual capture, casualty events, nuclear
delivery and paradrop response. See [SinglePlayerCombat.cs](../../src/OpenCiv2.Session/SinglePlayerCombat.cs)
and [the shared cases](../../tests/OpenCiv2.FoundationCases/SinglePlayerCombatCases.cs).
General desktop admission and complete-game acceptance remain open.

The `single-player-mission-composition` family joins actual V06 city/unit
missions to those same research, capture, nuclear and lifecycle services. It
checks private visits, retained fallback context/readiness, theft grants,
required failure/disposal, capture-event presentation diagnostics, poison,
bribery and planted nuclear delivery. See
[SinglePlayerMissions.cs](../../src/OpenCiv2.Session/SinglePlayerMissions.cs) and
[the shared cases](../../tests/OpenCiv2.FoundationCases/SinglePlayerMissionCases.cs).
General desktop movement/mission admission and complete-game acceptance remain
open; browser and cross-platform validation are deferred.

The `single-player-movement-composition` family joins the full U02 dispatcher
to those production services, including actual caravan/hut creation, transport,
expulsion, capture and contact. Private mission scheduling, combat events then
contact, capture diagnostics and failure/disposal are exercised through the
retained graph. See [SinglePlayerMovement.cs](../../src/OpenCiv2.Session/SinglePlayerMovement.cs)
and [the shared cases](../../tests/OpenCiv2.FoundationCases/SinglePlayerMovementCases.cs).
Desktop command admission and generated-game acceptance remain separate gates.

The `player-movement-command` family covers Session player admission around the
actual graph, including revalidation after queueing, private mission and focus
decisions, outcome continuation and required/cosmetic failures. See
[PlayerMovementCommands.cs](../../src/OpenCiv2.Session/PlayerMovementCommands.cs)
and [the shared cases](../../tests/OpenCiv2.FoundationCases/PlayerMovementCommandCases.cs).
The default authored desktop movement handler has not yet been replaced; its
general content/presentation binding and native acceptance remain open.

The `single-player-gameplay-construction` family executes movement contact,
scenario creation/contact/Library decisions, city capture and automatic AI
production through [SinglePlayerGameplay.cs](../../src/OpenCiv2.Session/SinglePlayerGameplay.cs).
Its [shared cases](../../tests/OpenCiv2.FoundationCases/SinglePlayerGameplayCases.cs)
supply authored state and presentation, while the root constructs all gameplay
children. Polling and disposal preserve committed prefixes. Native binding,
generated turns and complete-game acceptance remain open.

The `research-goal-continuation` family adds retained V03 lists, Help/reference
pages and path acknowledgment to science and captured technology. Actual capture,
diplomacy, espionage and creation/contact parents preserve the full nested reply.
See [ResearchGoalContinuationCases.cs](../../tests/OpenCiv2.FoundationCases/ResearchGoalContinuationCases.cs)
and the [native input driver](../../tools/dotnet/run_local_play_native.py).
Rule-reference pages use installed custom names and facts; full authored
Civilopedia prose and general desktop gameplay binding remain open.

The `player-notices` family covers recipient-scoped informational history and
the production research presentation adapter. Its snapshots are independent of
the initiating command's private effects, bounded, and cleared at session
replacement. See [PlayerNoticeCases.cs](../../tests/OpenCiv2.FoundationCases/PlayerNoticeCases.cs).
The desktop displays recent notices; general movement/diplomacy presentation
and full authored reference/tutorial content remain open.

Combat presentation uses actual U06 casualty events, C09 capture and U07 nuclear
delivery with private Session notices. Required promotion-notice failure retains
its committed prefix; nuclear-notice failure preserves the interception/blast.
The adapter accepts explicit casualty-color content and paradrop-targeting ports;
generated desktop host binding and native gameplay acceptance remain open. See
[CombatPresentationCases.cs](../../tests/OpenCiv2.FoundationCases/CombatPresentationCases.cs).

Mission presentation joins actual embassy/investigation, theft and bribery to
recipient-scoped Session notices. Tests retain required visit/grant replies and
check failures against the committed mission prefix. The incorruptible callback
now carries its actor; desertion uses the old owner's viewer after transfer.
Actual P06/P07 windows and native mission UI acceptance remain open. See
[MissionPresentationCases.cs](../../tests/OpenCiv2.FoundationCases/MissionPresentationCases.cs).

Movement/selection presentation uses actual arrival/hut, caravan-donation and
revelation/contact operations through Session. Required notice failure preserves
committed prefixes; cosmetic focus failure preserves selection and queued commands.
General native movement UI and host input binding remain open. See
[MovementPresentationCases.cs](../../tests/OpenCiv2.FoundationCases/MovementPresentationCases.cs).

The aggregate gameplay presentation bundle composes all concrete adapters and
supplies government, Leonardo, wonder-production and AI-airlift information.
Actual graph/contact and mutation/failure cases verify its recipients, retained
scenario suppression request and installed names. Host scheduling, targeting,
reports and complete-game acceptance remain open. See
[GameplayPresentationCases.cs](../../tests/OpenCiv2.FoundationCases/GameplayPresentationCases.cs).

Classic gameplay content now binds ordered names, preference updates and lazy
mission/revolt options to the gameplay graph. Authored resource cases exercise
scenario/home fallback, language/filename selection and malformed/missing text,
including actual retained mission decisions. Native JSON text and generated-host
acceptance remain open. See
[ClassicGameplayContentCases.cs](../../tests/OpenCiv2.FoundationCases/ClassicGameplayContentCases.cs).

`SinglePlayerUnitExecution` connects actual A03–A07 tactics and U04 execution to
the shared gameplay graph, including F04 human and A01 AI phases. Goto/contact,
two-pass work, human input/fortification and retained barbarian ransom cases cover
real children and failure/disposal prefixes. Full-turn scheduling and native
acceptance remain open. See
[SinglePlayerUnitExecutionCases.cs](../../tests/OpenCiv2.FoundationCases/SinglePlayerUnitExecutionCases.cs).
