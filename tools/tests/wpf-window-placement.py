"""Check real window placement over isolated application launches on Windows."""
import ctypes
from ctypes import wintypes
import json
import os
from pathlib import Path
import subprocess
import tempfile
import time

root=Path(__file__).resolve().parents[2]
exe=root/'bin/Release/net10.0-windows/HorizonArchive.exe'
user=ctypes.windll.user32
callback=ctypes.WINFUNCTYPE(wintypes.BOOL,wintypes.HWND,wintypes.LPARAM)

def wait_window(proc):
    for _ in range(100):
        found=[]
        @callback
        def find(hwnd,_):
            pid=wintypes.DWORD();user.GetWindowThreadProcessId(hwnd,ctypes.byref(pid))
            if pid.value==proc.pid and user.IsWindowVisible(hwnd):found.append(hwnd)
            return True
        user.EnumWindows(find,0)
        if found:return found[0]
        if proc.poll() is not None:raise RuntimeError('Application exited '+str(proc.returncode))
        time.sleep(.2)
    raise RuntimeError('Window unavailable')

def rect(hwnd):
    result=wintypes.RECT();assert user.GetWindowRect(hwnd,ctypes.byref(result))
    return (result.left,result.top,result.right-result.left,result.bottom-result.top)

def close(proc,hwnd):
    user.PostMessageW(hwnd,0x0010,0,0)
    try:proc.wait(timeout=15)
    except subprocess.TimeoutExpired:proc.terminate();proc.wait(timeout=5);raise RuntimeError('Test window did not close')

with tempfile.TemporaryDirectory(prefix='ha-window-placement-',ignore_cleanup_errors=True) as tmp:
    env=os.environ.copy();env['HORIZON_ARCHIVE_DATA_DIR']=tmp
    process=None
    try:
        process=subprocess.Popen([str(exe)],env=env);hwnd=wait_window(process);time.sleep(2)
        if not user.SetWindowPos(hwnd,None,80,70,1000,700,0x0014):raise RuntimeError('SetWindowPos failed')
        time.sleep(.5);expected=rect(hwnd);close(process,hwnd)
        settings=json.loads((Path(tmp)/'settings.json').read_text(encoding='utf-8-sig'))
        if not settings['RememberWindow'] or not settings['WindowPlacement']:raise RuntimeError('Window state missing')
        process=subprocess.Popen([str(exe)],env=env);hwnd=wait_window(process);time.sleep(2);actual=rect(hwnd)
        if any(abs(a-b)>5 for a,b in zip(actual,expected)):raise RuntimeError(f'Normal position not restored: {expected} -> {actual}')
        user.ShowWindow(hwnd,3);time.sleep(.5);close(process,hwnd)
        if not json.loads((Path(tmp)/'settings.json').read_text(encoding='utf-8-sig'))['WindowPlacement']['Maximized']:raise RuntimeError('Maximized state not saved')
        process=subprocess.Popen([str(exe)],env=env);hwnd=wait_window(process);time.sleep(2)
        if not user.IsZoomed(hwnd):raise RuntimeError('Maximized state not restored')
        close(process,hwnd)
        print('Isolated WPF: normal position, size and maximized state restored over restarts.')
    finally:
        if process and process.poll() is None:process.terminate();process.wait(timeout=5)
