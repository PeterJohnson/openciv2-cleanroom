-- Read full-session player observations, explicitly preparing reports when needed.
-- Pages at a pinned revision either agree or return stale=true; restart a scan
-- when the world changes. Queries never prepare economy or AI advice implicitly.
local function run(text)
    local command = game.command(text)
    while command.status == 'Pending' or command.status == 'AwaitingInteraction' do
        game.wait()
        command = game.result(command.id)
    end
    assert(command.status == 'Completed', command.code)
end
local status = game.status()
assert(status and status.can_act)
local revision = status.observation.revision
local cities = game.cities_page(0, 1, revision)
assert(not cities.stale and cities.total > 0)
local city = cities.items[1].target
local function same_revision(value)
    assert(value and not value.stale and value.observation.revision == revision)
end
same_revision(game.units_page(0, 2, revision))
same_revision(game.advances_page(0, 2, revision))
for _, layer in ipairs({'tiles', 'units', 'cities'}) do
    local page = game.map_page(layer, 0, 2, revision)
    same_revision(page)
    assert(page.observation.provenance == 'ObserverFiltered' and #page.items <= 2)
end
local notices = game.notices()
if notices then assert(type(notices.next) == 'string') end
assert(game.status().observation.revision == revision)
game.log('Player, unit, city, map and notice queries are pure')

-- city.prepare is an ordinary command because C03 calculation has effects.
run('city.prepare city=' .. city.slot .. ':' .. city.token)
revision = game.status().observation.revision
local summary = game.city_report(city)
same_revision(summary)
assert(summary.city.token == city.token)
for _, section in ipairs({'tiles', 'specialists', 'facilities', 'units', 'supported', 'routes', 'supplies', 'demands'}) do
    same_revision(game.city_report(city, section, 0, 2, revision))
end
assert(game.status().observation.revision == revision)
-- A new preparation publishes a new revision and invalidates the prior page.
run('city.prepare city=' .. city.slot .. ':' .. city.token)
assert(game.city_report(city, 'summary', 0, 1, revision).stale)
game.log('Prepared city sections and stale-page detection passed')

-- All currently supported private advisor providers, through their real command.
for kind = 0, 8 do
    run('advisor.prepare kind=' .. kind)
    revision = game.status().observation.revision
    same_revision(game.advisor_report(kind, 'rows', 0, 2, revision))
    if kind == 5 then same_revision(game.advisor_report(kind, 'buildings', 0, 2, revision)) end
    assert(game.status().observation.revision == revision)
end
assert(game.city_report(city) == nil) -- advisor preparation invalidated old city information
run('city.prepare city=' .. city.slot .. ':' .. city.token)
assert(game.advisor_report(8) == nil) -- city preparation invalidated old advisor information
game.log('All nine prepared advisor queries passed')
