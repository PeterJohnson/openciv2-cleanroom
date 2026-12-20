-- Start as the guest on turn one. Pause after the first submission,
-- transfer the host, then resume at the next local input boundary.
local initial = game.status()
assert(initial and initial.can_act and initial.local_player, 'Local turn required')

local function submit(player)
    assert(player.civilization == initial.civilization and player.ruler == initial.ruler, 'Player changed')
    local command = game.command('turn.end')
    while command.status == 'Pending' do
        game.wait()
        command = game.result(command.id)
    end
    assert(command.status == 'Completed', command.code)
    game.log('Submitted turn ' .. player.turn)
end

submit(initial)
while true do
    game.wait()
    local current = game.status()
    assert(current and not current.stopped, 'Session ended')
    if current.local_player and current.can_act then
        assert(current.turn == initial.turn + 1, 'Unexpected next turn')
        submit(current)
        break
    end
end
