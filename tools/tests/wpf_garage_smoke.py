"""Visual smoke of stock instance preview with a synthetic isolated garage on Windows."""
import ctypes
from ctypes import wintypes as wt
import json
import os
from pathlib import Path
import subprocess
import tempfile
import time

from wpf_media_smoke import CALLBACK, EXE, USER, capture


def main():
    root = Path(tempfile.mkdtemp(prefix='ha-wpf-garage-'))
    car = {'InstanceId': 5, 'CarId': 4199, 'Class': 'X', 'Pi': 999,
           'RawPi': 942, 'Thumbnail': None,
           'Name': '2019 Toyota Tacoma TRD Pro Forza Edition',
           'CatalogName': '2019 Toyota Tacoma TRD Pro Forza Edition',
           'Make': 'Toyota', 'Year': 2019, 'IsFavorite': False,
           'Upgrades': [], 'PurchasedParts': []}
    (root / 'state.json').write_text(json.dumps({'Version': 2, 'SavedAt': '2026-01-01T00:00:00Z',
        'Owned': [car['CatalogName']], 'Garage': [car], 'Overrides': {}}), encoding='utf-8')
    (root / 'settings.json').write_text(json.dumps({'SchemaVersion': 1, 'Language': 'ru',
        'StartupTab': 'garage', 'GarageView': 'cards', 'RememberViews': False,
        'ShowLiveries': False, 'ShowUpgradeImages': False}), encoding='utf-8')
    env = os.environ.copy(); env['HORIZON_ARCHIVE_DATA_DIR'] = str(root)
    proc = subprocess.Popen([str(EXE)], env=env); handle = wt.HWND()

    @CALLBACK
    def find(hwnd, arg):
        pid = wt.DWORD(); USER.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
        if pid.value == proc.pid and USER.IsWindowVisible(hwnd):
            handle.value = hwnd; return False
        return True

    try:
        for _ in range(40):
            if proc.poll() is not None: raise RuntimeError(f'process exited {proc.returncode}')
            USER.EnumWindows(find, 0)
            if handle.value: break
            time.sleep(.5)
        if not handle.value: raise RuntimeError('window not found')
        time.sleep(12)
        capture(handle, root / 'garage.bmp')
        print('Screenshot:', root / 'garage.bmp')
        print('Inspect screenshot for stock image and synthetic vehicle; image load is not asserted automatically.')
    finally:
        if proc.poll() is None:
            if handle.value: USER.PostMessageW(handle, 0x0010, 0, 0)
            try: proc.wait(timeout=5)
            except subprocess.TimeoutExpired: proc.terminate(); proc.wait(timeout=5)
        print('Test process exit:', proc.returncode)


if __name__ == '__main__': main()
