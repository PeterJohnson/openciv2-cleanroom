#!/usr/bin/env python3
"""Observe original Hills/Mountains loading, bulk import, Cancel and sheet output.

Use the authored distinct-palette desktop exports and the same arguments as
run_original_asset_interchange.py. All modified inputs, original runtime and
captures stay in its fresh external workspace. No game memory or source is read.
"""
import argparse
from pathlib import Path
import shutil

from PIL import Image
import run_original_asset_interchange as assets
from run_original_pixel_observation import digest


def rectangle(cell):
    return (1 + 65 * (cell % 8), 67 + 66 * (cell // 16) + 33 * (cell % 16 // 8), 64, 32)


def marker_sheet(source, destination, starts):
    with Image.open(source) as image:
        for bank, first in zip((2, 3), starts):
            for i in range(16):
                x, y, width, height = rectangle(bank * 16 + i)
                image.paste((first + i - 10) % 256, (x, y, x + width, y + height))
        colors = [tuple(image.getpalette()[(first + i - 10) % 256 * 3:((first + i - 10) % 256 + 1) * 3])
                  for first in starts for i in range(16)]
        if image.mode != 'P' or len(set(colors)) != 32:
            raise ValueError('Use authored distinct-palette desktop exports')
        image.save(destination)


class ConnectedTerrain(assets.Interchange):
    def select_terrain(self, row):
        self.click(self.terrain, 360, 60)
        popup = self.wait(size=(160, 116))
        self.key('Home')
        self.click(popup, 50, 10 + 19 * row)
        self.capture(f'selected-row-{row}-{len(self.report["observations"])}', self.terrain)

    def open_variant(self, row, choice):
        self.click(self.terrain, 74, 157)
        chooser = self.wait('Select ' + ('Hill' if row == 4 else 'Mountain') + ' to Edit', (521, 376))
        if choice == 1:
            self.capture(f'chooser-row-{row}-{len(self.report["observations"])}', chooser)
        self.click(chooser, 30 if choice <= 8 else 276, 55 + 33 * (choice if choice <= 8 else choice - 9))
        self.click(chooser, 260, 352)
        return self.wait(size=(424, 382))

    def observe(self, panel, row, choice, phase, source):
        name = f'{phase}-row{row}-variant{choice}'
        self.capture(name, panel)
        with Image.open(self.workspace / (name + '.png')) as captured, Image.open(source) as sheet:
            pixels = captured.convert('RGB')
            colors = {pixels.getpixel((28 + 4 * x, 56 + 4 * y)) for y in range(32) for x in range(64)}
            matches = []
            for cell in range(32, 64):
                x, y, _, _ = rectangle(cell)
                color = tuple(sheet.getpalette()[sheet.getpixel((x, y)) * 3:sheet.getpixel((x, y)) * 3 + 3])
                if colors == {color}:
                    matches.append(cell)
            record = {'phase': phase, 'terrainRow': row, 'choice': choice, 'matchingCells': matches,
                      'canvasColors': sorted(colors), 'canvasPixelsChecked': 2048}
            self.report['observations'].append(record)
            if len(matches) != 1:
                raise AssertionError('Displayed variant does not uniquely match an authored source cell: ' + str(record))
            print(name, matches[0], flush=True)
            return matches[0]

    def scan(self, phase, source):
        result = {}
        for row in (4, 5):
            self.select_terrain(row)
            for choice in range(1, 17):
                panel = self.open_variant(row, choice)
                result[f'{row}/{choice}'] = self.observe(panel, row, choice, phase, source)
                self.click(panel, 312, 356)
        self.report['mappings'][phase] = result
        return result

    def compare_output(self, before, imported, target_cell):
        returned = self.workspace / 'returned-TERRAIN2.BMP'
        shutil.copyfile(self.scenario.parent / 'TERRAIN2.BMP', returned)
        with Image.open(before) as original, Image.open(imported) as source, Image.open(returned) as after:
            expected = original.copy()
            with Image.open(next(p for p in (self.workspace / 'application').iterdir() if p.name.lower() == 'editorpt.gif')) as editor:
                back = [editor.getpixel((575 + x, 50 + y)) for y in range(32) for x in range(64)]
            for cell in range(68):
                left, top, width, height = rectangle(cell) if cell < 64 else (1 + 65 * (cell - 64), 331, 64, 32)
                values = [source.getpixel((left + x, top + y)) for y in range(height) for x in range(width)]
                values = [253 if v == 255 else v for v in values]
                key = 253
                if cell == target_cell:
                    values = [back[i] if v == key else v for i, v in enumerate(values)]
                    values[16 * width + 32] = 0  # Painted logical10.
                    values = [253 if v == 255 else v for v in values]
                    key = values[0]
                for y in range(height):
                    for x in range(width):
                        i = y * width + x
                        value = key if back[i] == 253 else back[i]
                        if values[i] != key:
                            value = values[i]
                        expected.putpixel((left + x, top + y), value)
            result = {'sha256': digest(returned), 'targetCell': target_cell,
                      'allPixelsMatch': expected.tobytes() == after.tobytes(),
                      'rgbPaletteMatches': original.getpalette() == after.getpalette(),
                      'changedPixels': sum(a != b for a, b in zip(original.tobytes(), after.tobytes()))}
            self.report['output'] = result
            if not result['allPixelsMatch'] or not result['rgbPaletteMatches']:
                raise AssertionError('Original output differs from observed target mappings and S04 composition')

    def run(self):
        self.report['schema'] = 'openciv2-original-connected-terrain/1'
        self.report['driverSha256'] = digest(Path(__file__))
        self.report['helperSha256'] = digest(Path(assets.__file__))
        self.report['scope'] = 'Original connected terrain mappings before/after bulk import, retained Cancel effects and exact sheet output'
        self.report['observations'] = []
        self.report['mappings'] = {}
        scenario = self.workspace / 'application/scenario/assets'
        before = self.workspace / 'marked-TERRAIN2.BMP'
        imported = self.workspace / 'marked-TERRAIN4.BMP'
        marker_sheet(self.workspace / 'input/TERRAIN2.BMP', before, (32, 64))
        marker_sheet(self.workspace / 'input/TERRAIN2.BMP', imported, (112, 160))
        shutil.copyfile(before, scenario / 'TERRAIN2.BMP')
        shutil.copyfile(imported, scenario / 'TERRAIN4.BMP')
        self.report['markedInputs'] = {p.name: digest(p) for p in (before, imported)}
        self.start(); self.menu(106)
        self.terrain = self.wait(size=(582, 428))
        initial = self.scan('loaded', before)
        if digest(scenario / 'TERRAIN2.BMP') != digest(before):
            raise AssertionError('Opening/Cancel changed initial sheet')
        self.report['initialCancelUnchanged'] = True
        self.select_terrain(4)
        panel = self.open_variant(4, 1)
        self.click(panel, 385, 150)
        file = self.wait('Import TERRAIN', (420, 239))
        self.click(file, 80, 80)  # Third sorted item: TERRAIN4.BMP; even file required by S04.
        self.click(file, 370, 191)
        picker = self.wait(size=(262, 288)); self.capture('bulk-picker', picker)
        self.click(picker, 130, 262)
        confirmation = self.wait('Warning', (356, 144)); self.capture('bulk-confirmation', confirmation)
        self.click(confirmation, 90, 120)
        panel = self.wait(size=(424, 382))
        self.observe(panel, 4, 1, 'bulk-refreshed', imported)
        self.click(panel, 312, 356)
        later = self.scan('bulk-retained', imported)
        if digest(scenario / 'TERRAIN2.BMP') != digest(before):
            raise AssertionError('Bulk/outer Cancel unexpectedly wrote a sheet')
        self.report['bulkCancelFileUnchanged'] = True
        self.report['loadingAndBulkMappingsEqual'] = initial == later
        if initial != later:
            raise AssertionError('Loading and bulk import have different connected terrain mappings')
        panel = self.open_variant(5, 16)
        self.click(panel, 26, 267); self.click(panel, 156, 120)
        self.capture('painted-mountain16', panel)
        self.click(panel, 110, 356)
        self.compare_output(before, imported, later['5/16'])
        self.click(self.terrain, 500, 402)
        self.capture('completed-connected-terrain', self.main)


if __name__ == '__main__':
    preflight = argparse.ArgumentParser(add_help=False)
    preflight.add_argument('--workspace', type=Path)
    options, _ = preflight.parse_known_args()
    if options.workspace is not None:
        parent = options.workspace.resolve().parent
        while not parent.exists():
            parent = parent.parent
        if shutil.disk_usage(parent).free < 2 * 1024 ** 3:
            preflight.error('The fresh Wine prefix requires at least 2 GiB free on the workspace filesystem')
    assets.Interchange = ConnectedTerrain
    assets.main()
