"""Unpack our distribution and exercise its IDE, CLI and native SDK as a new user."""
import ctypes as ct
import hashlib
from ctypes import wintypes as win
from pathlib import Path
import json
import os
import posixpath
import re
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ET
import zipfile
from verify_setup import check_destination

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "dist"
VERSION = ET.parse(ROOT / "Directory.Build.props").findtext("./PropertyGroup/Version")
RELEASE = f"ThreeStudio-{VERSION}-x64"

def check_docs(archive):
    documents = {"README.md", "README.zh.md", "docs/README.md", "docs/ROADMAP.md"}
    documents.update(("docs/en/classic-basic.md", "docs/zh-Hans/classic-basic.md"))
    documents.update(("docs/en/api.md","docs/zh-Hans/api.md"))
    assert archive.read("sdk/three_client.py") == (ROOT/"Sdk"/"three_client.py").read_bytes()
    example = layout_example = None
    for locale in ("en", "zh-Hans", "zh-Hant", "ja", "fr", "ru"):
        for page in ("README.md", "automation.md", "publishing.md", "forms.md", "layout.md"):
            documents.add(f"docs/{locale}/{page}")
        guide = archive.read(f"docs/{locale}/forms.md").decode("utf-8")
        steps = json.loads(guide.split("```json", 1)[1].split("```", 1)[0])
        if example is None:
            example = steps
        assert steps == example, locale
        guide = archive.read(f"docs/{locale}/layout.md").decode("utf-8")
        script = guide.split("```powershell", 1)[1].split("```", 1)[0].strip()
        tabs = guide.split("```powershell", 2)[2].split("```", 1)[0].strip()
        edits = json.loads(guide.split("```json", 1)[1].split("```", 1)[0])
        if layout_example is None:
            layout_example = script, edits, tabs
        assert (script, edits, tabs) == layout_example, locale
    assert archive.read("LICENSE") == (ROOT / "LICENSE").read_bytes()
    for name in ("THIRD-PARTY-NOTICES.txt", "ICSharpCode.AvalonEdit.dll"):
        assert archive.read(name) == (DIST / name).read_bytes()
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
    return example, layout_example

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
    checksums = (DIST / (RELEASE+"-SHA256.txt")).read_text(encoding="ascii").splitlines()
    assert checksums == [hashlib.sha256(path.read_bytes()).hexdigest()+"  "+path.name
                         for path in (DIST / (RELEASE+".zip"),setup)]
    print("Portable ZIP and setup file checksums OK")
    with setup.open("rb") as f:
        assert f.read(2) == b"MZ"
    check_destination(setup,ROOT/"build")
    with tempfile.TemporaryDirectory(dir=ROOT / "build", prefix="便携测试 ") as tmp:
        target = Path(tmp)
        with zipfile.ZipFile(DIST / (RELEASE + ".zip")) as archive:
            assert archive.testzip() is None
            manifest = (ROOT/"build"/"ThreeStudio.files.iss").read_text(encoding="utf-8-sig")
            files = [s.split('"')[1].replace("\\","/").removeprefix("../dist/") for s in manifest.splitlines()]
            assert files == archive.namelist() and len(files) == len(set(files))
            print("Installer and archive use the same",len(files),"files")
            steps, (script, edits, tabs) = check_docs(archive)
            for item in archive.namelist():
                assert "out" not in Path(item).parts
                assert archive.read(item) == (DIST / item).read_bytes()
            archive.extractall(target)
        project = target / "Examples" / "TextMeter"
        start = subprocess.STARTUPINFO()
        start.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        start.wShowWindow = 0
        with subprocess.Popen([target / "ThreeStudio.exe", project / "project.three"],
                              cwd=target, startupinfo=start, env=dict(os.environ,THREESTUDIO_UI_TEST="1")) as app:
            check_studio(app)

        def run_cli(*args):
            result = subprocess.run([target / "three.exe", *args, "--json"], timeout=120,
                                    capture_output=True, cwd=target, encoding="utf-8")
            assert result.returncode == 0, result
            return json.loads(result.stdout)["result"]

        registry = run_cli("discover")
        assert registry["version"] == VERSION
        assert len(registry["languages"]) == 9 and len(registry["examples"]) == 5
        sample = target / "Working copy"
        run_cli("example",sample,"--name","ShapeLab")
        assert (sample/"crystal.obj").is_file() and (sample/"steps.json").is_file()
        assert run_cli("test",sample,"--steps",sample/"steps.json")["passed"]
        # Replay only the documented CLI arguments, without executing shell code.
        def run_example(script, folder):
            for line in script.splitlines()[1:-1]:
                cli, command, placeholder, *args = line.split()
                assert cli == r".\three.exe" and placeholder == "$p" and command in ("new", "add", "arrange", "anchor")
                run_cli(command, folder, *(arg.strip('"') for arg in args))
        layout = target / "LayoutDemo"
        run_example(script, layout)
        buttons = run_cli("inspect", layout)["project"]["controls"]
        assert [(b["x"],b["y"],b["anchorY"]) for b in buttons] == [(x,316,"bottom") for x in (24,236,448)]
        request = dict(op="project.check",project=str(layout),args=dict(commands=edits))
        (layout / "check.json").write_text(json.dumps(request), encoding="utf-8")
        preview = run_cli("json",layout / "check.json")["candidate"]["controls"]
        assert all(b["y"] == 308 for b in preview)
        assert [b.get("anchorX") for b in preview] == [None,"center","right"]
        assert run_cli("inspect", layout)["project"]["controls"] == buttons
        print("Layout tutorial CLI and JSON example OK")
        demo = target / "TabsDemo"
        run_example(tabs, demo)
        items = run_cli("inspect", demo)["project"]["controls"]
        assert len(items) == 6 and items[2]["parent"] == "tabs" and items[2]["page"] == 1
        assert items[3]["text"] == "File>Open|File>-|File>Save"
        print("Tab and command bar tutorial OK")

        hello = target / "HelloForms"
        client = """
from sdk.three_client import Studio
with Studio() as api:
    created = api.call('project.create','ApiExample',name='ApiExample',language='rust',sample=True)
    changes = [dict(op='code.replace',args=dict(oldText='Hello, ',newText='Hi, '))]
    assert api.call('project.check','ApiExample',commands=changes,revision=created['revision'])['valid']
    saved = api.call('project.apply','ApiExample',commands=changes,revision=created['revision'])
    steps = [dict(op='click',id='go'),dict(op='expect',id='output',properties=dict(text='Hi, World'))]
    assert api.call('app.test','ApiExample',steps=steps)['passed']
    assert api.call('package.zip','ApiExample')['zip']
    assert api.call('project.restore','ApiExample',snapshot=created,revision=saved['revision'])['revision'] == created['revision']
"""
        subprocess.run([sys.executable,"-B","-c",client],cwd=target,timeout=120,check=True,
                       env=dict(os.environ,THREESTUDIO_UI_TEST="1"))
        print("Packaged Python client, native test, ZIP and restore OK")
        run_cli("new", hello, "--name", "HelloForms", "--lang", "rust", "--template", "forms")
        (hello / "steps.json").write_text(json.dumps(steps), encoding="utf-8")
        for folder in (project, target / "Examples" / "LineTidy", target / "Examples" / "ListMaker",
                       target / "Examples" / "CaseTools", target / "Examples" / "ShapeLab", hello):
            assert run_cli("test", folder, "--steps", folder / "steps.json")["passed"], folder
        run_cli("add-module", hello, "--source", "ResultForm.rs", "--form", "ResultForm")
        run_cli("bind", hello, "--id", "back")
        inspected = run_cli("inspect", hello)
        assert "fn on_back" in inspected["moduleCode"]["ResultForm.rs"]
        assert "fn on_back" not in inspected["code"]
        artifact = run_cli("package", hello)
        check_destination(Path(artifact["installer"]),ROOT/"build")
        with zipfile.ZipFile(artifact["zip"]) as package:
            assert set(package.namelist()) == {"HelloForms.exe", "ThreeUI-LICENSE.txt"}
            assert package.read("HelloForms.exe") == Path(artifact["exe"]).read_bytes()
        print("Portable ZIP, IDE launch, Rust SDK, TextMeter, LineTidy, ListMaker, CaseTools, ShapeLab, forms and module tutorial OK")

if __name__ == "__main__":
    verify()
