"""Exercise the built game's display UI and persisted window size on Windows.

Only clicks our newly launched player. Restore the user's display preferences and
cursor afterwards; never terminate a pre-existing game/editor process.
"""
import ctypes as C
from ctypes import wintypes as W
from pathlib import Path
import subprocess,time,winreg,re,argparse

parser=argparse.ArgumentParser()
parser.add_argument('--date',default='20261110')
parser.add_argument('--report-folder',default='Art/EliteField/Previews')
parser.add_argument('--mission-smoke',action='store_true',help='Also deploy the built player and inspect its tactical map and pause menu')
args=parser.parse_args()

root=Path(__file__).resolve().parents[1];exe=root/'Builds/Windows/MiniHelldivers.exe'
user=C.windll.user32
user.SetProcessDPIAware()
user.GetForegroundWindow.restype=W.HWND
user.FindWindowW.restype=W.HWND
user.GetWindowThreadProcessId.argtypes=[W.HWND,C.POINTER(W.DWORD)]
user.GetWindowThreadProcessId.restype=W.DWORD
user.ShowWindow.argtypes=[W.HWND,C.c_int]
user.PostMessageW.argtypes=[W.HWND,W.UINT,W.WPARAM,W.LPARAM]
user.SetForegroundWindow.argtypes=[W.HWND]
user.GetClientRect.argtypes=[W.HWND,C.POINTER(W.RECT)]
user.ClientToScreen.argtypes=[W.HWND,C.POINTER(W.POINT)]
user.SetWindowPos.argtypes=[W.HWND,W.HWND,C.c_int,C.c_int,C.c_int,C.c_int,W.UINT]
user.AttachThreadInput.argtypes=[W.DWORD,W.DWORD,W.BOOL]
user.BringWindowToTop.argtypes=[W.HWND]
user.SetFocus.argtypes=[W.HWND]
user.SetFocus.restype=W.HWND
registry=r'Software\Local\Mini Helldivers'
def relevant(name):return name.startswith(('MiniHelldivers.Display.','Screenmanager','UnitySelectMonitor','InterfaceScale'))
def read_prefs():
    values={}
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER,registry) as key:
            for i in range(winreg.QueryInfoKey(key)[1]):
                name,value,kind=winreg.EnumValue(key,i)
                if relevant(name):values[name]=(value,kind)
    except FileNotFoundError:pass
    return values
saved=read_prefs();cursor=W.POINT();user.GetCursorPos(C.byref(cursor));foreground=user.GetForegroundWindow();process=None
def window(pid):
    found=[]
    callback=C.WINFUNCTYPE(W.BOOL,W.HWND,W.LPARAM)
    @callback
    def visit(hwnd,param):
        owner=W.DWORD();user.GetWindowThreadProcessId(hwnd,C.byref(owner))
        if owner.value==pid:
            rect=W.RECT();user.GetClientRect(hwnd,C.byref(rect))
            if rect.right>600 and rect.bottom>400:found.append(hwnd)
        return True
    user.EnumWindows.argtypes=[callback,W.LPARAM]
    user.EnumWindows(visit,0)
    return found[0] if found else None
def size(hwnd):
    rect=W.RECT();user.GetClientRect(hwnd,C.byref(rect));return rect.right,rect.bottom

def focus(hwnd):
    """Acquire our player window and refuse to capture an occluding application."""
    user.ShowWindow(hwnd,1)
    foreground_thread=user.GetWindowThreadProcessId(user.GetForegroundWindow(),None)
    current_thread=C.windll.kernel32.GetCurrentThreadId()
    attached=foreground_thread!=current_thread and user.AttachThreadInput(current_thread,foreground_thread,True)
    try:
        user.SetWindowPos(hwnd,W.HWND(-1),0,0,0,0,0x0001|0x0002|0x0040)
        user.BringWindowToTop(hwnd);user.SetForegroundWindow(hwnd);user.SetFocus(hwnd)
    finally:
        if attached:user.AttachThreadInput(current_thread,foreground_thread,False)
    time.sleep(.4)
    if user.GetForegroundWindow()!=hwnd:
        raise RuntimeError('Player did not receive foreground focus; screen capture cancelled')
def click(hwnd,x,y):
    point=W.POINT(round(x),round(y));user.ClientToScreen(hwnd,C.byref(point));user.SetCursorPos(point.x,point.y)
    packed=(round(y)<<16)|(round(x)&0xffff)
    user.PostMessageW(hwnd,0x0200,0,packed);time.sleep(.12)
    user.PostMessageW(hwnd,0x0201,1,packed);time.sleep(.12);user.PostMessageW(hwnd,0x0202,0,packed);time.sleep(.7)
