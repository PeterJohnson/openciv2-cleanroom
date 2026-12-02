# Editing scenario events on desktop

Open **Edit world…**, enable editing, and choose **Events**. Editing marks the
game as cheated. **Begin editing events** opens a session that pauses gameplay,
scripts and saving. The panel shows the EVENTS destination and language extension.

Choose a trigger or action, then create or edit its draft. **Apply draft** changes
the live event collection. **Cancel draft** discards the form without undoing
previously applied edits. Switching the selected row or kind also discards an
unsubmitted form. Deletion requires an explicit draft confirmation. **Reload
events** refreshes a stale view and discards its form.

All nine trigger types are available. Actions depend on the selected trigger:
Negotiation and No schism do not offer actions; Scenario loaded offers sound,
music and suppression of wonder movies. Already present actions cannot be added
twice. Consumed status can be removed but cannot be added or edited.

Civilization, unit, technology and terrain lists use all installed editor choices,
without alive, prerequisite or enabled-rule filtering. Action recipients can refer
to the triggering attacker, defender or technology receiver. A city/home name is
checked against complete trimmed CITY text lines, not existing cities. Select
**Accept this name even if it is absent from CITY text** to explicitly use an
unknown name. The desktop adapter uses the established classic byte-comparison
profile; names requiring another comparison profile can use that confirmation.

Coordinates use `x,y` pairs separated by semicolons. Rectangles need four pairs;
creation accepts one to ten. Ten accepted creation locations retain the classic
stored count of nine and the tenth pair. Numeric values are limited to their S03
ranges on Apply. Message text accepts at most twenty lines; blank lines become
absent slots, while later nonblank lines remain in native event state. Classic
EVENTS text output stops at its first absent text line, as specified by S03.

**Classic sound file** applies the classic ten-character filename input, adds
`.WAV` when there is no period, and uppercases it. **Native sound resource** selects
declared audio without changing its path. To change between these two forms,
delete the sound action and add the other form. Neither choice previews playback.

**Finish and export EVENTS** keeps the accepted edits and writes the scenario
EVENTS file, retaining its previous bytes as EVENTS.BAK. A clamp notice requires
review and another Finish. Failed output is reported and closes the session;
accepted edits remain in the game. Supported native owner profiles preserve them.
Native text that cannot be encoded in Windows-1252 can therefore be retained even
when classic export fails.
Editing does not activate the separate events-loaded indicator.

**Cancel all event changes**, or closing the world editor while the session is
open, restores its starting events. Closing the game also cancels an open event
session. Section switching and other world edits remain unavailable until Finish
or Cancel. Hotseat and browser event controls remain outside this desktop slice.
Native saves retain edited events and selected custom rules in ordinary games,
including games with scenario mode enabled. Cold restore reuses the captured rule
sources and event media. Classic EVENTS export remains available.

At Finish, newly selected classic sound files are captured for live playback and
native saving, including both scenario and home fallback paths. Missing files are
recorded as absent. Existing captured bytes and missing-file results stay fixed;
editing does not reload earlier resources. Declared native audio continues to use
its package bindings. The archive retains up to 128 wave paths and 64 MiB of wave
bytes, including earlier accepted paths needed by replay. A capture failure keeps
the session open with feedback so you can correct the files or edit, retry Finish,
or Cancel all. A later EVENTS output failure retains the accepted media archive.

Creating a scenario folder changes live and saved sound lookup to that directory.
Existing captured home sounds remain the fallback; later event edits can capture
new filenames from the new folder. If the archive cannot accommodate the folder
change, the folder draft stays open without changing the game. Failed folder/SCN
output still selects the directory, following S03; native saves retain that media
context even when the original files are later removed.
