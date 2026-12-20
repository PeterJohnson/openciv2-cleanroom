#!/usr/bin/env python3
"""Linux X11 pointer and keyboard input for the production Avalonia desktop window."""
import argparse
import ctypes as C
import ctypes.util
import json
from pathlib import Path
import subprocess
import tempfile
import time


class ClientMessage(C.Structure):
    _fields_ = [("type", C.c_int), ("serial", C.c_ulong), ("send_event", C.c_int), ("display", C.c_void_p),
                ("window", C.c_ulong), ("message_type", C.c_ulong), ("format", C.c_int), ("data", C.c_long * 5)]


class Event(C.Union):
    _fields_ = [("message", ClientMessage), ("padding", C.c_long * 24)]


class WindowAttributes(C.Structure):
    _fields_ = [(name, C.c_int) for name in ('x', 'y', 'width', 'height', 'border_width', 'depth')] + [
        ('visual', C.c_void_p), ('root', C.c_ulong), ('window_class', C.c_int), ('bit_gravity', C.c_int),
        ('win_gravity', C.c_int), ('backing_store', C.c_int), ('backing_planes', C.c_ulong),
        ('backing_pixel', C.c_ulong), ('save_under', C.c_int), ('colormap', C.c_ulong),
        ('map_installed', C.c_int), ('map_state', C.c_int), ('all_event_masks', C.c_long),
        ('your_event_mask', C.c_long), ('do_not_propagate_mask', C.c_long), ('override_redirect', C.c_int),
        ('screen', C.c_void_p)]


