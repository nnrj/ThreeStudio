"""Inspect the real Inno destination page, then cancel. Never advance to installation."""
import ctypes as ct
from ctypes import wintypes as win
from pathlib import Path
import subprocess
import tempfile
import time

user = ct.WinDLL("user32",use_last_error=True)
kernel = ct.WinDLL("kernel32",use_last_error=True)
callback = ct.WINFUNCTYPE(win.BOOL, win.HWND, win.LPARAM)
user.EnumWindows.argtypes = [callback, win.LPARAM]
user.EnumChildWindows.argtypes = [win.HWND,callback,win.LPARAM]
user.GetClassNameW.argtypes = [win.HWND,win.LPWSTR,ct.c_int]
user.GetWindowTextW.argtypes = [win.HWND,win.LPWSTR,ct.c_int]
user.GetWindowThreadProcessId.argtypes = [win.HWND,ct.POINTER(win.DWORD)]
user.SendMessageTimeoutW.argtypes = [win.HWND,win.UINT,win.WPARAM,win.LPARAM,win.UINT,win.UINT,ct.c_void_p]
user.PostMessageW.argtypes = [win.HWND,win.UINT,win.WPARAM,win.LPARAM]
user.GetWindowLongW.argtypes = [win.HWND,ct.c_int]
user.GetDlgItem.argtypes = [win.HWND,ct.c_int]
user.GetDlgItem.restype = win.HWND
kernel.CreateJobObjectW.argtypes = [ct.c_void_p,win.LPCWSTR]
kernel.CreateJobObjectW.restype = win.HANDLE
kernel.AssignProcessToJobObject.argtypes = [win.HANDLE,win.HANDLE]
kernel.OpenProcess.argtypes = [win.DWORD,win.BOOL,win.DWORD]
kernel.OpenProcess.restype = win.HANDLE
kernel.IsProcessInJob.argtypes = [win.HANDLE,win.HANDLE,ct.POINTER(win.BOOL)]
kernel.TerminateJobObject.argtypes = [win.HANDLE,win.UINT]
kernel.CloseHandle.argtypes = [win.HANDLE]


def windows(parent=None):
    found = []
    @callback
    def visit(handle,_):
        found.append(handle)
        return True
    if parent:
        user.EnumChildWindows(parent,visit,0)
    else:
        user.EnumWindows(visit,0)
    return found


def ours(window,job):
    pid = win.DWORD()
    user.GetWindowThreadProcessId(window,ct.byref(pid))
    handle = kernel.OpenProcess(0x1000,False,pid)
    if not handle:
        return False
    try:
        inside = win.BOOL()
        return kernel.IsProcessInJob(handle,job,ct.byref(inside)) and inside.value
    finally:
        kernel.CloseHandle(handle)


def kind(window):
    buf = ct.create_unicode_buffer(128)
    user.GetClassNameW(window,buf,len(buf))
    return buf.value


def value(window):
    buf = ct.create_unicode_buffer(1024)
    user.SendMessageTimeoutW(window,0xD,len(buf),ct.addressof(buf),2,1000,None)
    return buf.value


def check_destination(setup,root):
    start = subprocess.STARTUPINFO()
    start.dwFlags = subprocess.STARTF_USESHOWWINDOW
    start.wShowWindow = 0
    with tempfile.TemporaryDirectory(dir=root,prefix="wizard ") as scratch:
        expected = str(Path(scratch)/"Destination")
        alternative = str(Path(scratch)/"另选目录")
        job = kernel.CreateJobObjectW(None,None)
        assert job
        proc = subprocess.Popen([str(setup),"/SP-","/LANG=en","/DIR="+expected],startupinfo=start)
        try:
            assert kernel.AssignProcessToJobObject(job,proc._handle),ct.get_last_error()
            deadline = time.monotonic()+20
            wizard = edit = None
            while time.monotonic() < deadline and proc.poll() is None:
                wizard = next((w for w in windows() if kind(w) == "TWizardForm" and ours(w,job)),None)
                if wizard:
                    edit = next((c for c in windows(wizard) if "Edit" in kind(c) and
                                 user.GetWindowLongW(c,-16) & 0x10000000 and value(c) == expected),None)
                    if edit:
                        break
                time.sleep(.08)
            assert wizard and edit, (setup.name,proc.poll(),[kind(c) for c in windows(wizard)] if wizard else "no wizard")
            buf = ct.create_unicode_buffer(alternative)
            assert user.SendMessageTimeoutW(edit,0xC,0,ct.addressof(buf),2,2000,None)
            assert value(edit) == alternative, "destination field not editable"
            assert user.PostMessageW(wizard,0x10,0,0)
            until = time.monotonic()+8
            while proc.poll() is None and time.monotonic() < until:
                for w in windows():
                    if kind(w) != "#32770" or not ours(w,job):
                        continue
                    yes = user.GetDlgItem(w,6)
                    if yes and "exit" in value(w).lower():
                        user.PostMessageW(yes,0xf5,0,0)
                time.sleep(.08)
            assert proc.poll() is not None and proc.returncode != 0, ("Installer cancellation",proc.poll())
            assert not Path(alternative).exists() and not Path(expected).exists()
            print(setup.name,"custom directory accepted and wizard cancelled before install",flush=True)
        finally:
            if proc.poll() is None:
                kernel.TerminateJobObject(job,1)
                if proc.poll() is None:
                    proc.terminate()
                proc.wait(timeout=5)
            kernel.CloseHandle(job)


if __name__ == "__main__":
    root = Path(__file__).resolve().parents[1]
    setup = max((root/"dist").glob("ThreeStudio-*-Setup.exe"),key=lambda p:p.stat().st_mtime)
    check_destination(setup,root/"build")
