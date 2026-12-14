"""Authored M5 rule/step integration inputs, not original-game observations."""
import hashlib
import json
import struct


def configure_rules(manifest):
    document = json.loads(manifest.read_bytes())
    path = manifest.parent / document['behaviors']['path']
    behavior = json.loads(path.read_bytes())
    behavior['format'] = 'openciv2-rule-behaviors/2'
    behavior['scenario'] = {'version': 3, 'variables': [
        {'id': 'campaign.open', 'initial': False}, {'id': 'campaign.phase', 'initial': 0}]}
    gate = {'scenarioEquals': {'id': 'campaign.open', 'value': True}}
    behavior['requirements']['terrain.fortress.technology'] = gate
    next(row for row in behavior['buildings'] if row['building'] == 'building.bank')['dependencies'] = gate
    behavior['modifiers']['unit.naval.nuclear-movement'] = {
        'when': {'all': [{'knowsAdvance': 'advance.radio'}, {'scenarioAtLeast': {'id': 'campaign.phase', 'value': 2}}]},
        'then': 2, 'otherwise': 0}
    data = (json.dumps(behavior, indent=2) + '\n').encode()
    path.write_bytes(data)
    document['behaviors']['sha256'] = hashlib.sha256(data).hexdigest()
    manifest.write_text(json.dumps(document, indent=2) + '\n')


def rule_task_source():
    spec = {'version': 1, 'kind': 'choose', 'prompt': 'Private saved scenario branch',
            'options': [{'id': 'go', 'label': 'Keep rule permissions'}, {'id': 'stay', 'label': 'Revoke rule permissions'}]}
    tail = ' spec=' + json.dumps(json.dumps(spec, separators=(',', ':')))
    return '''return function(s)
  local function command(next, text, data) return {next=next,command=text,data=data or s.data} end
  if s.phase=='start' then
    assert(scenario.variables_page().items[1].value==false)
    local units=scenario.units_page().items
    local occupied={}
    for _,u in ipairs(units) do table.insert(occupied,u.position) end
    for _,city in ipairs(scenario.cities_page().items) do table.insert(occupied,city.position) end
    local foreign=false
    for _,u in ipairs(units) do if u.owner==1 then foreign=true end end
    assert(foreign or scenario.cities_page().total>0)
    local offset=0
    while offset do
      local map=scenario.map_page(offset)
      for _,tile in ipairs(map.tiles.items) do
        local free=tile.terrain==10
        for _,position in ipairs(occupied) do
          local dx=math.abs(tile.position.x-position.x)
          if not map.flat then dx=math.min(dx,map.width-dx) end
          if dx+math.abs(tile.position.y-position.y)<8 then free=false end
        end
        if free then
          local x,y=tile.position.x,tile.position.y
          return command('open','scenario.create-unit civilization=2 type=33 locations="[[-1,-1],['..x..','..y..']]" veteran=true',{x=x,y=y})
        end
      end
      offset=map.tiles.next
    end
    error('No isolated sea tile in authored fixture')
  end
  assert(s.previous.status=='Completed')
  if s.phase=='open' then
    return command('phase','scenario.set-boolean name=campaign.open value=true')
  elseif s.phase=='phase' then
    return command('radio','scenario.set-integer name=campaign.phase value=2')
  elseif s.phase=='radio' then
    return command('bank','scenario.give-technology civilization=2 advance=66')
  elseif s.phase=='bank' then
    return command('award','scenario.give-technology civilization=1 advance=6')
  elseif s.phase=='award' then
    return command('choice','scenario.change-money civilization=2 amount=5')
  elseif s.phase=='choice' then
    return command('branch','scenario.dialog recipient='..scenario.identity().recipients[1].participant..''' + json.dumps(tail) + ''')
  elseif s.phase=='branch' then
    assert(s.previous.result.outcome=='Accepted')
    s.data.keep=s.previous.result.choice=='go'
    return command('phase-after','scenario.set-boolean name=campaign.open value='..tostring(s.data.keep))
  elseif s.phase=='phase-after' then
    return command('award-after','scenario.set-integer name=campaign.phase value='..(s.data.keep and '2' or '1'))
  elseif s.phase=='award-after' then
    return command('finish','scenario.change-money civilization=2 amount=13')
  end
  assert(s.phase=='finish' and scenario.variables_page().items[1].value==s.data.keep)
  return {done=true,data=s.data}
end'''