class X11:
    def __init__(self):
        self.x = C.CDLL(ctypes.util.find_library('X11'))
        signatures = {
            'XOpenDisplay': ([C.c_char_p], C.c_void_p), 'XDefaultRootWindow': ([C.c_void_p], C.c_ulong),
            'XInternAtom': ([C.c_void_p, C.c_char_p, C.c_int], C.c_ulong),
            'XQueryTree': ([C.c_void_p, C.c_ulong, C.POINTER(C.c_ulong), C.POINTER(C.c_ulong), C.POINTER(C.POINTER(C.c_ulong)), C.POINTER(C.c_uint)], C.c_int),
            'XGetWindowProperty': ([C.c_void_p, C.c_ulong, C.c_ulong, C.c_long, C.c_long, C.c_int, C.c_ulong, C.POINTER(C.c_ulong), C.POINTER(C.c_int), C.POINTER(C.c_ulong), C.POINTER(C.c_ulong), C.POINTER(C.POINTER(C.c_ubyte))], C.c_int),
            'XGetGeometry': ([C.c_void_p, C.c_ulong, C.POINTER(C.c_ulong), C.POINTER(C.c_int), C.POINTER(C.c_int), C.POINTER(C.c_uint), C.POINTER(C.c_uint), C.POINTER(C.c_uint), C.POINTER(C.c_uint)], C.c_int),
            'XGetWindowAttributes': ([C.c_void_p, C.c_ulong, C.POINTER(WindowAttributes)], C.c_int),
            'XStringToKeysym': ([C.c_char_p], C.c_ulong),
            'XKeysymToKeycode': ([C.c_void_p, C.c_ulong], C.c_uint),
            'XGetImage': ([C.c_void_p, C.c_ulong, C.c_int, C.c_int, C.c_uint, C.c_uint, C.c_ulong, C.c_int], C.c_void_p),
            'XGetPixel': ([C.c_void_p, C.c_int, C.c_int], C.c_ulong),
            'XResizeWindow': ([C.c_void_p, C.c_ulong, C.c_uint, C.c_uint], C.c_int),
            'XDestroyImage': ([C.c_void_p], C.c_int),
            'XRaiseWindow': ([C.c_void_p, C.c_ulong], C.c_int),
            'XGetInputFocus': ([C.c_void_p, C.POINTER(C.c_ulong), C.POINTER(C.c_int)], C.c_int),
            'XGetTransientForHint': ([C.c_void_p, C.c_ulong, C.POINTER(C.c_ulong)], C.c_int),
            'XFetchName': ([C.c_void_p, C.c_ulong, C.POINTER(C.c_char_p)], C.c_int),
            'XSetInputFocus': ([C.c_void_p, C.c_ulong, C.c_int, C.c_ulong], C.c_int),
            'XTranslateCoordinates': ([C.c_void_p, C.c_ulong, C.c_ulong, C.c_int, C.c_int, C.POINTER(C.c_int), C.POINTER(C.c_int), C.POINTER(C.c_ulong)], C.c_int),
            'XSendEvent': ([C.c_void_p, C.c_ulong, C.c_int, C.c_long, C.POINTER(Event)], C.c_int),
            'XFlush': ([C.c_void_p], C.c_int), 'XFree': ([C.c_void_p], C.c_int), 'XCloseDisplay': ([C.c_void_p], C.c_int),
        }
        for name, (args, result) in signatures.items():
            fn = getattr(self.x, name); fn.argtypes = args; fn.restype = result
        self.display = self.x.XOpenDisplay(None)
        if not self.display:
            raise RuntimeError('An X11 display is required (use xvfb-run in Linux CI).')
        self.root = self.x.XDefaultRootWindow(self.display)
        self.input = C.CDLL(ctypes.util.find_library('Xtst'))
        self.input.XTestFakeMotionEvent.argtypes = [C.c_void_p, C.c_int, C.c_int, C.c_int, C.c_ulong]
        self.input.XTestFakeButtonEvent.argtypes = [C.c_void_p, C.c_uint, C.c_int, C.c_ulong]
        self.input.XTestFakeKeyEvent.argtypes = [C.c_void_p, C.c_uint, C.c_int, C.c_ulong]
        self.pid_atom = self.x.XInternAtom(self.display, b'_NET_WM_PID', 0)

    def window_for(self, pid, excluding=None, visible=False, min_height=100):
        pending = [self.root]
        while pending:
            window = pending.pop(); kind, length, after = C.c_ulong(), C.c_ulong(), C.c_ulong(); fmt = C.c_int(); data = C.POINTER(C.c_ubyte)()
            status = self.x.XGetWindowProperty(self.display, window, self.pid_atom, 0, 1, 0, 6, C.byref(kind), C.byref(fmt), C.byref(length), C.byref(after), C.byref(data))
            try:
                if status == 0 and fmt.value == 32 and length.value == 1 and C.cast(data, C.POINTER(C.c_ulong))[0] == pid:
                    root, x, y, width, height, border, depth = C.c_ulong(), C.c_int(), C.c_int(), C.c_uint(), C.c_uint(), C.c_uint(), C.c_uint()
                    self.x.XGetGeometry(self.display, window, C.byref(root), C.byref(x), C.byref(y), C.byref(width), C.byref(height), C.byref(border), C.byref(depth))
                    attributes = WindowAttributes()
                    mapped = self.x.XGetWindowAttributes(self.display, window, C.byref(attributes)) and attributes.map_state == 2
                    if window != excluding and width.value > 100 and height.value > min_height and (mapped or not visible):
                        print(f'Owned native window: {window} ({width.value}x{height.value})', flush=True)
                        return window
            finally:
                if data: self.x.XFree(data)
            root, parent, count = C.c_ulong(), C.c_ulong(), C.c_uint(); children = C.POINTER(C.c_ulong)()
            if self.x.XQueryTree(self.display, window, C.byref(root), C.byref(parent), C.byref(children), C.byref(count)):
                try: pending.extend(children[i] for i in range(count.value))
                finally:
                    if children: self.x.XFree(children)
        return None

    def move(self, window, relative_x, relative_y):
        x, y, child = C.c_int(), C.c_int(), C.c_ulong()
        if not self.x.XTranslateCoordinates(self.display, window, self.root,
            int(relative_x), int(relative_y), C.byref(x), C.byref(y), C.byref(child)):
            raise RuntimeError('Cannot translate application pointer coordinates')
        self.input.XTestFakeMotionEvent(self.display, -1, x.value, y.value, 0)
        self.x.XFlush(self.display)
        time.sleep(.05)

    def wait_placement(self, window):
        # Layout observations can precede the window manager's initial mapping
        # and placement. Do not translate the first click while it is moving.
        deadline, stable, previous = time.monotonic() + 10, time.monotonic(), None
        while time.monotonic() < deadline:
            attrs = WindowAttributes()
            x, y, child = C.c_int(), C.c_int(), C.c_ulong()
            mapped = self.x.XGetWindowAttributes(self.display, window, C.byref(attrs)) and attrs.map_state == 2
            translated = self.x.XTranslateCoordinates(self.display, window, self.root, 0, 0, C.byref(x), C.byref(y), C.byref(child))
            current = (x.value, y.value, attrs.width, attrs.height) if mapped and translated else None
            if current is None or current != previous:
                stable, previous = time.monotonic(), current
            elif time.monotonic() - stable >= .25:
                return
            time.sleep(.025)
        raise RuntimeError('Owned native window did not finish initial mapping/placement')

    def button(self, number, pressed):
        self.input.XTestFakeButtonEvent(self.display, number, pressed, 0)
        self.x.XFlush(self.display)
        time.sleep(.05)

    def key(self, name):
        code = self.x.XKeysymToKeycode(self.display, self.x.XStringToKeysym(name.encode()))
        if code == 0: raise RuntimeError(f'No X11 keycode for {name}')
        for pressed in (1, 0):
            self.input.XTestFakeKeyEvent(self.display, code, pressed, 0)
            self.x.XFlush(self.display)
            time.sleep(.05)

    def chord(self, modifier, name, repeat=False, *, shift=False):
        keys = (modifier, 'Shift_L', name) if shift else (modifier, name)
        codes = [self.x.XKeysymToKeycode(self.display, self.x.XStringToKeysym(value.encode())) for value in keys]
        if not all(codes): raise RuntimeError('No X11 chord keycode')
        events = [(code, 1) for code in codes]
        if repeat:
            events.append((codes[-1], 1))
        events.extend((code, 0) for code in reversed(codes))
        for code, pressed in events:
            self.input.XTestFakeKeyEvent(self.display, code, pressed, 0)
            self.x.XFlush(self.display)
            time.sleep(.05)

    def save_decision(self, window, wait, storage, *, timed=False):
        """Use Ctrl+S and real picker controls without answering the caller."""
        before = wait(lambda s: (s.get('command') or {}).get('Interaction') and
                      s['commandState']['save-as']['enabled'])
        path = storage / 'choice.oc2save'
        assert not path.exists()
        def unchanged(state):
            assert state['command']['Interaction'] == before['command']['Interaction']
            assert state['play']['Observation'] == before['play']['Observation']
            assert state['play']['Ruler'] == before['play']['Ruler']
            assert state['play']['Gold'] == before['play']['Gold']
            assert not state.get('handoff')
        def open_picker():
            self.chord('Control_L', 's')
            state = wait(lambda s: (s.get('savePicker') or {}).get('pathFocused'))
            unchanged(state)
            return state
        def select(name):
            # Focus can arrive before layout, and an error can move the row.
            previous = None
            since = time.monotonic()
            def settled(s):
                nonlocal previous, since
                box = (s.get('savePicker') or {}).get('controls', {}).get(name)
                if box != previous:
                    previous, since = box, time.monotonic()
                return (box and box['enabled'] and box['height'] > 0 and box['width'] > 0
                        and time.monotonic() - since >= .25)
            state = wait(settled)
            self.click(window, state['savePicker']['controls'][name])
        def write(leaf):
            select('path')
            self.chord('Control_L', 'a')
            for char in leaf:
                self.key('period' if char == '.' else char)
            select('save')
        first = open_picker()
        if timed:
            assert first['turnTimer']
            time.sleep(2.1)
            held = wait(lambda s: s.get('savePicker'))
            assert held['turnTimer'] == first['turnTimer']
        select('cancel')
        unchanged(wait(lambda s: s.get('ready') and not s.get('savePicker')))
        if timed:
            wait(lambda s: s['turnTimer'] != first['turnTimer'])
        opened = open_picker()
        # An existing directory cannot be replaced by a file.
        blocked = storage / 'blocked.oc2save'
        blocked.mkdir()
        write(blocked.name)
        failed = wait(lambda s: 'Could not save' in (s.get('savePicker') or {}).get('message', ''))
        unchanged(failed)
        assert blocked.is_dir() and not path.exists()
        assert opened['turnTimer'] == failed['turnTimer']
        write(path.name)
        saved = wait(lambda s: path.is_file() and not s.get('savePicker'))
        unchanged(saved)
        return path, opened['turnTimer']

    def pixel(self, window, x, y):
        image = self.x.XGetImage(self.display, window, int(x), int(y), 1, 1, C.c_ulong(-1).value, 2)
        if not image: raise RuntimeError('Could not read the owned window')
        try: return self.x.XGetPixel(image, 0, 0)
        finally: self.x.XDestroyImage(image)

    @staticmethod
    def advanced_setup(wait, click):
        """Reach the combined launch form through the visible title menu."""
        state = wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy') and s.get('controls'))
        if 'seed' in state['controls']: return
        if 'home' in state['controls']: click('home')
        click('tools')
        click('advanced')
        wait(lambda s: (s.get('controls', {}).get('seed') or {}).get('height', 0) > 0)

    def select_setup_option(self, click, prompt, index):
        click('options')
        self.key('Home')
        horizontal = prompt['Id'] == 'style' or prompt['Id'].startswith('parameter.')
        for _ in range(index): self.key('Right' if horizontal else 'Down')

    def activate(self, window):
        # A managed Xwayland display needs a window-manager activation request;
        # raising an obscured client alone can leave the next click on its peer.
        atom = self.x.XInternAtom(self.display, b'_NET_ACTIVE_WINDOW', 0)

        def active():
            kind, count, after, fmt = C.c_ulong(), C.c_ulong(), C.c_ulong(), C.c_int()
            data = C.POINTER(C.c_ubyte)()
            self.x.XGetWindowProperty(self.display, self.root, atom, 0, 1, 0, 33,
                                     C.byref(kind), C.byref(fmt), C.byref(count), C.byref(after), C.byref(data))
            try:
                return C.cast(data, C.POINTER(C.c_ulong))[0] if count.value == 1 and fmt.value == 32 else None
            finally:
                if data:
                    self.x.XFree(data)

        current = active()
        if current is not None and current != window:
            event = Event()
            event.message.type = 33
            event.message.display = self.display
            event.message.window = window
            event.message.message_type = atom
            event.message.format = 32
            event.message.data[0] = 2  # Pager/tool activation of this owned client.
            self.x.XSendEvent(self.display, self.root, 0, (1 << 19) | (1 << 20), C.byref(event))
            self.x.XFlush(self.display)
            deadline = time.monotonic() + 3
            while active() != window:
                if time.monotonic() >= deadline:
                    raise RuntimeError('Window manager did not activate the owned test window')
                time.sleep(.005)

    def click(self, window, box):
        if not box['enabled']: raise RuntimeError('Control is disabled')
        self.x.XRaiseWindow(self.display, window)
        self.x.XSetInputFocus(self.display, window, 1, 0)
        self.move(window, box['x'] + box['width'] / 2, box['y'] + box['height'] / 2)
        self.button(1, 1)
        self.button(1, 0)

    def play_command(self, window, wait, name, scale=1, *, open_only=False):
        """Follow the visible menu path using real popup input. No direct dispatch."""
        def entry(s, index):
            path = (s.get('menu') or {}).get(name, [])
            return path[index] if index < len(path) else {}
        state = wait(lambda s: (s.get('menu') or {}).get(name))
        count = len(state['menu'][name])
        for index in range(count):
            state = wait(lambda s: (entry(s, index).get('bounds') or {}).get('height', 0) > 0)
            item = entry(state, index)
            if item['open']: continue
            box = item['bounds']
            if open_only and index == count-1: return state
            if not box['enabled']: raise RuntimeError(f'Disabled menu command {name} at {item["id"]}')
            self.move(window, scale * (box['x'] + box['width']/2), scale * (box['y'] + box['height']/2))
            if index == 0 or index == count-1:
                self.button(1, 1)
                self.button(1, 0)
            if index < count-1: wait(lambda s: entry(s, index).get('open'))

    def play_surface(self, window, read, wait, name):
        """Reach a game command through its visible menu or open the tools panel."""
        state = read()
        if not state.get('menu'): return False
        controls = state.get('controls', {})
        if name in ('cities', 'units', 'console', 'input') and not controls.get(name):
            self.click(window, controls['tools'])
            wait(lambda s: (s.get('controls', {}).get('console') or {}).get('height', 0) > 0)
        if name in state['menu'] and not controls.get(name):
            self.play_command(window, wait, name)
            return True
        return False

    def request_close(self, window):
        event = Event(); event.message = ClientMessage(33, 0, 1, self.display, window, self.x.XInternAtom(self.display, b'WM_PROTOCOLS', 0), 32,
            (C.c_long * 5)(self.x.XInternAtom(self.display, b'WM_DELETE_WINDOW', 0), 0, 0, 0, 0))
        self.x.XSendEvent(self.display, window, 0, 0, C.byref(event)); self.x.XFlush(self.display)

    def exit_prompt(self, window):
        focused, revert, owner = C.c_ulong(), C.c_int(), C.c_ulong()
        self.x.XGetInputFocus(self.display, C.byref(focused), C.byref(revert))
        if focused.value in (0, 1, window):
            return None
        if not self.x.XGetTransientForHint(self.display, focused, C.byref(owner)) or owner.value != window:
            return None
        title = C.c_char_p()
        if self.x.XFetchName(self.display, focused, C.byref(title)):
            try:
                if title.value == b'Exit OpenCiv2?':
                    return focused.value
            finally:
                self.x.XFree(title)
        return None

    def close_window(self, window):
        # Close the application at the current replay boundary. Requesting
        # Game → Quit here would submit an additional recorded player command.
        title = C.c_char_p()
        game = False
        if self.x.XFetchName(self.display, window, C.byref(title)):
            try:
                game = (title.value or b'').endswith((b'Single player', b'Hotseat'))
            finally:
                self.x.XFree(title)
        if game:
            self.x.XSetInputFocus(self.display, window, 1, 0)
            ctrl = self.x.XKeysymToKeycode(self.display, self.x.XStringToKeysym(b'Control_L'))
            self.input.XTestFakeKeyEvent(self.display, ctrl, 1, 0)
            try:
                self.chord('Shift_L', 'q')
            finally:
                self.input.XTestFakeKeyEvent(self.display, ctrl, 0, 0)
                self.x.XFlush(self.display)
        else:
            self.request_close(window)
        for attempt in range(50):
            time.sleep(.1)
            if self.exit_prompt(window):
                self.key('Tab')
                self.key('Return')
                return
            if not game and attempt == 5:
                return
        raise TimeoutError('Exit OpenCiv2 confirmation not shown')

    def fullscreen(self, window, enabled):
        event = Event(); event.message = ClientMessage(33, 0, 1, self.display, window,
            self.x.XInternAtom(self.display, b'_NET_WM_STATE', 0), 32,
            (C.c_long * 5)(int(enabled), self.x.XInternAtom(self.display, b'_NET_WM_STATE_FULLSCREEN', 0), 0, 1, 0))
        self.x.XSendEvent(self.display, self.root, 0, (1 << 19) | (1 << 20), C.byref(event)); self.x.XFlush(self.display)

    def close(self): self.x.XCloseDisplay(self.display)


