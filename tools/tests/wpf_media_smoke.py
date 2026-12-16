"""Isolated WPF/WebView background smoke test. Requires Windows and ffmpeg on PATH."""
import ctypes
from ctypes import wintypes as wt
import json
import os
from pathlib import Path
import struct
import subprocess
import tempfile
import time
import xml.etree.ElementTree as ET
import zlib

ROOT = Path(__file__).resolve().parents[2]
VERSION = ET.parse(ROOT / "HorizonArchive.csproj").findtext("./PropertyGroup/Version")
EXE = ROOT / f"bin/preview-{VERSION}-win-x64/HorizonArchive.exe"
USER = ctypes.windll.user32
GDI = ctypes.windll.gdi32
for fun in (USER.GetWindowDC, GDI.CreateCompatibleDC, GDI.CreateCompatibleBitmap, GDI.SelectObject):
    fun.restype = wt.HANDLE
USER.GetWindowDC.argtypes = [wt.HWND]
GDI.CreateCompatibleDC.argtypes = [wt.HANDLE]
GDI.CreateCompatibleBitmap.argtypes = [wt.HANDLE, ctypes.c_int, ctypes.c_int]
GDI.SelectObject.argtypes = [wt.HANDLE, wt.HANDLE]
GDI.GetDIBits.argtypes = [wt.HANDLE, wt.HANDLE, wt.UINT, wt.UINT, ctypes.c_void_p, ctypes.c_void_p, wt.UINT]
USER.PrintWindow.argtypes = [wt.HWND, wt.HANDLE, wt.UINT]
USER.SetWindowPos.argtypes = [wt.HWND, wt.HWND, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int, wt.UINT]
GDI.DeleteObject.argtypes = [wt.HANDLE]
GDI.DeleteDC.argtypes = [wt.HANDLE]
USER.ReleaseDC.argtypes = [wt.HWND, wt.HANDLE]
CALLBACK = ctypes.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)

class Header(ctypes.Structure):
    _fields_ = [('size',wt.DWORD),('width',wt.LONG),('height',wt.LONG),('planes',wt.WORD),('bitcount',wt.WORD),('compression',wt.DWORD),('sizeimage',wt.DWORD),('x',wt.LONG),('y',wt.LONG),('used',wt.DWORD),('important',wt.DWORD)]

def png_solid():
    def chunk(name, data):
        return struct.pack('>I', len(data)) + name + data + struct.pack('>I', zlib.crc32(name + data) & 0xffffffff)
    width, height = 32, 32
    scan = b''.join(b'\0' + bytes([30, 200, 80]) * width for _ in range(height))
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB',width,height,8,2,0,0,0)) + chunk(b'IDAT',zlib.compress(scan)) + chunk(b'IEND',b'')

def capture(handle, output):
    rect=wt.RECT(); USER.GetWindowRect(handle,ctypes.byref(rect)); w,h=rect.right-rect.left,rect.bottom-rect.top
    if not (0 < w < 6000 and 0 < h < 6000): raise RuntimeError(f'Unexpected window size {w}x{h}')
    dc=USER.GetWindowDC(handle); mem=GDI.CreateCompatibleDC(dc); bmp=GDI.CreateCompatibleBitmap(dc,w,h); old=GDI.SelectObject(mem,bmp)
    try:
        if not USER.PrintWindow(handle,mem,2): raise RuntimeError('PrintWindow failed')
        info=Header(ctypes.sizeof(Header),w,-h,1,32,0,0,0,0,0,0); buf=ctypes.create_string_buffer(w*h*4)
        if GDI.GetDIBits(mem,bmp,0,h,buf,ctypes.byref(info),0)!=h: raise RuntimeError('GetDIBits failed')
        raw=buf.raw;output.write_bytes(struct.pack('<2sIHHI',b'BM',54+len(raw),0,0,54)+bytes(info)+raw)
        # Sample the exposed background margin; no user content is involved.
        points=[]
        for y in range(90,h-20,31):
            for x in range(3,min(19,w),3):
                i=(y*w+x)*4;points.extend(raw[i:i+3])
        return bytes(points)
    finally:
        GDI.SelectObject(mem,old);GDI.DeleteObject(bmp);GDI.DeleteDC(mem);USER.ReleaseDC(handle,dc)

