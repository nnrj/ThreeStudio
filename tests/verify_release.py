"""Unpack our distribution and exercise its IDE, CLI and native SDK as a new user."""
import ctypes as ct
from ctypes import wintypes as win
from pathlib import Path
import json
import posixpath
import re
import subprocess
import tempfile
import time
import zipfile

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "dist"
RELEASE = "ThreeStudio-0.1.0-x64"

def check_docs(archive):
    documents = {"README.md", "README.zh.md", "docs/README.md"}
    for locale in ("en", "zh-Hans", "zh-Hant", "ja", "fr", "ru"):
        for page in ("README.md", "automation.md", "publishing.md"):
            documents.add(f"docs/{locale}/{page}")
    assert archive.read("LICENSE") == (ROOT / "LICENSE").read_bytes()
    paths = set(archive.namelist())
    assert documents <= paths, documents - paths
    for path in documents:
        raw = archive.read(path)
        assert raw == (ROOT / path).read_bytes(), path
        for link in re.findall(r"\]\(([^)]+)\)", raw.decode("utf-8")):
            if "://" in link or link.startswith("#"):
                continue
            target = posixpath.normpath(posixpath.join(posixpath.dirname(path), link.split("#")[0]))
            assert target in paths, (path, link)
            assert (ROOT / target).is_file(), target
    print("License, six language guides and offline Markdown links OK")

def check_studio(app):
    user = ct.WinDLL("user32", use_last_error=True)
    callback = ct.WINFUNCTYPE(win.BOOL, win.HWND, win.LPARAM)
    user.EnumWindows.argtypes = [callback, win.LPARAM]
    user.GetWindowThreadProcessId.argtypes = [win.HWND, ct.POINTER(win.DWORD)]
    user.PostMessageW.argtypes = [win.HWND, win.UINT, win.WPARAM, win.LPARAM]
    user.GetWindowTextW.argtypes = [win.HWND, win.LPWSTR, ct.c_int]
    window = None

    @callback
    def locate(hwnd, _):
        nonlocal window
        pid = win.DWORD()
        user.GetWindowThreadProcessId(hwnd, ct.byref(pid))
        if pid.value == app.pid:
            title = ct.create_unicode_buffer(128)
            user.GetWindowTextW(hwnd, title, 128)
            if "TextMeter" in title.value and "ThreeStudio" in title.value:
                window = hwnd
                return False
        return True

    try:
        deadline = time.monotonic() + 15
        while not window and time.monotonic() < deadline and app.poll() is None:
            user.EnumWindows(locate, 0)
            time.sleep(.1)
        assert window, ("Missing TextMeter project window", app.poll())
        assert user.PostMessageW(window, 0x0010, 0, 0)
        assert app.wait(timeout=8) == 0
    finally:
        if app.poll() is None:
            app.kill()
            app.wait(timeout=5)

def verify():
    setup = DIST / (RELEASE + "-Setup.exe")
    with setup.open("rb") as f:
        assert f.read(2) == b"MZ"
    with tempfile.TemporaryDirectory(dir=ROOT / "build", prefix="便携测试 ") as tmp:
        target = Path(tmp)
        with zipfile.ZipFile(DIST / (RELEASE + ".zip")) as archive:
            assert archive.testzip() is None
            check_docs(archive)
            for item in archive.namelist():
                assert "out" not in Path(item).parts
                assert archive.read(item) == (DIST / item).read_bytes()
            archive.extractall(target)
        project = target / "Examples" / "TextMeter"
        start = subprocess.STARTUPINFO()
        start.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        start.wShowWindow = 0
        with subprocess.Popen([target / "ThreeStudio.exe", project / "project.three"],
                              cwd=target, startupinfo=start) as app:
            check_studio(app)
        result = subprocess.run([target / "three.exe", "test", project, "--steps",
                                 project / "steps.json", "--json"], timeout=120,
                                capture_output=True, cwd=target, encoding="utf-8")
        assert result.returncode == 0 and json.loads(result.stdout)["result"]["passed"], result
        print("Portable ZIP contents, IDE launch, Rust SDK and TextMeter assertions OK")

if __name__ == "__main__":
    verify()
