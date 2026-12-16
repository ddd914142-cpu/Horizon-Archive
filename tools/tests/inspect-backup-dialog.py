"""Inspect only a named test process's native windows and capture its file dialog."""
import ctypes
from ctypes import wintypes as wt
from pathlib import Path
import sys
import tempfile
import os
from wpf_media_smoke import capture

user=ctypes.windll.user32
pid=int(sys.argv[1]); destination=Path(sys.argv[2])
callback=ctypes.WINFUNCTYPE(wt.BOOL,wt.HWND,wt.LPARAM)
user.GetDlgCtrlID.argtypes=[wt.HWND]; user.GetDlgCtrlID.restype=ctypes.c_int
dialogs=[]
def describe(hwnd):
    actual=wt.DWORD();user.GetWindowThreadProcessId(hwnd,ctypes.byref(actual))
    if actual.value!=pid:return
    name=ctypes.create_unicode_buffer(256);cls=ctypes.create_unicode_buffer(256)
    user.GetWindowTextW(hwnd,name,256);user.GetClassNameW(hwnd,cls,256)
    if cls.value in ('#32770','Edit','ComboBox','ComboBoxEx32','Button'):
        print(cls.value,user.GetDlgCtrlID(hwnd),repr(name.value),int(hwnd))
    if cls.value=='#32770' and user.IsWindowVisible(hwnd):dialogs.append(hwnd)
@callback
def child(hwnd,_):describe(hwnd);return True
@callback
def top(hwnd,_):
    actual=wt.DWORD();user.GetWindowThreadProcessId(hwnd,ctypes.byref(actual))
    if actual.value==pid:describe(hwnd);user.EnumChildWindows(hwnd,child,0)
    return True
user.EnumWindows(top,0)
if dialogs:
    if len(sys.argv)>3 and sys.argv[3] in ('prepare','submit','folder'):
        dialog=dialogs[0]; controls={}
        @callback
        def find_control(hwnd,_):
            ident=user.GetDlgCtrlID(hwnd)
            cls=ctypes.create_unicode_buffer(256);user.GetClassNameW(hwnd,cls,len(cls))
            if ident in (1001,1148) and cls.value=='Edit':controls[ident]=hwnd
            elif ident==1 and cls.value=='Button':controls[ident]=hwnd
            elif ident==1152:controls[ident]=hwnd
            return True
        user.EnumChildWindows(dialog,find_control,0)
        expected=1152 if sys.argv[3]=='folder' else (1001 if 1001 in controls else 1148)
        if 1 not in controls or expected not in controls:raise RuntimeError('File controls not found')
        user.SendMessageW.argtypes=[wt.HWND,wt.UINT,wt.WPARAM,wt.LPARAM];user.SendMessageW.restype=ctypes.c_ssize_t
        if sys.argv[3] in ('prepare','submit'):
            temp_root=Path(tempfile.gettempdir()).resolve()
            resolved=destination.resolve()
            try: relative=resolved.relative_to(temp_root)
            except ValueError: raise RuntimeError('Refusing destination outside the test temp directory')
            if len(relative.parts)<2 or not relative.parts[0].startswith('ha-'):raise RuntimeError('Refusing destination outside a dedicated test folder')
            target=controls[expected]
            user.SendMessageW(target,0x00b1,0,-1)  # EM_SETSEL: replace the default name.
            encoded=str(resolved).encode('utf-16-le')
            for index in range(0,len(encoded),2):user.SendMessageW(target,0x0102,int.from_bytes(encoded[index:index+2],'little'),0)
            actual=ctypes.create_unicode_buffer(len(str(resolved))+1)
            user.SendMessageW(target,0x000d,len(actual),ctypes.addressof(actual))
            if sys.argv[3]=='prepare':capture(dialog,resolved.parent/'dialog-preflight.png')
            if actual.value!=str(resolved):raise RuntimeError('File name did not match test destination: '+repr(actual.value))
            print('PREPARED',actual.value)
            if sys.argv[3]=='prepare':
                print('PREFLIGHT ONLY')
                sys.exit(0)
            if os.environ.get('HORIZON_ARCHIVE_DIALOG_SUBMIT')!='verified-fixture':raise RuntimeError('Automated file submission requires verified isolated fixture')
            if not user.PostMessageW(controls[1],0x00f5,0,0):raise RuntimeError('Could not submit file dialog')
            print('FILE SUBMITTED')
            sys.exit(0)
        class GuiInfo(ctypes.Structure):
            _fields_=[('size',wt.DWORD),('flags',wt.DWORD),('active',wt.HWND),('focus',wt.HWND),('capture',wt.HWND),('menu',wt.HWND),('move',wt.HWND),('caret',wt.HWND),('rect',wt.RECT)]
        info=GuiInfo();info.size=ctypes.sizeof(info);thread=user.GetWindowThreadProcessId(dialog,None)
        if not user.GetGUIThreadInfo(thread,ctypes.byref(info)) or not info.focus:raise RuntimeError('Dialog focus unavailable')
        focusclass=ctypes.create_unicode_buffer(256);user.GetClassNameW(info.focus,focusclass,256);print('FOCUS',focusclass.value,user.GetDlgCtrlID(info.focus))
        for char in str(destination):user.SendMessageW(info.focus,0x0102,ord(char),0)
        if not user.PostMessageW(controls[1],0x00f5,0,0):raise RuntimeError('Could not submit file dialog')
        print('FILE SUBMITTED')
    else:
        capture(dialogs[0],destination);print('SCREENSHOT',destination)
else:raise RuntimeError('No file dialog for test process')
