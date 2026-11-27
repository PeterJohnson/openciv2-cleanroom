#!/usr/bin/env python3
"""Check the scoped reference budgets in docs/performance/rule-hooks.md.

These are offline regression checks, never gameplay timeouts or heap quotas.
"""
import json
import math
from pathlib import Path
import statistics
import sys

import measure_rule_workloads as workloads

identity = workloads.identity


def bounded(name, value, limit):
    if not math.isfinite(value) or value < 0 or value > limit:
        raise ValueError(f'{name}: {value} exceeds reference budget {limit}')


def current(receipt, names):
    expected_sources = {}
    for name in names: expected_sources.update(workloads.automation.expected_inputs(name))
    expected_sources.update({p.relative_to(identity.ROOT).as_posix(): identity.sha(p)
                             for p in (identity.ROOT / 'tools/dotnet').glob('*') if p.is_file()})
    if receipt['sources'] != expected_sources:
        raise ValueError('Missing or stale measurement sources')
    if not receipt['artifacts']: raise ValueError('Missing measurement artifacts')
    for path, expected in receipt['artifacts'].items():
        if identity.sha(Path(path)) != expected:
            raise ValueError('Changed measurement artifact: ' + path)


def check(game, primitive):
    if game['format'] != 'openciv2-rule-workload-measurements/1' or primitive['format'] != 'openciv2-rule-hook-process-pilot/1':
        raise ValueError('Unexpected measurement format')
    current(game, workloads.ASSEMBLIES)
    current(primitive, ('OpenCiv2.Base', 'OpenCiv2.Contracts', 'OpenCiv2.Automation',
                        'OpenCiv2.AutomationCases', 'OpenCiv2.AutomationProbe'))
    trials = game['trials']
    expected = {(cities, mode, trial) for cities in (7, 49) for mode in ('classic', 'data', 'lua') for trial in range(5)}
    if len(trials) != len(expected) or {(t['cities'], t['measurement']['Mode'], t['trial']) for t in trials} != expected:
        raise ValueError('Expected five trials per fixture/mode')
    outcomes = {}; summaries = {}
    for t in trials:
        r = t['measurement']; cities = t['cities']; mode = r['Mode']
        workloads.validate(r, mode, cities, 4)
        outcome = [r[k] for k in ('QueryResults', 'QueryChecksum', 'RoundHashes', 'RandomSha256', 'FinalCities', 'FinalUnits')]
        if outcomes.setdefault(cities, outcome) != outcome:
            raise ValueError('Equivalent workload outcomes differ')
        for row in r['Measurements']:
            for field in ('Milliseconds', 'AllocatedBytes', 'AiPumpMilliseconds', 'AiPumpAllocatedBytes'):
                bounded(field, row[field], float('inf'))
    for cities in (7, 49):
        for mode in ('classic', 'data', 'lua'):
            runs = [t['measurement'] for t in trials if t['cities'] == cities and t['measurement']['Mode'] == mode]
            def median(stage, field, divisor=1):
                return statistics.median(row[field] / divisor for run in runs for row in run['Measurements']
                                         if row['Name'] in (('round-1', 'round-2', 'round-3') if stage == 'warm' else (stage,)))
            values = {key: median(stage, field, divisor) for key, stage, field, divisor in (
                ('cold', 'cold-load', 'Milliseconds', 1), ('first-ui', 'ui-cold', 'Milliseconds', 1),
                ('ui', 'ui-repeated', 'Milliseconds', 100), ('first-round', 'round-0', 'Milliseconds', 1),
                ('round', 'warm', 'Milliseconds', 1), ('ai', 'warm', 'AiPumpMilliseconds', 1),
                ('ui-bytes', 'ui-repeated', 'AllocatedBytes', 100), ('round-bytes', 'warm', 'AllocatedBytes', 1),
                ('ai-bytes', 'warm', 'AiPumpAllocatedBytes', 1))}
            limits = dict(zip(values, (1000, 50, .5 if cities == 7 else 4, 400, 25 if cities == 7 else 130,
                                      25 if cities == 7 else 120, 320*1024 if cities == 7 else 2*1024**2,
                                      (5 if cities == 7 else 32)*1024**2, (4 if cities == 7 else 24)*1024**2)))
            for key, value in values.items(): bounded(f'{cities}/{mode}/{key}', value, limits[key])
            summaries[cities, mode] = values
        for key in ('ui', 'round', 'ui-bytes', 'round-bytes'):
            factor = 1.05 if key.endswith('bytes') else 1.25
            bounded(f'{cities}/data overhead/{key}', summaries[cities, 'data'][key], summaries[cities, 'classic'][key] * factor)
    expected_rows = [('cold-compile', 1, 1), ('cold-invoke', 1, 2), ('repeated-invoke', 1000, 2000),
                     *[(name, 8, 8) for name in ('nested-table-budget', 'closure-table-budget', 'caught-error-budget',
                                               'collision-read-budget', 'array-growth', 'numeric-hash-collisions')]]
    for limit in (None, 128*1024**2):
        selected = [t['measurement'] for t in primitive['trials'] if t['managedHeapLimitBytes'] == limit]
        if len(selected) != 5: raise ValueError('Expected five primitive trials per process mode')
        for report in selected:
            if report['Format'] != 'openciv2-rule-hook-pilot/1' or report['Profile'] != workloads.PROFILE:
                raise ValueError('Unexpected primitive profile')
            if [(r['Name'], r['Calls'], r['Outcomes']) for r in report['Measurements']] != expected_rows:
                raise ValueError('Missing or divergent primitive outcomes')
        for name, _, _ in expected_rows[2:]:
            rows = [next(r for r in t['Measurements'] if r['Name'] == name) for t in selected]
            for row in rows:
                bounded(name, row['Milliseconds'], float('inf')); bounded(name, row['AllocatedBytes'], float('inf'))
            bounded(name + '/ms', statistics.median(r['Milliseconds']/r['Calls'] for r in rows), .035 if name == 'repeated-invoke' else 10)
            bounded(name + '/bytes', statistics.median(r['AllocatedBytes']/r['Calls'] for r in rows), (20 if name == 'repeated-invoke' else 512)*1024)
    if len(primitive['trials']) != 10: raise ValueError('Unexpected primitive trials')
    return summaries


if __name__ == '__main__':
    if len(sys.argv) != 3: raise SystemExit('Use check_rule_hook_budgets.py WORKLOAD_RECEIPT RESOURCE_RECEIPT')
    reports = [json.loads(Path(p).read_text(), object_pairs_hook=identity.unique_object) for p in sys.argv[1:]]
    check(*reports)
    print('All reference game/AI/UI and primitive resource budgets passed; exact cross-mode outcomes match.')
