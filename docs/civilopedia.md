# Desktop Civilopedia

Open **Civilopedia…** from the game view's report buttons. Choose a category or
search by topic name, then select an entry to read its current rule facts and
available authored description. Topics cover advances, improvements, wonders,
units, terrain/resources, governments and concepts. Names come from the active
rules, including scenario custom names. An unavailable description is identified
explicitly; an intentionally empty description stays empty.

Page headings and topic links show the current rule artwork where available:
technology category/epoch icons, buildings/wonders, units, terrain/resources and
governments. Accepted editor artwork takes precedence over the selected content
and stock fallback. Graphics refresh preserves the current page, text and history.
An unavailable illustration leaves the text and navigation usable.

Buttons in the detail page follow prerequisites, dependent rules, resources and
other authored links. Entries with the same name remain distinct. **Back** and
**Forward** restore the exact topic and whether its relationship view was open.
An unavailable destination remains named without a link.

For an advance, **Technology relationships** shows its prerequisite graph. Each
entry identifies whether your civilization knows it and links to its prerequisites.
Repeated prerequisites and cycles remain visible, with each advance expanded once.
Choose **Topic details** to return, or follow any available advance link.

Use **Refresh** to acquire current rules and content. A game-state change clears
the prepared book and requests this explicit refresh. A failed refresh leaves an
empty panel with an explanation; it cannot restore a stale catalog through history.
A failed individual link keeps the previous page and reports the problem.

**Close** or Escape returns to the game and discards the book and history. Ctrl+F
focuses search. The topic list and details scroll independently; the panel also
supports an 800×600 window.

Research **Help** pages also offer **Open in Civilopedia…** when their subject has
an encyclopedia entry. The link opens the exact advance, unit, improvement or
wonder, including a prerequisite captured by the preceding Help choice. The
question remains pending underneath. Close returns to that question without
answering or cancelling it. If another controller answers, the linked book closes.
A missing entry reports its absence; Refresh retries the same subject. Normal
owner admission still applies, including hotseat authentication and temporary-seat
restrictions. Older saved Help pages without links retain their inline facts.

Hotseat timers continue while the Civilopedia is open. Timer expiry, a private
question, handoff, changed human control, opening the editor or removing the game
view clears its private pages. Each new book contains only the current authenticated
civilization's technology knowledge. Opening and browsing submits no game command
and consumes neither game nor presentation RNG.

Classic sessions use their captured DESCRIBE/PEDIA resources. Native scenarios use
the selected locale's topic catalog and [Civilopedia text profile](content/encyclopedia-text-profile.md),
including the scenario's description and fact policies. Saved games with captured
inputs remain browsable after removing the original content directories. Older
saves that did not retain those inputs report that they are unavailable.

Research choices and goal/Help lists also show their offered advance, unit or
building illustrations. Graphics changes refresh those pictures while leaving the
question unanswered. Saved questions retain their illustration identities; older
saved questions without this metadata continue to display their original text.
