#!/usr/bin/env python3
"""Measure equivalent ordinary native games using built-in, data and pure Lua rules.

Fixtures are authored workloads, not original-game compatibility observations.
The baseline is the current built-in typed evaluator, not historical inline C#.
No rendering is timed; UI workloads call the production observer services.
"""
import argparse
import json
import os
from pathlib import Path
import platform
import shutil
import statistics
import subprocess
import tempfile
import time
import xml.etree.ElementTree as ET

import run_automation as automation
from rule_inputs import snapshot_bundle

identity = automation.identity
ROOT = identity.ROOT
ASSEMBLIES = identity.LIBRARIES - {'OpenCiv2.FoundationCases'} | {
    'OpenCiv2.App', 'OpenCiv2.MapRendering', 'OpenCiv2.IO.Native',
    'OpenCiv2.Platform.Native', 'OpenCiv2.Desktop', 'OpenCiv2.Automation', 'OpenCiv2.RuleHookWorkloads'}
PROFILE = 'openciv2-numeric-lua-pilot/2'
CALCULATION_PROFILE = 'openciv2-calculation-lua/1'


def equivalent_bundle(target, hooks, calculations=False):
    source = ROOT / 'data/gameplay/classic-mge-5.4.0f'
    manifest, _ = snapshot_bundle(source / 'gameplay.json', target)
    document = json.loads(manifest.read_bytes())
    behavior_bytes = (source / 'behaviors.json').read_bytes()
    behavior = json.loads(behavior_bytes)
    (target / 'behaviors.json').write_bytes(behavior_bytes)
    document.update(format='openciv2-gameplay/2', id='m4a-workload-' + ('lua' if hooks else 'data'), mode='custom',
                    behaviors={'path': 'behaviors.json', 'sha256': identity.sha(target / 'behaviors.json')}, hooks=[])
    if hooks and not calculations:
        # Shared exports preserve every classic leaf and its then/otherwise operand.
        code = ("return {gate=function(ctx) return ctx.known end, "
                "bonus=function(ctx) if ctx.known then return 1 end return 0 end, "
                "factor=function(ctx) if ctx.known then return 2 end return 1 end, "
                "inverse=function(ctx) if ctx.known then return 0 end return 1 end, "
                "theology=function(ctx) if ctx.known then return 3 end return 2 end}")
        (target / 'rules.lua').write_text(code)
        def hook(site, fact, export, low, high, kind):
            return {'id': 'workload-' + str(len(document['hooks'])), 'site': site,
                    'api': 'openciv2-rule-hooks/1', 'profile': PROFILE, 'path': 'rules.lua',
                    'sha256': identity.sha(target / 'rules.lua'), 'export': export, 'binding': 'replace',
                    'inputs': [{'name': 'known', 'fact': fact}],
                    'output': {'kind': kind, 'minimum': low, 'maximum': high}}
        for site, fact in behavior['requirements'].items():
            document['hooks'].append(hook(site, fact, 'gate', 0, 1, 'boolean'))
        exports = {(1, 0): 'bonus', (2, 1): 'factor', (0, 1): 'inverse', (3, 2): 'theology'}
        for site, modifier in behavior['modifiers'].items():
            operands = (modifier['then'], modifier['otherwise'])
            document['hooks'].append(hook(site, modifier['when'], exports[operands], min(operands), max(operands), 'integer'))
    if hooks and calculations:
        document.update(format='openciv2-gameplay/3', id='calculation-workload', calculations=[])
        (target / 'calculations.lua').write_text('return {run=function(ctx,builtin) return builtin() end}')
        for site in ('building.upkeep', 'city.building-content', 'city.happiness'):
            document['calculations'].append({'id': site, 'site': site, 'api': 'openciv2-rule-calculations/1',
                'profile': CALCULATION_PROFILE, 'path': 'calculations.lua', 'sha256': identity.sha(target / 'calculations.lua'),
                'export': 'run', 'binding': 'replace', 'facts': []})
    document['provenance']['notes'] = ['Authored performance fixture with equivalent classic behavior; no original-game observation claim.']
    manifest.write_text(json.dumps(document, indent=2) + '\n')
    return manifest


