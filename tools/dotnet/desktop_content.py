"""Authored scenario media and checks for the Linux desktop driver."""

import struct
import subprocess
import time
import wave


def effects(directory, marker):
    sound = directory / "SoUnD"
    sound.mkdir()
    files = ["Bell.WaV", "LargeXpl.wav"]
    if marker in (2000, 4000):
        files.append("BigGun.Wav")
    for index, name in enumerate(files):
        with wave.open(str(sound / name), "wb") as output:
            output.setparams((1, 2, 8000, 0, "NONE", ""))
            output.writeframes(
                struct.pack("<hh", marker + index, -marker - index) * 400
            )


def scenario(home, folder, second=False):
    if not second:
        effects(home, 2000)
    effects(folder, 5000 if second else 3000)
    (folder / "EVENTS.TXT").write_text(
        "@BEGINEVENTS\n@IF\nScenarioLoaded\n@THEN\nPlayWaveFile\nBELL.WAV\nJustOnce\n@ENDIF\n"
    )
    (folder / "PeDiA.TxT").write_text(
        "@PEDIAUNITFACTS\n" + "^Glass Island signal\n" * 15
    )
    (home / "PEDIA.TXT").write_text("@PEDIAUNITFACTS\n" + "^Home fact\n" * 15)
    (home / "DESCRIBE.TXT").write_text(
        (folder / "describe.txt")
        .read_text()
        .replace("A beacon on the hills", "Home article")
    )
    if second:
        for leaf, before, after in [
            ("PeDiA.TxT", "Glass Island signal", "Coral Island chime"),
            ("describe.txt", "A beacon on the hills", "A ruby in the sea"),
            ("art.txt", "Glass Islands", "Coral Islands"),
        ]:
            path = folder / leaf
            path.write_text(path.read_text().replace(before, after))
    path = folder / "rules.txt"
    path.write_bytes(
        path.read_bytes()
        .replace(b"governments 0,", b"Anarchy,")
        .replace(
            b"Lantern,no,0,2,0,1,1,3,1,10,0,0,nil,0",
            b"Lantern,no,0,2,0,1,1,3,1,10,0,0,nil,1",
        )
    )


def full_catalog(home, folder, probe, embedded):
    from pathlib import Path
    import re

    inventory = Path(__file__).resolve().parents[2] / "docs/content/desktop-effects.md"
    effects = re.findall(r"\| ([A-Z0-9-]+\.WAV) \|", inventory.read_text())
    assert len(set(effects)) == 35
    for leaf in effects:
        if leaf != "LARGEXPL.WAV":
            for parent in (home, folder):
                (parent / "SoUnD" / leaf).write_bytes(
                    (parent / "SoUnD" / "Bell.WaV").read_bytes()
                )
    names = ["BELL.WAV"] + [f"S{i:02}.WAV" for i in range(1, 30)]
    for i, name in enumerate(names[1:], 1):
        for parent, marker in ((home, 2000), (folder, 3000)):
            if i == 29 and parent == folder:
                continue
            with wave.open(str(parent / "SoUnD" / name), "wb") as stream:
                stream.setparams((1, 2, 8000, 0, "NONE", ""))
                stream.writeframes(struct.pack("<hh", marker + i, -marker - i) * 400)
    scn = folder / "art.scn"
    events = folder / "EVENTS.TXT"
    if embedded:
        subprocess.run(["dotnet", probe, "--embed-sounds", scn, *names], check=True)
        scn.with_suffix(".scn.embedded").replace(scn)
        events.unlink()
    else:
        events.write_text(
            "@BEGINEVENTS\n"
            + "".join(
                f"@IF\nScenarioLoaded\n@THEN\nPlayWaveFile\n{leaf}\nJustOnce\n@ENDIF\n"
                for leaf in names
            )
        )


def install(base, folder):
    effects(base, 4000)
    (base / "PeDia.txt").write_text("@PEDIAUNITFACTS\n" + "^Installed signal\n" * 15)
    path = base / "describe.txt"
    path.write_text(
        (folder / "describe.txt")
        .read_text()
        .replace("A beacon on the hills", "A copper compass")
    )


def playback(path):
    data = path.read_bytes() if path.exists() else b""
    markers = []
    while data:
        frames, rate, channels, loop = struct.unpack_from("<iiii", data)
        if rate == 22050:
            assert channels == 1 and not loop and frames > 800
            end = 16 + frames * 4
            assert (
                end <= len(data)
                and max(struct.unpack_from(f"<{frames}f", data, 16)) > 0.05
            )
            markers.append("free")
            data = data[end:]
            continue
        assert (frames, rate, channels, loop) == (800, 8000, 1, 0)
        sample = struct.unpack_from("<f", data, 16)[0]
        assert data[16:3216] == struct.pack("<ff", sample, -sample) * 400
        markers.append(round(sample * 32768))
        data = data[3216:]
    return markers


