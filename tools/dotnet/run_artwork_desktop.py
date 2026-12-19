"""Exercise authored P03 artwork via production S01/F06 controls on a private X server."""

import json
from pathlib import Path
import subprocess
import os
import argparse
import ctypes
import hashlib
import time

from PIL import Image, ImageDraw
from run_application_native import X11


def fixture(home, folder, color):
    folder.mkdir()
    data = bytearray((home / "art.scn").read_bytes())
    offset = len(data) - 0x152 - 100
    assert data[offset + 2 : offset + 20] == b"Authored campaign\0"
    data[offset + 90 : offset + 92] = observer.to_bytes(2, "little")
    (folder / "art.scn").write_bytes(data)
    (folder / "art.txt").write_text(
        "@SCENARIO\n@TITLE=The Glass Islands\n^^Find the bright lanterns.\n\n@END\n"
    )
    (folder / "rules.txt").write_bytes(
        (home / "RULES.TXT").read_bytes().replace(b"units 22,", b"Lantern,")
    )
    (folder / "describe.txt").write_text(
        "".join(
            "@@"
            + name
            + "_INDEX\n"
            + "0\n" * count
            + "-2\n@@Lamp\nA beacon on the hills.\n@END\n"
            for name, count in [
                ("ADVANCE", 100),
                ("IMPROVEMENT", 39),
                ("WONDER", 28),
                ("UNIT", 62),
                ("GOVERNMENT", 7),
                ("TERRAIN", 33),
            ]
        )
    )
    sheet = Image.new("P", (640, 480), 0)
    sheet.putpalette(
        [0, 0, 0, *color, 34, 27, 62, 255, 240, 110, 25, 168, 163] + [0] * 753
    )
    draw = ImageDraw.Draw(sheet)
    for i in range(62):
        x, y = 33 + 65 * (i % 9), 25 + 49 * (i // 9)
        draw.ellipse((x - 13, y - 22, x + 13, y + 12), fill=1, outline=2, width=2)
        draw.polygon(
            [(x - 10, y - 5), (x, y - 17), (x + 10, y - 5), (x, y + 7)], fill=3
        )
        draw.rectangle((x - 7, y + 11, x + 7, y + 19), fill=2)
    sheet.save(folder / "uNiTs.GiF", transparency=0, optimize=False)
    (folder / "Units.bmp").write_bytes(b"rejected")
    draw.rectangle((0, 0, 639, 479), fill=0)
    for i in range(11):
        y = 1 + i * 33
        draw.polygon(
            [(1, y + 16), (33, y), (64, y + 16), (33, y + 31)], fill=4, outline=2
        )
    sheet.save(folder / "Terrain1.gif", transparency=0, optimize=False)


def installation(directory):
    fixture(home, directory, (240, 112, 32))
    for name in ("art.scn", "art.txt", "describe.txt", "Units.bmp"):
        (directory / name).unlink()
    sheet = Image.new("P", (640, 480), 0)
    sheet.putpalette(
        [0, 0, 0, 181, 68, 24, 38, 41, 72, 248, 219, 117, 130, 245, 209, 242, 157, 71]
        + [0] * 750
    )
    draw = ImageDraw.Draw(sheet)

    def save(name):
        sheet.save(directory / (name + ".gif"), transparency=0, optimize=False)
        draw.rectangle((0, 0, 639, 479), fill=0)

    for i in range(11):
        for era in range(4):
            x, y = 15 + i * 28, 17 + 31 * era
            draw.rectangle((x - 11, y + 10, x + 11, y + 18), fill=era + 1, outline=2)
            draw.ellipse((x - 9, y - 10, x + 9, y + 11), fill=5, outline=2)
            draw.rectangle((x - 11, y - 10, x + 11, y - 5), fill=4, outline=2)
            for eye in [x - 4, x + 4]:
                draw.ellipse((eye - 1, y, eye + 1, y + 2), fill=2)
        x = 9 + i * 16
        draw.ellipse((x - 7, 137, x + 7, 155), fill=5, outline=2)
        draw.rectangle((x - 7, 155, x + 7, 162), fill=4)
    save("PeOpLe")
    for i in range(6):
        for j in range(8):
            x, y = (33 if j < 4 else 366) + (j % 4) * 65, 39 + i * 49
            draw.rectangle((x - 20, y + 21, x + 20, y + 42), fill=3, outline=2)
            draw.polygon(
                [(x - 23, y + 22), (x, y + 5), (x + 23, y + 22)], fill=1, outline=2
            )
            draw.rectangle((x - 4, y + 30, x + 4, y + 42), fill=2)
    for i in range(8):
        x = 1 + i * 15
        draw.rectangle((x, 423, x + 11, 440), fill=1 + i % 5)
    save("cities")
    for i in range(16):
        x, y = 1 + (i % 8) * 65, 133 + (i // 8) * 33
        for offset in [0, 66, 132]:
            draw.polygon(
                [
                    (x + 7, y + offset + 21),
                    (x + 32, y + offset),
                    (x + 56, y + offset + 21),
                ],
                fill=offset // 66 + 1,
                outline=2,
            )
    save("terrain2")
    for x in range(8, 640, 16):
        for y in range(8, 480, 16):
            draw.ellipse((x - 5, y - 5, x + 5, y + 5), fill=3, outline=2)
    save("icons")
    for name in ("editorpt.gif", "tiles86.gif"):
        (directory / name).write_bytes((directory / "icons.gif").read_bytes())


def pictures(directory):
    # Original geometric fixtures with small, unambiguous color signatures.
    index = {}
    for name, size in [
        ("title", (800, 600)),
        ("setup-0", (96, 64)),
        ("hall", (640, 480)),
        ("house-0", (40, 56)),
        ("house-1", (40, 56)),
        ("house-2", (40, 56)),
        ("house-3", (40, 56)),
        ("panorama-0", (1280, 480)),
        ("leader-0", (137, 168)),
    ]:
        sky = name.startswith(("panorama", "title", "hall"))
        image = Image.new("RGBA", size, (33, 45, 75, 255) if sky else (0, 0, 0, 0))
        draw = ImageDraw.Draw(image)
        w, h = size
        if sky:
            for y in range(h):
                draw.line(
                    [(0, y), (w, y)],
                    fill=(
                        18 + int(70 * y / h),
                        40 + int(70 * y / h),
                        80 + int(65 * y / h),
                    ),
                )
            draw.ellipse(
                (w * 0.74, h * 0.12, w * 0.74 + 80, h * 0.12 + 80), fill=(255, 178, 84)
            )
            for x in range(-140, w, 100):
                draw.polygon(
                    [(x, h * 0.64), (x + 100, h * 0.32), (x + 200, h * 0.64)],
                    fill=(62, 84, 103),
                )
            draw.rectangle((0, h * 0.64, w, h), fill=(27, 87, 106))
            for x in range(15, w, 58):
                draw.line((x, h * 0.79, x + 34, h * 0.79), fill=(77, 162, 172), width=3)
        else:
            draw.rectangle(
                (2, h * 0.4, w - 3, h - 2), fill=(255, 212, 137), outline=(31, 39, 60)
            )
            draw.polygon([(0, h * 0.4), (w / 2, 0), (w, h * 0.4)], fill=(201, 64, 33))
            draw.rectangle((w * 0.38, h * 0.64, w * 0.62, h - 2), fill=(32, 39, 60))
        image.save(directory / (name + ".png"))
        index[name] = name + ".png"
    for i in range(1, 15):
        index["panorama-" + str(i)] = "panorama-0.png"
    (directory / "desktop-art.json").write_text(json.dumps(index))
    return index


def run(label, path, loading=False):
    snapshot = root / (label + ".json")
    command = [
        "dotnet",
        app,
        *([] if classic and not args.with_hd else ["--assets", atlas]),
        "--fonts",
        fonts,
        "--observe",
        str(snapshot),
        "--storage-directory",
        str(storage),
        "--renderer-settings",
        str(root / "renderer.json"),
    ]
    if args.sources:
        if classic and not args.base and not loading:
            command.extend(["--classic-art", str(base)])
        for name, selected in zip(("--sounds", "--civilopedia"), args.sources):
            source = {"c": str(base), "o": "modern", "d": "default"}[selected]
            command.extend([name, "default" if loading else source])
    if args.alder:
        command.extend(["--game", "alder-valley", "--installation-art", str(base)])
        if label == "scenario":
            command.extend(["--scenario-art", str(folder)])
    if args.explicit and not loading:
        command.extend(["--scenario-art", str(root / "override")])
    log = (root / (label + ".log")).open("w")
    command.extend(["--map-renderer", args.renderer])
    process = subprocess.Popen(
        command,
        stdout=log,
        stderr=subprocess.STDOUT,
        env=dict(
            os.environ,
            OC2_TEST_PCM=str(root / (label + ".pcm")),
            OC2_TEST_DEVICE_LOG=str(root / (label + ".device")),
            **({"OC2_TEST_HOLD": "1"} if args.damage == "queue" else {}),
            AVALONIA_GLOBAL_SCALE_FACTOR=str(scale),
        ),
    )
    driver = X11()

    def read():
        try:
            return json.loads(snapshot.read_text())
        except (FileNotFoundError, json.JSONDecodeError):
            return {}

    def wait(test, seconds=20):
        deadline = time.monotonic() + seconds
        while time.monotonic() < deadline:
            if process.poll() is not None:
                raise RuntimeError("Desktop exited")
            state = read()
            if test(state):
                return state
            time.sleep(0.06)
        raise TimeoutError(
            (
                state.get("message"),
                list(state.get("controls", {})),
                (state.get("prompt") or {}).get("Id"),
            )
        )

    def press(box):
        driver.click(
            window,
            {
                k: v * scale if k in ("x", "y", "width", "height") else v
                for k, v in box.items()
            },
        )

    def click(name):
        print(name, flush=True)
        if name in (read().get("menu") or {}):
            driver.play_command(window, wait, name, scale)
            return
        wait(
            lambda s: (s.get("controls", {}).get(name) or {}).get("enabled")
            and s["controls"][name]["height"] > 0
        )
        time.sleep(0.2)
        box = read()["controls"][name]
        # Inspection can push Start and Save below the scroll viewport.
        # Bring the button into view before using its screen coordinates.
        if (
            name in ("scenario", "save-art", "apply-art")
            and (box["y"] + box["height"] + 90) * scale > pixels[1]
        ):
            driver.move(window, pixels[0] // 2, pixels[1] // 2)
            for _ in range(6):
                driver.button(5, 1)
                driver.button(5, 0)
            time.sleep(0.6)
            box = read()["controls"][name]
            capture(name + "-scrolled")
        press(box)

    def enter(name, value):
        click(name)
        driver.chord("Control_L", "a")
        for char in str(value.relative_to(Path.cwd())):
            if char.isupper():
                driver.chord("Shift_L", char.lower())
            else:
                driver.key(
                    {" ": "space", ".": "period", "-": "minus", "/": "slash"}.get(
                        char, char
                    )
                )

    def capture(name):
        time.sleep(0.45)
        target = root / (label + "-" + name + ".png")
        subprocess.run(
            ["import", "-window", str(window), str(target)], check=True, timeout=10
        )
        result = Image.open(target).convert("RGB")
        assert result.size == pixels
        return result

    def open_file(path, loading=False, cancel=False):
        if hotseat:
            click("local")
            click("hotseat-load" if loading else "hotseat-scenario")
        else:
            click("load-game" if loading else "play-scenario")
        if not loading:
            enter("directory", home)
        retry = args.retry_content and not loading
        enter("load-path", (root / "first" / "art.scn") if retry else path)
        if not loading and not cancel:
            click("inspect-art")
            time.sleep(0.5)
            capture(path.parent.name + "-sources")
        click("load" if loading else "scenario")
        if not loading:
            if retry:
                wait(lambda s: (s.get("prompt") or {}).get("Id") == "scenario-briefing")
                capture("first-briefing")
                click("back")
                wait(lambda s: (s.get("prompt") or {}).get("Id") == "scenario-file")
                enter("scenario-path", path)
                click("accept")
            pages = (
                [
                    "scenario-briefing",
                    "scenario-difficulty",
                    "scenario-options",
                    "hotseat-timer",
                    "hotseat-count",
                ]
                + ["scenario-human", "scenario-human-name", "scenario-human-gender"] * 2
                if hotseat
                else [
                    "scenario-" + p
                    for p in [
                        "briefing",
                        "civilization",
                        "difficulty",
                        "gender",
                        "leader",
                    ]
                ]
            )
            for page in pages:
                state = wait(lambda s: (s.get("prompt") or {}).get("Id") == page)
                if page == "scenario-briefing":
                    capture(path.parent.name + "-" + page)
                    if cancel:
                        click("cancel-setup")
                        click("return")
                        return
                if page in ("scenario-civilization", "scenario-human", "hotseat-count"):
                    prompt = state["prompt"]
                    index = next(
                        (
                            i
                            for i, item in enumerate(prompt["Options"])
                            if (
                                item["Label"] == "2"
                                if page == "hotseat-count"
                                else item["Id"] == observer
                            )
                        ),
                        0,
                    )
                    driver.select_setup_option(click, prompt, index)
                click("accept")

    def playable():
        if hotseat:
            for i in range(12):
                state = wait(
                    lambda s: (s.get("handoffControls") or {}).get("continue")
                    or s.get("mapDrawn")
                    and s.get("play")
                )
                if state.get("play"):
                    break
                assert (
                    not state["mapDrawn"]
                    and not state["cities"]
                    and not state["command"]
                )
                capture(f"private-{i}")
                current = (read().get("handoffControls") or {}).get("continue")
                if current and current["enabled"]:
                    if args.content:
                        assert not desktop_content.playback(root / (label + ".pcm"))
                        print("private handoff silent", label, i, flush=True)
                    press(current)
                time.sleep(0.6)
        state = wait(lambda s: s.get("mapDrawn") and s.get("play"))
        for _ in range(10):
            state = wait(
                lambda s: any(
                    v and v["height"] > 0 for v in (s.get("choices") or {}).values()
                )
                or (s.get("play") or {}).get("CanAct")
            )
            if not state.get("choices"):
                break
            time.sleep(0.25)
            choice = next(
                (
                    v
                    for v in (read().get("choices") or {}).values()
                    if v and v["enabled"] and v["height"] > 0
                ),
                None,
            )
            if choice is None:
                continue
            press(choice)
            time.sleep(0.4)
        return state

    try:
        if args.alder:
            wait(lambda s: s and driver.window_for(process.pid), 50)
        else:
            wait(lambda s: s.get("controls", {}).get("play-scenario"), 50)
        window = driver.window_for(process.pid)
        driver.wait_placement(window)
        driver.x.XResizeWindow.argtypes = [
            ctypes.c_void_p,
            ctypes.c_ulong,
            ctypes.c_uint,
            ctypes.c_uint,
        ]
        driver.x.XResizeWindow(driver.display, window, *pixels)
        driver.x.XFlush(driver.display)
        time.sleep(0.8)
        if args.alder:
            colors = {v for k, v in capture("map").getcolors(pixels[0] * pixels[1])}
            orange = (240, 112, 32)
            expected, excluded = (
                (pink, orange) if label == "scenario" else (orange, pink)
            )
            assert expected in colors and excluded not in colors
            print(label, expected)
            return
        if args.content and not loading:
            # A new title normally seeds from the clock. Use the same real
            # Settings control in each process for comparable owner states.
            click("settings")
            click("seed")
            driver.chord("Control_L", "a")
            for digit in "123":
                driver.key(digit)
            click("home")
        if classic and loading and (args.media_settings or not args.sources):
            click("settings")
            click("game-content")
            capture("moved")
            if args.media_settings:
                click("forget-installation")
                capture("forgotten")
            click("home")
            click("home")
        if classic and not loading and not args.sources:
            click("settings")
            click("game-content")
            enter("installation", base)
            if args.media_settings:
                for key in ("sound-mode", "article-mode"):
                    click(key)
                    driver.key("End")
                    driver.key("Return")
            click("verify-installation")
            time.sleep(0.65)
            capture("verified")
            click("art-mode")
            driver.key("Home" if args.base else "End")
            driver.key("Return")
            click("apply-art" if args.temporary else "save-art")
            capture("preferences")
            click("home")
            click("home")
            time.sleep(0.6)
            capture("title")
        open_file(path, loading)
        state = playable()
        assert state["play"]["Units"][0]["Name"] == "Lantern"
        image = capture("map")
        colors = {v for k, v in image.getcolors(pixels[0] * pixels[1])}
        assert (248, 42, 145) in colors
        assert (25, 168, 163) in colors
        print(
            "units",
            len(state["play"]["Units"]),
            "cities",
            len(state["cities"]["Records"]),
            flush=True,
        )
        art = state["artwork"]
        receipts = {s["Source"]: s["Sha256"] for s in art["Sources"]}
        if args.complete:
            assert "scenario/UNITS.BMP" in receipts and all(
                k.startswith(("scenario/", "picture/"))
                or k in {"installation/EDITORPT.GIF", "installation/TILES86.GIF"}
                for k in receipts
            )
        else:
            assert any(
                message.startswith("scenario/UNITS.BMP")
                for message in art["Diagnostics"]
            )
        assert len(receipts) == (8 + len(picture_index) if installation_active else 2)
        for logical, sha in receipts.items():
            layer, name = logical.split("/")
            origin = (
                (root / "offline" if loading else folder)
                if layer == "scenario"
                else (root / "absent" if loading else base)
            )
            if layer == "scenario" and args.explicit:
                origin = root / ("removed" if loading else "override")
            if layer == "picture":
                name = picture_index[name].upper()
            source = next(p for p in origin.iterdir() if p.name.upper() == name)
            assert digest(source) == sha
        checks[label] = dict(
            art=receipts,
            turn=state["play"]["Turn"],
            units=state["play"]["Units"],
            cities=state["cities"]["Records"],
        )
        if (loading and not hotseat) or (args.damage or "").startswith("event-"):
            driver.chord("Control_L", "p")
            wait(lambda s: (s.get("optionFields") or {}).get("options.cancel"))
            capture("graphics")
            press(read()["optionFields"]["options.cancel"]["box"])
            wait(lambda s: not s.get("optionsOpen") and s.get("mapFocused"))
        if loading and not hotseat:
            zoom = state["camera"]["Zoom"]
            driver.key("x")
            wait(lambda s: (s.get("camera") or {}).get("Zoom", zoom) < zoom)
            capture("zoom")
            driver.key("z")
            wait(lambda s: (s.get("camera") or {}).get("Zoom") == zoom)
        if args.content:
            if not loading:
                click("save-native")
                wait(
                    lambda s: native.exists()
                    and s.get("message", "").startswith("Saved")
                )
            if args.retry_content:
                driver.chord("Shift_L", "c")
                wait(lambda s: s.get("findResults"))
                click("find.open")
                wait(lambda s: s.get("cityOpen"))
                assert pink in {
                    v for k, v in capture("city").getcolors(pixels[0] * pixels[1])
                }
                driver.key("Escape")
                wait(lambda s: not s.get("cityOpen"))
            if args.damage == "queue" and not loading:
                trace = root / (label + ".device")
                assert trace.read_text() == "O"
                for enabled in (False, True):
                    driver.chord("Control_L", "o")
                    fields = wait(
                        lambda s: (s.get("optionFields") or {}).get("options.apply")
                    )["optionFields"]
                    assert fields["options.field.0"]["value"] != enabled
                    press(fields["options.field.0"]["box"])
                    wait(
                        lambda s: s["optionFields"]["options.field.0"]["value"]
                        == enabled
                    )
                    press(fields["options.apply"]["box"])
                    wait(lambda s: not s.get("optionsOpen") and s.get("mapFocused"))
                    time.sleep(0.4)
                    assert trace.read_text() == "OC"
                    assert desktop_content.playback(root / (label + ".pcm")) == [3000]
                # Preserve the completed event and both random streams while
                # changing only presentation preferences and device lifetime.
                before = desktop_content.checkpoint(native)
                stamp = native.stat().st_mtime_ns
                click("save-native")
                wait(
                    lambda s: native.stat().st_mtime_ns != stamp
                    and s.get("message", "").startswith("Saved")
                )
                assert desktop_content.checkpoint(native) == before
                print("Mute cycle preserved the owner blocks", flush=True)
            if args.damage == "mute":
                driver.chord("Control_L", "o")
                fields = wait(
                    lambda s: (s.get("optionFields") or {}).get("options.apply")
                )["optionFields"]
                if fields["options.field.0"]["value"]:
                    press(fields["options.field.0"]["box"])
                    wait(
                        lambda s: s["optionFields"]["options.field.0"]["value"] is False
                    )
                press(fields["options.apply"]["box"])
                wait(lambda s: not s.get("optionsOpen") and s.get("mapFocused"))
            selected = args.sources or ("cc" if args.media_settings else "oo")
            desktop_content.base_page(
                root, label, driver, click, wait, capture, selected[1]
            )
            if not loading or not args.replace_content:
                desktop_content.exercise(
                    root,
                    label,
                    driver,
                    click,
                    wait,
                    read,
                    capture,
                    press,
                    args.damage,
                    full=args.catalog is not None,
                )
            if not loading:
                return
        if (
            loading
            and not hotseat
            and not classic
            and (not args.content or args.replace_content)
        ):
            (root / "away").rename(home)
            fixture(home, root / "second", mint)
            if args.content:
                desktop_content.scenario(home, root / "second", second=True)
            else:
                (root / "second" / "rules.txt").unlink()
            for name, color, cancel in [
                ("second", pink, True),
                ("second", mint, False),
                ("offline", pink, False),
            ]:
                click("new-game")
                wait(lambda s: s.get("controls", {}).get("play-scenario"))
                if args.content:
                    earlier = desktop_content.playback(root / (label + ".pcm"))
                open_file(root / name / "art.scn", cancel=cancel)
                state = playable()
                assert state["play"]["Units"][0]["Name"] == (
                    "units 22" if color == mint and not args.content else "Lantern"
                )
                picture = capture("cancel" if cancel else name)
                palette = {v for k, v in picture.getcolors(pixels[0] * pixels[1])}
                assert (
                    color in palette
                    and (mint if color == pink else pink) not in palette
                )
                if args.content:
                    if cancel:
                        assert (
                            desktop_content.playback(root / (label + ".pcm")) == earlier
                        )
                        desktop_content.exercise(
                            root, label, driver, click, wait, read, capture, press
                        )
                    else:
                        desktop_content.exercise(
                            root,
                            label,
                            driver,
                            click,
                            wait,
                            read,
                            capture,
                            press,
                            earlier=earlier,
                            second=name == "second",
                        )
        if loading and not hotseat:
            if classic:
                (root / "absent").rename(base)
            click("new-game")
            wait(lambda s: s.get("controls", {}).get("play-scenario"))
            if classic and not args.base and not args.temporary and not args.media_settings and not args.sources:
                # The profile was opened with a missing installation. Reapply after repair.
                click("settings")
                click("game-content")
                click("art-mode")
                driver.key("End")
                driver.key("Return")
                click("save-art")
                click("home")
                click("home")
            click("start")
            for _ in range(25):
                state = wait(
                    lambda s: s.get("mapDrawn")
                    or (s.get("controls", {}).get("accept") or {}).get("enabled")
                )
                if state.get("mapDrawn"):
                    break
                if (state.get("prompt") or {}).get("Id") == "size":
                    capture("size")
                click("accept")
                time.sleep(0.4)
            wait(lambda s: s.get("mapDrawn"))
            playable()
            picture = capture("ordinary")
            ordinary = (read().get("artwork") or {}).get("Sources", [])
            if (
                classic
                and not args.base
                and not args.temporary
                and not args.media_settings
                and not args.sources
            ):
                assert len(ordinary) == len(picture_index) + 8
                assert all(
                    item["Source"].startswith(("installation/", "picture/"))
                    for item in ordinary
                )
            else:
                assert not ordinary
            if classic:
                base.rename(root / "absent")
            assert not set([pink, mint]).intersection(
                v for k, v in picture.getcolors(pixels[0] * pixels[1])
            )
        if not loading:
            click("save-native")
            wait(lambda s: native.exists() and s.get("message", "").startswith("Saved"))
            time.sleep(0.5)
            if hotseat:
                return
            for key in ("F2", "F4"):
                driver.key(key)
                wait(lambda s: s.get("advisorsOpen"))
                capture(key)
                driver.key("Escape")
                wait(lambda s: not s.get("advisorsOpen"))
                time.sleep(0.35)
            click("single-player.menu/classic.PEDIA/907")
            wait(lambda s: s.get("encyclopediaSelection"))
            driver.chord("Control_L", "f")
            driver.chord("Control_L", "a")
            for key in "lantern":
                driver.key(key)
            state = wait(lambda s: s["encyclopediaSelection"]["count"] == 1)
            press(dict(state["encyclopediaControls"]["topics"], height=30))
            assert pink in {
                v for k, v in capture("pedia").getcolors(pixels[0] * pixels[1])
            }
            driver.key("Escape")
            time.sleep(0.5)
            driver.chord("Shift_L", "c")
            wait(lambda s: s.get("findResults"))
            click("find.open")
            wait(lambda s: s.get("cityOpen"))
            assert pink in {
                v for k, v in capture("city").getcolors(pixels[0] * pixels[1])
            }
            if installation_active:
                press(read()["cityControls"]["view"])
                assert (27, 87, 106) in {
                    v for k, v in capture("panorama").getcolors(pixels[0] * pixels[1])
                }
                driver.key("Escape")
                time.sleep(0.5)
            for name in ["production-tab", "production"]:
                state = wait(
                    lambda s: (s.get("cityControls", {}).get(name) or {}).get(
                        "height", 0
                    )
                    > 0
                )
                time.sleep(0.3)
                press(read()["cityControls"][name])
            wait(lambda s: (s.get("command") or {}).get("Interaction"))
            assert pink in {
                v for k, v in capture("production").getcolors(pixels[0] * pixels[1])
            }
    except Exception:
        if "window" in locals() and process.poll() is None:
            capture("failure")
        raise
    finally:
        process.terminate()
        process.wait(timeout=12)
        log.close()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("output", "probe", "app", "assets", "fonts"):
        parser.add_argument(key, type=Path)
    parser.add_argument("--catalog", choices=["embedded", "external"])
    parser.add_argument("--content", action="store_true")
    parser.add_argument("--replace-content", action="store_true")
    parser.add_argument("--retry-content", action="store_true")
    parser.add_argument("--sources", choices=["dd", "oo", "oc", "co", "cc"])
    parser.add_argument("--media-settings", action="store_true")
    parser.add_argument(
        "--damage",
        choices=[
            "empty",
            "bad",
            "home",
            "free",
            "mute",
            "unreadable",
            "queue",
            "event-bad",
            "event-empty",
            "event-large",
            "event-missing",
            "event-unreadable",
            "event-home",
            "event-free",
        ],
    )
    parser.add_argument("--alder", action="store_true")
    parser.add_argument("--temporary", action="store_true")
    parser.add_argument("--with-hd", action="store_true")
    parser.add_argument(
        "--complete", action="store_true", help="Place all six families in the scenario"
    )
    parser.add_argument("--hotseat", action="store_true")
    parser.add_argument(
        "--explicit",
        action="store_true",
        help="Override the file folder on initial entry",
    )
    parser.add_argument(
        "--classic",
        action="store_true",
        help="Select Classic through Settings and run without HD",
    )
    parser.add_argument(
        "--base",
        choices=["default", "hd"],
        help="Verify the installation but keep Modern as the base",
    )
    parser.add_argument("--width", type=int, choices=[800, 1200], default=1200)
    parser.add_argument("--scale", type=float, choices=[1, 1.5], default=1)
    parser.add_argument("--renderer", choices=["cpu", "gpu"], default="cpu")
    args = parser.parse_args()
    probe, app, atlas, fonts = args.probe, args.app, args.assets, args.fonts
    hotseat, classic, width, scale = args.hotseat, args.classic, args.width, args.scale
    if args.base:
        classic = True
        args.with_hd = True
    if args.complete and (not classic or args.base):
        parser.error("--complete requires --classic")
    installation_active = classic and not args.base
    pixels = round(width * scale), round((600 if width == 800 else 850) * scale)
    root = args.output.resolve()
    checks = {}

    def digest(path):
        return hashlib.sha256(path.read_bytes()).hexdigest()

    root.mkdir()
    home, folder, storage = root / "home", root / "isles", root / "storage"
    observer = int(
        subprocess.check_output(["dotnet", probe, "--desktop-artwork", str(home)])
    )
    native = storage / (
        "Hotseat-Scenario.oc2save" if hotseat else "Single-Scenario.oc2save"
    )
    pink, mint = (248, 42, 145), (95, 245, 35)
    fixture(home, folder, pink)
    base = root / "classic"
    if args.content:
        import desktop_content

        desktop_content.scenario(home, folder)
        if args.catalog:
            desktop_content.full_catalog(
                home, folder, probe, args.catalog == "embedded"
            )
        if args.retry_content:
            fixture(home, root / "first", mint)
            desktop_content.scenario(home, root / "first", second=True)
        if args.damage == "queue":
            catalog = folder / "EVENTS.TXT"
            event = catalog.read_text().split("\n", 1)[1]
            catalog.write_text(
                catalog.read_text() + event.replace("BELL.WAV", "LARGEXPL.WAV") + event
            )
        elif args.damage == "event-free":
            catalog = folder / "EVENTS.TXT"
            catalog.write_text(catalog.read_text().replace("BELL.WAV", "CATAPULT.WAV"))
        elif (args.damage or "").startswith("event-"):
            bell = folder / "SoUnD" / "Bell.WaV"
            if args.damage in ("event-missing", "event-home", "event-unreadable"):
                bell.rename(root / "bell")
                if args.damage == "event-unreadable":
                    bell.mkdir()
                elif args.damage == "event-missing":
                    (home / "SoUnD" / "Bell.WaV").rename(root / "home-bell")
            elif args.damage == "event-large":
                with bell.open("wb") as stream:
                    stream.truncate(64 * 1024 * 1024 + 1)
            else:
                bell.write_bytes(b"broken" if args.damage == "event-bad" else b"")
        elif args.damage and args.damage != "mute":
            for wav in (folder / "SoUnD").iterdir():
                if args.damage == "unreadable":
                    wav.rename(root / wav.name)
                    wav.mkdir()
                elif args.damage in ("home", "free"):
                    wav.rename(root / wav.name)
                else:
                    wav.write_bytes(b"" if args.damage == "empty" else b"broken")
    if args.alder:
        installation(base)
        run("installation", None)
        run("scenario", None)
        raise SystemExit(0)
    if classic:
        installation(base)
        if args.content:
            desktop_content.install(base, folder)
        picture_index = pictures(base)
        if args.complete:
            for file in ("terrain2.gif", "cities.gif", "PeOpLe.gif", "icons.gif"):
                (folder / file).write_bytes((base / file).read_bytes())
            Image.open(folder / "uNiTs.GiF").point(
                lambda index: 253 if index == 0 else index
            ).save(folder / "Units.bmp")
            (folder / "uNiTs.GiF").write_bytes((base / "uNiTs.GiF").read_bytes())
    if args.content:
        path = folder / "describe.txt"
        data = path.read_text()
        path.write_text(
            data[: data.index("@@GOVERNMENT_INDEX")]
            + data[data.index("@@TERRAIN_INDEX") :]
        )
    if args.explicit:
        override = root / "override"
        override.mkdir()
        for file in folder.iterdir():
            if file.suffix.lower() in (".gif", ".bmp"):
                file.rename(override / file.name)
        alternate = root / "alternate"
        fixture(home, alternate, mint)
        (alternate / "uNiTs.GiF").rename(folder / "uNiTs.GiF")
    run("entry", folder / "art.scn")
    if args.explicit:
        override.rename(root / "removed")
    folder.rename(root / "offline")
    home.rename(root / "away")
    if classic:
        base.rename(root / "absent")
    run("recovery", native, True)
    assert checks["entry"] == checks["recovery"]
    if args.content:
        inputs = {
            str(p.relative_to(root)): digest(p)
            for layer in ("away", "offline", "absent", "home", "second", "first")
            for p in (root / layer).rglob("*")
            if p.is_file()
        }
        (root / "inputs.json").write_text(json.dumps(inputs, indent=2))
        for name in ("entry", "recovery"):
            print(name, desktop_content.playback(root / (name + ".pcm")), flush=True)
    hashes = {
        p.name: digest(p)
        for p in [*root.glob("*.png"), *app.parent.glob("OpenCiv2*.dll"), probe, native]
    }
    (root / "result.json").write_text(
        json.dumps(
            dict(args=vars(args), checks=checks, hashes=hashes), default=str, indent=2
        )
    )
