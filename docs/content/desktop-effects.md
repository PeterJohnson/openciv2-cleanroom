# Desktop sound identities

The Linux [selection guide](desktop-options.md) covers ordinary effects.
[Combat](../../src/OpenCiv2.Session/SinglePlayerCombatPresentation.cs) maps
Helicopter to HelicopterShot and includes the separate nuclear cue. S04
offers additional slots for preview and explicit replacement. The table
covers [all fixed leaves](../../src/OpenCiv2.Formats/Classic/UnitSoundFile.cs)
and their matching [free media entries](media.json). A free entry is eligible
only if the selected WAV is absent or the player chose OpenCiv2 with no
override. An empty or malformed selection stays silent. The editor's
current-file preview requires a WAV. Selected-file preview uses the draft.

Named PlayWaveFile requests are independent. They use the requested leaf
under scenario SOUND, then game home SOUND, with only a matching pinned
free entry eligible at an absent home. Native events use declared resources.
A named event can address files beyond these fixed unit slots. No track,
movie or disc behavior follows from this selection.

| Identity | Desktop use | SOUND leaf | Free effect |
| --- | --- | --- | --- |
| AirCombat | Combat and editor | AIRCOMBT.WAV | sound.aircombt |
| BigGun | Editor | BIGGUN.WAV | sound.biggun |
| Catapult | Combat and editor | CATAPULT.WAV | sound.catapult |
| Cavalry | Combat and editor | CAVALRY.WAV | sound.cavalry |
| DiveCrash | Combat and editor | DIVCRASH.WAV | sound.divcrash |
| DiveBomb | Combat and editor | DIVEBOMB.WAV | sound.divebomb |
| Elephant | Combat and editor | ELEPHANT.WAV | sound.elephant |
| EngineSputter | Editor | ENGNSPUT.WAV | sound.engnsput |
| Fire | Combat and editor | FIRE---.WAV | sound.fire--- |
| HelicopterShot | Combat and editor | HELISHOT.WAV | sound.helishot |
| Infantry | Combat and editor | INFANTRY.WAV | sound.infantry |
| LargeExplosion | Combat and editor | LARGEXPL.WAV | sound.largexpl |
| MachineGuns | Combat and editor | MCHNGUNS.WAV | sound.mchnguns |
| MediumGun | Editor | MEDGUN.WAV | sound.medgun |
| Missile | Combat and editor | MISSILE.WAV | sound.missile |
| NavalBattle | Editor | NAVBTTLE.WAV | sound.navbttle |
| NuclearExplosion | Combat and editor | NUKEXPLO.WAV | sound.nukexplo |
| SwordFight | Combat and editor | SWORDFGT.WAV | sound.swordfgt |
| SwordHorse | Combat and editor | SWRDHORS.WAV | sound.swrdhors |
| Torpedoes | Combat and editor | TORPEDOS.WAV | sound.torpedos |
| JetSputter | Editor | JETSPUTR.WAV | sound.jetsputr |
| JetCrash | Combat and editor | JETCRASH.WAV | sound.jetcrash |
| JetBomb | Combat and editor | JETBOMB.WAV | sound.jetbomb |
| JetCombat | Combat and editor | JETCOMBT.WAV | sound.jetcombt |
| CustomLand | Combat and editor | CUSTOM1.WAV | Silence |
| CustomShip | Combat and editor | CUSTOM2.WAV | Silence |
| CustomAir | Combat and editor | CUSTOM3.WAV | Silence |
| Extra1 | Combat and editor | EXTRA1.WAV | Silence |
| Extra2 | Combat and editor | EXTRA2.WAV | Silence |
| Extra3 | Combat and editor | EXTRA3.WAV | Silence |
| Extra4 | Combat and editor | EXTRA4.WAV | Silence |
| Extra5 | Combat and editor | EXTRA5.WAV | Silence |
| Extra6 | Combat and editor | EXTRA6.WAV | Silence |
| Extra7 | Combat and editor | EXTRA7.WAV | Silence |
| Extra8 | Combat and editor | EXTRA8.WAV | Silence |