def run_one(root, name, ext, media, moving, saving=False, solid=False):
    directory=root/name;directory.mkdir(); assets=directory/'background-assets';assets.mkdir();identifier='6ba7b810-9dad-11d1-80b4-00c04fd430c8';(assets/(identifier.replace('-','')+ext)).write_bytes(media)
    (directory/'backgrounds.json').write_text(json.dumps({'Version':1,'Items':[{'Id':identifier,'Name':'fixture'+ext,'Extension':ext}]}),encoding='utf-8')
    (directory/'settings.json').write_text(json.dumps({'SchemaVersion':1,'Language':'ru','CatalogView':'table','GarageView':'table','RememberViews':True,'LastCatalogView':'cards','LastGarageView':'table','CardColumns':'auto','ResourceSaving':saving,'CarPreview':{'Mode':'custom','Color':'#d0e0ff'},'BackgroundId':None if solid else identifier,'SolidBackgroundColor':'#1ec850' if solid else None,'Background':{'SurfaceOpacity':.65}}),encoding='utf-8')
    env=os.environ.copy();env['HORIZON_ARCHIVE_DATA_DIR']=str(directory);proc=subprocess.Popen([str(EXE)],env=env);handle=wt.HWND()
    @CALLBACK
    def find(hwnd, arg):
        pid=wt.DWORD(); USER.GetWindowThreadProcessId(hwnd,ctypes.byref(pid))
        if pid.value==proc.pid and USER.IsWindowVisible(hwnd): handle.value=hwnd;return False
        return True
    try:
        for _ in range(40):
            if proc.poll() is not None: raise RuntimeError(f'{name}: process exited {proc.returncode}')
            USER.EnumWindows(find,0)
            if handle.value: break
            time.sleep(.5)
        if not handle.value: raise RuntimeError(f'{name}: window not found')
        time.sleep(8);first=capture(handle,directory/'first.bmp');time.sleep(1.3);second=capture(handle,directory/'second.bmp')
        if not (directory/'web-app').exists(): raise RuntimeError('WebView profile was not isolated')
        if not moving and not saving:
            if not USER.SetWindowPos(handle,None,0,0,850,700,0x0006): raise RuntimeError('Window resize failed')
            time.sleep(2);capture(handle,directory/'narrow.bmp')
        if moving or saving:
            delta=sum(abs(a-b) for a,b in zip(first,second));print(name,'frame difference:',delta,'samples',len(first))
            if moving and delta < 1500: raise RuntimeError('Video motion not observed in sampled margin')
            if saving and delta > 300: raise RuntimeError('Video did not remain paused in sampled margin')
            if saving and max(first) < 80: raise RuntimeError('Still background not observed in sampled margin')
        else:
            triples=list(zip(first[0::3],first[1::3],first[2::3]));green=sum(g>r*1.5 and g>b*1.5 and g>100 for b,g,r in triples)
            print(name,'green samples:',green,'/',len(triples))
            if green < len(triples)//2: raise RuntimeError('PNG background not observed')
        print(name,'screenshots:',directory)
    finally:
        if proc.poll() is None:
            if handle.value: USER.PostMessageW(handle,0x0010,0,0)
            try: proc.wait(timeout=5)
            except subprocess.TimeoutExpired: proc.terminate();proc.wait(timeout=5)
        print(name,'process exit:',proc.returncode)

def main():
    if not EXE.is_file(): raise SystemExit(f'Missing executable: {EXE}')
    root=Path(tempfile.mkdtemp(prefix='ha-wpf-media-'));video=root/'fixture.mp4'
    subprocess.run(['ffmpeg','-hide_banner','-loglevel','error','-f','lavfi','-i','testsrc2=size=320x180:rate=15','-t','8','-c:v','libx264','-pix_fmt','yuv420p','-y',str(video)],check=True,timeout=45)
    run_one(root,'png','.png',png_solid(),False)
    run_one(root,'video','.mp4',video.read_bytes(),True)
    run_one(root,'video-saving','.mp4',video.read_bytes(),False,True)
    for extension, codec in [('.gif','gif'),('.webp','libwebp_anim')]:
        path=root/('animation'+extension)
        subprocess.run(['ffmpeg','-hide_banner','-loglevel','error','-f','lavfi','-i','testsrc2=size=64x64:rate=5','-t','1','-c:v',codec,'-y',str(path)],check=True,timeout=45)
        run_one(root,extension[1:]+'-saving',extension,path.read_bytes(),False,True)
    print('Isolated WPF media smoke: passed; artifacts:',root)

if __name__=='__main__':main()