def launch(index):
    log=root/f'WindowsDisplayValidation{args.date}_{index}.log'
    proc=subprocess.Popen([str(exe),'-screen-fullscreen','0','-logFile',str(log)],cwd=exe.parent)
    for _ in range(100):
        hwnd=window(proc.pid)
        if hwnd:break
        if proc.poll() is not None:raise RuntimeError('Player exited during startup')
        time.sleep(.1)
    else:
        close(proc)
        raise RuntimeError('No player window')
    try:focus(hwnd)
    except Exception:
        close(proc)
        raise
    time.sleep(3)
    return proc,hwnd,log
def close(proc):
    if proc is not None and proc.poll() is None:
        hwnd=window(proc.pid)
        if hwnd:user.PostMessageW(hwnd,0x0010,0,0)
        try:proc.wait(timeout=8)
        except subprocess.TimeoutExpired:proc.terminate();proc.wait(timeout=8)
def ui_scale(w,h):
    return min(max(1,min(w/1600,h/900)),w/960,h/640)
def panel(hwnd):
    w,h=size(hwnd);scale=ui_scale(w,h);cw,ch=w/scale,h/scale
    return scale,(cw-560)/2,(ch-580)/2
def choose_size(hwnd,column):
    scale,x,y=panel(hwnd)
    click(hwnd,(x+10+16+column*(157.333+8)+78.667)*scale,(y+122+132)*scale)
def check_logs(paths):
    for path in paths:
        content=path.read_text(encoding='utf8',errors='replace')
        assert not re.search(r'Exception:|Shader error|Crash!!!|Fatal error',content),path

def capture_client(hwnd,name):
    from PIL import ImageGrab
    if user.GetForegroundWindow()!=hwnd:
        raise RuntimeError('Player lost foreground focus; screen capture cancelled')
    point=W.POINT(0,0);user.ClientToScreen(hwnd,C.byref(point));w,h=size(hwnd)
    image=ImageGrab.grab(bbox=(point.x,point.y,point.x+w,point.y+h))
    folder=root/args.report_folder;folder.mkdir(parents=True,exist_ok=True)
    image.save(folder/name)
    return image

def key(hwnd,virtual_key):
    if user.GetForegroundWindow()!=hwnd:
        raise RuntimeError('Player lost focus; keyboard input cancelled')
    user.keybd_event(virtual_key,0,0,0);time.sleep(.12)
    user.keybd_event(virtual_key,0,2,0);time.sleep(.8)

def mission_smoke(hwnd,log):
    w,h=size(hwnd);scale=ui_scale(w,h);cw,ch=w/scale,h/scale
    width=min(cw-48,1120);left=(cw-width)/2;top=max(18,ch*.055)
    click(hwnd,(left+width-142)*scale,(top+102+158+174+27)*scale)
    width=min(cw-48,1320);left=(cw-width)/2
    click(hwnd,(left+width-95)*scale,(ch-38)*scale)
    width=min(cw-40,1480);left=(cw-width)/2;map_size=min(ch-176,width-336,820)
    info_x=left+map_size+20;info_width=width-map_size-20
    click(hwnd,(info_x+info_width*.24)*scale,(ch-32)*scale)
    click(hwnd,(info_x+info_width*.75)*scale,(ch-32)*scale)
    click(hwnd,(left+width-90)*scale,(ch-39)*scale)
    deadline=time.monotonic()+90
    while time.monotonic()<deadline:
        contents=log.read_text(encoding='utf8',errors='replace')
        if re.search(r'Exception:|Shader error|Crash!!!|Fatal error',contents):
            raise RuntimeError('Built mission reported a runtime error')
        if 'DEPLOYMENT_READY' in contents:break
        time.sleep(.25)
    else:raise RuntimeError('Built mission did not deploy through the actual menu')
    key(hwnd,0x4d)
    map_image=capture_client(hwnd,'Windows_ExpeditionMap.png')
    map_size=max(420,min(cw-400,ch-190,920));map_x=(cw-map_size-302)/2
    header=map_image.crop((round((map_x+map_size+20)*scale),round(110*scale),round((map_x+map_size+280)*scale),round(145*scale)))
    assert sum(r>150 and g>95 and b<125 for r,g,b in header.get_flattened_data())>30,'Built tactical reconnaissance panel did not open'
    key(hwnd,0x4d);key(hwnd,0x1b)
    capture_client(hwnd,'Windows_ExpeditionPause.png')
    print('EXPEDITION_WINDOWS_GAMEPLAY_PASS deployment=REAL_MENU tacticalReconPanel=VISIBLE pauseMenu=CAPTURED',flush=True)
