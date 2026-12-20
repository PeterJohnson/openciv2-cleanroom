-- Start from the local player's turn in a desktop network game.
local player = game.status()
assert(player and player.local_player and player.can_act, 'Local turn required')
local page = game.map_page('tiles', 0, 1, player.observation.revision)
assert(page.observation.provenance == 'ObserverFiltered', 'Expected a player map')
local command = game.command('turn.end')
while command.status == 'Pending' do
    game.wait()
    command = game.result(command.id)
end
assert(command.status == 'Completed', command.code)
game.log('Turn submitted')
