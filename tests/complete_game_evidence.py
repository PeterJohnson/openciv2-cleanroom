#!/usr/bin/env python3
"""Mutation checks for a real complete-game receipt, including recorded replay.

These test receipt admission, not gameplay or classic-file validation. The latter
subprocess is replaced with a passing structural response so each mutation need
not invoke the CLI hundreds of times. Run check_generated_game.py separately with
the actual CLI to validate every settled save.
"""
import argparse
import copy
import json
from pathlib import Path
import subprocess
import sys
import tempfile
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'tools/dotnet'))
import check_generated_game as checker


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('receipt', type=Path)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    original = json.loads(args.receipt.read_text())
    assert original.get('recordReplay') is True, 'Use a real recorded complete-game receipt'
    checks = []

    def structural_response(command, **_):
        assert command[:2] == ['structural-validation-stub', 'validate']
        path = Path(command[2])
        return subprocess.CompletedProcess(command, 0, json.dumps({
            'source': {'sha256': checker.identity.sha(path)},
            'validation': {'status': 'passed-available-checks'}, 'diagnostics': []}), '')

    with tempfile.TemporaryDirectory(prefix='oc2-game-evidence-') as directory:
        receipt = Path(directory) / 'game.json'
        for suffix in ('.HALLFAME.DAT', '.SAV', '.oc2replay', '.replayed.SAV'):
            Path(str(receipt) + suffix).symlink_to(Path(str(args.receipt) + suffix).resolve())

        def run(report):
            receipt.write_text(json.dumps(report))
            with patch.object(checker.subprocess, 'run', side_effect=structural_response):
                return checker.check(receipt, ['structural-validation-stub'], require_replay=True)

        assert run(original)['replay'] is not None

        def reject(name, mutate, message):
            changed = copy.deepcopy(original)
            mutate(changed)
            try:
                run(changed)
            except ValueError as error:
                assert message in str(error), (name, str(error))
            else:
                raise AssertionError('Accepted invalid receipt: ' + name)
            checks.append(name)

        def row(report, name):
            return next(c for c in report['checks'] if c['name'] == name)

        def rounds(report):
            return [c for c in report['checks'] if c['name'].startswith('human-ai-round-')]

        reject('resumed-segment', lambda r: r.update(scope='resumed-segment'), 'completed new game')
        reject('bounded-run', lambda r: r.update(requireOutcome=False), 'completed new game')
        reject('unfinished-game', lambda r: r.update(ended=False), 'completed new game')
        reject('missing-round', lambda r: r['checks'].remove(rounds(r)[1]), 'misnumbered full-round')
        reject('failed-command', lambda r: rounds(r)[0]['state']['command'].update(Status=5), 'not completed')
        reject('missing-score-report', lambda r: r.update(decisions=[d for d in r['decisions']
               if d['spec']['Prompt'].split('\n')[0] != 'Civilization score']), 'Missing ending report')
        def reorder(report):
            history = next(d for d in reversed(report['decisions']) if d['spec']['Prompt'].split('\n')[0] == 'Power history')
            rating = next(d for d in reversed(report['decisions']) if d['spec']['Prompt'].split('\n')[0] == 'Civilization rating')
            history['spec']['Prompt'], rating['spec']['Prompt'] = rating['spec']['Prompt'], history['spec']['Prompt']
        reject('reordered-ending', reorder, 'out of order')
        reject('missing-hall-effect', lambda r: rounds(r)[-1]['state']['command'].update(Committed=[
            e for e in rounds(r)[-1]['state']['command']['Committed'] if e['Name'] != 'hall.saved']), 'Missing committed ending')
        reject('changed-settled-save', lambda r: row(r, 'initial-settled-save').update(sha256='0' * 64), 'Settled save changed')
        reject('missing-replay-declaration', lambda r: r.pop('recordReplay'), 'recorded complete game')
        reject('false-replay-declaration', lambda r: r.update(recordReplay=False), 'recorded complete game')
        reject('nonboolean-replay-declaration', lambda r: r.update(recordReplay='true'), 'Invalid replay declaration')
        reject('missing-replay-result', lambda r: r['checks'].remove(row(r, 'native-record-replay-save-equality')), 'successful replay check')
        reject('duplicate-replay-result', lambda r: r['checks'].append(copy.deepcopy(row(r, 'native-record-replay-save-equality'))), 'successful replay check')
        reject('changed-capsule', lambda r: row(r, 'native-record-replay-save-equality').update(capsuleSha256='0' * 64), 'Replay capsule changed')
        reject('changed-replayed-save', lambda r: row(r, 'native-record-replay-save-equality').update(saveSha256='0' * 64), 'Replayed save differs')
        reject('failed-close', lambda r: row(r, 'native-close').update(exitCode=2), 'clean native close')

    args.output.write_text(json.dumps({'format': 'openciv2-complete-game-rejections/1',
        'nativeReceipt': str(args.receipt), 'nativeSha256': checker.identity.sha(args.receipt),
        'checks': checks, 'structuralValidation': 'stubbed; run the actual CLI checker separately',
        'sources': {str(p.relative_to(checker.identity.ROOT)): checker.identity.sha(p) for p in
                    (Path(__file__).resolve(), Path(checker.__file__).resolve())}}, indent=2) + '\n')
    print(f'{len(checks)} complete-game evidence rejection checks passed.')


if __name__ == '__main__':
    main()
