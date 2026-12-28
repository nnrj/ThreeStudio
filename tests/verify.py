"""Windows integration checks. Run with Python 3 x64 after build.ps1."""
from pathlib import Path
import ctypes as ct
from ctypes import wintypes as win
import json
import os
import shutil
import subprocess
import sys
import tempfile
import time
import zipfile

ROOT = Path(__file__).resolve().parents[1]
# Keep native test windows offscreen and prevent them from taking keyboard focus.
os.environ["THREESTUDIO_UI_TEST"] = "1"
CLI = ROOT / "dist" / "three.exe"
LANGUAGES = ("cpp", "rust", "asm", "python", "java", "c", "vbnet", "vb6", "csharp")
user = ct.WinDLL("user32", use_last_error=True)
user.FindWindowW.argtypes = [win.LPCWSTR, win.LPCWSTR]
user.FindWindowW.restype = win.HWND
user.GetDlgItem.argtypes = [win.HWND, ct.c_int]
user.GetDlgItem.restype = win.HWND
user.SendMessageTimeoutW.argtypes = [win.HWND, win.UINT, win.WPARAM, win.LPARAM, win.UINT, win.UINT, ct.c_void_p]
user.PostMessageW.argtypes = [win.HWND, win.UINT, win.WPARAM, win.LPARAM]

def cli(*args, request=None, fail=False):
    command = [str(CLI), *(str(a) for a in args)]
    data = json.dumps(request) if request is not None else None
    proc = subprocess.run(command, text=True, encoding="utf-8", input=data, capture_output=True, timeout=120)
    value = json.loads(proc.stdout)
    assert value["ok"] != fail and (proc.returncode != 0) == fail, (proc.stderr, value)
    return value.get("result")

def send(hwnd, msg, wp=0, lp=0):
    assert hwnd and user.SendMessageTimeoutW(hwnd, msg, wp, lp, 2, 4000, None), (hwnd, msg, ct.get_last_error())

def check_window(exe, name, language, mode=None):
    start = subprocess.STARTUPINFO()
    start.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    start.wShowWindow = 0
    command = [str(CLI), mode, str(exe), "--json"] if mode else [str(exe)]
    with subprocess.Popen(command, cwd=exe.parent, startupinfo=start, stdout=subprocess.PIPE,
                          stderr=subprocess.PIPE, text=True, encoding="utf-8") as app:
        hwnd = 0
        try:
            until = time.monotonic() + (60 if mode else 15)
            while time.monotonic() < until and app.poll() is None:
                hwnd = user.FindWindowW("ThreeUI.Form", name)
                if hwnd and user.GetDlgItem(hwnd, 105):
                    break
                time.sleep(.05)
            assert hwnd, (name, app.poll())
            field, button, output = [user.GetDlgItem(hwnd, i) for i in (103, 104, 105)]
            previous = ct.create_unicode_buffer(128)
            send(output, 0x000D, 128, ct.addressof(previous))
            text = ct.create_unicode_buffer("世界 🌐")
            send(field, 0x000C, 0, ct.addressof(text))
            send(button, 0x00F5)
            buf = ct.create_unicode_buffer(128)
            send(output, 0x000D, 128, ct.addressof(buf))
            expected = text.value if language == "asm" else "Hello, " + text.value
            assert buf.value == (previous.value if mode == "preview" else expected), (language, buf.value)
            user.PostMessageW(hwnd, 0x0010, 0, 0)
            stdout, stderr = app.communicate(timeout=8)
            assert app.returncode == 0, (stdout, stderr)
            if mode:
                assert json.loads(stdout)["result"]["exitCode"] == 0
            if mode == "debug":
                states = [json.loads(line) for line in stderr.splitlines() if line.startswith('{"phase"')]
                assert [(s["phase"], s["id"], s["controls"]["output"]["text"]) for s in states] == [
                    ("before", "go", previous.value), ("after", "go", expected)
                ], stderr
        finally:
            if app.poll() is None:
                if hwnd:
                    user.PostMessageW(hwnd, 0x0010, 0, 0)
                try:
                    app.wait(timeout=2)
                except subprocess.TimeoutExpired:
                    app.kill()

