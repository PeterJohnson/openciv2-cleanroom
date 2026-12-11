# Bundled English presentation content

The desktop's `openciv2.classic.en` revision 1 pack composes these presentation
files with the four approved stock rule/name components. See the
[standalone content guide](../../../docs/content/bundled-classic.md) for startup,
external staging, admission, save behavior and validation scope.

Presentation prose is authored in this cleanroom repository under its license.
`text-provenance.json` records retained repository strings against revision
`58e98c54` and independently authored entries. No original GAME, MENU, PEDIA,
DESCRIBE or COUNCIL payload, and no Civilopedia content from
`codex/classic-menus-civilopedia`, is included. The approved stock data retains its
separate conversion provenance and original copyright/license; it is not
relicensed by the presentation content's MIT license.

This directory alone is not an external pack mount. Run
`python3 tools/stage_bundled_content.py build/content/classic-en` from the repository
root to materialize all manifest components with their provenance notices.
