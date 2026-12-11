#!/usr/bin/env python3
"""Load desktop-exported S04 sheets in an external original English MGE runtime.

Use a fresh external workspace and an isolated 1280x900 X11 display. All original
runtime files, screenshots and original output stay outside the repository.
Only UI input and ordinary image files are observed; no game memory or code.
"""
import argparse
import ctypes
from datetime import datetime, timezone
import json
import os
from pathlib import Path
import shutil
import subprocess
import time

from PIL import Image
from run_original_pixel_observation import Observation, digest
from run_original_map_interchange import RUNTIME
from run_application_native import WindowAttributes


class Interchange(Observation):
    def windows(self):
        visible = []
        for item in super().windows():
            attributes = WindowAttributes()
            if self.x.x.XGetWindowAttributes(self.x.display, item[0], ctypes.byref(attributes)) and attributes.map_state == 2:
                visible.append(item)
        return visible

    def start(self):
        heralds = self.wait('Civ2 Diplomatic Heralds')
        self.capture('first-run-heralds', heralds); self.key('Return')
        startup = self.wait('Civilization II Multiplayer Gold', (343, 344))
        self.click(startup, 30, 151); self.click(startup, 85, 320)
        self.wait('Select Scenario To Load')
        self.scenario = self.workspace / 'application/scenario/assets/assets.scn'
        self.text('z:' + str(self.scenario).replace('/', '\\')); self.key('Return')
        self.wait('Begin Scenario'); self.key('Return')
        self.wait(size=(686, 184)); self.key('Return')
        self.wait('Select Difficulty Level'); self.key('Return')
        self.wait('Select Gender'); self.key('Return')
        name = self.wait('Please Enter Your Name'); self.click(name, 170, 102)
        self.main = self.wait('Civilization II Multiplayer Gold', (1280, 872))
        time.sleep(1); self.capture('loaded-exported-sheets', self.main)
        self.click(self.main, 300, 10)
        menu = self.wait(size=(250, 340)); self.click(menu, 50, 10)
        confirmation = self.wait('Confirmation')
        self.click(confirmation, 100, 175); self.click(confirmation, 280, 216)
        warning = self.wait('User Warning'); self.click(warning, 460, 512)

    def menu(self, y):
        self.click(self.main, 346, 10)
        menu = self.wait(size=(222, 168)); self.capture('editor-menu-' + str(y), menu); self.click(menu, 50, y)

    def compare(self, name):
        target = self.scenario.parent / (name + '.BMP')
        original = self.workspace / 'input' / target.name
        returned = self.workspace / ('returned-' + target.name)
        shutil.copyfile(target, returned)
        with Image.open(original) as before, Image.open(returned) as after:
            if before.mode != 'P' or after.mode != 'P' or before.size != (640, 480) or after.size != before.size:
                raise AssertionError('Unexpected indexed sheet shape: ' + name)
            differences = [(x, y, before.getpixel((x, y)), after.getpixel((x, y)))
                           for y in range(480) for x in range(640) if before.getpixel((x, y)) != after.getpixel((x, y))]
            # P03/S04 file geometry and indexed drawing, with the capture-key
            # hypothesis independently discriminated by first/center controls.
            left, top, width, height, backdrop = {
                'UNITS': (1, 1, 64, 48, (575, 1)),
                'CITIES': (1, 39, 64, 48, (575, 1)),
                'ICONS': (343, 1, 36, 20, None),
                'TERRAIN1': (1, 1, 64, 32, (575, 50)),
                'TERRAIN2': (1, 67, 64, 32, (575, 50))}[name]
            with Image.open(next(p for p in (self.workspace / 'application').iterdir() if p.name.lower() == 'editorpt.gif')) as sheet:
                back = [sheet.getpixel((backdrop[0] + x, backdrop[1] + y)) if backdrop else 253
                        for y in range(height) for x in range(width)]
            work = []
            for y in range(height):
                for x in range(width):
                    pixel = before.getpixel((left + x, top + y))
                    pixel = 253 if pixel == 255 else pixel  # P03 extraction's logical9→7.
                    work.append(back[y * width + x] if pixel == 253 else pixel)
            if name == 'UNITS' and self.report['unitControl'] != 'none':
                work[0 if self.report['unitControl'] == 'first' else 24 * width + 32] = 0
            work = [253 if value == 255 else value for value in work]
            key = work[0]
            expected = before.copy()
            for y in range(height):
                for x in range(width):
                    i = y * width + x
                    value = key if back[i] == 253 else back[i]
                    if work[i] != key: value = work[i]
                    expected.putpixel((left + x, top + y), value)
            result = {'inputSha256': digest(original), 'returnedSha256': digest(returned),
                      'changedPixels': len(differences), 'firstDifferences': differences[:32],
                      'paletteEqual': before.getpalette() == after.getpalette(),
                      'selectedRectangle': [left, top, width, height], 'sampledKeyLogical': (key + 10) % 256,
                      'matchesSampledKeyCapture': expected.tobytes() == after.tobytes()}
            self.report['roundtrips'][name] = result
            print(name, json.dumps(result), flush=True)
            if not result['matchesSampledKeyCapture'] or not result['paletteEqual']:
                raise AssertionError('Original output differs from the capture-key contract: ' + name)

    def run(self):
        self.start()
        self.menu(139)
        unit = self.wait(size=(582, 428)); self.capture('units-loaded', unit)
        self.click(unit, 74, 157)
        panel = self.wait(size=(424, 382)); self.capture('unit-pixels-loaded', panel)
        self.click(panel, 312, 356)
        if digest(self.scenario.parent / 'UNITS.BMP') != digest(self.workspace / 'input/UNITS.BMP'):
            raise AssertionError('Opening/cancelling changed the exported sheet')
        self.report['unitCancelUnchanged'] = True
        self.click(unit, 74, 157); panel = self.wait(size=(424, 382))
        if self.report['unitControl'] != 'none':
            self.click(panel, 26, 267)
            self.click(panel, *((28, 56) if self.report['unitControl'] == 'first' else (156, 152)))
            self.capture('unit-painted-control', panel)
        self.click(panel, 110, 356); time.sleep(.5)
        self.compare('UNITS'); self.click(unit, 500, 402)
        if any(window == unit for window, _, _ in self.windows()):
            self.capture('unit-after-cancel', unit)
            self.key('Escape')
        self.menu(55)
        city = self.wait(size=(582, 428)); self.capture('cities-loaded', city)
        self.click(city, 74, 157)
        panel = self.wait(size=(424, 382)); self.capture('city-pixels-loaded', panel)
        self.click(panel, 110, 356); time.sleep(.5)
        self.compare('CITIES'); self.click(city, 480, 402)
        self.menu(89)
        improvement = self.wait(size=(582, 428)); self.capture('improvements-loaded', improvement)
        self.click(improvement, 74, 133)
        panel = self.wait(size=(424, 382)); self.capture('improvement-pixels-loaded', panel)
        self.click(panel, 110, 356); time.sleep(.5)
        self.compare('ICONS'); self.click(improvement, 500, 402)
        self.menu(106)
        terrain = self.wait(size=(582, 428)); self.capture('terrain-loaded', terrain)
        self.click(terrain, 74, 157)
        panel = self.wait(size=(424, 382)); self.capture('terrain-pixels-loaded', panel)
        self.click(panel, 110, 356); time.sleep(.5)
        self.compare('TERRAIN1'); self.click(terrain, 505, 92)
        river = self.wait('Select River to Edit', (521, 408)); self.capture('river-choice', river)
        self.click(river, 260, 384)
        panel = self.wait(size=(424, 382)); self.capture('river-pixels-loaded', panel)
        self.click(panel, 110, 356); time.sleep(.5)
        self.compare('TERRAIN2'); self.click(terrain, 500, 402)
        self.capture('completed-editors', self.main)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('installation', 'wine', 'scenario', 'units', 'sheets', 'workspace'):
        parser.add_argument('--' + name, type=Path, required=True)
    parser.add_argument('--unit-control', choices=('none', 'first', 'center'), default='none')
    args = parser.parse_args()
    repository = Path(__file__).resolve().parents[2]
    for name in ('installation', 'wine', 'scenario', 'units', 'sheets', 'workspace'):
        setattr(args, name, getattr(args, name).resolve())
    if (args.workspace.exists() or args.workspace.is_relative_to(repository)
            or args.workspace.is_relative_to(args.installation) or args.installation.is_relative_to(repository)):
        parser.error('Use an external installation and a new external workspace')
    sheets = {name: args.sheets / (name + '.BMP') for name in ('ICONS', 'CITIES', 'TERRAIN1', 'TERRAIN2')}
    sheets['UNITS'] = args.units
    for path in sheets.values():
        with Image.open(path) as image:
            if image.mode != 'P' or image.size != (640, 480):
                parser.error('Expected an indexed 640x480 exported sheet: ' + str(path))
    selected = [p for p in args.installation.iterdir() if p.is_file()
                and (p.name.lower() in RUNTIME | {'civ2.exe'} or p.suffix.lower() in ('.txt', '.gif'))]
    names = [p.name.lower() for p in selected]
    if len(names) != len(set(names)) or not (RUNTIME | {'civ2.exe', 'editorpt.gif'}).issubset(names):
        parser.error('Missing or case-ambiguous original runtime/content files')
    args.workspace.mkdir(parents=True)
    app = args.workspace / 'application'; app.mkdir()
    scenario = app / 'scenario/assets/assets.scn'; scenario.parent.mkdir(parents=True)
    inputs = args.workspace / 'input'; inputs.mkdir()
    report = {'schema': 'openciv2-original-asset-interchange/1', 'dateUtc': datetime.now(timezone.utc).isoformat(),
              'provenance': 'independent original executable UI and ordinary output files; no game memory or reconstruction code',
              'installationFiles': {p.name: digest(p) for p in selected}, 'wineSha256': digest(args.wine),
              'scenarioSha256': digest(args.scenario), 'driverSha256': digest(Path(__file__)),
              'inputSheets': {name: {'path': str(path), 'sha256': digest(path)} for name, path in sheets.items()},
              'unitControl': args.unit_control, 'actions': [], 'screenshots': {}, 'roundtrips': {}, 'passed': False}
    for path in selected:
        shutil.copyfile(path, app / path.name)
    for name, path in sheets.items():
        shutil.copyfile(path, scenario.parent / (name + '.BMP'))
        shutil.copyfile(path, inputs / (name + '.BMP'))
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
            observation = Interchange(args.workspace, report); observation.run()
            if any(digest(p) != report['installationFiles'][p.name] for p in selected):
                raise AssertionError('Source installation changed')
            report['passed'] = True
        except Exception as error:
            report['failure'] = repr(error)
            raise
        finally:
            (args.workspace / 'report.json').write_text(json.dumps(report, indent=2) + '\n')
            subprocess.run([str(args.wine.parent / 'wineserver'), '-k'], env=environment, timeout=10)
            if observation: observation.x.close()


if __name__ == '__main__':
    main()
