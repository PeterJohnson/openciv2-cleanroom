"""N01 direct TCP/IP. Run on an isolated Xwayland display with two native processes."""
import argparse
import json
from pathlib import Path
import subprocess
import time

from run_application_native import X11


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--desktop', type=Path, default=Path('src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop'))
    parser.add_argument('--content', type=Path, default=Path('build/desktop/content'))
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    driver = X11()
    processes = []
    windows = {}

    def launch(role):
        observation = root / (role + '.json')
        process = subprocess.Popen([str(args.desktop), '--checkout-content', str(args.content.resolve()),
                                    '--storage-directory', str(root / role), '--game', 'new',
                                    '--map-renderer', 'cpu', '--observe', str(observation)])
        processes.append(process)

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
                if box and box['height'] > 0:
                    return box
            raise TimeoutError(f'{role} did not show {name}')

        control('network')
        window = driver.window_for(process.pid)
        windows[role] = window
        driver.wait_placement(window)
        for name in ('network', 'network-' + role):
            control(name)
            time.sleep(.3)
            driver.click(window, control(name))
        control('back')

    try:
        launch('host')
        launch('join')
        time.sleep(2)
        for role, window in windows.items():
            subprocess.run(['import', '-window', str(window), str(root / (role + '.png'))], check=True)
    finally:
        for process in processes:
            if process.poll() is None:
                process.terminate()
            process.wait(timeout=10)


if __name__ == '__main__':
    main()