def main():
    parser = argparse.ArgumentParser(description=__doc__); parser.add_argument('--output', type=Path, required=True); parser.add_argument('--map', action='store_true'); parser.add_argument('--assets', type=Path); parser.add_argument('--fonts', type=Path); parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True); args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='oc2-application-') as directory, open(str(args.output) + '.log', 'w') as log:
        checks = []
        options = ['--assets', str(args.assets), '--fonts', str(args.fonts)] if args.map else []
        if args.map:
            bad = Path(directory) / 'bad-assets'
            bad.mkdir()
            (bad / 'package.json').write_bytes((args.assets / 'package.json').read_bytes())
            original = args.assets / 'LICENSE'
            for name, diagnostic in [('pin-hash-rejection', 'SHA-256 mismatch'), ('linked-file-containment', 'leaves its mounted directory')]:
                candidate = bad / 'LICENSE'
                if name == 'pin-hash-rejection':
                    data = original.read_bytes()
                    candidate.write_bytes(bytes([data[0] ^ 1]) + data[1:])
                else:
                    candidate.symlink_to(original.resolve())
                result = subprocess.run([*args.adapter, '--assets', str(bad), '--fonts', str(args.fonts)],
                                        capture_output=True, text=True, timeout=10)
                if result.returncode != 2 or diagnostic not in result.stderr:
                    raise RuntimeError(f'{name}: {result.returncode}, {result.stderr}')
                checks.append({'name': name, 'exitCode': result.returncode, 'diagnostic': result.stderr.strip()})
                candidate.unlink()
        snapshot = Path(directory) / 'state.json'
        process = subprocess.Popen([*args.adapter, '--game', 'riverbend', *options, '--observe', str(snapshot),
                                    '--storage-directory', str(Path(directory) / 'storage'),
                                    '--renderer-settings', str(Path(directory) / 'renderer.json')], stdout=log, stderr=subprocess.STDOUT)
        driver = None
        try:
            driver = X11()
            def read(): return json.loads(snapshot.read_text()) if snapshot.exists() else {}
            def wait(test):
                deadline = time.monotonic() + 30
                while time.monotonic() < deadline:
                    if process.poll() is not None: raise RuntimeError('Desktop host exited early; inspect log')
                    state = read()
                    if test(state): return state
                    time.sleep(.03)
                raise RuntimeError('Desktop observation timeout: ' + json.dumps(read()))
            wait(lambda s: s.get('controls', {}).get('send', {}).get('width', 0) > 0)
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('Cannot find the launched process window')
            driver.wait_placement(window)
            def check(name, test):
                state = read()
                if not test(state): raise RuntimeError(name + ': ' + json.dumps(state))
                checks.append({'name': name, 'state': state})
            def click(name):
                state = wait(lambda s: (box := s.get('controls', {}).get(name, {})).get('enabled') and box.get('width', 0) > 0)
                box = dict(state['controls'][name]); factor = state['scaling']
                for key in ('x', 'y', 'width', 'height'): box[key] *= factor
                driver.click(window, box)
            def status(value): return wait(lambda s: s.get('status') == value)
            check('observer-filtered-units', lambda s: s['observer'] == '1' and [u['slot'] for u in s['units']] == ['0', '1', '2'])
            if args.map:
                initial_map = read()['map']
                click('mapOptions')
                options = wait(lambda s: s.get('controls', {}).get('motionToggle') is not None)
                factor = options['scaling']

                def toggle_box(box):
                    driver.move(window, (box['x'] + box['width'] / 2) * factor, (box['y'] + box['height'] / 2) * factor)
                    driver.button(1, 1)
                    driver.button(1, 0)

                modes = ('grid', 'cityRadius', 'ownership', 'bare')
                for enabled in (True, False):
                    for mode in modes:
                        box = wait(lambda s: s['controls']['modeToggles'][mode] is not None)['controls']['modeToggles'][mode]
                        before = read()['map']
                        toggle_box(box)
                        after = wait(lambda s: s['map'][mode] == enabled)['map']
                        if any(after[key] != before[key] for key in modes if key != mode):
                            raise RuntimeError(f'{mode} changed another map display mode')
                        if any(after[key] != initial_map[key] for key in ('revision', 'x', 'y', 'zoom', 'selection', 'tileX', 'tileY', 'stackTop')):
                            raise RuntimeError(f'{mode} changed the selected world or camera')
                    check('native-map-modes-enabled' if enabled else 'native-map-modes-restored',
                          lambda s: all(s['map'][mode] == enabled for mode in modes))

                toggle_box(wait(lambda s: s['controls']['motionToggle'] is not None)['controls']['motionToggle'])
                wait(lambda s: s['map']['reducedMotion'])
                driver.key('Escape')
                wait(lambda s: s['controls']['motionToggle'] is None)
            click('send'); status('AwaitingInteraction'); check('asynchronous-decision', lambda s: s['effects'] == 0)
            click('cancel'); status('Cancelled'); check('cancel-preserves-state', lambda s: s['effects'] == 0)
            click('send'); status('AwaitingInteraction'); click('confirm'); status('Completed'); check('confirmed-reorder', lambda s: s['changed'] is True and s['effects'] == 1)
            if args.map:
                wait(lambda s: s['map']['notices'] == 1)
                check('decisions-and-completion-notice-under-reduced-motion', lambda s: s['map']['reducedMotion'] and
                      s['effects'] == 1 and s['changed'] is True and s['map']['notices'] == 1)
            click('send'); status('AwaitingInteraction'); click('confirm'); status('Completed'); check('repeat-is-no-op', lambda s: s['changed'] is False and s['effects'] == 0)
            click('send'); status('AwaitingInteraction'); click('decline'); status('Cancelled'); check('decline', lambda s: s['effects'] == 0)
            if args.map:
                def map_pixels(x, y):
                    state = read()
                    box = state['controls']['map']
                    return ((box['x'] + x) * state['scaling'], (box['y'] + y) * state['scaling'])

                def map_click(x, y):
                    px, py = map_pixels(x, y)
                    driver.click(window, dict(x=px, y=py, width=0, height=0, enabled=True))

                def center(x, y):
                    camera = read()['map']
                    return camera['x'] + x * 32 * camera['zoom'], camera['y'] + y * 16 * camera['zoom']

                wait(lambda s: s.get('map', {}).get('stackTop') == 1)
                land = driver.pixel(window, *map_pixels(*center(4, 2)))
                sky = driver.pixel(window, *map_pixels(93, 10))
                check('native-map-contrast', lambda s: land != sky and s['map']['stackVisible'] == 3)
                map_click(*center(12, 4))
                wait(lambda s: s['map']['tileX'] == 12 and s['map']['tileY'] == 4)
                check('native-river-road-crossing', lambda s: s['map']['selection'] == 'Tile' and
                      'River' in s['map']['detail'] and 'Remembered features Road' in s['map']['detail'])
                map_click(*center(14, 6))
                wait(lambda s: s['map']['tileX'] == 14 and s['map']['tileY'] == 6)
                check('native-forest-resource-pick', lambda s: s['map']['selection'] == 'Tile' and
                      'Forest · Special resource 1' in s['map']['detail'])
                map_click(*center(-1, 1))
                wait(lambda s: s['map']['tileX'] == 55 and s['map']['tileY'] == 1)
                check('wrapped-map-pick', lambda s: s['map']['selection'] == 'Tile')
                map_click(93, 10)
                wait(lambda s: s['map']['selection'] is None)
                check('vertical-edge-miss', lambda s: s['map']['tileY'] is None)

                x, y = center(6, 4)
                map_click(x - 8, y - 8)
                wait(lambda s: s['map']['selection'] == 'City')
                check('city-pick', lambda s: 'Riverbend' in s['map']['detail'])
                driver.move(window, *map_pixels(300, 350))
                driver.button(1, 1)
                driver.move(window, *map_pixels(378, 390))
                driver.button(1, 0)
                wait(lambda s: s['map']['x'] > 145)
                check('pointer-drag-pans-without-reselection', lambda s: s['map']['selection'] == 'City')
                driver.key('Left')
                wait(lambda s: s['map']['x'] > 190)
                driver.move(window, *map_pixels(350, 240))
                driver.button(4, 1)
                driver.button(4, 0)
                wait(lambda s: s['map']['zoom'] > 1.25)
                check('native-pan-and-wheel-zoom', lambda s: s['map']['zoom'] > 1.25)

                x, y = center(2, 2)
                map_click(x, y - 13)
                wait(lambda s: s['map']['selection'] == 'Unit' and s['selected'] == 1)
                driver.key('Return')
                status('AwaitingInteraction')
                driver.key('Escape')
                status('Cancelled')
                check('keyboard-map-order-and-escape', lambda s: s['effects'] == 0 and s['map']['stackTop'] == 1)
                state = read()
                x_before = state['map']['x']
                # Leave the map first so its hover text no longer reflows
                # the sidebar between resolving and clicking the console.
                driver.move(window, (state['width'] - 9) * state['scaling'], 8 * state['scaling'])
                wait(lambda s: s['serviceTicks'] >= state['serviceTicks'] + 4)
                click('input')
                wait(lambda s: s['inputFocused'])
                driver.key('Left')
                check('console-focus-isolates-map', lambda s: s['inputFocused'] and s['map']['x'] == x_before)
                driver.key('Return')
                status('AwaitingInteraction')
                click('confirm')
                status('Completed')
                check('console-and-map-share-command', lambda s: s['effects'] == 0 and s['changed'] is False)
            def raw_click(box):
                scale = read()['scaling']
                driver.move(window, (box['x'] + box['width'] / 2) * scale, (box['y'] + box['height'] / 2) * scale)
                driver.button(1, 1); driver.button(1, 0)

            def menu_action(group, action):
                raw_click(read()['menu']['groups'][group]['bounds'])
                wait(lambda s: s['menu']['groups'][group]['open'])
                item = wait(lambda s: s['menu']['actions'][action]['bounds'] is not None)['menu']['actions'][action]['bounds']
                if not item['enabled']: raise RuntimeError('Menu action disabled: ' + action)
                raw_click(item)

            initial_dispatches = read()['menu']['dispatches']
            menu_action('Orders', 'unit.stack-bottom'); status('AwaitingInteraction')
            check('menu-action-dialog', lambda s: s['menu']['dispatches'] == initial_dispatches + 1 and
                  s['dialog']['visible'] and not s['menu']['groups']['Orders']['open'] and not s['menu']['actions']['unit.stack-bottom']['enabled'])
            wait(lambda s: all(b['width'] > 60 and b['height'] > 20 for b in s['dialog']['regions'].values()))
            check('custom-choice-regions', lambda s: s['dialog']['regions']['choice.1']['focused'] and all(
                b['enabled'] and b['width'] > 60 and b['height'] > 20 and b['x'] >= 0 and b['y'] >= 0 and
                b['x'] + b['width'] <= s['width'] and b['y'] + b['height'] <= s['height'] for b in s['dialog']['regions'].values()))
            for _ in range(3): driver.key('Tab')
            driver.chord('Control_L', 'Return'); driver.chord('Control_L', 'g')
            raw_click(dict(x=5, y=5, width=0, height=0))
            check('dialog-focus-cycle-and-isolation', lambda s: s['dialog']['visible'] and s['dialog']['regions']['choice.1']['focused'] and
                  s['menu']['dispatches'] == initial_dispatches + 1 and not s['map']['grid'] and not s['controls']['mapOptions']['enabled'])
            driver.key('Escape'); status('Cancelled')
            check('dialog-cancel-focus-return', lambda s: not s['dialog']['visible'] and s['controls']['map']['focused'] and s['effects'] == 0)
            driver.chord('Control_L', 'Return', repeat=True); status('AwaitingInteraction')
            driver.key('space'); status('Completed')
            check('central-shortcut-exactly-once', lambda s: s['menu']['dispatches'] == initial_dispatches + 2 and s['effects'] <= 1)
            menu_action('View', 'view.grid')
            wait(lambda s: s['map']['grid'] and s['menu']['actions']['view.grid']['checked'])
            driver.chord('Control_L', 'g', repeat=True)
            wait(lambda s: not s['map']['grid'])
            check('menu-checked-and-shortcut-repeat', lambda s: s['menu']['dispatches'] == initial_dispatches + 4 and not s['menu']['actions']['view.grid']['checked'])
            initial_motion = read()['map']['reducedMotion']
            for action, field in [('view.bare', 'bare'), ('view.reduced-motion', 'reducedMotion')]:
                original = read()['map'][field]
                for enabled in (not original, original):
                    menu_action('View', action)
                    wait(lambda s: s['map'][field] == enabled and s['menu']['actions'][action]['checked'] == enabled)
            menu_action('View', 'view.map-options')
            for enabled in (True, False):
                box = wait(lambda s: s['controls']['modeToggles']['grid'] is not None)['controls']['modeToggles']['grid']
                raw_click(box)
                wait(lambda s: s['map']['grid'] == enabled and s['menu']['actions']['view.grid']['checked'] == enabled)
            driver.key('Escape'); wait(lambda s: s['controls']['modeToggles']['grid'] is None)
            menu_action('View', 'view.console')
            check('menu-preferences-and-console', lambda s: s['inputFocused'] and not s['map']['bare'] and not s['map']['grid'] and
                  s['map']['reducedMotion'] == initial_motion and s['menu']['dispatches'] == initial_dispatches + 10)
            click('input'); driver.chord('Control_L', 'g')
            check('text-input-shortcut-isolation', lambda s: s['inputFocused'] and not s['map']['grid'] and s['menu']['dispatches'] == initial_dispatches + 10)
            factor = read()['scaling']
            driver.x.XResizeWindow(driver.display, window, int(680 * factor), int(640 * factor)); driver.x.XFlush(driver.display)
            wait(lambda s: abs(s['width'] - 680) < 2 and abs(s['height'] - 640) < 2)
            menu_action('Orders', 'unit.stack-bottom'); status('AwaitingInteraction')
            small = wait(lambda s: all(b['width'] > 60 and b['height'] > 20 for b in s['dialog']['regions'].values()))
            if any(b['x'] < 0 or b['y'] < 0 or b['x'] + b['width'] > small['width'] or b['y'] + b['height'] > small['height'] for b in small['dialog']['regions'].values()):
                raise RuntimeError('Resized native dialog hit region outside viewport')
            click('cancel'); status('Cancelled')
            check('resized-dialog-and-cancel', lambda s: not s['dialog']['visible'] and s['effects'] == 0 and s['menu']['dispatches'] == initial_dispatches + 11)
            driver.chord('Alt_L', 'o'); wait(lambda s: s['menu']['groups']['Orders']['open'])
            driver.key('Down'); driver.key('Return'); status('AwaitingInteraction')
            driver.key('Escape'); status('Cancelled')
            check('keyboard-menu-route', lambda s: s['menu']['dispatches'] == initial_dispatches + 12 and s['effects'] == 0 and s['controls']['map']['focused'])
            driver.close_window(window)
            if process.wait(timeout=10) != 0: raise RuntimeError('Desktop did not exit successfully')
            args.output.write_text(json.dumps({'format': 'openciv2-application-input/1', 'platform': 'X11', 'input': 'XTest pointer and keyboard events at owned process window' if args.map else 'XTest pointer events at owned process window', 'identity': json.loads(Path(str(snapshot) + '.identity.json').read_text()), 'checks': checks}, indent=2) + '\n')
            print(f'{len(checks)} Avalonia native input checks passed.')
        finally:
            if driver: driver.close()
            if process.poll() is None: process.terminate(); process.wait(timeout=10)


if __name__ == '__main__': main()
