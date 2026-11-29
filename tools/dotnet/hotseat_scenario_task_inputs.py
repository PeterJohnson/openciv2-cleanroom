"""Authored explicit scenario task; no original-game behavior claim."""
import json


def task_source():
    spec = {'version': 1, 'kind': 'choose', 'prompt': 'Private saved scenario branch',
            'options': [{'id': 'go', 'label': 'Accept branch'}, {'id': 'stay', 'label': 'Decline branch'}]}
    tail = ' spec=' + json.dumps(json.dumps(spec, separators=(',', ':')))
    return '''return function(s)
  if s.phase=='start' then
    return {next='choice',data={},command='scenario.change-money civilization=2 amount=5'}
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
