"""Exercise the published EXE against a damaged recovery journal in an isolated profile."""
import ctypes
from ctypes import wintypes
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time

exe = Path(os.environ['HORIZON_ARCHIVE_TEST_EXE']).resolve(strict=True)
user = ctypes.windll.user32
callback = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
user.GetWindowTextLengthW.argtypes = [wintypes.HWND]
user.GetWindowTextW.argtypes = [wintypes.HWND, wintypes.LPWSTR, ctypes.c_int]
user.GetClassNameW.argtypes = [wintypes.HWND, wintypes.LPWSTR, ctypes.c_int]
user.PostMessageW.argtypes = [wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM]

def text(hwnd):
    value = ctypes.create_unicode_buffer(user.GetWindowTextLengthW(hwnd) + 1)
    user.GetWindowTextW(hwnd, value, len(value))
    return value.value

with tempfile.TemporaryDirectory(prefix='ha-startup-recovery-') as name:
    root = Path(name)
    recovery = root / 'restore-recovery'
    recovery.mkdir()
    journal = recovery / 'journal.json'
    journal.write_bytes(b'{damaged journal')
    state = root / 'state.json'
    state.write_bytes(b'preserve original state')
    env = dict(os.environ, HORIZON_ARCHIVE_DATA_DIR=str(root))
    process = subprocess.Popen([str(exe)], env=env)
    try:
        dialog = None
        for _ in range(120):
            found = []
            @callback
            def visit(hwnd, _):
                pid = wintypes.DWORD()
                user.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
                cls = ctypes.create_unicode_buffer(256)
                user.GetClassNameW(hwnd, cls, len(cls))
                if pid.value == process.pid and cls.value == '#32770' and user.IsWindowVisible(hwnd):
                    found.append(hwnd)
                return True
            user.EnumWindows(visit, 0)
            if found:
                dialog = found[0]
                break
            if process.poll() is not None:
                raise AssertionError('Application exited before showing recovery error')
            time.sleep(.25)
        if not dialog:
            raise AssertionError('Recovery error dialog did not appear')
        contents = []
        @callback
        def child(hwnd, _):
            contents.append(text(hwnd))
            return True
        user.EnumChildWindows(dialog, child, 0)
        message = '\n'.join(contents)
        assert 'Не удалось завершить восстановление данных' in message, message
        assert 'Could not complete data recovery' in message, message
        assert state.read_bytes() == b'preserve original state'
        assert journal.read_bytes() == b'{damaged journal'
        user.PostMessageW(dialog, 0x0010, 0, 0)  # Close only this test process's dialog.
        process.wait(timeout=10)
        assert state.read_bytes() == b'preserve original state'
        assert journal.read_bytes() == b'{damaged journal'
        print('Published EXE: damaged recovery journal reported bilingually; state and journal preserved.')
    finally:
        if process.poll() is None:
            process.kill()
            process.wait(timeout=10)
