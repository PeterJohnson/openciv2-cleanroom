#!/usr/bin/env python3
"""Verify a completed new-game native receipt and structurally validate its settled saves.

This verifies implementation evidence and the CLI's declared available checks.
It does not establish original-game compatibility or restore a saved RNG stream.
"""
import argparse
import json
from pathlib import Path
import subprocess

from run_application import validate
import write_identity as identity


def require(condition, message):
    if not condition: raise ValueError(message)


def check(receipt, adapter, require_replay=False):
    report = json.loads(receipt.read_text())
    require(report.get('format') == 'openciv2-generated-desktop/1', 'Unknown native receipt')
    require(report.get('scope') == 'new-game' and report.get('requireOutcome') and report.get('ended'),
            'A completed new game, not a resumed segment or bounded run, is required')
    recorded = report.get('recordReplay', False)
    require(type(recorded) is bool, 'Invalid replay declaration')
    require(not require_replay or recorded, 'A recorded complete game is required')
    require(validate(report['identity'], desktop_automation=recorded) == report['compiledSources'], 'Compiled-source manifest differs')
    for field in ('contentInputs', 'invokedArtifacts'):
        for path, digest in report[field].items():
            require(identity.sha(Path(path)) == digest, 'Changed input/artifact: ' + path)
    for path, digest in report['reportingSources'].items():
        require(identity.sha(identity.ROOT / path) == digest, 'Changed reporting source: ' + path)
    checks = report['checks']
    initial = next(c for c in checks if c['name'] == 'generated-human-entry')
    require(initial['state']['play']['CompletedRounds'] == 0, 'Game did not start at its first human boundary')
    rounds = [c for c in checks if c['name'].startswith('human-ai-round-')]
    require(bool(rounds), 'No completed rounds')
    for index, row in enumerate(rounds, 1):
        play = row['state']['play']; command = row['state']['command']
        require(row['name'] == f'human-ai-round-{index}' and play['CompletedRounds'] == index,
                'Missing or misnumbered full-round snapshot')
        require(command['Status'] == 3, 'Round command was not completed')
        require(play['Stopped'] if index == len(rounds) else play['CanAct'] and not play['Stopped'],
                'Invalid player boundary or final stop')
    final = rounds[-1]['state']
    require(any(e['Name'] == 'game.outcome.handled' for e in final['command']['Committed']), 'No handled normal outcome')
    ending = next(c for c in checks if c['name'] == 'normal-ending-reports')
    headings = [d['spec']['Prompt'].split('\n')[0] for d in report['decisions']]
    required_reports = ['Power history', 'Civilization score', 'Civilization rating', 'Hall of Fame']
    for title in required_reports:
        require(title in headings, 'Missing ending report: ' + title)
    report_start = max(i for i, title in enumerate(headings) if title == 'Power history')
    require(headings[report_start:report_start + 4] == required_reports, 'Ending reports are out of order')
    effects = [e['Name'] for e in final['command']['Committed']]
    required_effects = ['civilization.score.prepared', 'civilization.rating.prepared', 'hall.saved', 'game.outcome.handled']
    require(all(name in effects for name in required_effects), 'Missing committed ending effects')
    require([effects.index(name) for name in required_effects] == sorted(effects.index(name) for name in required_effects),
            'Ending effects are out of order')

    hall = Path(str(receipt) + '.HALLFAME.DAT')
    require(identity.sha(hall) == ending['hallSha256'], 'Hall of Fame artifact changed')
    for decision in report['decisions']:
        require(decision['reply'] in decision['spec']['Choices'], 'Reply was not offered')
        if capture := decision.get('capture'):
            require(identity.sha(Path(capture['path'])) == capture['sha256'], 'Ending screenshot changed')
    settled = [next(c for c in checks if c['name'] == 'initial-settled-save'), *[r['save'] for r in rounds]]
    results = []
    for saved in settled:
        path = Path(saved['path']); digest = identity.sha(path)
        require(digest == saved['sha256'] and path.stat().st_size == saved['bytes'], 'Settled save changed: ' + str(path))
        command = [*adapter, 'validate', str(path), '--json']
        result = subprocess.run(command, capture_output=True, text=True, timeout=30)
        require(result.returncode == 0, 'Structural validation failed: ' + str(path) + '\n' + result.stdout + result.stderr)
        decoded = json.loads(result.stdout)
        require(decoded['source']['sha256'] == digest and decoded['validation']['status'] == 'passed-available-checks',
                'Unexpected validator receipt: ' + str(path))
        results.append({'path': str(path), 'sha256': digest, 'validation': decoded['validation'], 'diagnostics': decoded['diagnostics']})
    saved_final = Path(str(receipt) + '.SAV')
    require(identity.sha(saved_final) == settled[-1]['sha256'], 'Final saved game differs from its settled snapshot')
    require(any(c['name'] == 'native-close' and c['exitCode'] == 0 for c in checks), 'No clean native close')
    replay = None
    if recorded:
        matches = [c for c in checks if c['name'] == 'native-record-replay-save-equality']
        require(len(matches) == 1, 'Missing or duplicate successful replay check')
        recorded_check = matches[0]
        capsule = Path(str(receipt) + '.oc2replay')
        replayed = Path(str(receipt) + '.replayed.SAV')
        require(identity.sha(capsule) == recorded_check['capsuleSha256'], 'Replay capsule changed')
        require(identity.sha(replayed) == recorded_check['saveSha256'] == settled[-1]['sha256'],
                'Replayed save differs from final settled snapshot')
        replay = {'capsuleSha256': identity.sha(capsule), 'saveSha256': identity.sha(replayed)}
    return {'format': 'openciv2-complete-game-check/1', 'nativeReceipt': str(receipt), 'nativeSha256': identity.sha(receipt),
            'rounds': len(rounds), 'year': final['play']['Year'], 'endingHeadings': ending['headings'],
            'hallSha256': identity.sha(hall), 'compiledInputCount': len(report['compiledSources']), 'saves': results, 'replay': replay}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('receipt', type=Path)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--require-replay', action='store_true', help='Require a recorded full game and byte-identical replayed save')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    artifacts = {str(p.resolve()): identity.sha(p) for p in Path(args.adapter[-1]).resolve().parent.rglob('*')
                 if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p.relative_to(identity.ROOT)): identity.sha(p) for p in
                 (Path(__file__).resolve(), identity.ROOT / 'tools/dotnet/run_application.py', identity.ROOT / 'tools/dotnet/write_identity.py')}
    result = check(args.receipt, args.adapter, args.require_replay)
    require(all(identity.sha(Path(p)) == h for p, h in artifacts.items()), 'Validator artifacts changed during checks')
    require(all(identity.sha(identity.ROOT / p) == h for p, h in reporting.items()), 'Checker sources changed during checks')
    result.update(adapter=args.adapter, validatorArtifacts=artifacts, reportingSources=reporting)
    args.output.write_text(json.dumps(result, indent=2) + '\n')
    print(f"Verified normal ending after {result['rounds']} rounds in {result['year']}; {len(result['saves'])} settled saves passed available structural checks.")


if __name__ == '__main__': main()
