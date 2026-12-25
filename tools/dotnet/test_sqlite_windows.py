"""Windows counterpart to test_sqlite_signals.py. Only signal a private test console."""
import ctypes
import os
from pathlib import Path
import signal
import sqlite3
import struct
import subprocess
import sys
import tempfile
import time


def run(driver):
    # Same authored large map and publication contract as the Linux signal check.
    data = struct.pack("<hhhHHhh", 200, 200, 20000, 0, 24, 1, 1) + b"\xff" * 84 + bytes([10, 0, 0, 0, 0, 0]) * 20000
    with tempfile.TemporaryDirectory(prefix="oc2-export-windows-") as temporary:
        root = Path(temporary)
        source = root / "map.mp"
        source.write_bytes(data)
        dest = root / "export.sqlite"
        args = [driver, "export", source, "--sqlite", dest, "--json"]
        with subprocess.Popen(args, stdout=subprocess.PIPE, stderr=subprocess.PIPE) as child:
            try:
                deadline = time.monotonic() + 30
                while not list(root.glob("*.oc2-tmp-*")):
                    if child.poll() is not None or time.monotonic() > deadline:
                        raise RuntimeError("Did not observe staging")
                    time.sleep(.002)
                members = (ctypes.c_ulong * 2)()
                kernel = ctypes.windll.kernel32
                if kernel.GetConsoleProcessList(members, 2) != 2 or set(members) != {os.getpid(), child.pid}:
                    raise RuntimeError("Private console required")
                signal.signal(signal.SIGINT, signal.SIG_IGN)
                if not kernel.GenerateConsoleCtrlEvent(signal.CTRL_C_EVENT, 0):
                    raise RuntimeError("Ctrl+C delivery failed")
                out, err = child.communicate(timeout=30)
                if child.returncode != 130 or out or b"cancelled" not in err or dest.exists():
                    raise RuntimeError((child.returncode, out, err))
            finally:
                if child.poll() is None:
                    child.kill()
        if list(root.glob("*.oc2-tmp-*")) or source.read_bytes() != data:
            raise RuntimeError("Changed input or staging leak")
        print("Ctrl+C cancelled export during staging with exit 130")
        reader, writer = os.pipe()
        os.close(reader)
        try:
            result = subprocess.run(args, stdout=writer, stderr=subprocess.PIPE, timeout=60)
        finally:
            os.close(writer)
        if result.returncode != 2 or b"Output write failed" not in result.stderr or not dest.exists():
            raise RuntimeError((result.returncode, result.stderr, dest.exists()))
        db = sqlite3.connect(dest)
        try:
            if db.execute("pragma integrity_check").fetchall() != [("ok",)]:
                raise RuntimeError("Invalid retained database")
        finally:
            db.close()
        print("Closed output kept a valid database and returned 2")


if __name__ == "__main__":
    if sys.platform != "win32":
        raise SystemExit("Run on Windows")
    if len(sys.argv) == 2:
        startup = subprocess.STARTUPINFO()
        startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        startup.wShowWindow = subprocess.SW_HIDE
        result = subprocess.run([sys.executable, __file__, sys.argv[1], "private"],
                                creationflags=subprocess.CREATE_NEW_CONSOLE,
                                startupinfo=startup, capture_output=True, text=True)
        print(result.stdout, result.stderr)
        sys.exit(result.returncode)
    run(Path(sys.argv[1]).resolve())
