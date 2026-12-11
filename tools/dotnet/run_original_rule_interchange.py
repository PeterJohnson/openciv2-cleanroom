#!/usr/bin/env python3
"""Observe desktop S04 rule exports in an isolated original English MGE runtime.

Only ordinary files and UI controls are observed. Original binaries, screenshots
and returned files remain in a fresh external workspace. This reuses the
repository's independently authored original-asset observation input driver.
"""
import argparse
from datetime import datetime, timezone
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import time

from run_original_asset_interchange import Interchange
from run_original_map_interchange import RUNTIME
from run_original_pixel_observation import digest


class RuleInterchange(Interchange):
    def run(self):
        self.start()
        rules = self.scenario.parent / 'RULES.TXT'
        before = rule_rows(rules)
        for name, y in [('advances', 38), ('improvements', 89), ('units', 139), ('terrain', 106), ('tribes', 123)]:
            self.menu(y)
            panel = self.wait(size=(582, 428))
            self.capture(name + '-loaded', panel)
            if name == 'units' or name == 'advances' and self.report['advanceInput'] != 'keep':
                # Coordinates observed in the loaded original controls, not from
                # executable structures. Make a real original-authored change.
                self.click(panel, *((234, 234) if name == 'advances' else (175, 306)))
                # These original edit boxes do not implement Ctrl+A. Clear the
                # observed short numeric field using their actual editing keys.
                self.key('End')
                for _ in range(8):
                    self.key('BackSpace')
                self.text('19' if name == 'advances' else '6')
                self.key('Tab')
                self.capture(name + '-edited', panel)
            self.click(panel, 80 if name != 'tribes' else 100, 402)
            time.sleep(.5)
            self.capture(name + '-returned', self.main)
            self.report.setdefault('intermediateAdvanceRows', {})[name] = rule_rows(rules)['CIVILIZE'][0]
        self.menu(72)
        cosmic = self.wait(size=(582, 502)); self.capture('cosmic-loaded', cosmic)
        self.click(cosmic, 80, 476); time.sleep(.5)
        returned = self.workspace / 'returned-RULES.TXT'; shutil.copyfile(rules, returned)
        expected = {name: [row.copy() for row in rows] for name, rows in before.items()}
        if self.report['advanceInput'] != 'keep':
            expected['CIVILIZE'][0][1] = '19'
        expected['UNITS'][0][9] = '6'
        actual = rule_rows(returned)
        differences = [{'section': name, 'row': i, 'expected': row, 'actual': actual[name][i]}
                       for name, rows in expected.items() for i, row in enumerate(rows) if row != actual[name][i]]
        self.report['roundtrip'] = {'returnedSha256': digest(returned), 'rowsCompared': sum(map(len, expected.values())),
                                    'sectionRows': {name: len(rows) for name, rows in expected.items()}, 'differences': differences,
                                    'originalEdits': {'advance0AiValue': self.report['advanceInput'], 'unit0CostRows': 6}}
        if differences:
            raise AssertionError('Original rule output differs from loaded values and accepted edits: ' + str(differences[:3]))


def rule_rows(path):
    """Required F03/S04 counts; text after those rows is retained source tail."""
    counts = {'COSMIC': 22, 'CIVILIZE': 100, 'IMPROVE': 67, 'ENDWONDER': 28,
              'UNITS': 62, 'TERRAIN': 33, 'GOVERNMENTS': 7, 'LEADERS': 21, 'CARAVAN': 16}
    result = {name: [] for name in counts}; section = None
    for line in path.read_text(encoding='cp1252').splitlines():
        line = line.split(';', 1)[0].strip()
        if line.startswith('@'):
            section = line[1:]
        elif line and section in counts and len(result[section]) < counts[section]:
            # Commas delimit names; numeric/reference fields may use spaces.
            first, separator, rest = line.partition(',')
            row = [first.strip(), *re.split(r'[,\s]+', rest.strip())] if separator else [line]
            result[section].append([value for value in row if value])
    if any(len(result[name]) != count for name, count in counts.items()):
        raise ValueError('Missing required complete rule rows')
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('installation', 'wine', 'scenario', 'rules', 'workspace'):
        parser.add_argument('--' + name, type=Path, required=True)
    parser.add_argument('--advance-input', choices=('19', 'keep'), default='keep',
                        help='keep accepts the loaded advance row; 19 diagnoses the separate original numeric-input discrepancy')
    args = parser.parse_args()
    repository = Path(__file__).resolve().parents[2]
    for name in ('installation', 'wine', 'scenario', 'rules', 'workspace'):
        setattr(args, name, getattr(args, name).resolve())
    if (args.workspace.exists() or args.workspace.is_relative_to(repository)
            or args.workspace.is_relative_to(args.installation) or args.installation.is_relative_to(repository)):
        parser.error('Use an external installation and a fresh external workspace')
    selected = [p for p in args.installation.iterdir() if p.is_file()
                and (p.name.lower() in RUNTIME | {'civ2.exe'} or p.suffix.lower() in ('.txt', '.gif'))]
    names = [p.name.lower() for p in selected]
    if len(names) != len(set(names)) or not (RUNTIME | {'civ2.exe', 'rules.txt', 'debug.txt'}).issubset(names):
        parser.error('Missing or case-ambiguous original runtime/content files')
    args.workspace.mkdir(parents=True)
    app = args.workspace / 'application'; app.mkdir()
    scenario = app / 'scenario/assets/assets.scn'; scenario.parent.mkdir(parents=True)
    report = {'schema': 'openciv2-original-rule-interchange/1', 'dateUtc': datetime.now(timezone.utc).isoformat(),
              'provenance': 'independent original executable UI and ordinary output files; no game memory or reconstruction code',
              'installationFiles': {p.name: digest(p) for p in selected}, 'wineSha256': digest(args.wine),
              'scenarioSha256': digest(args.scenario), 'rulesSha256': digest(args.rules), 'driverSha256': digest(Path(__file__)),
              'advanceInput': args.advance_input, 'actions': [], 'screenshots': {}, 'passed': False}
    for path in selected:
        shutil.copyfile(path, app / path.name)
    shutil.copyfile(args.scenario, scenario)
    shutil.copyfile(args.rules, scenario.parent / 'RULES.TXT')
    environment = os.environ.copy()
    environment.update(WINEPREFIX=str(args.workspace / 'prefix'), WINEARCH='win64', WINEDEBUG='-all,err+module',
                       WINEDLLOVERRIDES='mscoree,mshtml=;winemenubuilder.exe=d;winewayland.drv=d')
    environment.pop('WAYLAND_DISPLAY', None)
    observation = None
    with (args.workspace / 'wine.log').open('w') as log:
        subprocess.Popen([str(args.wine), str(next(p for p in app.iterdir() if p.name.lower() == 'civ2.exe'))],
                         cwd=app, env=environment, stdout=log, stderr=subprocess.STDOUT)
        try:
            observation = RuleInterchange(args.workspace, report); observation.run()
            if any(digest(p) != report['installationFiles'][p.name] for p in selected):
                raise AssertionError('Source installation changed')
            report['passed'] = True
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
