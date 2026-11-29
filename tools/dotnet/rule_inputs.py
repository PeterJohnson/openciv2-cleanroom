"""Owned rule fixtures for native tests; only explicitly declared data/script sources are copied."""
import hashlib
import json
from pathlib import Path
import struct
import subprocess
import tempfile


def create_pilot(target, terrain=False, buildings=False, modifiers=False, hooks=False):
    """Author a complete v2 selection fixture from repository data, not game observations."""
    source = Path(__file__).resolve().parents[2] / 'data/gameplay/classic-mge-5.4.0f'
    manifest, _ = snapshot_bundle(source / 'gameplay.json', target)
    document = json.loads(manifest.read_bytes())
    behavior = json.loads((source / 'behaviors.json').read_bytes())
    behavior['requirements']['terrain.fortress.technology'] = True if terrain else {'knowsAdvance': 'advance.radio'}
    if terrain: behavior['requirements']['terrain.airbase.technology'] = {'knowsAdvance': 'advance.refrigeration'}
    if buildings:
        next(row for row in behavior['buildings'] if row['building'] == 'building.barracks')['dependencies'] = {'knowsAdvance': 'advance.radio'}
    if modifiers:
        for site, value in [('building.barracks.gunpowder-upkeep', 5), ('building.barracks.mobile-warfare-upkeep', 0),
                            ('building.temple.mysticism-content', 4), ('building.temple.burial-content', 0), ('building.temple.oracle-factor', 1)]:
            behavior['modifiers'][site] = {'when': True, 'then': value, 'otherwise': 0}
    encoded = (json.dumps(behavior, indent=2) + '\n').encode()
    (target / 'behaviors.json').write_bytes(encoded)
    document.update(format='openciv2-gameplay/2', id='m4a-modifier-pilot' if modifiers else 'm4a-building-pilot' if buildings else 'm4a-terrain-pilot' if terrain else 'm4a-desktop-pilot', mode='custom',
                    behaviors={'path': 'behaviors.json', 'sha256': hashlib.sha256(encoded).hexdigest()}, hooks=[])
    if hooks:
        code = ("return {gate=function(ctx) return ctx.allowed end, upkeep=function(ctx) return 5 end, "
                "content=function(ctx) if not ctx.known then return 0 end return math.min(2,math.floor(ctx.size/8)) end}").encode()
        (target / 'rules.lua').write_bytes(code)
        def hook(name, site, export, fields, boolean=False, maximum=2):
            return {'id': name, 'site': site, 'api': 'openciv2-rule-hooks/1', 'profile': 'openciv2-numeric-lua-pilot/2',
                    'path': 'rules.lua', 'sha256': hashlib.sha256(code).hexdigest(), 'export': export, 'binding': 'replace',
                    'inputs': fields, 'output': {'kind': 'boolean' if boolean else 'integer', 'minimum': 0, 'maximum': 1 if boolean else maximum}}
        document['id'] = 'm4a-hook-desktop-pilot'
        document['hooks'] = [
            hook('fortress-gate', 'terrain.fortress.technology', 'gate', [{'name': 'allowed', 'fact': True}], True),
            hook('airbase-gate', 'terrain.airbase.technology', 'gate', [{'name': 'allowed', 'fact': {'knowsAdvance': 'advance.refrigeration'}}], True),
            hook('barracks-upkeep', 'building.barracks.gunpowder-upkeep', 'upkeep', [], maximum=5),
            hook('colosseum-bonus', 'building.colosseum.technology-content', 'content',
                 [{'name': 'known', 'fact': {'knowsAdvance': 'advance.electronics'}}, {'name': 'size', 'integer': 'city-size'}])]
    document['provenance']['notes'] = ['Authored ordinary-game rule selection fixture; no original-game observation claim.']
    manifest.write_text(json.dumps(document, indent=2) + '\n')
    return manifest


def snapshot_bundle(source, target):
    source = Path(source).resolve(); root = source.parent
    manifest = source.read_bytes(); document = json.loads(manifest)
    paths = [value['path'] for value in document['components'].values()]
    if 'behaviors' in document: paths.append(document['behaviors']['path'])
    paths += [hook['path'] for hook in document.get('hooks', [])]
    paths = list(dict.fromkeys(paths))
    inputs = {str(source): hashlib.sha256(manifest).hexdigest()}
    target.mkdir()
    (target / 'gameplay.json').write_bytes(manifest)
    for path in paths:
        selected = (root / path).resolve()
        if root not in selected.parents or Path(path).is_absolute() or '..' in Path(path).parts:
            raise ValueError('Rule fixture source leaves its selected directory')
        data = selected.read_bytes()
        inputs[str(selected)] = hashlib.sha256(data).hexdigest()
        output = target / path; output.parent.mkdir(parents=True, exist_ok=True); output.write_bytes(data)
    return target / 'gameplay.json', inputs


def continuation_identity(data):
    """Read a saved rule identity through its format's integrity-checked decoder."""
    if data[:8] == b'OC2DSP01':
        probe = Path(__file__).resolve().parents[2] / 'tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll'
        with tempfile.TemporaryDirectory(prefix='oc2-rule-identity-') as directory:
            saved = Path(directory) / 'game.oc2save'
            saved.write_bytes(data)
            result = subprocess.run(['dotnet', str(probe), '--single-player-save-identity', str(saved)],
                                    check=True, capture_output=True, text=True, timeout=30)
            return json.loads(result.stdout)
    if data[:8] != b'OC2RULE1' or hashlib.sha256(data[:-32]).digest() != data[-32:]:
        raise ValueError('Invalid generated rule capsule')
    length, = struct.unpack_from('<i', data, 8)
    if not 0 < length <= 65536 or 12 + length > len(data) - 32:
        raise ValueError('Invalid generated rule identity length')
    return json.loads(data[12:12 + length])


def fresh_game_state(data):
    """Compare fresh world/RNG/gameplay/resources/view components exactly.

    Owner metadata also retains a fresh runtime identity and imported preference/
    classic adapter records. Those may differ after the first setup writes its
    preferences. Same-owner cancellation checks still compare the complete file.
    """
    if data[:8] != b'OC2DSP01':
        return data

    def checked(value, magic):
        assert value.startswith(magic) and hashlib.sha256(value[:-32]).digest() == value[-32:]

    def block(value, offset):
        length, = struct.unpack_from('<i', value, offset)
        assert 0 <= length <= len(value) - offset - 36
        return value[offset + 4:offset + 4 + length], offset + 4 + length

    checked(data, b'OC2DSP01')
    engine, outer_end = block(data, 8)
    checked(engine, (b'OC2ONE01', b'OC2ONE02', b'OC2ONE03', b'OC2ONE04'))
    parts = []; offset = 8
    for _ in range(5):
        part, offset = block(engine, offset); parts.append(part)
    assert offset == len(engine) - 32
    return (*parts[:4], data[outer_end:-32])


if __name__ == '__main__':
    import argparse
    parser = argparse.ArgumentParser(description='Create an authored custom rule selection fixture in a new directory.')
    parser.add_argument('directory', type=Path)
    parser.add_argument('--terrain', action='store_true', help='Allow early Fortress work and give Airbase a different technology gate')
    parser.add_argument('--buildings', action='store_true', help='Require Radio for Barracks construction')
    parser.add_argument('--modifiers', action='store_true', help='Change Temple content and Barracks upkeep operands')
    parser.add_argument('--hooks', action='store_true', help='Bind pure Lua terrain, upkeep and city-content operands')
    args = parser.parse_args()
    print(create_pilot(args.directory, args.terrain, args.buildings, args.modifiers, args.hooks))
