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
replays the mixed history through format38. A format37 header control also checks
the legacy decoder; it is derived from the format36 recording, not a separate
historical run.

- Decompressed size: 2,328,930 bytes.
- Decompressed SHA-256: `7f181ae745f8d2b31732fcd84420c049f5ba52c36fa74d61a08e28e4f7f18b1a`.
- Gzip SHA-256: `c1e87dbad1b11efd8085dc7e55eed5ca028e62a76b000848ddcb0fa46a41df44`.

Do not regenerate this fixture with the corrected implementation: its purpose is
to preserve the historical behavior and detect accidental replay migration.
