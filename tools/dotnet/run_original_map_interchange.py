#!/usr/bin/env python3
"""Opt-in F06 raw-map observation using an external original MGE map editor.

Run on a dedicated X11 display (run_xwayland_virtual.py). No game memory,
reconstruction implementation or executable patching is used. Original runtime
files and screenshots stay in a fresh workspace OUTSIDE this repository.
"""
import argparse
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import platform
import re
import shutil
import struct
import subprocess
import time

from run_application_native import X11


RUNTIME = {
    'civ2map.exe', 'intro.dll', 'tiles.dll', 'civ2art.dll', 'pv.dll',
    'ss.dll', 'mk.dll', 'timerdll.dll', 'wonder.dll', 'cv.dll', 'xdaemon.dll',
}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def map_summary(data):
    # F06 section 4: header, separate start arrays, six-byte tile records.
    if len(data) < 98:
        raise ValueError('Incomplete F06 raw-map header/start arrays')
    header = struct.unpack_from('<7h', data)
    width, height, area = header[:3]
    if width <= 0 or width % 2 or height <= 0 or area != width // 2 * height:
        raise ValueError('This observation requires canonical positive map dimensions')
    if len(data) != 98 + 6 * area:
        raise ValueError('Unexpected F06 raw-map length')
    return {'bytes': len(data), 'sha256': hashlib.sha256(data).hexdigest(),
            'header': list(header), 'startX': list(struct.unpack_from('<21h', data, 14)),
            'startY': list(struct.unpack_from('<21h', data, 56)),
            'tilesSha256': hashlib.sha256(data[98:]).hexdigest()}


class Editor:
    def __init__(self, output, report):
        self.x = X11()
        self.output = output
        self.report = report

    def windows(self):
        tree = subprocess.check_output(['xwininfo', '-root', '-tree'], text=True, timeout=5)
        (self.output / 'windows.txt').write_text(tree)
        return {title: int(handle, 16) for handle, title in re.findall(
            r'(0x[0-9a-f]+) "([^"]+)": \("civ2map\.exe" "civ2map\.exe"\)', tree)}

    def wait(self, title, present=True, timeout=30):
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            windows = self.windows()
            if (title in windows) == present:
                return windows.get(title)
            time.sleep(.1)
        raise TimeoutError(f'Window {title!r} present={present} timed out; inspect windows.txt')

    def capture(self, name, window):
        path = self.output / (name + '.png')
        subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=15)
        self.report['screenshots'][path.name] = digest(path)

    def text(self, value):
        # Only authored ASCII basenames enter the original file chooser.
        if not re.fullmatch('[a-z.]+', value):
            raise ValueError('Expected lowercase ASCII map basename')
        for char in value:
            self.x.key('period' if char == '.' else char)

    def load(self, main, name, stage):
        self.x.chord('Control_L', 'l')
        dialog = self.wait('Select Map To Load')
        self.capture(stage + '-load', dialog)
        self.text(name)
        self.x.key('Return')
        self.wait('Select Map To Load', present=False)
        time.sleep(.5)
        self.capture(stage + '-displayed', main)

    def save(self, main, name, stage):
        self.x.chord('Control_L', 'a')
        dialog = self.wait('Select File Name For Saved Map')
        self.capture(stage + '-save', dialog)
        self.text(name)
        self.x.key('Return')
        self.wait('Select File Name For Saved Map', present=False)
        notice = self.wait('Map Saved')
        self.capture(stage + '-confirmation', notice)
        self.x.key('Return')
        self.wait('Map Saved', present=False)
        deadline = time.monotonic() + 10
        while time.monotonic() < deadline:
            found = [p for p in (self.output / 'application').iterdir() if p.name.lower() == name]
            if found and found[0].stat().st_size:
                time.sleep(.5)
                self.capture(stage + '-saved', main)
                return found[0]
            time.sleep(.1)
        raise TimeoutError('Original editor did not write ' + name)