def checkpoint_parts(image):
    """Integrity-check the scoped desktop/owner envelopes; compare semantic components.

    The production loader still validates every metadata field on each load. The
    three engine blobs are the complete world/process and the two RNG checkpoints.
    Presentation timer and command-clock sampling are deliberately not gameplay.
    """
    def checked(value, magic):
        assert value.startswith(magic) and hashlib.sha256(value[:-32]).digest() == value[-32:]

    def block(value, offset):
        size, = struct.unpack_from('<i', value, offset)
        assert 0 < size <= len(value) - offset - 36
        return value[offset + 4:offset + 4 + size], offset + 4 + size

    checked(image, b'OC2DHT03')
    engine, _ = block(image, 8)
    checked(engine, b'OC2HOT05')
    offset = 8
    parts = []
    for _ in range(3):
        part, offset = block(engine, offset)
        parts.append(part)
    return tuple(parts)


def timer_replay_summary(image):
    """Inspect documented OC2MULT1/OC2DHR02 timer evidence after production replay.

    This does not implement gameplay or replace the production decoder/auditor.
    Clock samples and state remain exact in the capsule; the receipt records counts.
    """
    def checked(value, magic):
        assert len(value) >= 40 and value.startswith(magic)
        assert hashlib.sha256(value[:-32]).digest() == value[-32:]

    def block(value, offset):
        assert offset + 4 <= len(value) - 32
        size, = struct.unpack_from('<i', value, offset)
        assert 0 < size <= len(value) - offset - 36
        return value[offset + 4:offset + 4 + size], offset + 4 + size

    segments = [image]
    if image.startswith(b'OC2MULT1'):
        checked(image, b'OC2MULT1')
        count, = struct.unpack_from('<i', image, 8)
        assert 2 <= count <= 16
        segments = []
        offset = 12
        for _ in range(count):
            segment, offset = block(image, offset)
            segments.append(segment)
        assert offset == len(image) - 32
    summaries = []
    for segment in segments:
        checked(segment, b'OC2DHR02')
        document, offset = block(segment, 8)
        _, offset = block(segment, offset)  # Captured service bytes.
        timers, offset = block(segment, offset)
        assert offset == len(segment) - 64  # Final world hash and envelope checksum.
        checked(document, b'OC2HRP01')
        _, offset = block(document, 8)  # Private native owner.
        replay, offset = block(document, offset)
        assert offset == len(document) - 32
        checked(replay, b'OC2REPLY')
        version, = struct.unpack_from('<I', replay, 8)
        if version == 41:
            version, = struct.unpack_from('<I', replay, 12)
        assert version in (33, 34) and timers.startswith(b'OC2TMR01')
        count, = struct.unpack_from('<i', timers, 8)
        assert 0 < count <= 65536
        offset = 12
        calls = [0, 0, 0]
        expired = 0
        for _ in range(count):
            length, = struct.unpack_from('<i', timers, offset)
            offset += 4
            assert 0 <= length <= 1048576 - sum(calls)
            for _ in range(length):
                kind, registration, value, success = struct.unpack_from('<BQIB', timers, offset)
                offset += 14
                assert kind in (0, 1, 2) and success in (0, 1)
                assert (registration == 0 and not success) if kind == 0 else 0 < registration <= 65536
                assert kind != 1 or value <= 500
                assert kind != 2 or value == 0 and not success
                calls[kind] += 1
            seconds, blink, tick, shown, registered, pending, suspended = struct.unpack_from('<iIIBBBB', timers, offset)
            offset += 16
            assert all(flag in (0, 1) for flag in (shown, registered, pending, suspended))
            assert not pending or registered
            expired += seconds == 0 and shown and registered and not pending
        assert offset == len(timers)
        summaries.append({'version': version, 'frames': count, 'clockSamples': calls[0],
                          'schedules': calls[1], 'cancellations': calls[2], 'expiredFrames': expired,
                          'lastSeconds': seconds, 'lastPending': bool(pending)})
    return summaries