def validate(report, mode, cities, rounds, calculations=False):
    if (report['Format'], report['Mode'], report['Profile'], report['InitialCities'], report['InitialUnits'], report['Civs']) != (
            'openciv2-rule-workloads/1', mode, CALCULATION_PROFILE if calculations and mode == 'lua' else PROFILE, cities, cities * 2, 7):
        raise ValueError('Unexpected workload or fixture: ' + str({k: report[k] for k in (
            'Format', 'Mode', 'Profile', 'InitialCities', 'InitialUnits', 'Civs')}))
    rows = report['Measurements']
    if [(r['Name'], r['Calls']) for r in rows] != [('cold-load', 1), ('initialization', 1), ('ui-cold', 1), ('ui-repeated', 100), *[(f'round-{r}', 1) for r in range(rounds)]]:
        raise ValueError('Missing workload stages')
    if len(report['RoundHashes']) != rounds or sum(r['AiPumpSteps'] for r in rows) == 0:
        raise ValueError('Missing completed rounds or AI work')
    if any(r['Milliseconds'] < 0 or r['AllocatedBytes'] < 0 for r in rows):
        raise ValueError('Invalid workload measurement')
    names = [b['Assembly'] for b in report['Build']]
    if set(names) != ASSEMBLIES or len(names) != len(ASSEMBLIES):
        raise ValueError('Missing or duplicate workload assembly')
    sdk = json.loads((ROOT / 'global.json').read_text())['sdk']['version']
    runtime = ET.parse(ROOT / 'Directory.Build.props').findtext('PropertyGroup/RuntimeFrameworkVersion')
    for build in report['Build']:
        if build['Sources'] != automation.expected_inputs(build['Assembly']) or (
                build['Sdk'], build['Runtime'], build['Target'], build['Configuration']) != (sdk, runtime, 'net11.0', 'Release'):
            raise ValueError('Stale or unpinned workload assembly: ' + build['Assembly'])
    calls = {site: sum(r['HookCalls'].get(site, 0) for r in rows) for site in rows[-1]['HookCalls']}
    if mode == 'lua':
        if calculations:
            if set(calls) != {'building.upkeep', 'city.building-content', 'city.happiness'} or not all(calls.values()):
                raise ValueError('Missing whole-calculation gameplay calls')
        elif len(calls) != 17 or not calls['terrain.worker.role'] or not calls['building.colosseum.technology-content']:
            raise ValueError('Missing requirement/modifier gameplay calls')
        if not sum(sum(r['AiPumpHookCalls'].values()) for r in rows):
            raise ValueError('Missing AI hook invocations')
        if any(n < 0 or n > row['HookCalls'][site] for row in rows for site, n in row['AiPumpHookCalls'].items()):
            raise ValueError('Invalid AI invocation accounting')
    elif calls:
        raise ValueError('Unexpected Lua calls in data-only mode')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--assembly', type=Path, required=True)
    parser.add_argument('--content', type=Path, required=True)
    parser.add_argument('--report', type=Path, required=True)
    parser.add_argument('--trials', type=int, default=5)
    parser.add_argument('--rounds', type=int, default=4)
    parser.add_argument('--calculations', action='store_true', help='Measure the three whole-calculation adapters delegating to C#')
    args = parser.parse_args()
    if args.trials < 1 or args.rounds < 1: parser.error('Trials and rounds must be positive')
    assembly = args.assembly.resolve()
    environment = {k: v for k, v in os.environ.items() if not k.upper().startswith(('DOTNET_GCHEAPHARDLIMIT', 'COMPLUS_GCHEAPHARDLIMIT'))}
    sources = {}
    for name in ASSEMBLIES: sources.update(automation.expected_inputs(name))
    sources.update({p.relative_to(ROOT).as_posix(): identity.sha(p) for p in (ROOT / 'tools/dotnet').glob('*') if p.is_file()})
    artifacts = {str(p): identity.sha(p) for p in assembly.parent.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    dotnet = Path(shutil.which('dotnet')).resolve()
    artifacts[str(dotnet)] = identity.sha(dotnet)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    selected = [p.resolve() for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves]
    selected_names = {p.name.lower() for p in selected}
    if not leaves - {'citypref.txt'} <= selected_names or len(selected) != len(selected_names):
        raise ValueError('Missing or duplicate selected classic text leaves (citypref.txt is optional)')
    inputs = {str(p): identity.sha(p) for p in selected}
    if not assembly.is_file() or str(args.report.resolve()) in artifacts | inputs or args.report.resolve() in {ROOT / p for p in sources}:
        raise ValueError('Missing assembly or report would overwrite an input')
    trials = []; fixtures = {}; authored = {}
    with tempfile.TemporaryDirectory(prefix='oc2-rule-workloads-') as directory:
        root = Path(directory); content = root / 'content'; content.mkdir()
        for p in selected: shutil.copyfile(p, content / p.name)
        manifests = {mode: equivalent_bundle(root / mode, mode == 'lua', args.calculations) for mode in ('data', 'lua')}
        authored = {p.relative_to(root).as_posix(): {'sha256': identity.sha(p), 'text': p.read_text()}
                    for mode in manifests for p in (root / mode).rglob('*') if p.is_file()}
        for cities in (7, 49):
            fixture = root / f'{cities}.SAV'; prepare = root / f'prepare-{cities}'; prepare.mkdir()
            command = [str(dotnet), str(assembly), '--prepare', str(content), str(prepare), str(fixture), str(cities)]
            subprocess.run(command, env=environment, capture_output=True, text=True, check=True, timeout=120)
            fixtures[str(cities)] = {'sha256': identity.sha(fixture), 'command': command}
            reference = None
            for trial in range(args.trials):
                modes = ['classic', 'data', 'lua']
                modes = modes[trial % 3:] + modes[:trial % 3]
                for mode in modes:
                    working = root / f'run-{cities}-{trial}-{mode}'
                    command = [str(dotnet), str(assembly), '--measure', str(content), str(fixture), str(working), mode,
                               str(manifests.get(mode, '-')), str(args.rounds)]
                    start = time.perf_counter()
                    result = subprocess.run(command, env=environment, capture_output=True, text=True, timeout=180)
                    if result.returncode: raise RuntimeError(f'{cities}/{trial}/{mode}: {result.stderr}')
                    wall = (time.perf_counter() - start) * 1000
                    report = json.loads(result.stdout, object_pairs_hook=identity.unique_object)
                    try:
                        validate(report, mode, cities, args.rounds, args.calculations)
                    except ValueError:
                        args.report.parent.mkdir(parents=True, exist_ok=True)
                        Path(str(args.report) + '.failure.json').write_text(json.dumps(report, indent=2) + '\n')
                        raise
                    outcome = {k: report[k] for k in ('QueryChecksum', 'QueryResults', 'RoundHashes', 'RandomSha256', 'FinalCities', 'FinalUnits')}
                    if reference is None: reference = outcome
                    if outcome != reference: raise ValueError(f'Divergent equivalent workload: {cities}/{trial}/{mode}')
                    trials.append({'cities': cities, 'trial': trial, 'command': command, 'processWallMilliseconds': wall, 'measurement': report})
                    print(f'{cities} cities, trial {trial + 1}, {mode}: equivalent outcome, {wall:.1f} ms process', flush=True)
    if any(identity.sha(ROOT / p) != h for p, h in sources.items()) or any(identity.sha(Path(p)) != h for p, h in (artifacts | inputs).items()):
        raise ValueError('Workload sources, artifacts or selected content changed during measurement')
    output = {'format': 'openciv2-rule-workload-measurements/1', 'machine': platform.platform(),
              'calculationDelegation': args.calculations,
              'revision': subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=ROOT, text=True).strip(),
              'sources': sources, 'artifacts': artifacts, 'contentInputs': inputs, 'authoredRules': authored,
              'fixtures': fixtures, 'trials': trials,
              'scope': 'Native ordinary game services; authored 7/49-city worlds; current built-in typed evaluator baseline. UI observers, not rendered frames. Allocations are measured on the simulation thread. Lua counts include dictionary increments per invocation. AI pump time/counts include continuations starting under an AI turn owner, not isolated policy functions.'}
    args.report.parent.mkdir(parents=True, exist_ok=True)
    args.report.write_text(json.dumps(output, indent=2) + '\n')
    for cities in (7, 49):
        for mode in ('classic', 'data', 'lua'):
            selected = [t['measurement'] for t in trials if t['cities'] == cities and t['measurement']['Mode'] == mode]
            for name in [r['Name'] for r in selected[0]['Measurements']]:
                rows = [next(r for r in t['Measurements'] if r['Name'] == name) for t in selected]
                print(cities, mode, name, 'median ms', round(statistics.median(r['Milliseconds'] for r in rows), 3),
                      'bytes', statistics.median(r['AllocatedBytes'] for r in rows), 'hooks', sum(rows[0]['HookCalls'].values()))


if __name__ == '__main__': main()
