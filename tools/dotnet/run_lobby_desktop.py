"""N01/N03 direct TCP/IP startup, movement and sequential or simultaneous turns. Run on an isolated Xwayland display with two native processes."""
import argparse
import ctypes
import ipaddress
import json
from pathlib import Path
import signal
import socket
import subprocess
import time

from run_application_native import WindowAttributes, X11


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--desktop', type=Path, default=Path('src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop'))
    parser.add_argument('--content', type=Path, default=Path('build/desktop/content'))
    parser.add_argument('--simultaneous', action='store_true')
    parser.add_argument('--drag', action='store_true', help='Hold each map drag past the N03 watchdog deadline and check capture release')
    parser.add_argument('--timed-drag', action='store_true', help='Exercise --drag while the turn clock publishes revisions')
    parser.add_argument('--turn-notice', action='store_true', help='Let the first local turn announcement expire on each desktop')
    parser.add_argument('--save-expiry', action='store_true', help='Hold Save Game open through host clock expiry')
    parser.add_argument('--decision-expiry', action='store_true', help='Leave the host city name prompt open until the turn clock expires')
    parser.add_argument('--autoplay', action='store_true', help='Enable one turn of autoplay via the custom timer')
    parser.add_argument('--scenario-from', type=Path, help='Generate an authored scenario from a cleanroom save with FoundationProbe')
    parser.add_argument('--scenario-reward', action='store_true', help='Exercise an every-turn JustOnce gift to the second civilization')
    parser.add_argument('--scenario-play', action='store_true', help='Use a turn-one scenario and continue through multiple rounds')
    parser.add_argument('--scenario-rules', action='store_true', help='Install the independent F03 fixture in both scenario folders')
    parser.add_argument('--profile', action='store_true')
    parser.add_argument('--large', action='store_true', help='Use the large map in the world setup test')
    parser.add_argument('--world', action='store_true', help='Host a normal flat world at Prince with restless tribes')
    parser.add_argument('--options-vote', action='store_true', help='Reject and approve both double settings, then reverse them unless transferring the host')
    parser.add_argument('--options', action='store_true')
    parser.add_argument('--vote', action='store_true')
    ballot = parser.add_mutually_exclusive_group()
    ballot.add_argument('--lose-host', action='store_true', help='Stop the host with the timer question open')
    ballot.add_argument('--lose-guest', action='store_true', help='Stop the guest while the host awaits a timer vote')
    ballot.add_argument('--vote-timeout', action='store_true', help='Let both visible timer ballot windows expire')
    parser.add_argument('--double', action='store_true')
    parser.add_argument('--reject-record', action='store_true', help='Check unsupported local replay recording before opening TCP/IP')
    parser.add_argument('--console', action='store_true', help='End turn two via the visible command console on both peers')
    parser.add_argument('--script', action='store_true', help='Use the automation desktop and end turn two from the local player script')
    parser.add_argument('--step-loss', action='store_true', help='Stop the host while the guest task is paused after one submission')
    parser.add_argument('--step-transfer', action='store_true', help='Check step state and receipts across a planned host change')
    parser.add_argument('--step-resume-movement', action='store_true',
                        help='Resume the step script during the reopened simultaneous movement phase')
    parser.add_argument('--script-transfer', action='store_true', help='Pause guest automation across a planned host change')
    parser.add_argument('--save', action='store_true')
    parser.add_argument('--test-password', action='store_true', help='Use a disposable test password with --save, --resume-from or --reconnect')
    parser.add_argument('--resume-from', type=Path, help='Load the host NET from a prior --save output and check the restored turn')
    parser.add_argument('--transfer', action='store_true')
    parser.add_argument('--parley', action='store_true')
    negotiation = parser.add_mutually_exclusive_group()
    negotiation.add_argument('--parley-timeout', action='store_true', help='Leave a negotiation invitation unanswered until both dialogs close')
    negotiation.add_argument('--withdraw', action='store_true', help='Withdraw an unanswered parley request')
    negotiation.add_argument('--treaty', action='store_true', help='Agree to a ceasefire, cancel it and check the retained treaty editor')
    negotiation.add_argument('--embassy', action='store_true', help='Found a city and visit peer cities and help in an embassy scenario from --scenario-from')
    negotiation.add_argument('--intelligence', action='store_true', help='Open the Civilopedia and check a denied peer intelligence visit during negotiations')
    negotiation.add_argument('--intelligence-expiry', action='store_true', help='Expire the turn timer in peer intelligence and finish the draft gift')
    negotiation.add_argument('--gold-edit', action='store_true', help='Type 5x9 with a 50-gold treasury and settle the corrected five-gold offer')
    negotiation.add_argument('--city-offer', action='store_true', help='Found a city, retain its selection during disclosure, decline it and accept gold')
    negotiation.add_argument('--unit-offer', action='store_true', help='Retain a checked unit across sorting and disclosure, decline it and then accept gold')
    negotiation.add_argument('--disclosure', action='store_true', help='Share and hide details with an offer and chat draft open')
    parser.add_argument('--chat', action='store_true')
    parser.add_argument('--chat-files', action='store_true', help='Reload private chat logs, use file macros and verify history on exit')
    parser.add_argument('--bad-address', action='store_true', help='Correct an invalid local address before hosting')
    parser.add_argument('--naming-loss', choices=['host', 'join'], help='Disconnect this process while the other player is naming a city')
    parser.add_argument('--tutorial-loss', choices=['host', 'join'], help='Disconnect this process during the simultaneous introduction')
    parser.add_argument('--restart', action='store_true', help='Recover from a busy host port, then cancel and reopen LAN discovery')
    parser.add_argument('--bad-guest-rules', action='store_true', help='Reject malformed local scenario rules on the guest and retry in both existing windows')
    parser.add_argument('--bad-rules', action='store_true', help='Try malformed rules before loading a valid campaign')
    parser.add_argument('--retry', action='store_true', help='Join before the host starts listening, then retry the address')
    parser.add_argument('--expire', action='store_true', help='Wait for a LAN listing to expire, then rehost')
    parser.add_argument('--lan', action='store_true')
    parser.add_argument('--ruler', action='store_true', help='Edit the joining ruler, civilization and government title')
    parser.add_argument('--reconnect', action='store_true', help='Stop the guest on turn two and reclaim its civilization from a fresh process')
    parser.add_argument('--rejoin', action='store_true', help='Leave before launch and register again in the same lobby')
    parser.add_argument('--reject', action='store_true', help='Reject the first registration and admit the second')
    parser.add_argument('--cross-claims', action='store_true', help='Two guests claim one civilization before the host can reply. Use a 4000-pixel screen.')
    parser.add_argument('--claim-timeout', action='store_true', help='Suspend the test host while the guest requests a civilization and verify timeout recovery')
    parser.add_argument('--claim-conflict', action='store_true', help='Claim the highlighted civilization from the host, then reselect as guest')
    parser.add_argument('--registration', action='store_true')
    parser.add_argument('--external', choices=('host', 'join'),
                        help='Launch only this cleanroom role. Use the UI with an external peer until desktop exit or OUTPUT/stop.')
    parser.add_argument('--bind-address', type=ipaddress.IPv4Address, help='Local address for --external')
    parser.add_argument('--second-guest', action='store_true', help='Use a distinct player name on a second external join')
    parser.add_argument('--load-net', type=Path, help='Start --external host from a private classic NET')
    parser.add_argument('--rivers', type=Path, help='Install a private Rivers campaign directory for this external peer')
    parser.add_argument('--player-script', type=Path, help='Load a local player script in the external automation desktop')
    parser.add_argument('--player-steps', type=int, help='Run --player-script with this step state version')
    args = parser.parse_args()
    if args.player_steps is not None and (not args.player_script or not 1 <= args.player_steps <= 0xffffffff):
        parser.error('--player-steps requires --player-script and a positive uint32 version')
    if (args.bind_address or args.rivers or args.player_script) and not args.external:
        parser.error('--bind-address, --rivers and --player-script require --external')
    if args.second_guest and args.external != 'join':
        parser.error('--second-guest requires --external join')
    if args.load_net and (args.external != 'host' or args.load_net.suffix.lower() != '.net'):
        parser.error('--load-net requires --external host and a .NET file')
    if args.external:
        unsupported = [key for key, value in vars(args).items()
                       if value and key not in ('output', 'desktop', 'content', 'external', 'bind_address', 'load_net', 'lan',
                                                'rivers', 'player_script', 'player_steps', 'second_guest')]
        if unsupported:
            parser.error(f'Use the desktop UI for external peer options: {unsupported}')
    if args.save_expiry and (args.timed_drag or args.autoplay or args.intelligence_expiry or args.decision_expiry):
        parser.error('--save-expiry needs its own custom turn clock')
    if args.timed_drag:
        if args.autoplay or args.decision_expiry or args.intelligence_expiry:
            parser.error('--timed-drag needs its own custom turn clock')
        args.drag = True
    if args.intelligence_expiry:
        args.intelligence = True
        if args.autoplay or args.decision_expiry:
            parser.error('--intelligence-expiry needs its own custom turn clock')
    if args.decision_expiry and args.autoplay:
        parser.error('--decision-expiry needs an interactive first turn')
    if args.cross_claims and (args.claim_timeout or args.claim_conflict):
        parser.error('--cross-claims requires both guests to make their first request together')
    if args.test_password and not (args.save or args.resume_from or args.reconnect):
        parser.error('--test-password requires --save, --resume-from or --reconnect')
    if args.embassy:
        args.scenario_play = True
        args.parley = True
    if args.unit_offer or args.city_offer:
        args.disclosure = True
    if args.withdraw or args.disclosure or args.parley_timeout or args.gold_edit or args.intelligence or args.treaty:
        args.parley = True
    if args.chat_files:
        args.chat = True
    if args.large:
        args.world = True
    if args.world:
        args.profile = True
    if args.step_loss:
        args.step_transfer = True
    if args.step_resume_movement:
        if args.step_loss or args.script_transfer or not args.simultaneous:
            parser.error('--step-resume-movement requires a planned simultaneous step transfer')
        args.step_transfer = True
    if args.tutorial_loss or args.naming_loss:
        if args.world or args.resume_from or args.scenario_from:
            parser.error('Disconnect during introduction or naming requires a fresh Chieftain game')
        args.simultaneous = True
    if args.expire or args.restart:
        args.lan = True
    if args.retry and args.lan:
        parser.error('--retry requires a direct Internet join')
    if args.lose_host or args.lose_guest or args.vote_timeout:
        args.vote = True
    if args.bad_rules or args.bad_guest_rules:
        args.scenario_rules = True
    if args.scenario_reward and not args.resume_from:
        args.scenario_play = True
    if args.scenario_play and not args.scenario_from:
        parser.error("--scenario-play requires --scenario-from")
    if args.scenario_rules and not args.scenario_from:
        parser.error('--scenario-rules requires --scenario-from')
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    campaign = Path('scenarios/rivers')
    if args.rivers:
        installed = root / args.external / campaign
        installed.mkdir(parents=True)
        for filename in ('campaign.scn', 'campaign.txt', 'RULES.TXT', 'events.txt'):
            (installed / filename).write_bytes((args.rivers / filename).read_bytes())
        scenario = installed / 'campaign.scn'
    resuming_campaign = args.resume_from and (args.resume_from / 'host' / campaign).is_dir()
    if args.load_net:
        restored = (installed if args.rivers else root) / 'resume.net'
        restored.write_bytes(args.load_net.read_bytes())
    previous_seats = {}
    turn_offset = 0
    if args.resume_from:
        if args.scenario_from:
            parser.error('Choose either --resume-from or --scenario-from')
        if resuming_campaign:
            # Keep the original F03 context and independent briefing texts.
            # Only the host loads the NET. Events resume from stored state.
            for role in ('host', 'join'):
                destination = root / role / campaign
                destination.mkdir(parents=True)
                for filename in ('RULES.TXT', 'campaign.txt'):
                    item = args.resume_from / role / campaign / filename
                    if item.is_file():
                        (destination / filename).write_bytes(item.read_bytes())
            source, = (args.resume_from / 'host' / campaign).glob('*.NET')
            restored = root / 'host' / campaign / 'resume.net'
        else:
            source, = (args.resume_from / 'host').glob('*.NET')
            restored = root / 'resume.net'
        restored.write_bytes(source.read_bytes())
        for role in ('host', 'join'):
            snapshot = args.resume_from / f'{role}-save.json'
            if not snapshot.exists():
                saved_round = 2 if resuming_campaign and args.simultaneous else 1
                snapshot = args.resume_from / f'{role}-{saved_round}.json'
            previous_seats[role] = json.loads(snapshot.read_text())
        turn_offset = previous_seats['host']['play']['Turn'] - 1
    if args.chat_files:
        # The default lobby uses Player in seats 1 and 2. Seed separate
        # histories before either process starts, including a Latin-1 name.
        for seat, peer in enumerate(('host', 'join'), start=1):
            directory = root / peer / 'chat' / b'Player'.hex().upper() / str(seat)
            directory.mkdir(parents=True)
            (directory / 'chatlog.txt').write_bytes(f'André: private {peer}\r\n'.encode('latin1'))
    if args.scenario_from:
        scenario = root / 'host' / 'scenarios' / 'rivers' / 'campaign.scn'
        scenario.parent.mkdir(parents=True)
        guest = root / 'join' / 'scenarios' / 'rivers'
        guest.mkdir(parents=True)
        (guest / 'campaign.txt').write_text('@SCENARIO\n^Guest briefing. Hold both banks.\n\n@END\n')
        probe = Path('tests/OpenCiv2.FoundationProbe/bin/Release/net11.0/OpenCiv2.FoundationProbe.dll')
        if args.scenario_rules:
            fixture = root / 'fixture'
            subprocess.run(['dotnet', str(probe), '--desktop-artwork', str(fixture)], check=True)
            for folder in (scenario.parent, guest):
                (folder / 'RULES.TXT').write_bytes((fixture / 'RULES.TXT').read_bytes())
        subprocess.run(['dotnet', str(probe), '--desktop-embassy-scenario' if args.embassy else '--desktop-new-scenario', str(args.scenario_from), str(scenario)], check=True)
        scenario.with_suffix('.txt').write_text('@SCENARIO\n^^Technology %NUMBER0/10\nHold both banks.\n\n@END\n')
        events = '@BEGINEVENTS\n@IF\nScenarioLoaded\n@THEN\nText\nFlood warning\nENDTEXT\nJustOnce\n@ENDIF\n'
        if args.scenario_reward:
            events += '@IF\nTurn\nTurn=Every\n@THEN\nChangeMoney\nReceiver=Scenario People 2\nAmount=17\nJustOnce\n@ENDIF\n'
        (scenario.parent / 'events.txt').write_text(events + '@ENDEVENTS\n')
        args.profile = True
    driver = X11()
    driver.x.XMoveWindow.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_int, ctypes.c_int]
    processes = []
    pickers = {}
    active = {}
    windows = {}
    controls = {}

    def launch(role):
        observation = root / (role + '.json')
        script = ['--script', 'examples/automation/network-turn.lua'] if args.script or args.script_transfer or args.step_transfer else []
        if args.player_script:
            script = ['--script', str(args.player_script.resolve(strict=True))]
            if args.player_steps is not None:
                script += ['--steps', str(args.player_steps)]
        if args.reject_record:
            script = ['--script', 'examples/automation/network-turn.lua', '--record', str(root / 'local.trace')]
        if args.script_transfer and role == 'join':
            script = ['--script', 'examples/automation/network-handoff.lua']
        if args.step_transfer and role == 'join':
            script = ['--script', 'examples/automation/network-steps.lua', '--steps', '1']
        process = subprocess.Popen([str(args.desktop), *script, '--checkout-content', str(args.content.resolve()),
                                    '--storage-directory', str(root / role), '--game', 'new',
                                    '--map-renderer', 'cpu', '--observe', str(observation)])
        processes.append(process)
        active[role] = process

        def control(name):
            deadline = time.monotonic() + 45
            while time.monotonic() < deadline:
                if process.poll() is not None:
                    raise RuntimeError(f'{role} exited with {process.returncode}')
                time.sleep(.1)
                try:
                    box = json.loads(observation.read_text()).get('controls', {}).get(name)
                except (FileNotFoundError, json.JSONDecodeError):
                    continue
                if box and box['height'] > 0 and box['enabled']:
                    return box
            raise TimeoutError(f'{role} did not show {name}')

        controls[role] = control
        control('network')
        window = driver.window_for(process.pid)
        windows[role] = window
        driver.wait_placement(window)
        driver.x.XMoveWindow(driver.display, window, {"host": 10, "join": 1300, "third": 2580}[role], 100)
        driver.x.XFlush(driver.display)
        driver.wait_placement(window)
        if args.external:
            driver.activate(window)
            time.sleep(.4)
        if args.retry and role == 'host':
            driver.click(window, control('network'))
            control('network-host')
            return
        steps = ('network', 'network-host' if role == 'host' else 'network-join')
        if args.lan:
            steps = (('network', 'network-lan', 'network-host') if role == 'host'
                     else ('network', 'network-find', 'network-connect'))
        if args.expire and role == 'join':
            steps = ('network', 'network-find')
        def expect_failure(prefix, filename):
            deadline = time.monotonic() + 10
            while time.monotonic() < deadline:
                time.sleep(.2)
                current = json.loads(observation.read_text())
                if current['message'].startswith(prefix):
                    subprocess.run(['import', '-window', str(window), str(root / filename)], check=True)
                    return
            raise TimeoutError(f"Expected {prefix}, received {current['message']}")

        if args.reject_record:
            driver.click(window, control('network'))
            for side in ('host', 'join'):
                driver.click(window, control('network-' + side))
                expect_failure('Local replay recording cannot capture', side + '-record.png')
                driver.click(window, control('home'))
                driver.click(window, control('network'))
            assert not (root / 'local.trace').exists()
            return

        def choose_file(path):
            driver.activate(window)
            driver.click(window, control('network-load'))
            deadline = time.monotonic() + 12
            while time.monotonic() < deadline:
                dialog = driver.window_for(process.pid, excluding=window, visible=True, min_height=150)
                if dialog:
                    break
                time.sleep(.1)
            else:
                raise RuntimeError('No native network file chooser')
            driver.wait_placement(dialog)
            driver.activate(dialog)
            time.sleep(.6)
            driver.x.XSetInputFocus(driver.display, dialog, 1, 0)
            driver.chord('Control_L', 'l')
            driver.chord('Control_L', 'a')
            for char in str(path):
                driver.key({'/': 'slash', '.': 'period', '-': 'minus'}.get(char, char))
            time.sleep(.5)
            driver.key('Return')
            time.sleep(2)

        pickers[role] = choose_file
        for name in steps:
            if (args.cross_claims and name in ('network-join', 'network-find')) or (
                    args.bind_address and name == steps[1]):
                # N01 promotion identifies the successor by its advertised address.
                driver.activate(window)
                driver.click(window, control('local-address'))
                driver.chord('Control_L', 'a')
                address_text = str(args.bind_address) if args.bind_address else ('127.0.0.2' if role == 'join' else '127.0.0.3')
                for char in address_text:
                    driver.key('period' if char == '.' else char)
                time.sleep(.3)
            if (role == 'third' or args.second_guest) and name in ('network-join', 'network-find'):
                driver.activate(window)
                driver.click(window, control('player-name'))
                driver.chord('Control_L', 'a')
                for letter in 'river':
                    driver.key(letter)
            if args.restart and name == 'network-host':
                with socket.socket() as occupied:
                    occupied.bind(('127.0.0.1', 4993))
                    occupied.listen()
                    driver.click(window, control(name))
                    expect_failure('TCP port 4993 is already in use.', 'busy-port.png')
                control('network-host')
            if args.restart and name == 'network-find':
                driver.click(window, control(name))
                control('network-connect')
                subprocess.run(['import', '-window', str(window), str(root / 'before-cancel.png')], check=True)
                driver.click(window, control('back'))
                control('network-find')
            if name == 'network-host' and args.bad_address:
                driver.activate(window)
                def address(value):
                    driver.click(window, control('local-address'))
                    driver.chord('Control_L', 'a')
                    for char in value:
                        driver.key('period' if char == '.' else char)
                    time.sleep(.3)
                address('0.0.0.0')
                driver.click(window, control(name))
                expect_failure('Enter a local IPv4 address', 'invalid-address.png')
                address('192.0.2.51')
                expect_failure('This address was not detected', 'unavailable-address.png')
                driver.click(window, control('network-adapter'))
                time.sleep(.4)
                driver.key('Down')
                driver.key('Home')
                driver.key('Return')
                deadline = time.monotonic() + 5
                while json.loads(observation.read_text())['message']:
                    if time.monotonic() > deadline:
                        subprocess.run(['import', '-window', str(window), str(root / 'adapter-failure.png')], check=True)
                        raise AssertionError('Selecting loopback did not clear the address warning')
                    time.sleep(.1)
            if name == 'network-host' and (args.resume_from or args.load_net):
                choose_file(restored)
                continue
            if name == 'network-host' and (args.scenario_from or args.rivers):
                if args.bad_rules:
                    invalid = scenario.with_suffix('.oc2save')
                    invalid.write_bytes(b'unsupported native container')
                    choose_file(invalid)
                    expect_failure('TCP/IP requires a classic', 'bad-save.png')
                    rules = scenario.parent / 'RULES.TXT'
                    valid = rules.read_bytes()
                    rules.write_text('@COSMIC\n3\n')
                    choose_file(scenario)
                    expect_failure('Cannot install RULES.TXT.', 'bad-rules.png')
                    rules.write_bytes(valid)
                choose_file(scenario)
                control('network-scenario-level')
                subprocess.run(['import', '-window', str(window), str(root / 'briefing.png')], check=True)
                continue
            if args.world and name == 'network-host':
                driver.activate(window)
                for field, row in [('size', 2 if args.large else 1), ('difficulty', 2), ('barbarians', 2)]:
                    driver.click(window, control('network-' + field))
                    time.sleep(.3)
                    driver.key('Home')
                    for _ in range(row):
                        driver.key('Down')
                    driver.key('Return')
                    time.sleep(.3)
                driver.click(window, control('network-flat'))
                time.sleep(.3)
                subprocess.run(['import', '-window', str(window), str(root / 'world.png')], check=True)
            control(name)
            time.sleep(.3)
            driver.click(window, control(name))
        control('back')

    try:
        if args.external:
            launch(args.external)
            print(f'External peer session. Create {root / "stop"} to end the test desktop.', flush=True)
            while not (root / 'stop').exists():
                result = active[args.external].poll()
                if result is not None:
                    raise SystemExit(result)
                time.sleep(.2)
            return
        launch('host')
        if args.reject_record:
            return
        launch('join')
        if args.cross_claims:
            controls['host']('network-start')
            launch('third')
        time.sleep(2)
        def click(role, name):
            control = controls[role]
            control(name)
            time.sleep(.4)
            driver.click(windows[role], control(name))

        def confirm_password(role):
            def submit(text):
                driver.activate(windows[role])
                click(role, 'network-password')
                for char in text:
                    driver.key(char)
                click(role, 'network-confirm')
            submit('mistyped')
            deadline = time.monotonic() + 10
            while time.monotonic() < deadline:
                state = json.loads((root / (role + '.json')).read_text())
                if 'Incorrect password' in state['message']:
                    (root / (role + '-retry.json')).write_text(json.dumps(state))
                    break
                time.sleep(.1)
            else:
                raise TimeoutError('No password correction prompt')
            click(role, 'network-cancel-password')
            controls[role]('network-tribes')
            click(role, 'network-confirm')
            submit('sample')

        if args.expire:
            controls['join']('network-connect')
            def capture_listing(filename):
                subprocess.run(['import', '-window', str(windows['join']), str(root / filename)], check=True)
            capture_listing('listed.png')
            click('host', 'back')
            controls['host']('network-host')
            deadline = time.monotonic() + 25
            while time.monotonic() < deadline:
                time.sleep(.2)
                join = json.loads((root / 'join.json').read_text())['controls']['network-connect']
                if join and not join['enabled']:
                    break
            else:
                raise TimeoutError('Stale game remained selectable')
            capture_listing('expired.png')
            click('host', 'network-lan')
            click('host', 'network-host')
            click('join', 'network-connect')
            controls['host']('network-start')
        if args.retry:
            controls['join']('network-retry')
            subprocess.run(['import', '-window', str(windows['join']), str(root / 'retry.png')], check=True)
            click('host', 'network-host')
            controls['host']('back')
            click('join', 'network-retry')
            controls['host']('network-start')

        if args.rejoin or args.reject:
            controls['host']('network-start')
            if args.reject:
                click('host', 'network-reject')
                deadline = time.monotonic() + 10
                while time.monotonic() < deadline:
                    time.sleep(.2)
                    result = json.loads((root / 'join.json').read_text())
                    if result['message'] == 'The host declined your connection.':
                        (root / 'rejected.json').write_text(json.dumps(result))
                        subprocess.run(['import', '-window', str(windows['join']), str(root / 'rejected.png')], check=True)
                        break
                else:
                    raise TimeoutError(f"Guest rejection message was {result['message']}")
            click('join', 'back')
            controls['join']('network-join')
            deadline = time.monotonic() + 10
            while time.monotonic() < deadline:
                time.sleep(.2)
                if not json.loads((root / 'host.json').read_text())['controls']['network-start']['enabled']:
                    break
            else:
                raise TimeoutError('Player remained in the lobby after cancellation')
            click('join', 'network-join')
            controls['host']('network-start')
        if args.bad_guest_rules:
            guest_rules = guest / 'RULES.TXT'
            valid = guest_rules.read_bytes()
            guest_rules.write_text('@COSMIC\n3\n')
            click('host', 'network-start')
            deadline = time.monotonic() + 30
            while time.monotonic() < deadline:
                time.sleep(.2)
                result = json.loads((root / 'join.json').read_text())
                if result.get('message', '').startswith('Cannot prepare scenario rivers.'):
                    (root / 'guest-error.json').write_text(json.dumps(result))
                    assert not (result['controls'].get('network-confirm') or {}).get('height')
                    subprocess.run(['import', '-window', str(windows['join']), str(root / 'guest-error.png')], check=True)
                    break
            else:
                raise TimeoutError(f"Guest scenario error was {result.get('message')}")
            click('join', 'back')
            controls['join']('network-join')
            click('host', 'back')
            controls['host']('network-load')
            guest_rules.write_bytes(valid)
            if args.lan:
                click('host', 'network-lan')
            pickers['host'](scenario)
            controls['host']('network-scenario-level')
            click('join', 'network-join')
            controls['host']('network-start')

        if args.registration:
            for role, window in windows.items():
                subprocess.run(['import', '-window', str(window), str(root / (role + '.png'))], check=True)
            return
        if args.world:
            click('host', 'network-starts')
        if args.chat or args.parley:
            click('host', 'network-chat')
        if args.simultaneous and not args.resume_from:
            click('host', 'network-simultaneous')
        if args.double:
            click('host', 'network-movement')
            click('host', 'network-production')
        if args.autoplay or args.decision_expiry or args.intelligence_expiry or args.timed_drag or args.save_expiry:
            driver.activate(windows['host'])
            click('host', 'network-time')
            driver.key('End')
            driver.key('Return')
            click('host', 'network-custom-time')
            if args.autoplay:
                driver.key('minus')
                driver.key('1')
                click('host', 'network-start')
                click('host', 'network-custom-time')
            for key in ('180' if args.autoplay or args.timed_drag else '35' if args.intelligence_expiry else '15'):
                driver.key(key)
        click('host', 'network-start')
        if not args.claim_conflict:
            click('host', 'network-confirm')
            if args.test_password and args.resume_from:
                confirm_password('host')
            time.sleep(1)
        if args.profile:
            controls['join']('network-profile')
            subprocess.run(['import', '-window', str(windows['join']), str(root / 'joining.png')], check=True)
        click('join', 'network-profile')
        if args.claim_conflict:
            controls['join']('network-confirm')
            click('host', 'network-confirm')
            deadline = time.monotonic() + 10
            while time.monotonic() < deadline:
                time.sleep(.1)
                snapshot = json.loads((root / 'join.json').read_text())
                if 'already chosen' in snapshot.get('message', ''):
                    if snapshot['controls']['network-confirm']['enabled']:
                        raise RuntimeError('Confirm remained enabled after a conflicting claim')
                    (root / 'conflict.json').write_text(json.dumps(snapshot))
                    subprocess.run(['import', '-window', str(windows['join']), str(root / 'conflict.png')], check=True)
                    break
            else:
                raise TimeoutError('No visible civilization conflict')
            driver.activate(windows['join'])
            click('join', 'network-tribes')
            driver.key('Home')
            controls['join']('network-confirm')
        if args.ruler:
            driver.activate(windows['join'])
            click('join', 'network-custom-names')
            for field, text in [('ruler', 'linn'), ('plural', 'rangers'), ('adjective', 'forest'), ('title-1', 'chief')]:
                click('join', 'network-' + field)
                driver.chord('Control_L', 'a')
                for char in text:
                    driver.key(char)
            subprocess.run(['import', '-window', str(windows['join']), str(root / 'ruler.png')], check=True)
        if args.cross_claims:
            click('third', 'network-profile')
            for peer in ('join', 'third'):
                controls[peer]('network-confirm')
            # The host owns both requests. Leave both in its socket queues so
            # the clients select against the same published lock mask.
            host_process = active['host']
            host_process.send_signal(signal.SIGSTOP)
            try:
                for peer in ('join', 'third'):
                    click(peer, 'network-confirm')
            finally:
                host_process.send_signal(signal.SIGCONT)
            deadline = time.monotonic() + 15
            while time.monotonic() < deadline:
                time.sleep(.2)
                requests = {peer: json.loads((root / (peer + '.json')).read_text())
                            for peer in ('join', 'third')}
                conflicts = [p for p, state in requests.items() if 'already chosen' in state.get('message', '')]
                if conflicts:
                    loser, = conflicts
                    break
            else:
                raise TimeoutError('Neither guest reported a crossed claim')
            (root / 'claims.json').write_text(json.dumps(requests))
            assert not requests[loser]['controls']['network-confirm']['enabled']
            driver.activate(windows[loser])
            click(loser, 'network-tribes')
            driver.key('Home')
            click(loser, 'network-confirm')
        if args.claim_timeout:
            controls['join']('network-confirm')
            limit = 15 if args.lan else 60
            host_process = active['host']
            host_process.send_signal(signal.SIGSTOP)
            try:
                started = time.monotonic()
                click('join', 'network-confirm')
                while time.monotonic() - started < limit + 10:
                    time.sleep(.1)
                    try:
                        result = json.loads((root / 'join.json').read_text())
                    except (FileNotFoundError, json.JSONDecodeError):
                        continue
                    if result.get('message') != 'The host did not answer the civilization request.':
                        continue
                    elapsed = time.monotonic() - started
                    assert limit <= elapsed < limit + 10, elapsed
                    controls['join']('back')
                    (root / 'claim-timeout.json').write_text(json.dumps(dict(elapsed=elapsed, guest=result)))
                    subprocess.run(['import', '-window', str(windows['join']),
                                    str(root / 'claim-timeout.png')], check=True, timeout=6)
                    break
                else:
                    raise TimeoutError('The guest did not report an unanswered civilization request')
            finally:
                host_process.send_signal(signal.SIGCONT)
            click('join', 'back')
            controls['join']('network-host')
            return
        if not args.cross_claims:
            click('join', 'network-confirm')
        if args.tutorial_loss:
            for role in windows:
                controls[role]('network-continue')
            lost = args.tutorial_loss
            survivor = 'join' if lost == 'host' else 'host'
            active[lost].terminate()
            active[lost].wait(timeout=10)
            deadline = time.monotonic() + 15
            while time.monotonic() < deadline:
                time.sleep(.2)
                try:
                    state = json.loads((root / (survivor + '.json')).read_text())
                except (FileNotFoundError, json.JSONDecodeError):
                    continue
                if state.get('message', '').endswith('was lost.'):
                    (root / 'disconnected.json').write_text(json.dumps(state))
                    subprocess.run(['import', '-window', str(windows[survivor]), str(root / 'disconnected.png')], check=True)
                    assert state['kind'] != 'network'
                    assert not any(box['height'] > 0 and box['enabled']
                                   for key, box in state['controls'].items() if box and key != 'back'), state['controls']
                    click(survivor, 'back')
                    controls[survivor]('network-host')
                    return
            raise TimeoutError('No disconnect notice during simultaneous introduction')
        def receive_world(role):
            continued = False
            deadline = time.monotonic() + 45
            while True:
                try:
                    snapshot = json.loads((root / (role + '.json')).read_text())
                    status = snapshot.get('message', '')
                except (FileNotFoundError, json.JSONDecodeError):
                    snapshot = {}
                    status = 'Observation unavailable'
                intro = snapshot.get('controls', {}).get('network-continue')
                if not continued and intro and intro['height'] > 0 and intro['enabled']:
                    time.sleep(.5)
                    subprocess.run(['import', '-window', str(windows[role]),
                                    str(root / (role + '-tutorial.png'))], check=True)
                    driver.click(windows[role], intro)
                    continued = True
                if snapshot.get('kind') == 'network':
                    break
                if time.monotonic() >= deadline:
                    raise TimeoutError(f'{role} did not receive the world, last status {status}')
                time.sleep(.2)
        for role in windows:
            receive_world(role)

        def read(role):
            return json.loads((root / (role + '.json')).read_text())

        if args.cross_claims:
            peers = {peer: read(peer)['play']['Civilization'] for peer in windows}
            assert len(set(peers.values())) == 3, peers
            assert all(not read(peer)['play']['Stopped'] for peer in windows)
            (root / 'civilizations.json').write_text(json.dumps(peers))
            if not args.transfer:
                return

        def child_window(peer):
            deadline = time.monotonic() + 10
            while time.monotonic() < deadline:
                time.sleep(.25)
                chat = driver.window_for(active[peer].pid, excluding=windows[peer], visible=True, min_height=65 if args.parley else 100)
                if chat:
                    driver.wait_placement(chat)
                    return chat
            raise TimeoutError(f'{peer} did not open its dialog')

        notices = {}
        def ready(role, turn, *, rebound=False):
            deadline = time.monotonic() + 45
            answered = set()
            placed = {}
            while time.monotonic() < deadline:
                time.sleep(.15)
                state = read(role)
                play = state['play']
                if play['Stopped'] or (state.get('command') or {}).get('Status') == 5:
                    raise RuntimeError(f"{role} failed on turn {turn}: {state['message']}")
                if rebound and not (state.get('message') or '').startswith(('You are now hosting.', 'New host · ')):
                    continue
                if play['CanAct'] and play['Turn'] == turn + turn_offset:
                    if args.turn_notice and turn == 1:
                        assert role in notices, (role, 'missing turn notice')
                        assert notices[role]['elapsed'] >= 18, notices[role]
                        notices[role].setdefault('closed', time.monotonic() - notices[role]['started'])
                        (root / 'notices.json').write_text(json.dumps(notices))
                    if args.scenario_reward:
                        expected = 67 if role == 'join' else 50
                        assert play['Gold'] == expected, (role, play['Turn'], play['Civilization'], play['Gold'], expected)
                    if args.ruler and role == 'join' and turn == 1:
                        assert (play['Ruler'], play['Civilization'], play['RulerTitle']) == ('linn', 'rangers', 'chief'), play
                    return state
                for peer in windows:
                    observed = read(peer)
                    interaction = (observed.get('command') or {}).get('Interaction')
                    if args.turn_notice and turn == 1:
                        if 'it is your turn.' in (observed.get('visiblePrompt') or ''):
                            if peer not in notices:
                                notices[peer] = dict(started=time.monotonic(), elapsed=0)
                                (root / f'{peer}-notice.json').write_text(json.dumps(observed))
                            notice = notices[peer]
                            notice['elapsed'] = time.monotonic() - notice['started']
                            continue
                        if peer in notices and 'closed' not in notices[peer]:
                            notice = notices[peer]
                            notice['closed'] = time.monotonic() - notice['started']
                            (root / 'notices.json').write_text(json.dumps(notices))
                    if not interaction:
                        continue
                    key = (peer, interaction['Id']['Value'])
                    choices = observed.get('choices') or {}
                    if key not in answered and len(choices) == 1 and next(iter(choices.values())):
                        if (args.turn_notice or rebound) and placed.get(key) != choices:
                            # Expiry or promotion may replace a dialog before layout settles.
                            placed[key] = choices
                            continue
                        answered.add(key)
                        driver.activate(windows[peer])
                        driver.click(windows[peer], next(iter(choices.values())))
            raise TimeoutError(f"{role} turn {turn}: {state['message']}")

        if args.script_transfer or args.step_transfer or (args.cross_claims and args.transfer):
            def wait_for(role, predicate):
                deadline = time.monotonic() + 20
                while time.monotonic() < deadline:
                    time.sleep(.1)
                    state = read(role)
                    task = state.get('automation') or {}
                    if task.get('Status') == 'Failed':
                        raise RuntimeError(task['Detail'])
                    if predicate(state):
                        return state
                raise TimeoutError(f"{role} transfer: {task} {state['message']}")

            def action(role, command):
                driver.activate(windows[role])
                driver.play_command(windows[role], lambda predicate: wait_for(role, predicate), command)

            ready('host', 1)
            if args.cross_claims:
                def seat(role):
                    return read(role)['play']['Observation']['Observer']['Value']
                guests = sorted(('join', 'third'), key=seat)
                assert [seat(role) for role in guests] == [2, 3]
                action('host', 'network.transfer')
                if args.simultaneous:
                    wait_for('host', lambda s: not s['play']['CanAct'])
                    for peer in guests:
                        ready(peer, 1)
                        click(peer, 'end')
                turn = 1
                for peer in guests:
                    state = ready(peer, turn, rebound=True)
                    assert peers[peer] == state['play']['Civilization']
                    assert not state['play']['Stopped']
                    if peer == 'join':
                        assert state['message'] == 'You are now hosting.', state['message']
                    else:
                        assert state['message'].startswith('New host · '), state['message']
                    (root / f'{peer}-resumed.json').write_text(json.dumps(state))
                    click(peer, 'end')
                continued = ready(guests[0], turn + 1)
                (root / 'continued.json').write_text(json.dumps(continued))
                other = wait_for(guests[1], lambda s: s['play']['Turn'] == turn + 1)
                assert not other['play']['Stopped']
                (root / 'other-continued.json').write_text(json.dumps(other))
                return
            if not args.simultaneous:
                click('host', 'end')
            original = ready('join', 1)
            action('join', 'script.start')
            submission = '(1 submitted)' if args.step_transfer else 'Submitted turn 1'
            wait_for('join', lambda s: submission in s['automation']['Detail'])
            action('join', 'script.pause')
            paused = wait_for('join', lambda s: s['automation']['Paused'])
            (root / 'paused.json').write_text(json.dumps(paused))
            ready('host', 1 if args.simultaneous else 2)
            if args.step_loss:
                active['host'].terminate()
                active['host'].wait(timeout=10)
                ended = wait_for('join', lambda s: s['kind'] == 'network-disconnected')
                (root / 'stopped.json').write_text(json.dumps(ended))
                assert ended['play']['Stopped'] and not ended['play']['CanAct']
                assert ended['automation'] == dict(Status='Stopped', Detail='Network session ended',
                                                   CanStart=False, CanPause=False, CanCancel=False, Paused=False)
                assert ended['play']['Turn'] == paused['play']['Turn']
                return
            action('host', 'network.transfer')
            if args.simultaneous:
                resumed = ready('join', 1, rebound=True)
                assert resumed['automation']['Paused']
                (root / 'resumed.json').write_text(json.dumps(resumed))
                if not args.step_resume_movement:
                    click('join', 'end')
            promoted = resumed if args.step_resume_movement else ready('join', 2, rebound=True)
            assert promoted['automation']['Paused']
            assert promoted['play']['Civilization'] == original['play']['Civilization']
            (root / 'promoted.json').write_text(json.dumps(promoted))
            action('join', 'script.pause')
            if args.step_transfer:
                ready('join', 3)
            finished = wait_for('join', lambda s: s['automation']['Status'] == 'Completed')
            if args.step_transfer:
                submissions = 3 if args.step_resume_movement else 2
                assert finished['automation']['Detail'].endswith(f'({submissions} submitted)')
            else:
                assert finished['automation']['Detail'].splitlines() == ['Submitted turn 1', 'Submitted turn 2']
            continued = ready('join', 3)
            (root / 'continued.json').write_text(json.dumps(continued))
            return

        if args.scenario_from:
            for role in windows:
                state = read(role)
                assert state['play']['Civilization'].startswith('Scenario People'), state['play']['Civilization']
            turn = read('host')['play']['Turn']
            for role in (windows if args.simultaneous else ['host']):
                state = ready(role, turn)
                (root / (role + '-scenario.json')).write_text(json.dumps(state))
            print('Scenario input', turn, flush=True)
            if not args.scenario_play:
                return
            assert turn == 1, 'Use a turn-one NET as the scenario source'

        if args.autoplay:
            guest_ended = False
            deadline = time.monotonic() + 50
            while time.monotonic() < deadline:
                for role in windows:
                    state = read(role)
                    if state['play']['Stopped']:
                        raise RuntimeError(state['message'])
                    if state['play']['CanAct']:
                        # Sequential host expiration reaches the guest before
                        # its first turn when the host civilization plays first.
                        if not args.simultaneous and role == 'join' and state['play']['Turn'] == 1:
                            if not guest_ended:
                                click(role, 'end')
                                guest_ended = True
                            continue
                        assert state['play']['Turn'] == 2, state['play']
                        assert state['networkVote']['TimerSeconds'] == 180
                        print('Autoplay complete', role, flush=True)
                        return
                    choices = state.get('choices') or {}
                    if choices and (state['play']['Turn'] >= 2 or role == 'join' and not args.simultaneous):
                        driver.click(windows[role], next(iter(choices.values())))
                time.sleep(.3)
            raise TimeoutError('No interactive turn after autoplay')

        def positions_at(snapshot):
            return [(unit['Unit']['Slot'], unit['Unit']['Position']) for unit in snapshot['play']['Units']]

        for turn in (1, 2, 3):
            for role in windows:
                state = ready(role, turn)
                other = 'host' if role == 'join' else 'join'
                if args.simultaneous and role == 'host':
                    ready(other, turn)
                    assert read(role)['play']['CanAct']
                else:
                    assert not read(other)['play']['CanAct']
                print(role, turn, state['play']['ActiveUnit'], flush=True)
                (root / f'{role}-{turn}.json').write_text(json.dumps(state))
                if args.resume_from and turn == 1:
                    previous = previous_seats[role]
                    for key in ('Gold', 'Civilization', 'Turn', 'Year'):
                        assert state['play'][key] == previous['play'][key], (role, key)
                    assert positions_at(state) == positions_at(previous)
                    assert state['rules']['gameplay'] == previous['rules']['gameplay']
                if args.save and args.simultaneous and turn > 1 and role == 'host':
                    assert not state['resynchronizationPending']
                if turn == 3:
                    break
                window = windows[role]
                def wait(predicate, peer=role):
                    deadline = time.monotonic() + 12
                    while time.monotonic() < deadline:
                        time.sleep(.08)
                        snapshot = read(peer)
                        if predicate(snapshot):
                            return snapshot
                    raise TimeoutError(f'{peer} move menu')
                if args.naming_loss:
                    lost = args.naming_loss
                    survivor = 'join' if lost == 'host' else 'host'
                    window = windows[survivor]
                    driver.activate(window)
                    driver.key('b')
                    naming = wait(lambda s: s.get('textInput') and s.get('founding'), survivor)
                    driver.click(window, naming['textInput'])
                    driver.chord('Control_L', 'a')
                    for key in 'haven':
                        driver.key(key)
                    (root / 'naming.json').write_text(json.dumps(read(survivor)))
                    departed = read(lost)
                    active[lost].terminate()
                    active[lost].wait(timeout=10)
                    disconnected = wait(lambda s: s.get('message') == 'Lost connection to the host.'
                                        if lost == 'host' else 'disconnected' in s.get('message', ''), survivor)
                    (root / 'disconnected.json').write_text(json.dumps(disconnected))
                    time.sleep(.5)
                    subprocess.run(['import', '-window', str(window), str(root / 'disconnected.png')], check=True)
                    if lost == 'host':
                        assert disconnected['kind'] == 'network-disconnected'
                        assert disconnected['play']['Stopped'] and not disconnected['play']['CanAct']
                        assert not any(disconnected.get(k) for k in ('command', 'prompt', 'textInput', 'choices'))
                        assert disconnected['cities']['Records'] == naming['cities']['Records']
                        driver.key('Return')
                        click('join', 'network')
                        controls['join']('network-join')
                        return
                    assert disconnected['textInput']['enabled']
                    assert disconnected['command']['Interaction']['Id'] == naming['command']['Interaction']['Id']
                    (root / 'join.json').rename(root / 'lost-join.json')
                    launch('join')
                    click('join', 'network-profile')
                    click('join', 'network-confirm')
                    wait(lambda s: 'Waiting for the host to send the world' in s.get('message', ''), 'join')
                    queued = read('host')
                    (root / 'queued.json').write_text(json.dumps(queued))
                    assert queued['command']['Interaction']['Id'] == naming['command']['Interaction']['Id']
                    driver.activate(window)
                    driver.key('Return')
                    report = wait(lambda s: 'haven' in (s.get('prompt') or '') and not s.get('textInput') and s.get('choices'))
                    (root / 'submitted.json').write_text(json.dumps(report))
                    city, = report['cities']['Records']
                    assert city['Name'] == 'haven'
                    driver.click(window, report['choices']['0'])
                    # If the last settler ended movement, the host can reach
                    # its next research choice before yielding for admission.
                    boundary = wait(lambda s: s.get('prompt') == 'Choose the next advance.' and
                                    s.get('choices', {}).get('1') or read('join')['kind'] == 'network')
                    if boundary.get('prompt') == 'Choose the next advance.':
                        (root / 'research.json').write_text(json.dumps(boundary))
                        driver.click(window, boundary['choices']['1'])
                    receive_world('join')
                    returned = read('join')
                    (root / 'reconnected.json').write_text(json.dumps(returned))
                    assert returned['play']['Civilization'] == departed['play']['Civilization']
                    assert positions_at(returned) == positions_at(departed)
                    # Each observer's city projection contains only its own records.
                    assert not returned['cities']['Records']
                    resumed = ready('join', 2)
                    (root / 'resumed.json').write_text(json.dumps(resumed))
                    assert resumed['play']['ActiveUnit'] == departed['play']['ActiveUnit']
                    after = read('host')
                    (root / 'host-after-reconnect.json').write_text(json.dumps(after))
                    restored, = after['cities']['Records']
                    for field in ('Slot', 'Token', 'Name', 'Position'):
                        assert restored[field] == city[field], field
                    return
                if args.drag and turn == 1:
                    driver.activate(window)
                    area = state['worldMap']
                    x = area['x'] + area['width'] // 2
                    y = area['y'] + area['height'] // 2
                    driver.move(window, x, y)
                    before = read(role)['camera']
                    driver.button(1, True)
                    try:
                        driver.move(window, x + 48, y)
                        first = wait(lambda s: s['camera'] != before)['camera']
                        started = time.monotonic()
                        time.sleep(8)
                        driver.move(window, x + 96, y)
                        sample = wait(lambda s: s['camera'] != first)
                        held = sample['camera']
                        if args.timed_drag:
                            assert state['turnTimer'] and sample['turnTimer'] != state['turnTimer']
                            assert sample['play']['Observation']['Revision'] > state['play']['Observation']['Revision']
                        time.sleep(4)
                        driver.move(window, x + 144, y)
                        time.sleep(.6)
                        released = read(role)['camera']
                        result = dict(before=before, first=first, held=held, released=released,
                                      elapsed=time.monotonic() - started)
                        (root / f'{role}-drag.json').write_text(json.dumps(result))
                        assert held == released, result
                    finally:
                        driver.button(1, False)
                    # A fresh gesture must capture again after the forced release.
                    time.sleep(.5)
                    driver.button(1, True)
                    try:
                        driver.move(window, x + 48, y)
                        wait(lambda s: s['camera'] != held)
                    finally:
                        driver.button(1, False)
                if args.reconnect and turn == 2 and role == 'host':
                    before_loss = read('join')
                    (root / 'before-loss.json').write_text(json.dumps(before_loss))
                    processes[1].terminate()
                    processes[1].wait(timeout=10)
                    (root / 'join.json').rename(root / 'disconnected.json')
                    wait(lambda s: 'disconnected' in s.get('message', ''))
                    launch('join')
                    click('join', 'network-profile')
                    click('join', 'network-confirm')
                    if args.test_password:
                        confirm_password('join')
                    receive_world('join')
                    returned = read('join')
                    (root / 'reconnected.json').write_text(json.dumps(returned))
                    assert returned['rules']['gameplay'] == before_loss['rules']['gameplay']
                    assert returned['play']['Civilization'] == before_loss['play']['Civilization']
                    assert returned['play']['Gold'] == before_loss['play']['Gold']
                    assert positions_at(returned) == positions_at(before_loss)
                    ready('host', 2)
                    click('host', 'end')
                    if args.simultaneous:
                        ready('host', 3)
                    recovered = ready('join', 3 if args.simultaneous else 2)
                    (root / 'recovered-input.json').write_text(json.dumps(recovered))
                    if args.chat:
                        assert all(read(peer)['chat']['contacts'] == 1 and not read(peer)['chat']['Open'] for peer in windows)
                        driver.activate(windows['join'])
                        driver.chord('Control_L', 'c')
                        chat = child_window('join')
                        driver.activate(chat)
                        for y in (28, 510):
                            driver.click(chat, dict(enabled=True, x=20, y=y, width=8, height=8))
                        for key in ('b', 'a', 'c', 'k', 'Return'):
                            driver.key(key)
                        received = child_window('host')
                        assert read('host')['chat']['Open']
                        for peer, dialog in (('host', received), ('join', chat)):
                            subprocess.run(['import', '-window', str(dialog), str(root / (peer + '-chat-reconnected.png'))], check=True)
                            driver.activate(dialog)
                            driver.key('Escape')
                        driver.activate(windows['join'])
                    click('join', 'end')
                    if args.simultaneous:
                        click('host', 'end')
                    resumed = ready('host', 4 if args.simultaneous else 3)
                    (root / 'continued.json').write_text(json.dumps(resumed))
                    return
                # N03 §5 exhausts all units before production and skips the
                # ordinary all-unit reset in the resumed simultaneous round.
                exhausted = (args.resume_from or args.scenario_play) and args.simultaneous
                if exhausted and turn == 1:
                    assert state['play']['ActiveUnit'] is None
                    assert all(unit['MovesLeft'] == 0 for unit in state['play']['Units'])
                if turn == (2 if exhausted else 1):
                    driver.x.XRaiseWindow(driver.display, window)
                    driver.x.XSetInputFocus(driver.display, window, 1, 0)
                    if args.intelligence and role == 'host':
                        driver.activate(window)
                        driver.play_command(window, wait, 'encyclopedia')
                        book = wait(lambda s: s.get('encyclopediaSelection'))
                        assert book['encyclopediaSelection']['count'] > 1
                        (root / 'encyclopedia.json').write_text(json.dumps(book['encyclopediaSelection']))
                        driver.key('Escape')
                        wait(lambda s: not s.get('encyclopediaOpen'))
                    if args.save_expiry and role == 'host':
                        driver.activate(window)
                        driver.chord('Control_L', 's')
                        opened = wait(lambda s: s.get('savePicker'))
                        assert opened['turnTimer']
                        (root / 'picker.json').write_text(json.dumps(opened))
                        ticking = wait(lambda s: s.get('savePicker') and s['turnTimer']
                                       and s['turnTimer'] != opened['turnTimer'])
                        (root / 'ticking.json').write_text(json.dumps(ticking))
                        # No host input until the session advances itself.
                        if not args.simultaneous:
                            ready('join', 1)
                            click('join', 'end')
                        continued = ready('host', 2)
                        assert not continued.get('savePicker')
                        assert not continued['play']['CommandPending']
                        assert not list((root / 'host').glob('*.[nN][eE][tT]'))
                        (root / 'continued.json').write_text(json.dumps(continued))
                        return
                    if args.decision_expiry and role == 'host':
                        driver.activate(window)
                        driver.key('b')
                        naming = wait(lambda s: s.get('textInput') and s.get('founding'))
                        (root / 'naming.json').write_text(json.dumps(naming))
                        assert naming['turnTimer']
                        deadline = time.monotonic() + 25
                        while time.monotonic() < deadline:
                            time.sleep(.2)
                            expired = read(role)
                            if expired['turnTimer'].endswith('0:00'):
                                break
                        (root / 'expired.json').write_text(json.dumps(expired))
                        assert expired['command']['Interaction']['Id'] == naming['command']['Interaction']['Id']
                        assert expired['textInput']
                        assert expired['turnTimer'].endswith('0:00'), expired['turnTimer']
                        driver.key('Escape')
                        wait(lambda s: not s.get('founding') and not s['play']['CommandPending'])
                        if not args.simultaneous:
                            ready('join', 1)
                            click('join', 'end')
                        continued = ready('host', 2)
                        assert not continued['cities']['Records']
                        assert continued['play']['ActiveUnit'] == naming['play']['ActiveUnit']
                        assert not continued['play']['CommandPending']
                        assert not continued.get('founding')
                        (root / 'continued.json').write_text(json.dumps(continued))
                        return
                    if (args.city_offer or args.embassy) and role == 'host':
                        driver.activate(window)
                        driver.key('b')
                        naming = wait(lambda s: s.get('textInput') and s.get('founding'))
                        driver.click(window, naming['textInput'])
                        driver.chord('Control_L', 'a')
                        for key in 'cedar':
                            driver.key(key)
                        driver.click(window, read(role)['choices']['0'])
                        report = wait(lambda s: 'cedar' in (s.get('prompt') or '').lower() and not s.get('textInput') and s.get('choices'))
                        (root / 'founded.json').write_text(json.dumps(report))
                        time.sleep(.7)
                        subprocess.run(['import', '-window', str(window), str(root / 'founded.png')], check=True)
                        driver.click(window, read(role)['choices']['0'])
                        time.sleep(.6)
                        # Founding can consume the final settler and pass control.
                        # Allow the other player to acknowledge the turn notice.
                        current = read(role)
                        if current.get('founding') and current['command']['Interaction']['Id'] == report['command']['Interaction']['Id']:
                            driver.click(window, current['choices']['0'])
                        wait(lambda s: not s.get('founding') and not s['play']['CommandPending'])
                        if not read(role)['play']['CanAct']:
                            ready('join', turn)
                    if (args.chat or args.parley) and role == 'host':
                        driver.click(window, dict(enabled=True, x=1110, y=170, width=4, height=4))
                        time.sleep(.5)
                        if args.city_offer or args.embassy:
                            driver.activate(windows['join'] if args.embassy else window)
                        driver.chord('Control_L', 'c')
                        time.sleep(.5)
                        first = 'join' if read('join')['chat']['Open'] else 'host'
                        second = 'join' if first == 'host' else 'host'
                        sender = child_window(first)
                        driver.activate(sender)
                        if args.parley:
                            def action(peer, stage, x=32, bottom=35):
                                deadline = time.monotonic() + 10
                                while read(peer)['meeting']['stage'] != stage:
                                    if time.monotonic() >= deadline:
                                        raise TimeoutError(f'{peer} waiting for {stage}, got {read(peer)["meeting"]}')
                                    time.sleep(.1)
                                panel = child_window(peer)
                                driver.activate(panel)
                                attrs = WindowAttributes()
                                driver.x.XGetWindowAttributes(driver.display, panel, ctypes.byref(attrs))
                                subprocess.run(['import', '-window', str(panel), str(root / (stage + '.png'))], check=True)
                                driver.click(panel, dict(enabled=True, x=x, y=attrs.height-bottom, width=4, height=4))
                                return panel
                            before = {peer: read(peer)['meeting']['Balance'] for peer in windows}
                            driver.click(sender, dict(enabled=True, x=470, y=62, width=4, height=4))
                            if args.withdraw or args.parley_timeout:
                                deadline = time.monotonic() + 10
                                while read(second)['meeting']['stage'] != 'Invited':
                                    if time.monotonic() >= deadline:
                                        raise TimeoutError('No negotiation invitation')
                                    time.sleep(.1)
                                if args.parley_timeout:
                                    started = time.monotonic()
                                    invite = child_window(second)
                                    subprocess.run(['import', '-window', str(invite), str(root / 'unanswered.png')], check=True)
                                    deadline = started + 32
                                else:
                                    action(first, 'Requesting')
                                while any(read(peer)['meeting']['stage'] != 'Closed' for peer in windows):
                                    if time.monotonic() >= deadline:
                                        raise TimeoutError('Meeting remained open after withdrawal or timeout')
                                    time.sleep(.1)
                                if args.parley_timeout:
                                    elapsed = time.monotonic() - started
                                    result = {peer: read(peer)['meeting'] for peer in windows}
                                    (root / 'invitation-timeout.json').write_text(json.dumps(dict(elapsed=elapsed, sender=first, peers=result)))
                                    assert 18 <= elapsed <= 32, elapsed
                                    expected = 'No reply.' if args.lan else 'Audience declined.'
                                    assert result[first]['Notice'] == expected, result
                                else:
                                    assert read(second)['meeting']['Notice'] == 'Negotiation cancelled.'
                                assert before == {peer: read(peer)['meeting']['Balance'] for peer in windows}
                            else:
                                action(second, 'Invited')
                                action(first, 'Accepted')
                                panel = action(first, 'Compose', 50, 103)
                                driver.click(panel, dict(enabled=True, x=55, y=116, width=4, height=4))
                                for key in ('h', 'i', 'Return'):
                                    driver.key(key)
                                deadline = time.monotonic() + 10
                                while read(second)['chat']['Unread'] == 0:
                                    if time.monotonic() >= deadline:
                                        raise TimeoutError('No message in negotiation history')
                                    time.sleep(.1)
                                assert not read(second)['chat']['Open']
                                action(first, 'Compose', 50, 103)
                                time.sleep(.5)
                                if args.treaty:
                                    def choose_treaty(window, y):
                                        driver.activate(window)
                                        driver.click(window, dict(enabled=True, x=55, y=y, width=4, height=4))
                                        driver.key('End')
                                        driver.key('Return')
                                        time.sleep(.5)

                                    choose_treaty(panel, 182)
                                    action(first, 'Compose')
                                    action(second, 'Review')
                                    deadline = time.monotonic() + 10
                                    while read(first)['meeting']['Notice'] != 'Offer accepted.':
                                        if time.monotonic() >= deadline:
                                            raise TimeoutError('Ceasefire was not accepted')
                                        time.sleep(.1)
                                    time.sleep(.6)
                                    panel = child_window(second)
                                    choose_treaty(panel, 182)
                                    choose_treaty(panel, 225)
                                    driver.click(panel, dict(enabled=True, x=50, y=116, width=4, height=4))
                                    driver.key('d')
                                    time.sleep(.4)
                                    action(second, 'Compose')
                                    deadline = time.monotonic() + 10
                                    while any(read(peer)['meeting']['Notice'] != 'Treaty cancelled.' for peer in windows):
                                        if time.monotonic() >= deadline:
                                            raise TimeoutError('Cancellation did not reach both players')
                                        time.sleep(.1)
                                    assert read(first)['meeting']['stage'] == 'AwaitOffer'
                                    assert read(second)['meeting']['stage'] == 'Compose'
                                    assert read(second)['meeting']['draft']
                                    assert before == {peer: read(peer)['meeting']['Balance'] for peer in windows}
                                    panel = child_window(second)
                                    subprocess.run(['import', '-window', str(panel), str(root / 'cancelled.png')], check=True, timeout=6)
                                    action(first, 'AwaitOffer')
                                    time.sleep(.8)
                                    assert all(read(peer)['meeting']['stage'] == 'Closed' for peer in windows)
                                    return
                                if args.unit_offer or args.city_offer:
                                    if args.city_offer:
                                        assert first == 'host'
                                    driver.click(panel, dict(enabled=True, x=70, y=249, width=4, height=4))
                                    if args.city_offer:
                                        driver.key('Down')
                                    driver.key('Down')
                                    driver.key('Return')
                                    time.sleep(.5)
                                    driver.click(panel, dict(enabled=True, x=23, y=287 if args.city_offer else 319, width=4, height=4))
                                    if args.unit_offer:
                                        driver.click(panel, dict(enabled=True, x=54, y=287, width=4, height=4))
                                    subprocess.run(['import', '-window', str(panel), str(root / ('selected-city.png' if args.city_offer else 'sorted.png'))], check=True)
                                elif args.gold_edit:
                                    assert before[first] == 50
                                    for key in ('5', 'x', '9'):
                                        driver.key(key)
                                        time.sleep(.3)
                                    subprocess.run(['import', '-window', str(panel), str(root / 'gold.png')], check=True)
                                else:
                                    driver.key('1')
                                if args.disclosure:
                                    panel = child_window(second)
                                    driver.activate(panel)
                                    driver.click(panel, dict(enabled=True, x=55, y=116, width=4, height=4))
                                    driver.key('x')
                                    for reveal in (True, False):
                                        action(second, 'AwaitOffer', 115)
                                        deadline = time.monotonic() + 10
                                        while time.monotonic() < deadline:
                                            time.sleep(.1)
                                            meeting = read(first)['meeting']
                                            if meeting['cities'] == meeting['units'] == reveal:
                                                assert read(second)['meeting']['draft']
                                                (root / ('shared.json' if reveal else 'hidden.json')).write_text(json.dumps(meeting))
                                                break
                                        else:
                                            raise TimeoutError(f'Disclosure stalled at {meeting}')
                                if args.embassy:
                                    assert first == 'join'
                                    driver.click(panel, dict(enabled=True, x=330, y=116, width=4, height=4))
                                    time.sleep(.7)
                                    visit = driver.window_for(active[first].pid, excluding=windows[first], visible=True, min_height=500)
                                    assert visit, 'Embassy report not found'
                                    driver.activate(visit)
                                    def capture(name):
                                        time.sleep(.4)
                                        subprocess.run(['import', '-window', str(visit), str(root / (name + '.png'))], check=True, timeout=6)
                                    capture('embassy')
                                    driver.click(visit, dict(enabled=True, x=116, y=527, width=4, height=4))
                                    capture('cities')
                                    driver.click(visit, dict(enabled=True, x=51, y=58, width=4, height=4))
                                    capture('returned')
                                    driver.click(visit, dict(enabled=True, x=51, y=193, width=4, height=4))
                                    capture('advance')
                                    def pixels(name):
                                        return subprocess.check_output(['convert', str(root / (name + '.png')), 'rgb:-'])
                                    assert pixels('cities') != pixels('embassy')
                                    assert pixels('advance') != pixels('returned')
                                    driver.key('Escape')
                                    capture('refreshed')
                                    driver.key('Escape')
                                    time.sleep(.4)
                                    assert read(first)['meeting']['stage'] == 'Compose'
                                if args.intelligence:
                                    if args.intelligence_expiry:
                                        deadline = time.monotonic() + 40
                                        while read(first)['turnTimer'][-4:] > '0:10':
                                            if time.monotonic() >= deadline:
                                                raise TimeoutError('No turn clock progress during Parley')
                                            time.sleep(.2)
                                        assert read(first)['turnTimer'][-4:] >= '0:05'
                                    driver.click(panel, dict(enabled=True, x=330, y=116, width=4, height=4))
                                    time.sleep(.6)
                                    visit = child_window(first)
                                    assert visit != panel, 'Intelligence window not found'
                                    driver.activate(visit)
                                    subprocess.run(['import', '-window', str(visit), str(root / 'no-intelligence.png')], check=True)
                                    if args.intelligence_expiry:
                                        deadline = time.monotonic() + 14
                                        while not read(first)['turnTimer'].endswith('0:00'):
                                            if time.monotonic() >= deadline:
                                                raise TimeoutError('No turn expiry during intelligence visit')
                                            time.sleep(.2)
                                        time.sleep(.5)
                                        (root / 'expired.json').write_text(json.dumps(read(first)))
                                        assert child_window(first) == panel, 'Intelligence still open at zero'
                                    else:
                                        driver.key('Escape')
                                    time.sleep(.4)
                                    assert read(first)['meeting']['stage'] == 'Compose'
                                action(first, 'Compose')
                                if args.unit_offer or args.city_offer:
                                    action(second, 'Review', 229)
                                    (root / 'Review.png').rename(root / ('city-review.png' if args.city_offer else 'unit-review.png'))
                                    action(first, 'Compose', 50, 103)
                                    assert read(first)['meeting']['Notice'] == 'Offer declined.'
                                    assert before == {peer: read(peer)['meeting']['Balance'] for peer in windows}
                                    driver.key('1')
                                    action(first, 'Compose')
                                action(second, 'Review')
                                action(first, 'AwaitOffer')
                                time.sleep(.8)
                                gift = min(5 if args.gold_edit else 1, before[first])
                                assert read(first)['meeting']['Balance'] == before[first] - gift
                                assert read(second)['meeting']['Balance'] == before[second] + gift
                                assert all(read(peer)['meeting']['stage'] == 'Closed' for peer in windows)
                                if args.intelligence_expiry:
                                    if not args.simultaneous:
                                        ready('join', 1)
                                        click('join', 'end')
                                    continued = ready('host', 2)
                                    (root / 'continued.json').write_text(json.dumps(continued))
                                    return
                                if args.embassy:
                                    return
                                if args.city_offer:
                                    result = read(first)
                                    (root / 'retained.json').write_text(json.dumps(result))
                                    cedar, = (city for city in report['cities']['Records'] if city['Name'].lower() == 'cedar')
                                    assert any(city['Token'] == cedar['Token'] and city['Name'] == cedar['Name']
                                               for city in result['cities']['Records'])
                                    return
                        else:
                            for y in (28, 510):
                                driver.click(sender, dict(enabled=True, x=20, y=y, width=8, height=8))
                            if args.chat_files:
                                for peer in windows:
                                    profile, = (root / peer / 'chat').glob('*/*/CIV.INI')
                                    for n in (1, 2, 3):
                                        profile.with_name(f'chatmac{n}.txt').write_bytes(f'{peer}{n} \r\n'.encode('ascii'))
                                for key in ('F3', 'Right', 'F4', 'Right', 'F5', 'Right'):
                                    driver.key(key)
                            for key in ('F1', 'F2', 'Right', 'h', 'i', 'Return'):
                                driver.key(key)
                            subprocess.run(['import', '-window', str(sender), str(root / 'sent.png')], check=True)
                            receiver = child_window(second)
                            subprocess.run(['import', '-window', str(receiver), str(root / 'received.png')], check=True)
                            for chat in (receiver, sender):
                                driver.x.XSetInputFocus(driver.display, chat, 1, 0)
                                driver.key('Escape')
                        driver.x.XSetInputFocus(driver.display, window, 1, 0)
                    original = state['play']['Units']
                    positions = [u['Unit']['Position'] for u in original]
                    if args.profile:
                        driver.activate(window)
                        driver.play_command(window, wait, 'profile')
                        opened = wait(lambda snapshot: (snapshot.get('optionFields') or {}).get('network.profile.close'))
                        subprocess.run(['import', '-window', str(window), str(root / f'{role}-profile.png')], check=True)
                        driver.click(window, opened['optionFields']['network.profile.close']['box'])
                        wait(lambda snapshot: not snapshot['optionsOpen'])
                    if args.options_vote and role == 'host':
                        flags = ('DoubleMovement', 'DoubleProduction')

                        def doubles(peer):
                            values = read(peer)['networkVote']['CurrentOptions']
                            return tuple(values[k] for k in flags)

                        original = doubles('host')
                        assert original == doubles('join')
                        # Carry both approved changes into the successor's first fresh turn.
                        ballots = (False, True) if args.transfer else (False, True, True)
                        for step, accept in enumerate(ballots):
                            previous = doubles('host')
                            driver.activate(window)
                            driver.play_command(window, wait, 'options.multiplayer')
                            dialog = child_window('host')
                            driver.activate(dialog)
                            for y in (118, 159):
                                driver.click(dialog, dict(enabled=True, x=27, y=y, width=4, height=4))
                            subprocess.run(['import', '-window', str(dialog), str(root / f'options-{step}.png')], check=True, timeout=6)
                            driver.click(dialog, dict(enabled=True, x=43, y=224, width=4, height=4))
                            wait(lambda s: s['networkVote']['Voting'])
                            ballot = child_window('join')
                            driver.activate(ballot)
                            subprocess.run(['import', '-window', str(ballot), str(root / f'ballot-{step}.png')], check=True, timeout=6)
                            assert previous == doubles('join') == doubles('host')
                            driver.key('Return' if accept else 'Escape')
                            notice = 'Multiplayer options approved.' if accept else 'Multiplayer options rejected.'
                            deadline = time.monotonic() + 10
                            while not all(read(peer)['networkVote']['VoteNotice'] == notice and
                                          not read(peer)['networkVote']['Voting'] for peer in windows):
                                if time.monotonic() > deadline:
                                    raise TimeoutError(f'Waiting for option ballot {step}')
                                time.sleep(.1)
                            expected = tuple(not value for value in previous) if accept else previous
                            for peer in windows:
                                (root / f'{peer}-options-{step}.json').write_text(json.dumps(read(peer)))
                                assert doubles(peer) == expected, (peer, step, doubles(peer), expected)
                            wait(lambda s: s['play']['CanAct'])
                        if not args.transfer:
                            assert doubles('host') == original
                        driver.activate(window)
                    if args.options and role == 'join':
                        flag = 'ClearChatOnNewGame'
                        initial = state['networkVote']['CurrentOptions'][flag]
                        host_flag = read('host')['networkVote']['CurrentOptions'][flag]
                        driver.activate(window)
                        driver.play_command(window, wait, 'options.multiplayer')
                        dialog = child_window('join')
                        driver.activate(dialog)
                        subprocess.run(['import', '-window', str(dialog), str(root / 'options.png')], check=True)
                        driver.click(dialog, dict(enabled=True, x=22, y=28, width=10, height=10))
                        driver.click(dialog, dict(enabled=True, x=24, y=136, width=30, height=16))
                        changed = wait(lambda snapshot: snapshot['networkVote']['CurrentOptions'][flag] != initial)
                        assert not changed['networkVote']['Voting']
                        assert read('host')['networkVote']['CurrentOptions'][flag] == host_flag
                        driver.activate(window)
                    if args.vote and role == 'host':
                        driver.play_command(window, wait, 'timer')
                        dialog = child_window('host')
                        driver.x.XSetInputFocus(driver.display, dialog, 1, 0)
                        for key in ('minus', '2', 'Return', 'minus', '1', 'Return', '9', 'Return', 'Escape'):
                            driver.key(key)
                        wait(lambda snapshot: snapshot['play']['CanAct'])
                        driver.x.XSetInputFocus(driver.display, window, 1, 0)
                        driver.play_command(window, wait, 'timer')
                        dialog = child_window('host')
                        driver.x.XSetInputFocus(driver.display, dialog, 1, 0)
                        driver.chord('Control_L', 'a')
                        for key in ('1', '8', '0', 'Return'):
                            driver.key(key)
                        dialog = child_window('join')
                        ballot = wait(lambda s: s['networkVote']['Question'] is not None, 'join')['networkVote']
                        assert ballot['Question']['Kind'] == 64
                        assert ballot['Question']['Description'] == '03:00'
                        assert not ballot['Voting']
                        subprocess.run(['import', '-window', str(dialog), str(root / 'vote.png')], check=True)
                        if args.lose_host:
                            processes[0].terminate()
                            processes[0].wait(timeout=10)
                            deadline = time.monotonic() + 15
                            while time.monotonic() < deadline:
                                time.sleep(.2)
                                guest = read('join')
                                if guest['message'] == 'Lost connection to the host.' and not guest['play']['CanAct']:
                                    if not driver.window_for(processes[1].pid, excluding=windows['join'], visible=True, min_height=100):
                                        subprocess.run(['import', '-window', str(windows['join']), str(root / 'lost-host.png')], check=True)
                                        return
                            raise TimeoutError('Guest did not dismiss the ballot and report host loss')
                        if args.lose_guest or args.vote_timeout:
                            started = time.monotonic()
                            initial = state['networkVote']['TimerSeconds']
                            assert read('host')['networkVote']['Voting']
                            if args.lose_guest:
                                processes[1].terminate()
                                processes[1].wait(timeout=10)
                            peers = ['host'] if args.lose_guest else list(windows)
                            while time.monotonic() - started < 55:
                                time.sleep(.25)
                                if not all(read(peer)['networkVote']['VoteNotice'] == 'Timer change rejected.'
                                           for peer in peers):
                                    continue
                                if any(driver.window_for(processes[i].pid, excluding=windows[peer],
                                                         visible=True, min_height=100)
                                       for i, peer in enumerate(peers)):
                                    continue
                                for peer in peers:
                                    result = read(peer)
                                    assert result['networkVote']['TimerSeconds'] == initial
                                    assert not result['networkVote']['Voting']
                                    assert result['networkVote']['Question'] is None
                                    (root / f'{peer}-timeout.json').write_text(json.dumps(result))
                                    subprocess.run(['import', '-window', str(windows[peer]),
                                                    str(root / f'{peer}-timeout.png')], check=True)
                                assert read('host')['play']['CanAct']
                                print('Ballot rejected after', time.monotonic() - started, flush=True)
                                return
                            raise TimeoutError('Unanswered ballot did not restore the prior timer')
                        driver.x.XSetInputFocus(driver.display, dialog, 1, 0)
                        driver.click(dialog, dict(enabled=True, x=26, y=88, width=42, height=20))
                        deadline = time.monotonic() + 10
                        while time.monotonic() < deadline:
                            time.sleep(.2)
                            if all(read(peer)['networkVote']['TimerSeconds'] == 180 and not read(peer)['networkVote']['Voting'] for peer in windows):
                                break
                        else:
                            raise TimeoutError('Turn timer vote did not take effect')
                        driver.x.XSetInputFocus(driver.display, window, 1, 0)
                    if args.test_password and not args.resume_from and role == ('join' if args.reconnect else 'host'):
                        driver.play_command(window, wait, 'password')
                        deadline = time.monotonic() + 12
                        while time.monotonic() < deadline:
                            dialog = driver.window_for(processes[int(role == 'join')].pid, excluding=window, visible=True)
                            if dialog:
                                break
                            time.sleep(.1)
                        else:
                            raise TimeoutError('No change password dialog')
                        driver.wait_placement(dialog)
                        driver.activate(dialog)
                        time.sleep(.4)
                        for char in 'sample':
                            driver.key(char)
                        driver.key('Return')
                        time.sleep(.5)
                        driver.key('Return')
                        time.sleep(.5)
                        driver.activate(window)
                    if args.save:
                        (root / f'{role}-save.json').write_text(json.dumps(read(role)))
                        driver.play_command(window, wait, 'save')
                        folder = root / role
                        if args.scenario_from or resuming_campaign:
                            folder /= campaign
                        wait(lambda s: any(p.stat().st_size > 0 for p in folder.glob('Network-*.NET')))
                        if role == 'host':
                            driver.play_command(window, wait, 'network.sync')
                            if args.simultaneous:
                                wait(lambda s: s['resynchronizationPending'])
                    if args.transfer and role == 'host':
                        def check_handoff(snapshot):
                            vote = snapshot['networkVote']
                            assert not vote['Voting']
                            if args.options_vote:
                                assert tuple(vote['CurrentOptions'][k] for k in flags) == expected
                            if args.vote:
                                assert vote['TimerSeconds'] == 180
                                assert snapshot['turnTimer'], 'Missing active turn clock after promotion'

                        driver.play_command(window, wait, 'network.transfer')
                        if args.simultaneous:
                            wait(lambda s: not s['play']['CanAct'])
                            click('join', 'end')
                        state = ready('join', turn, rebound=True)
                        check_handoff(state)
                        assert state['play']['CanAct']
                        (root / 'promoted.json').write_text(json.dumps(state))
                        click('join', 'end')
                        state = ready('join', turn + 1)
                        check_handoff(state)
                        (root / 'continued.json').write_text(json.dumps(state))
                        return
                    for key in [1, 5, 7, 3, 0, 2, 6, 4]:
                        prior = read(role)['command']['Correlation']
                        driver.play_command(window, wait, 'move.' + str(key))
                        current = wait(lambda s: s['command']['Correlation'] != prior and
                                       (not s['play']['CommandPending'] or s.get('prompt')))
                        if positions != [u['Unit']['Position'] for u in current['play']['Units']]:
                            print(role, 'moved', key, flush=True)
                            break
                    else:
                        raise RuntimeError(f"{role} could not move: {current['message']}")
                    time.sleep(1)
                state = read(role)
                if state['play']['CanAct'] and state['play']['Turn'] == turn + turn_offset:
                    if args.console and turn == 2:
                        driver.activate(window)
                        prior = state['command']['Correlation']
                        if not state['controls'].get('console'):
                            click(role, 'tools')
                        if not read(role)['controls'].get('input'):
                            click(role, 'console')
                        click(role, 'input')
                        driver.chord('Control_L', 'a')
                        for key in 'turn.end':
                            driver.key('period' if key == '.' else key)
                        driver.key('Return')
                        result = wait(lambda s: s['command']['Correlation'] != prior and not s['play']['CanAct'])
                        (root / f'{role}-console.json').write_text(json.dumps(result))
                    elif args.script and turn == 2:
                        driver.x.XRaiseWindow(driver.display, window)
                        driver.x.XSetInputFocus(driver.display, window, 1, 0)
                        driver.play_command(window, wait, 'script.start')
                        deadline = time.monotonic() + 15
                        while time.monotonic() < deadline:
                            time.sleep(.2)
                            task = read(role)['automation']
                            if task['Status'] == 'Completed':
                                assert 'Turn submitted' in task['Detail']
                                print(role, task['Detail'], flush=True)
                                break
                            if task['Status'] == 'Failed':
                                raise RuntimeError(task['Detail'])
                        else:
                            raise TimeoutError(f'{role} script did not finish')
                    else:
                        click(role, 'end')
                time.sleep(.75)
        for role, window in windows.items():
            subprocess.run(['import', '-window', str(window), str(root / (role + '.png'))], check=True)
        if args.chat_files:
            leaving, staying = ('join', 'host') if args.simultaneous else ('host', 'join')
            window = windows[leaving]
            driver.activate(window)
            driver.request_close(window)
            deadline = time.monotonic() + 30
            while time.monotonic() < deadline:
                state = read(leaving)
                if state.get('prompt') == 'Quit this game?' and (state.get('choices') or {}).get('1'):
                    driver.click(window, state['choices']['1'])
                    break
                time.sleep(.1)
            else:
                raise TimeoutError('No quit confirmation')
            while time.monotonic() < deadline:
                if read(leaving).get('kind') == 'new-game-setup':
                    break
                time.sleep(.1)
            else:
                raise TimeoutError('Did not return to title')
            log, = (root / leaving / 'chat').glob('*/*/chatlog.txt')
            history = log.read_text(encoding='latin1')
            assert history.startswith(f'André: private {leaving}\n'), history
            assert f'private {staying}' not in history, history
            assert f'{first}1 {first}2 {first}3 ' in history, history
            assert 'hi' in history
            while time.monotonic() < deadline:
                state = read(staying)
                if 'has left the game' in (state.get('prompt') or '') and state.get('choices'):
                    driver.activate(windows[staying])
                    driver.click(windows[staying], next(iter(state['choices'].values())))
                    break
                time.sleep(.1)
            else:
                raise TimeoutError('Missing departure notice')
            state = ready(staying, 3)
            (root / 'after-quit.json').write_text(json.dumps(state))
    finally:
        for process in processes:
            if process.poll() is None:
                process.terminate()
            process.wait(timeout=10)


if __name__ == '__main__':
    main()
