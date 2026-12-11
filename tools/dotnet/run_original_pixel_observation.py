#!/usr/bin/env python3
"""Observe S04 pixel OK/Cancel through an external English MGE installation.

Requires Pillow and an isolated 1280x900 X11 display (run_xwayland_virtual.py).
Use the INTEROP.SCN produced by DesktopEventInterchangeChecks. Original runtime,
images and screenshots remain in a fresh workspace outside this repository.
No executable patching, memory access or reconstructed game code is used.
"""
import argparse
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import time

from PIL import Image
from run_application_native import X11
from run_original_map_interchange import RUNTIME


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


class Observation:
    def __init__(self, workspace, report):
        self.x = X11()
        self.workspace = workspace
        self.report = report

    def windows(self):
        tree = subprocess.check_output(['xwininfo', '-root', '-tree'], text=True, timeout=5)
        (self.workspace / 'windows.txt').write_text(tree)
        found = []
        for line in tree.splitlines():
            match = re.search(r'(0x[0-9a-f]+) (?:"([^"]*)"|\(has no name\)): '
                              r'\("civ2.exe" "civ2.exe"\)\s+(\d+)x(\d+)\+', line)
            if match:
                found.append((int(match[1], 16), match[2] or '', (int(match[3]), int(match[4]))))
        return found

    def wait(self, title=None, size=None, timeout=30):
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            for window, actual_title, actual_size in reversed(self.windows()):
                if (title is None or title == actual_title) and (size is None or size == actual_size):
                    return window
            time.sleep(.1)
        raise TimeoutError(f'Original window title={title!r}, size={size}; inspect windows.txt')

    def capture(self, name, window):
        path = self.workspace / (name + '.png')
        subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
        self.report['screenshots'][path.name] = digest(path)

    def click(self, window, x, y):
        self.report['actions'].append({'click': [window, x, y]})
        # Forcing input focus onto a Wine transient menu dismisses it. Use genuine
        # pointer motion/button input and let the native window manager own focus.
        self.x.move(window, x + 1, y + 1)
        self.x.button(1, 1)
        self.x.button(1, 0)
        time.sleep(.35)

    def key(self, name):
        self.report['actions'].append({'key': name})
        self.x.key(name)
        time.sleep(.25)

    def text(self, value):
        if not re.fullmatch(r'[a-zA-Z0-9_ .:/\\-]+', value):
            raise ValueError('The original chooser driver requires an ASCII workspace path')
        self.report['actions'].append({'text': value})
        for char in value:
            if char == ':':
                self.x.chord('Shift_L', 'semicolon')
            elif char == '_':
                self.x.chord('Shift_L', 'minus')
            elif char.isupper():
                self.x.chord('Shift_L', char.lower())
            else:
                self.x.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash', '\\': 'backslash'}.get(char, char))

    def paint(self, panel, name):
        self.click(panel, 385, 112)  # Clear to the original unit backdrop.
        self.click(panel, 350, 112)  # Eyedropper.
        self.click(panel, 48, 80)    # Source (5,6): file 255, logical 9.
        self.click(panel, 156, 80)   # Target (32,6): backdrop file 253, logical 7.
        for palette, point in [((26, 267), (172, 80)), ((398, 327), (188, 80)),
                               ((110, 267), (204, 80)), ((134, 267), (220, 80))]:
            self.click(panel, *palette)
            self.click(panel, *point)
        self.capture(name, panel)

    def run(self):
        heralds = self.wait('Civ2 Diplomatic Heralds')
        self.capture('first-run-heralds', heralds)
        self.key('Return')  # Default is off; this experiment does not use video.
        startup = self.wait('Civilization II Multiplayer Gold', (343, 344))
        self.click(startup, 30, 151)
        self.click(startup, 85, 320)
        self.wait('Select Scenario To Load')
        scenario = self.workspace / 'application/scenario/pixels/pixels.scn'
        self.text('z:' + str(scenario).replace('/', '\\'))
        self.key('Return')
        self.wait('Begin Scenario'); self.key('Return')
        self.wait(size=(686, 184)); self.key('Return')  # tribes 0
        self.wait('Select Difficulty Level'); self.key('Return')
        self.wait('Select Gender'); self.key('Return')
        name = self.wait('Please Enter Your Name')
        self.click(name, 170, 102)
        main = self.wait('Civilization II Multiplayer Gold', (1280, 872))
        time.sleep(1)
        self.click(main, 300, 10)
        menu = self.wait(size=(250, 340)); self.click(menu, 50, 10)
        confirmation = self.wait('Confirmation')
        self.click(confirmation, 100, 175); self.click(confirmation, 280, 216)
        warning = self.wait('User Warning'); self.click(warning, 460, 512)
        self.click(main, 346, 10)
        menu = self.wait(size=(222, 168))
        self.capture('admitted-editor-menu', menu); self.click(menu, 50, 139)
        unit = self.wait(size=(582, 428)); self.capture('units-editor', unit)
        # A no-edit OK produces the original writer's baseline, including its
        # reserved palette bytes and all other sprites/marker rows.
        self.click(unit, 74, 157)
        panel = self.wait(size=(424, 382)); self.click(panel, 110, 356)
        sheet = scenario.parent / 'UNITS.BMP'
        time.sleep(.5)
        before = self.workspace / 'before.bmp'; shutil.copyfile(sheet, before)
        self.report['beforeSha256'] = digest(before)
        self.click(unit, 74, 157)
        panel = self.wait(size=(424, 382)); self.paint(panel, 'cancel-draft')
        self.click(panel, 312, 356); time.sleep(.5)
        self.report['cancelSha256'] = digest(sheet)
        if digest(sheet) != digest(before):
            raise AssertionError('Cancel changed the existing sheet')
        self.click(unit, 74, 157)
        panel = self.wait(size=(424, 382)); self.paint(panel, 'accepted-draft')
        self.click(panel, 110, 356); time.sleep(.5)
        accepted = self.workspace / 'accepted.bmp'; shutil.copyfile(sheet, accepted)
        self.report['acceptedSha256'] = digest(accepted)
        self.capture('accepted-unit', unit)
        with Image.open(accepted) as image, Image.open(before) as baseline, Image.open(self.workspace / 'application/EDITORPT.GIF') as backdrop:
            points = [(32, 6), (36, 6), (40, 6), (44, 6), (48, 6)]
            samples = [image.getpixel((1 + x, 1 + y)) for x, y in points]
            differences = [(x, y, image.getpixel((1 + x, 1 + y))) for y in range(48) for x in range(64)
                           if image.getpixel((1 + x, 1 + y)) != backdrop.getpixel((575 + x, 1 + y))]
            other_equal = all(image.getpixel((x, y)) == baseline.getpixel((x, y))
                              for y in range(480) for x in range(640) if not (1 <= x < 65 and 1 <= y < 49))
            palette_equal = image.getpalette() == baseline.getpalette()
            if samples != [253, 0, 191, 7, 9] or differences != [(36, 6, 0), (40, 6, 191), (44, 6, 7), (48, 6, 9)] or not other_equal or not palette_equal:
                raise AssertionError((samples, differences, other_equal, palette_equal))
            self.report['output'] = {'mode': image.mode, 'size': image.size, 'samplePoints': points, 'fileIndices': samples,
                                     'logicalIndices': [(value + 10) % 256 for value in samples],
                                     'onlyDifferencesFromBackdrop': differences, 'otherSheetPixelsUnchanged': other_equal,
                                     'paletteEqual': palette_equal}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ('installation', 'wine', 'scenario', 'workspace'):
        parser.add_argument('--' + option, type=Path, required=True)
    args = parser.parse_args()
    repository = Path(__file__).resolve().parents[2]
    for name in ('installation', 'wine', 'scenario', 'workspace'):
        setattr(args, name, getattr(args, name).resolve())
    if (args.workspace.exists() or args.workspace.is_relative_to(repository)
            or args.workspace.is_relative_to(args.installation) or args.installation.is_relative_to(repository)):
        parser.error('Use an external installation and a new external workspace')
    args.workspace.mkdir(parents=True)
    app = args.workspace / 'application'; app.mkdir()
    selected = [p for p in args.installation.iterdir() if p.is_file()
                and (p.name.lower() in RUNTIME | {'civ2.exe'} or p.suffix.lower() in ('.txt', '.gif'))]
    names = [p.name.lower() for p in selected]
    if len(names) != len(set(names)) or not (RUNTIME | {'civ2.exe', 'editorpt.gif'}).issubset(names):
        parser.error('Missing or case-ambiguous original runtime/content files')
    report = {'schema': 'openciv2-original-pixel-observation/1', 'dateUtc': datetime.now(timezone.utc).isoformat(),
              'provenance': 'independent original executable UI and ordinary output files; no game memory or reconstruction code',
              'installationFiles': {p.name: digest(p) for p in selected}, 'wineSha256': digest(args.wine),
              'scenarioSha256': digest(args.scenario), 'driverSha256': digest(Path(__file__)),
              'actions': [], 'screenshots': {}, 'passed': False}
    for source in selected:
        shutil.copyfile(source, app / source.name)
    # Use a fixed spelling only inside this fresh workspace.
    backdrop = next(p for p in app.iterdir() if p.name.lower() == 'editorpt.gif')
    if backdrop.name != 'EDITORPT.GIF':
        backdrop.rename(app / 'EDITORPT.GIF')
    scenario = app / 'scenario/pixels/pixels.scn'; scenario.parent.mkdir(parents=True)
    shutil.copyfile(args.scenario, scenario)
    environment = os.environ.copy()
    environment.update(WINEPREFIX=str(args.workspace / 'prefix'), WINEARCH='win64', WINEDEBUG='-all,err+module',
                       WINEDLLOVERRIDES='mscoree,mshtml=;winemenubuilder.exe=d;winewayland.drv=d')
    environment.pop('WAYLAND_DISPLAY', None)
    observation = None
    with (args.workspace / 'wine.log').open('w') as log:
        subprocess.Popen([str(args.wine), str(next(p for p in app.iterdir() if p.name.lower() == 'civ2.exe'))],
                         cwd=app, env=environment, stdout=log, stderr=subprocess.STDOUT)
        try:
            observation = Observation(args.workspace, report)
            observation.run()
            report['passed'] = True
            print(json.dumps(report['output']))
        except Exception as error:
            report['failure'] = repr(error)
            raise
        finally:
            (args.workspace / 'report.json').write_text(json.dumps(report, indent=2) + '\n')
            subprocess.run([str(args.wine.parent / 'wineserver'), '-k'], env=environment, timeout=10)
            if observation:
                observation.x.close()


if __name__ == '__main__':
    main()
