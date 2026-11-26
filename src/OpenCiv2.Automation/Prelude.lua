-- API 1: owned observations and descriptor commands through a scoped player client.
local call = _oc2_call
_oc2_call = nil
game = {}
function game.units() return call('units', '') end
function game.production_events() return call('production_events', '') end
function game.production_choices(city) return call('production_choices', tostring(city.slot) .. ':' .. city.token) end
function game.commands() return call('commands', '') end
function game.command(text) return call('command', text) end
function game.result(id) return call('result', id) end
function game.reply(id, choice, text)
    if text == nil then return call('reply', id .. ':' .. tostring(choice)) end
    assert(type(text) == 'string', 'reply text must be a string')
    return call('reply_text', id .. ':' .. tostring(choice) .. ':' .. text)
end
function game.cancel(id) return call('cancel', id) end
function game.wait() return call('wait', '') end
function game.log(text) return call('log', text) end

-- Pages use zero-based offsets and exact decimal revision strings. A changed
-- revision returns stale=true with no rows; start a fresh scan at offset zero.
local function page(offset, limit, revision)
    assert(revision == nil or type(revision) == 'string' and #revision > 0, 'revision must be a nonempty string')
    return tostring(offset == nil and 0 or offset) .. ':' .. tostring(limit == nil and 32 or limit) .. ':' .. (revision or '')
end
function game.units_page(offset, limit, revision) return call('units_page', page(offset, limit, revision)) end
function game.cities_page(offset, limit, revision) return call('cities_page', page(offset, limit, revision)) end
function game.status() return call('status', '') end
function game.advances_page(offset, limit, revision) return call('advances_page', page(offset, limit, revision)) end
function game.notices(after, limit)
    assert(after == nil or type(after) == 'string', 'notice sequence must be a string')
    return call('notices', (after or '0') .. ':' .. tostring(limit == nil and 32 or limit))
end
function game.map_page(layer, offset, limit, revision) return call('map_page', layer .. ':' .. page(offset, limit, revision)) end
function game.city_report(city, section, offset, limit, revision)
    return call('city_report', tostring(city.slot) .. ':' .. city.token .. ':' .. (section == nil and 'summary' or section) .. ':' .. page(offset, limit, revision))
end
function game.advisor_report(kind, section, offset, limit, revision)
    return call('advisor_report', tostring(kind) .. ':' .. (section == nil and 'rows' or section) .. ':' .. page(offset, limit, revision))
end
