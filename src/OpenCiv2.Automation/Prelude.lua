-- API 1: the host selects a player or scenario capability before execution.
local profile = _oc2_profile
_oc2_profile = nil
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

-- Authored dialogs suspend in the host, not in a Lua polling loop.
ui = {}
local function keys(t, allowed)
    assert(type(t) == 'table', 'dialog requires a table')
    for k in pairs(t) do assert(allowed[k], 'unknown dialog field') end
end
local function quote(s)
    assert(type(s) == 'string' and #s <= 16384, 'invalid dialog text')
    local parts = {'"'}
    for i=1,#s do
        local c = string.byte(s,i)
        if c == 34 or c == 92 then parts[#parts+1] = '\\' .. string.char(c)
        elseif c < 32 then parts[#parts+1] = string.format('\\u%04x',c)
        else parts[#parts+1] = string.char(c) end
    end
    parts[#parts+1] = '"'
    return table.concat(parts)
end
local function dialog(kind, spec, recipient)
    keys(spec, {prompt=true, options=true, timeout_ms=true, default=true, text=true})
    assert(kind ~= 'message' or spec.options == nil and spec.text == nil, 'message has no options or input')
    local opts = kind == 'message' and {{id='ack',label='OK'}} or spec.options
    assert(type(opts)=='table' and #opts >= 1 and #opts <= 16, 'invalid dialog options')
    for k in pairs(opts) do assert(type(k)=='number' and k%1==0 and k>=1 and k<=#opts, 'invalid dialog option index') end
    local encoded = {}
    for i=1,#opts do
        local o = opts[i]
        keys(o, {id=true,label=true,detail=true})
        encoded[i] = '{"id":' .. quote(o.id) .. ',"label":' .. quote(o.label) .. ',"detail":' .. quote(o.detail == nil and '' or o.detail) .. '}'
    end
    local json = '{"version":1,"kind":' .. quote(kind) .. ',"prompt":' .. quote(spec.prompt) .. ',"options":[' .. table.concat(encoded,',') .. ']'
    if spec.timeout_ms ~= nil then
        assert(type(spec.timeout_ms)=='number' and spec.timeout_ms%1==0 and spec.timeout_ms>=1 and spec.timeout_ms<=3600000, 'invalid dialog timeout')
        json = json .. ',"timeout_ms":' .. tostring(spec.timeout_ms)
    end
    if spec.default ~= nil then json = json .. ',"default":' .. quote(spec.default) end
    if spec.text ~= nil then
        local t = spec.text
        keys(t, {label=true,initial=true,max_length=true,submit=true})
        assert(type(t.max_length)=='number' and t.max_length%1==0 and t.max_length>=1 and t.max_length<=256, 'invalid dialog input limit')
        json = json .. ',"text":{"label":' .. quote(t.label) .. ',"initial":' .. quote(t.initial == nil and '' or t.initial) .. ',"maximum_length":' .. tostring(t.max_length) .. ',"submit":' .. quote(t.submit) .. '}'
    end
    if profile == 'Scenario' then
        assert(type(recipient)=='string' and #recipient>0, 'explicit recipient identity required')
        return call('scenario_dialog', recipient .. ':' .. json .. '}')
    end
    return call('dialog', json .. '}')
end
function ui.message(spec) return dialog('message', spec) end
function ui.choose(spec) return dialog('choose', spec) end

-- The public tables describe the selected profile; host dispatch enforces the
-- capability even if untrusted source replaces tables or a worker forges calls.
if profile == 'Scenario' then
    scenario = {commands=game.commands, command=game.command, result=game.result,
        cancel=game.cancel, wait=game.wait, log=game.log}
    game = nil
    function scenario.identity() return call('scenario_identity', '') end
    function scenario.units_page(offset, limit, revision) return call('scenario_units_page', page(offset, limit, revision)) end
    function scenario.cities_page(offset, limit, revision) return call('scenario_cities_page', page(offset, limit, revision)) end
    function scenario.civilizations_page(offset, limit, revision) return call('scenario_civilizations_page', page(offset, limit, revision)) end
    function scenario.map_page(offset, limit, revision) return call('scenario_map_page', page(offset, limit, revision)) end
    function ui.message(recipient, spec) return dialog('message', spec, recipient) end
    function ui.choose(recipient, spec) return dialog('choose', spec, recipient) end
end