def observe(args, report):
    app = args.workspace / 'application'
    app.mkdir()
    selected = {}
    for path in args.installation.iterdir():
        if path.is_file() and (path.name.lower() in RUNTIME or path.suffix.lower() in ('.txt', '.gif')):
            if path.name.lower() in selected:
                raise ValueError('Case-ambiguous installation file: ' + path.name)
            selected[path.name.lower()] = path
    missing = RUNTIME - selected.keys()
    if missing:
        raise ValueError('Missing original runtime files: ' + ', '.join(sorted(missing)))
    report['installationFiles'] = {p.name: digest(p) for p in selected.values()}
    for path in selected.values():
        shutil.copyfile(path, app / path.name)
    source = args.map.read_bytes()
    report['input'] = map_summary(source)
    (app / 'input.mp').write_bytes(source)
    environment = os.environ.copy()
    environment.update(WINEPREFIX=str(args.workspace / 'prefix'), WINEARCH='win64',
                       WINEDEBUG='-all,err+module',
                       WINEDLLOVERRIDES='mscoree,mshtml=;winemenubuilder.exe=d;winewayland.drv=d')
    environment.pop('WAYLAND_DISPLAY', None)
    editor = None
    process = None
    with (args.workspace / 'wine.log').open('w') as log:
        try:
            process = subprocess.Popen([str(args.wine), str(app / selected['civ2map.exe'].name)],
                                       cwd=app, env=environment, stdout=log, stderr=subprocess.STDOUT)
            editor = Editor(args.workspace, report)
            # Observed English original first-run UI. Unexpected dialogs fail;
            # no guessed responses are sent to unknown windows.
            herald = editor.wait('Civ2 Diplomatic Heralds', timeout=60)
            editor.capture('first-run-heralds', herald)
            editor.x.key('Return')  # Original default: turn off heralds.
            size = editor.wait('Select Size of World')
            editor.capture('initial-size', size)
            editor.x.key('Return')  # Original default normal blank world.
            editor.wait('Select Size of World', present=False)
            main = editor.wait('Civilization II Map Editor')
            editor.x.wait_placement(main)
            editor.load(main, 'input.mp', 'export')
            returned = editor.save(main, 'roundtrip.mp', 'export')
            report['roundtrip'] = map_summary(returned.read_bytes())
            if returned.read_bytes() != source:
                raise ValueError('Original map-editor output differs from the cleanroom export')
            # Explicitly load the original output and save under another name.
            editor.load(main, 'roundtrip.mp', 'reload')
            repeated = editor.save(main, 'reloaded.mp', 'reload')
            report['reloaded'] = map_summary(repeated.read_bytes())
            if repeated.read_bytes() != source:
                raise ValueError('Original reloaded output differs from the cleanroom export')
            report['checks'] = ['original-load-save-exact', 'original-reload-save-exact',
                                'source-installation-files-unchanged']
            if any(digest(path) != report['installationFiles'][path.name] for path in selected.values()):
                raise ValueError('Source installation changed during observation')
        finally:
            # This prefix was created exclusively for this invocation.
            subprocess.run([str(args.wine.with_name('wineserver')), '-k'], env=environment,
                           stdout=log, stderr=subprocess.STDOUT, timeout=10, check=True)
            if process is not None:
                process.wait(timeout=10)
            if editor is not None:
                editor.x.close()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--installation', type=Path, required=True)
    parser.add_argument('--wine', type=Path, required=True)
    parser.add_argument('--map', type=Path, required=True)
    parser.add_argument('--workspace', type=Path, required=True)
    args = parser.parse_args()
    for key in ('installation', 'wine', 'map', 'workspace'):
        setattr(args, key, getattr(args, key).resolve())
    repository = Path(__file__).resolve().parents[2]
    if args.workspace.is_relative_to(repository) or args.installation.is_relative_to(repository):
        parser.error('Original installation and observation workspace must be outside the repository')
    if args.workspace.is_relative_to(args.installation):
        parser.error('The observation workspace must not be inside the source installation')
    args.workspace.mkdir(parents=True, exist_ok=False)
    report = {'schemaVersion': 1, 'passed': False,
              'evidence': 'independent-original-program-observation',
              'scope': 'One F06 raw map loaded/saved and reloaded/saved in the original map editor',
              'utc': datetime.now(timezone.utc).isoformat(), 'platform': platform.platform(),
              'driverSha256': digest(Path(__file__)),
              'x11HelperSha256': digest(Path(__file__).with_name('run_application_native.py')),
              'wineVersion': subprocess.check_output([str(args.wine), '--version'], text=True).strip(),
              'wineSha256': digest(args.wine), 'mapSource': str(args.map),
              'installationSource': str(args.installation), 'screenshots': {}}
    try:
        observe(args, report)
        report['passed'] = True
    except (OSError, ValueError, RuntimeError, subprocess.SubprocessError) as error:
        report['error'] = str(error)
    (args.workspace / 'report.json').write_text(json.dumps(report, indent=2) + '\n')
    print(json.dumps({'passed': report['passed'], 'report': str(args.workspace / 'report.json'),
                      'error': report.get('error')}))
    return 0 if report['passed'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
