#!/usr/bin/env python3
"""Compare pure-hook in-process measurements with a heap-limited process pilot.

This is a bounded test driver, not gameplay IPC. It does not choose the production
resource model or qualify full-turn, AI or UI overhead.
"""
import argparse
import json
import os
from pathlib import Path
import platform
import statistics
import subprocess
import time

import run_automation as automation


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--assembly', type=Path, required=True)
    parser.add_argument('--report', type=Path, required=True)
    args = parser.parse_args()
    assembly = args.assembly.resolve()
    environment = {key: value for key, value in os.environ.items()
                   if not key.upper().startswith(('DOTNET_GCHEAPHARDLIMIT', 'COMPLUS_GCHEAPHARDLIMIT'))}
    inputs = {}
    for name in ('OpenCiv2.Base', 'OpenCiv2.Contracts', 'OpenCiv2.Automation',
                 'OpenCiv2.AutomationCases', 'OpenCiv2.AutomationProbe'):
        inputs.update(automation.expected_inputs(name))
    inputs.update({p.relative_to(automation.ROOT).as_posix(): automation.identity.sha(p)
                   for p in (automation.ROOT / 'tools/dotnet').glob('*') if p.is_file()})
    artifacts = {str(p): automation.identity.sha(p) for p in sorted(assembly.parent.glob('*'))
                 if p.is_file() and p.suffix != '.pdb'}
    if (not assembly.is_file() or str(args.report.resolve()) in artifacts or
            args.report.resolve() in {automation.ROOT / p for p in inputs}):
        raise ValueError('Missing probe or report would overwrite an input')
    trials = []
    # Interleave modes so all heap-limited measurements do not follow all ordinary ones.
    for trial in range(10):
        limited = trial % 2 == 1
        env = dict(environment)
        if limited:
            env['DOTNET_GCHeapHardLimit'] = '8000000'  # 128 MiB managed heap, not total process memory.
        started = time.perf_counter()
        mode = '--pure-hook-pilot-limited' if limited else '--pure-hook-pilot'
        result = subprocess.run(['dotnet', str(assembly), mode], env=env,
                                capture_output=True, text=True, timeout=20, check=True)
        wall = (time.perf_counter() - started) * 1000
        report = json.loads(result.stdout, object_pairs_hook=automation.identity.unique_object)
        if report['Format'] != 'openciv2-rule-hook-pilot/1':
            raise ValueError('Unexpected pilot format')
        expected = [('cold-compile', 1, 1), ('cold-invoke', 1, 2), ('repeated-invoke', 1000, 2000),
                    ('nested-table-budget', 8, 8), ('closure-table-budget', 8, 8), ('caught-error-budget', 8, 8), ('collision-read-budget', 8, 8),
                    ('array-growth', 8, 8), ('numeric-hash-collisions', 8, 8)]
        if [(r['Name'], r['Calls'], r['Outcomes']) for r in report['Measurements']] != expected:
            raise ValueError('Missing or divergent pilot outcomes')
        for build in report['Build']:
            if build['Sources'] != automation.expected_inputs(build['Assembly']):
                raise ValueError('Stale compiled pilot sources')
        trials.append({'managedHeapLimitBytes': 128 * 1024 * 1024 if limited else None,
                       'processWallMilliseconds': wall, 'measurement': report})
    if any(automation.identity.sha(automation.ROOT / p) != sha for p, sha in inputs.items()):
        raise ValueError('Sources changed during measurement')
    if any(automation.identity.sha(Path(p)) != sha for p, sha in artifacts.items()):
        raise ValueError('Artifacts changed during measurement')
    output = {'format': 'openciv2-rule-hook-process-pilot/1', 'machine': platform.platform(),
              'revision': subprocess.check_output(['git', 'rev-parse', 'HEAD'], text=True).strip(),
              'sources': inputs, 'artifacts': artifacts, 'trials': trials,
              'scope': 'Primitive runtime calls only; no game workload or production IPC qualification.'}
    args.report.parent.mkdir(parents=True, exist_ok=True)
    args.report.write_text(json.dumps(output, indent=2) + '\n')
    for limited in (False, True):
        selected = [t for t in trials if bool(t['managedHeapLimitBytes']) == limited]
        print('128 MiB worker' if limited else 'Ordinary process')
        print('  median whole-process ms:', round(statistics.median(t['processWallMilliseconds'] for t in selected), 3))
        for name, _, _ in expected:
            rows = [next(r for r in t['measurement']['Measurements'] if r['Name'] == name) for t in selected]
            print(' ', name, 'median us/call:', round(statistics.median(r['Milliseconds'] * 1000 / r['Calls'] for r in rows), 3),
                  'median allocated bytes/call:', round(statistics.median(r['AllocatedBytes'] / r['Calls'] for r in rows)))


if __name__ == '__main__':
    main()
