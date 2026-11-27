#!/usr/bin/env python3
"""Validate shipped M4a behavior data and specification provenance, without executing gameplay."""
import re
from pathlib import Path
from check_gameplay import (SchemaSet, check_document, contained, digest, heading_anchors,
                           leaf_paths, pointer_value, read_json)
from check_content_schemas import ROOT
import json
from generate_rule_behaviors import check as check_generated


def check(root=ROOT):
    check_generated(root)
    schemas = SchemaSet(root / 'docs/content/schemas')
    ledger = read_json(root / 'docs/content/rule-behavior-defaults.json')
    check_document(ledger, schemas, 'openciv2-rule-behavior-defaults/1')
    baseline = ledger['baseline']
    path = contained(root, baseline['path'])
    if digest(path.read_bytes()) != baseline['sha256']:
        raise ValueError('Shipped behavior bytes differ from provenance ledger')
    document = read_json(path)
    check_document(document, schemas, 'openciv2-rule-behaviors/1')
    document.pop('extensions', None)
    fingerprint = digest(json.dumps(document, sort_keys=True, separators=(',', ':'), ensure_ascii=True).encode())
    if fingerprint != baseline['semanticSha256']:
        raise ValueError('Shipped behavior fingerprint changed')
    source = (root / 'src/OpenCiv2.Formats/Content/RuleBehaviorContent.cs').read_text()
    pinned = re.search(r'ClassicSha256 = "([0-9a-f]{64})"', source)
    if not pinned or pinned[1] != fingerprint:
        raise ValueError('Runtime classic behavior trust pin differs')
    specs = {}
    for spec in ledger['specifications']:
        if spec['id'] in specs or not spec['path'].startswith('docs/algorithms/' + spec['id'] + '-'):
            raise ValueError('Invalid specification identity/path')
        raw = contained(root, spec['path']).read_bytes()
        if digest(raw) != spec['sha256']:
            raise ValueError('Review changed specification: ' + spec['id'])
        specs[spec['id']] = set(heading_anchors(raw.decode()))
    leaves = set(leaf_paths(document)); covered = set(); pointers = set(); used = set()
    for binding in ledger['bindings']:
        pointer = binding['pointer']
        if pointer in pointers: raise ValueError('Duplicate provenance pointer')
        pointers.add(pointer); pointer_value(document, pointer)
        for source in binding['sources']:
            spec, _, anchor = source.partition('#')
            if anchor not in specs.get(spec, set()): raise ValueError('Unknown source section: ' + source)
            used.add(spec)
        covered.update(leaf for leaf in leaves if leaf == pointer or leaf.startswith(pointer + '/'))
    if leaves != covered or used != set(specs): raise ValueError('Incomplete behavior provenance')
    return len(pointers), len(leaves)


if __name__ == '__main__':
    bindings, leaves = check()
    print(f'Checked {bindings} behavior bindings covering {leaves} leaves; no gameplay executed.')