try:
    process,hwnd,log=launch(1)
    w,h=size(hwnd);scale=ui_scale(w,h);cw,ch=w/scale,h/scale
    width=min(cw-48,1120);left=(cw-width)/2;top=max(18,ch*.055)
    click(hwnd,(left+width-90)*scale,(top+102+158+174+100)*scale)
    scale,x,y=panel(hwnd);tab_width=(560-48-6*4)/5
    click(hwnd,(x+24+4*(tab_width+6)+tab_width/2)*scale,(y+89)*scale)
    guide=capture_client(hwnd,'Windows_ControlGuide.png')
    pixels=guide.crop((round((x+24+4*(tab_width+6))*scale),round((y+72)*scale),round((x+24+4*(tab_width+6)+tab_width)*scale),round((y+106)*scale))).get_flattened_data()
    assert sum(r>150 and g>100 and b<120 for r,g,b in pixels)>10,'Control guide tab did not open'
    point=W.POINT(round((x+280)*scale),round((y+300)*scale));user.ClientToScreen(hwnd,C.byref(point));user.SetCursorPos(point.x,point.y)
    user.PostMessageW(hwnd,0x020A,((-840)&0xffff)<<16,(point.y<<16)|(point.x&0xffff));time.sleep(.7)
    end=capture_client(hwnd,'Windows_ControlGuideScrolled.png')
    from PIL import ImageChops
    assert ImageChops.difference(guide,end).getbbox(),'Control guide does not scroll in the player'
    print('CONTROL_GUIDE_WINDOWS_PASS nativeClick=VERIFIED scroll=VERIFIED',flush=True)
    click(hwnd,(x+560-87)*scale,(y+580-32)*scale)
    click(hwnd,(x+24+3*(tab_width+6)+tab_width/2)*scale,(y+89)*scale)
    choose_size(hwnd,0);assert size(hwnd)==(960,640),f'960x640 setting failed: {size(hwnd)}'
    print('DISPLAY_WINDOW_PASS size=960x640 actualClient=VERIFIED',flush=True)
    choose_size(hwnd,1);assert size(hwnd)==(1280,720),f'1280x720 setting failed: {size(hwnd)}'
    scale,x,y=panel(hwnd);click(hwnd,(x+10+384)*scale,(y+177)*scale)
    fullscreen=size(hwnd);assert fullscreen[0]>=1280 and fullscreen[1]>=720,'Borderless setting failed'
    from PIL import ImageGrab
    point=W.POINT(0,0);user.ClientToScreen(hwnd,C.byref(point))
    folder=root/args.report_folder;folder.mkdir(parents=True,exist_ok=True)
    capture_client(hwnd,'Windows_FullscreenSettings.png')
    print(f'DISPLAY_BORDERLESS_PASS actualClient={fullscreen}',flush=True)
    scale,x,y=panel(hwnd);click(hwnd,(x+10+136)*scale,(y+177)*scale);choose_size(hwnd,1)
    assert size(hwnd)==(1280,720),'Windowed mode did not restore chosen size'
    close(process);process=None
    process,hwnd,second_log=launch(2)
    assert size(hwnd)==(1280,720),f'Saved size not restored after restart: {size(hwnd)}'
    if args.mission_smoke:mission_smoke(hwnd,second_log)
    close(process);process=None;check_logs([log,second_log])
    print('DISPLAY_PERSISTENCE_PASS restart=1280x720 logs=NO_EXCEPTIONS',flush=True)
except Exception:
    from PIL import ImageGrab
    if process is not None and window(process.pid) and user.GetForegroundWindow()==window(process.pid):
        hwnd=window(process.pid);point=W.POINT(0,0);user.ClientToScreen(hwnd,C.byref(point));w,h=size(hwnd)
        folder=root/args.report_folder;folder.mkdir(parents=True,exist_ok=True)
        ImageGrab.grab(bbox=(point.x,point.y,point.x+w,point.y+h)).save(folder/'DisplayFailure.png')
    raise
finally:
    close(process)
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER,registry) as key:
        for name in read_prefs():
            if name not in saved:winreg.DeleteValue(key,name)
        for name,(value,kind) in saved.items():winreg.SetValueEx(key,name,0,kind,value)
    user.SetCursorPos(cursor.x,cursor.y)
    if foreground:user.SetForegroundWindow(foreground)
