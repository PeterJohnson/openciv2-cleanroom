#!/usr/bin/env python3
"""Check explicit desktop hook-provider admission and safe compile diagnostics.

Run under tools/dotnet/run_xvfb.py; input installation files are classic text data.
The authored Lua sources are implementation tests, not original-game observations.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'tools/dotnet'))
from rule_inputs import create_pilot


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--content', type=Path, required=True)
    parser.add_argument('--desktop', type=Path, required=True)
    parser.add_argument('--optional', type=Path, required=True)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix='oc2-hook-admission-') as directory:
        root = Path(directory)
        manifest = create_pilot(root / 'rules', hooks=True)
        common = ['--game', 'generated', '--classic-content', str(args.content.resolve()),
                  '--gameplay', str(manifest), '--seed', '99', '--world-size', '0', '--opponents', '2',
                  '--barbarians', '0', '--renderer-settings', str(root / 'renderer.json')]
        def reject(assembly, prefix, name, expected):
            result = subprocess.run(['dotnet', str(assembly.resolve()), *prefix, *common,
                                     '--storage-directory', str(root / name)], capture_output=True, text=True, timeout=45)
            output = result.stdout + result.stderr
            assert result.returncode == 2, (name, result.returncode, output)
            assert expected in output, (name, output)
            assert 'PRIVATE_BAD_SCRIPT' not in output, output
            assert not list((root / name).glob('*.oc2save')), name
        reject(args.desktop, [], 'missing-provider', 'require an explicit pure-hook provider')
        document = json.loads(manifest.read_bytes())
        source = b'return {gate = function(ctx) PRIVATE_BAD_SCRIPT( end}'
        (manifest.parent / 'rules.lua').write_bytes(source)
        for hook in document['hooks']:
            hook['sha256'] = hashlib.sha256(source).hexdigest()
        manifest.write_text(json.dumps(document))
        reject(args.optional, ['--human'], 'compile-failure', "Rule hook 'fortress-gate' at 'terrain.fortress.technology': syntax")
        dependencies = json.loads(args.desktop.with_suffix('.deps.json').read_bytes())
        assert not any(name.startswith('LuaCSharp/') for name in dependencies['libraries'])
    print('Desktop hooks: missing provider, sanitized compile failure and Lua-free dependency checks passed.')


if __name__ == '__main__':
    main()
