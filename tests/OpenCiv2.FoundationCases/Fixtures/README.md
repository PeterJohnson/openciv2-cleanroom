# Pixel capture compatibility fixture

`pixel-key-v36.oc2replay.gz` is an authored cleanroom regression recording, not
original-game evidence. It was captured on 2026-12-11 from
`PixelAssetBulkExtent` at commit `1936772d`, before correcting accepted pixel
capture. The capture added only a temporary write of
`NativeScenarioReplayCodec.Encode(document)` after the existing round-trip check.
The 14 unrelated map-rendering/documentation changes recorded in
`docs/validation/m5-original-assets-2026-12-11.json` were present. No original
installation data or reconstructed implementation was used.

The case refreshes an 80×50 unit draft with a separately accepted 64×48 bulk
import, paints its retained outer extent and accepts it. Legacy acceptance keeps
key253 although the normalized first pixel is42. Its native owner, input/source
archives, publication/output hashes and world/RNG audits are retained unchanged.
The regression replays that behavior, then appends a new sampled-key edit and
replays the mixed history through the current format (originally38, now39 with
connected terrain admission). A format37 header control also checks
the legacy decoder; it is derived from the format36 recording, not a separate
historical run.

- Decompressed size: 2,328,930 bytes.
- Decompressed SHA-256: `7f181ae745f8d2b31732fcd84420c049f5ba52c36fa74d61a08e28e4f7f18b1a`.
- Gzip SHA-256: `c1e87dbad1b11efd8085dc7e55eed5ca028e62a76b000848ddcb0fa46a41df44`.

Do not regenerate this fixture with the corrected implementation: its purpose is
to preserve the historical behavior and detect accidental replay migration.

## Connected terrain admission fixture

`connected-targets-v38.oc2replay.gz` is an authored cleanroom recording captured
on 2026-12-11 before enabling connected Hills/Mountains targets, at source commit
`19f4ca58` (the executable build is unchanged from `e0d0271a`). The capture's
FoundationCases, Contracts, Formats and Session DLL hashes match the preceding
`m5-pixel-capture-2026-12-11.json` receipt. The same 14
unrelated files described above were present. An external capture program used
the existing `WithTerrainRuleOwner(false, ...)` and `BeginFixtureNativeReplay`
helpers, opened a terrain-rule session and submitted import, export and pixel
requests for Hills/Mountains choices 1 and 16, then canceled the parent. All 12
requests were rejected with `stale_editor`; no source/output callback was used.
It records 14 frames including the parent Begin/Cancel. No original assets or
reconstructed implementation were used.

The fixture keeps those historical rejections through version38. The regression
then appends new admitted import/export/pixel requests and verifies mixed
version39 replay, version gating and rejection of tampered admission modes.
Do not regenerate the fixture with the newly enabled routing.

- Decompressed size: 544,517 bytes.
- Decompressed SHA-256: `893c7c349ed9bb126d4a6109c6ab021579b6d408adb0cac67ed58730b4ec14dc`.
- Gzip SHA-256: `7c5b3ac3ee9a88409185dbca4a1d3ea82a50bfc0abfbaad67fcf101dc644dac8`.
