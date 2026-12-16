"""Operate only the top-level Horizon Archive window owned by the supplied test PID."""
import ctypes
from ctypes import wintypes
import json
import sys

pid=int(sys.argv[1]);action=sys.argv[2];user=ctypes.windll.user32;windows=[]
callback=ctypes.WINFUNCTYPE(wintypes.BOOL,wintypes.HWND,wintypes.LPARAM)
@callback
def find(hwnd,_):
    actual=wintypes.DWORD();user.GetWindowThreadProcessId(hwnd,ctypes.byref(actual))
    title=ctypes.create_unicode_buffer(256);user.GetWindowTextW(hwnd,title,256)
    if actual.value==pid and title.value=='Horizon Archive':windows.append(hwnd)
    return True
user.EnumWindows(find,0)
if len(windows)!=1:raise RuntimeError('Expected one named test window, found '+str(len(windows)))
hwnd=windows[0]
if action=='minimize':user.ShowWindow(hwnd,6)
elif action=='maximize':user.ShowWindow(hwnd,3)
elif action=='close':user.PostMessageW(hwnd,0x0010,0,0)
elif action=='resize':
    width,height=map(int,sys.argv[3:5])
    if not (800<=width<=2000 and 500<=height<=1200):raise ValueError('Unsafe test window size')
    user.SetWindowPos.argtypes=[wintypes.HWND,wintypes.HWND,ctypes.c_int,ctypes.c_int,ctypes.c_int,ctypes.c_int,wintypes.UINT]
    if not user.SetWindowPos(hwnd,None,0,0,width,height,0x0016):raise RuntimeError('Window resize failed')
elif action!='state':raise ValueError('Unknown action')
print(json.dumps({'visible':bool(user.IsWindowVisible(hwnd)),'maximized':bool(user.IsZoomed(hwnd)),'minimized':bool(user.IsIconic(hwnd))}))
