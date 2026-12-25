#!/usr/bin/env python3
"""Measure a verified Mac ZIP on an idle foreground desktop. Moves the pointer and clicks."""
import argparse
import json
from pathlib import Path
import subprocess
import tempfile
import time

from measure_cli import BUDGET_PATH, quantile
from package_desktop_macos import RID, graphics_root, host_rid, sha
from run_application import validate


def extract(archive, root):
    subprocess.run(['ditto', '-x', '-k', archive, root], check=True)
    installation = root / 'OpenCiv2'
    if installation.is_dir():
        installation = installation.rename(root / 'Moved game 京都')
    else:
        installation = root
    return installation / 'OpenCiv2.app'


def measure(app, home, driver):
    state = home / 'state.json'
    graphics = graphics_root(app)
    command = [app / 'Contents/MacOS/OpenCiv2.Desktop', '--game', 'riverbend',
               '--assets', graphics / 'assets', '--fonts', graphics / 'fonts',
               '--observe', state, '--storage-directory', home / 'storage',
               '--renderer-settings', home / 'renderer.json']
    empty = home / 'empty'
    empty.mkdir()
    env = dict(PATH='/usr/bin:/bin', HOME=str(home), DOTNET_ROOT=str(empty), DOTNET_ROOT_ARM64=str(empty))
    start = time.perf_counter()
    process = subprocess.Popen(command, cwd=home, env=env)
    try:
        def wait(test):
            deadline = time.monotonic() + 30
            while time.monotonic() < deadline:
                if process.poll() is not None:
                    raise RuntimeError('Desktop exited during measurement')
                if state.exists():
                    value = json.loads(state.read_text())
                    if test(value):
                        return value
                time.sleep(.005)
            raise TimeoutError('Desktop readiness or input timeout')

        def enabled(value, name):
            box = value.get('controls', {}).get(name, {})
            return box.get('enabled') and box.get('width', 0) > 0 and box.get('height', 0) > 0

        wait(lambda s: s.get('contentLoaded') and s.get('map', {}).get('composition')
             and enabled(s, 'send') and s.get('observer') == '1'
             and [u['slot'] for u in s.get('units', [])] == ['0', '1', '2'])
        ready = (time.perf_counter() - start) * 1000
        identity = json.loads(state.with_suffix('.json.identity.json').read_text())
        inputs = len(validate(identity))
        time.sleep(1)
        rss = []
        for _ in range(10):
            rss.append(int(subprocess.check_output(['ps', '-o', 'rss=', '-p', str(process.pid)])) * 1024)
            time.sleep(.1)
        if min(rss) <= 0:
            raise ValueError('Missing idle RSS')

        def press(x, y):
            subprocess.run([driver, str(process.pid), str(x), str(y)], check=True, timeout=10)

        def click(name):
            value = wait(lambda s: enabled(s, name))
            box = value['controls'][name]
            time.sleep(.18)
            press(box['x'] + box['width'] / 2, box['y'] + box['height'] / 2 - value['height'])

        press(110, 14)  # Focus the title bar.
        time.sleep(.3)
        click('send')
        wait(lambda s: s.get('status') == 'AwaitingInteraction')
        click('confirm')
        done = wait(lambda s: s.get('status') == 'Completed')
        if not done['changed'] or done['effects'] != 1:
            raise ValueError('Riverbend command did not produce one effect')
        press(16, 14)  # Standard close button.
        if process.wait(timeout=10) != 0:
            raise RuntimeError('Unclean desktop exit')
        return dict(readyMs=ready, idleRssBytes=rss, compiledInputs=inputs, effects=done['effects'])
    finally:
        if process.poll() is None:
            process.terminate()
            process.wait(timeout=10)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('--report', type=Path, required=True)
    parser.add_argument('--repeat', action='store_true', help='Use one extraction and three warmups')
    args = parser.parse_args()
    if host_rid() != RID:
        parser.error('Run on Apple silicon with native Python')
    archive = args.archive.resolve()
    digest = sha(archive)
    if archive.with_suffix('.zip.sha256').read_text().strip() != digest + '  ' + archive.name:
        raise ValueError('Archive checksum mismatch')

    samples = []
    warmups = 3 if args.repeat else 0
    with tempfile.TemporaryDirectory(prefix='Mac launch 試 ') as work:
        root = Path(work).resolve()
        driver = root / 'input'
        subprocess.run(['xcrun', 'swiftc', Path(__file__).with_name('desktop_macos_input.swift'),
                        '-o', driver], check=True)
        installed = extract(archive, root) if args.repeat else None
        for index in range(warmups + 15):
            with tempfile.TemporaryDirectory(dir=root) as directory:
                home = Path(directory) / 'profile'
                home.mkdir()
                sample = measure(installed or extract(archive, Path(directory)), home, driver)
                samples.append(dict(iteration=index, warmup=index < warmups, **sample))
                print(index, round(sample['readyMs'], 1), max(sample['idleRssBytes']) / 2**20, flush=True)

    limits = json.loads(BUDGET_PATH.read_text())['desktop']
    rows = samples[warmups:]
    ms = [s['readyMs'] for s in rows]
    peak = max(max(s['idleRssBytes']) for s in rows) / 2**20
    passed = max(ms) <= limits['readyMs'] and peak <= limits['idleRssMiB']
    report = dict(archive=archive.name, sha256=digest, freshExtraction=not args.repeat, limits=limits,
                  medianMs=quantile(ms, .5), p95Ms=quantile(ms, .95), maxMs=max(ms),
                  maxIdleRssMiB=peak, withinBudgets=passed, samples=samples)
    args.report.write_text(json.dumps(report, indent=2) + '\n')
    if not passed:
        raise SystemExit('Desktop startup or idle RSS exceeded budget')


if __name__ == '__main__':
    main()
