-- Start at local input. Each step runs in a new VM on the same player lease.
return function(s)
    local player = game.status()
    assert(player.local_player and player.can_act, 'Local turn required')
    if s.phase == 'start' then
        return {next='second', data={seat=player.civilization, first=player.turn,
            rounds=player.completed_rounds}, command='turn.end'}
    end
    assert(s.previous.status == 'Completed', s.previous.code)
    assert(player.civilization == s.data.seat, 'Player changed')
    -- A simultaneous handoff can reopen movement on the same calendar turn.
    -- End that phase once, only after the previous round actually completed.
    local last = s.phase == 'second' and s.data.first or s.data.first + 1
    if player.turn == last then
        assert(not s.data.resumed and s.data.rounds and player.completed_rounds ~= s.data.rounds,
            'Unexpected repeated movement')
        return {next=s.phase, data={seat=s.data.seat, first=s.data.first,
            rounds=player.completed_rounds, resumed=true}, command='turn.end'}
    end
    if s.phase == 'second' then
        assert(player.turn == s.data.first + 1, 'Unexpected second turn')
        return {next='finish', data={seat=s.data.seat, first=s.data.first,
            rounds=player.completed_rounds}, command='turn.end'}
    end
    assert(s.phase == 'finish' and player.turn == s.data.first + 2, 'Unexpected final turn')
    return {done=true, data=s.data}
end
