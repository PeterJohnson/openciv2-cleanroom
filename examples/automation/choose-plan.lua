-- Player-authored UI, delivered through Session's ordinary private interaction lane.
local ack = ui.message{prompt='Choose a plan for the next turn.'}
if ack.outcome ~= 'Accepted' then game.log('Plan cancelled'); return end
local result = ui.choose{
    prompt='Choose your plan',
    options={{id='expand',label='Expand',detail='Prepare another settlement'},
             {id='improve',label='Improve',detail='Develop existing cities'}},
    text={label='Plan name',initial='Next turn',max_length=40,submit='improve'}
}
if result.outcome ~= 'Accepted' then game.log('Plan cancelled'); return end
assert(result.choice == 'expand' or result.choice == 'improve')
game.log('Selected ' .. result.choice .. (result.text and ': ' .. result.text or ''))
local expiry = ui.choose{
    prompt='This reminder expires automatically',
    options={{id='later',label='Later'}},timeout_ms=1000,default='later'
}
if expiry.outcome == 'TimedOut' then
    assert(expiry.default_used and expiry.choice == 'later')
    game.log('Reminder default recorded')
else
    game.log('Reminder ' .. expiry.outcome)
end
