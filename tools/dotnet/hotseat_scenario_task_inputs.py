"""Authored explicit scenario task; no original-game behavior claim."""
import json


def turn_event_task_source(expected_gold):
    """Two committed effects around an independent S02 event and explicit pause."""
    return '''return function(s)
  if s.phase=='start' then
    return {next='waiting',data={prefix=true},command='scenario.change-money civilization=2 amount=5'}
  elseif s.phase=='waiting' then
    assert(s.data.prefix)
    if scenario.civilizations_page().items[3].gold < ''' + str(expected_gold) + ''' then
      return {next='waiting',data=s.data}
    end
    return {next='finish',data={prefix=true,tail=true},command='scenario.change-money civilization=2 amount=13'}
  else
    assert(s.phase=='finish' and s.previous.status=='Completed' and s.data.prefix and s.data.tail)
    return {done=true,data=s.data}
  end
end'''


def task_source(joint=False):
    spec = {'version': 1, 'kind': 'choose', 'prompt': 'Private saved scenario branch',
            'options': [{'id': 'go', 'label': 'Accept branch'}, {'id': 'stay', 'label': 'Decline branch'}]}
    tail = ' spec=' + json.dumps(json.dumps(spec, separators=(',', ':')))
    gate = '''    local ready=false
    for _,unit in ipairs(scenario.units_page().items) do
      if unit.owner==2 and unit.orders==3 then ready=true end
    end
    if not ready then return {next='start',data={}} end
''' if joint else ''
    return '''return function(s)
  if s.phase=='start' then
''' + gate + '''    return {next='choice',data={},command='scenario.change-money civilization=2 amount=5'}
  elseif s.phase=='choice' then
    assert(s.previous.status=='Completed')
    return {next='branch',data={},command='scenario.dialog recipient=' .. scenario.identity().recipients[1].participant .. ''' + json.dumps(tail) + '''}
  elseif s.phase=='branch' then
    assert(s.previous.result.outcome=='Accepted' and s.previous.result.choice=='go')
    return {next='finish',data={},command='scenario.change-money civilization=2 amount=13'}
  else
    assert(s.previous.status=='Completed')
    return {done=true,data={finished=true}}
  end
end'''


def player_source():
    return '''return function(s)
  local status=game.status()
  assert(status.ruler=='Scenario Two')
  if s.phase=='start' then
    local unit=game.units_page().items[1].target
    return {next='slept',data={gold=status.gold},command='unit.sleep unit='..unit.slot..':'..unit.token}
  elseif s.phase=='slept' then
    assert(s.previous.status=='Completed')
    return {next='branch',data=s.data}
  elseif s.phase=='branch' then
    if status.gold<s.data.gold+18 then return {next='branch',data=s.data} end
    return {next='finish',data={chosen=true},command='civilization.rates tax=3 science=5'}
  else
    assert(s.phase=='finish' and s.previous.status=='Completed' and s.data.chosen)
    return {done=true,data=s.data}
  end
end'''