def base_page(root, label, driver, click, wait, capture, mode):
    click("single-player.menu/classic.PEDIA/909")
    wait(lambda s: (s.get("encyclopediaSelection") or {}).get("Name") == "Anarchy")
    capture("government")
    text = subprocess.check_output(
        ["tesseract", str(root / (label + "-government.png")), "stdout"], text=True
    ).lower()
    print("Government", text[:360], flush=True)
    assert {"c": "compass", "o": "revolution", "d": "home article"}[mode] in text
    driver.key("Escape")
    time.sleep(0.5)


def exercise(
    root,
    label,
    driver,
    click,
    wait,
    read,
    capture,
    press,
    damage=None,
    earlier=None,
    second=False,
    full=False,
):
    path = root / (label + ".pcm")
    expected = {
        "home": [2000, 4001],
        "free": [2000, "free"],
        "bad": [],
        "empty": [],
        "unreadable": [],
        "mute": [3000],
    }.get(damage, [3000, 3001])
    if second:
        expected = [5000, 5001]
    if earlier is None:
        earlier = []
    print("event PCM", playback(path), flush=True)

    def answer():
        state = read()
        choices = state.get("choices") or {}
        prompt = state.get("prompt") or ""
        if not choices:
            return False
        print("prompt", prompt, list(choices), flush=True)
        key = (
            "1"
            if prompt.startswith(("Receive an emissary", "Attack the ", "Keep playing"))
            else next(iter(choices))
        )
        press(choices[key])
        time.sleep(0.6)
        return True

    if not read().get("unitHelp"):
        driver.key("v")
        time.sleep(0.6)
        for _ in range(5):
            if not answer():
                break
    press(wait(lambda s: (s.get("unitHelp") or {}).get("width"))["unitHelp"])
    wait(lambda s: (s.get("encyclopediaSelection") or {}).get("Name") == "Lantern")
    which = ("second-" if second else "return-" if earlier else "") + "article"
    capture(which)
    text = subprocess.check_output(
        ["tesseract", str(root / (label + "-" + which + ".png")), "stdout"], text=True
    )
    print(text, flush=True)
    driver.key("Escape")
    time.sleep(0.6)
    if read().get("mode") == "View":
        driver.key("v")
        time.sleep(0.4)
    if label == "recovery" and not earlier:
        expected = expected[1:]
    if full and label == "entry":
        expected = [*range(3000, 3029), 2029, 3001]
        for _ in range(150):
            if len(playback(path)) >= 30:
                break
            time.sleep(0.1)
        assert playback(path) == expected[:-1]
    if (damage or "").startswith("event-"):
        expected = [3001]
        if label == "entry" and damage in ("event-home", "event-free"):
            expected.insert(0, 2000 if damage == "event-home" else "free")
    moves = 0
    for _ in range(16):
        time.sleep(0.35)
        if answer():
            continue
        if (
            damage != "mute" and expected and playback(path) == earlier + expected
        ) or read().get("handoff"):
            break
        if moves < 2 and read().get("mapFocused"):
            driver.key("Right")
            moves += 1
            time.sleep(0.6)
    capture("cue")
    print("after cue", playback(path), read().get("message"), flush=True)
    if second:
        assert "in the sea" in text and "chime" in text and "beacon" not in text
    else:
        assert "beacon" in text and "signal" in text and "Home fact" not in text
    assert moves, "no movement submitted"
    if damage == "free":
        assert read().get("lastSound") == "Stock LARGEXPL.WAV"
    assert playback(path) == earlier + expected


def checkpoint(path):
    """Compare the fixture's engine blocks independently of presentation data.

    MapProbe --scenario-bases first validates the complete desktop and owner
    envelopes. Only the two idle classic scenario owners in this matrix use
    these signatures and layout. Reject a changed checkpoint explicitly.
    """
    from hashlib import sha256

    with path.open("rb") as source:
        assert source.read(8) in (b"OC2DSP01", b"OC2DHT01")
        owner_size = struct.unpack("<i", source.read(4))[0]
        assert source.read(8) in (b"OC2ONE01", b"OC2HOT02")
        remaining = owner_size - 8
        hashes = {}
        for name in ("world", "gameplay_rng", "presentation_rng", "gameplay_archive"):
            length = struct.unpack("<i", source.read(4))[0]
            assert 0 < length <= remaining - 4
            data = source.read(length)
            assert len(data) == length
            remaining -= length + 4
            hashes[name] = sha256(data).hexdigest()
        return hashes


if __name__ == "__main__":
    import json
    import sys
    from pathlib import Path

    root = Path(sys.argv[1])
    for mode in ("single", "hot"):
        states = {}
        for triple in "ddd ooo ooc oco occ coo coc cco ccc".split():
            folder = root / f"fixed-{triple}-{mode}"
            assert (folder / "result.json").is_file()
            (save,) = (folder / "storage").glob("*-Scenario.oc2save")
            states[triple] = checkpoint(save)
        for triple, state in states.items():
            assert state == states["ddd"], (mode, triple, state, states["ddd"])
        print(mode, json.dumps(states["ddd"], sort_keys=True))
