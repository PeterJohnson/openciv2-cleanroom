-- Start at local input. Each step runs in a new VM on the same player lease.
return function(s)
    local player = game.status()
    assert(player.local_player and player.can_act, 'Local turn required')
    if s.phase == 'start' then
        return {next='second', data={seat=player.civilization, first=player.turn}, command='turn.end'}
    end
    assert(s.previous.status == 'Completed', s.previous.code)
    assert(player.civilization == s.data.seat, 'Player changed')
    if s.phase == 'second' then
        assert(player.turn == s.data.first + 1, 'Unexpected second turn')
        return {next='finish', data=s.data, command='turn.end'}
    end
    assert(s.phase == 'finish' and player.turn == s.data.first + 2, 'Unexpected final turn')
    return {done=true, data=s.data}
end