def verify_components(folder):
    kinds = cli("discover", "--json")["components"]
    cli("new", folder, "--lang", "python", "--name", "Widgets", "--json")
    (folder / "triangle.obj").write_text("v 0 0 0\nv 0 1 0\nv 1 0 0\nf 1 2 3\n", encoding="utf-8")
    changes = [{"op": "form.set", "args": {"width": 1024, "height": 940}}]
    for i, kind in enumerate(kinds):
        widget = {"id": kind.lower(), "kind": kind, "x": 12+(i%4)*252, "y": 10+(i//4)*185}
        if kind == "Model3D":
            widget["text"] = "triangle.obj"
        if kind == "Button":
            widget["handler"] = "on_button"
        changes.append({"op": "component.add", "args": widget})
    changes.append({"op": "code.set", "args": {"code": """
def on_button():
    clear("canvas")
    rect("canvas", 10, 10, 100, 30, 0x1441ca)
    ellipse("canvas", 10, 50, 64, 30, 0x139672)
    draw_text("canvas", 80, 61, "图表", 0x192333)
    line("canvas", 10, 10, 90, 90, 0x808080)
    set_text("label", text("listbox") + "/" + text("combobox"))
    set_value("progressbar", value("slider"))
    enable("button", False)
"""}})
    cli("json", request={"op": "project.apply", "project": str(folder), "args": {"commands": changes}})
    steps = [
        {"op": "click", "id": "checkbox"},
        {"op": "expect", "id": "checkbox", "properties": {"value": 1}},
        {"op": "setValue", "id": "listbox", "value": 1},
        {"op": "setValue", "id": "combobox", "value": 2},
        {"op": "setValue", "id": "slider", "value": 62},
        {"op": "click", "id": "button"},
        {"op": "expect", "id": "button", "properties": {"enabled": False}},
        {"op": "expect", "id": "label", "properties": {"text": "Two/Three"}},
        {"op": "expect", "id": "progressbar", "properties": {"value": 62}},
    ]
    result = cli("json", request={"op": "app.test", "project": str(folder), "args": {"steps": steps}})
    assert len(result["state"]["controls"]) == len(kinds) == 20
    print("All 20 controls, OBJ import and widget events OK", flush=True)

def verify():
    (ROOT / "build").mkdir(exist_ok=True)
    license_bytes = (ROOT / "LICENSE").read_bytes()
    assert license_bytes.startswith(b"MIT License")
    with tempfile.TemporaryDirectory(dir=ROOT / "build", prefix="测试 project ") as tmp:
        for language in LANGUAGES:
            folder = Path(tmp) / language
            name = f"Test{os.getpid()}_{language}"
            created = cli("new", folder, "--lang", language, "--name", name, "--sample", "--json")
            assert created["project"]["language"] == language
            product = cli("package" if language == "cpp" else "build", folder, "--json")
            exe = Path(product["exe"])
            runtime = exe if language in ("cpp", "c", "rust", "asm") else exe.parent / "ThreeUI.dll"
            if runtime == exe:
                files = {exe.name}
                if language == "cpp":
                    files.add("ThreeUI-LICENSE.txt")
                assert {f.name for f in exe.parent.iterdir()} == files, language
                assert b"Microsoft.Windows.Common-Controls" in exe.read_bytes(), (language, "Missing manifest")
            assert license_bytes in runtime.read_bytes(), (language, "Missing ThreeUI notice")
            check_window(exe, name, language)
            if language == "cpp":
                assert Path(product["installer"]).exists()
                with zipfile.ZipFile(product["zip"]) as z:
                    assert z.read(exe.name) == exe.read_bytes()
                    assert z.read("ThreeUI-LICENSE.txt") == license_bytes
                check_window(folder, name, language, "preview")
                check_window(folder, name, language, "debug")
                print("Native preview and before/after event trace OK", flush=True)
            if language in ("rust", "python"):
                steps = [
                    {"op": "setText", "id": "name", "text": "你好 🌐"},
                    {"op": "click", "id": "go"},
                    {"op": "expect", "id": "output", "properties": {"text": "Hello, 你好 🌐"}}
                ]
                test = {"op": "app.test", "project": str(folder), "args": {"steps": steps}}
                result = cli("json", request=test)
                assert result["passed"] and result["state"]["controls"]["name"]["text"] == "你好 🌐"
                if language == "python":
                    steps[2]["properties"]["text"] = "wrong"
                    cli("json", request=test, fail=True)
                print(language, "app.test OK", flush=True)
            print(language, "OK", exe.stat().st_size, flush=True)

        meter = Path(tmp) / "TextMeter"
        shutil.copytree(ROOT / "dist" / "Examples" / "TextMeter", meter, ignore=shutil.ignore_patterns("out"))
        result = cli("test", meter, "--steps", meter / "steps.json", "--json")
        assert result["passed"]
        print("Rust TextMeter: multiline input, statistics and clear OK", flush=True)
        verify_components(Path(tmp) / "Widgets")

        base = {"project": str(folder), "baseRevision": created["revision"]}
        add = {"op": "component.add", "args": {"kind": "Button", "id": "ok", "text": "保存"}}
        bind = {"op": "event.bind", "args": {"id": "ok"}}
        def batch(op, *edits):
            return dict(base, op=op, args={"commands": edits})
        cli("json", request=batch("project.apply", add, add), fail=True)
        cli("json", request=batch("project.check", add, bind))
        assert cli("inspect", folder, "--json")["revision"] == created["revision"]
        updated = cli("json", request=batch("project.apply", add, bind))
        assert "on_ok" in updated["code"] and updated["revision"] != created["revision"]
        cli("json", request=batch("project.apply", bind), fail=True)
        print("Batch validation, rollback, preflight and revision checks passed.")

if __name__ == "__main__":
    verify()
