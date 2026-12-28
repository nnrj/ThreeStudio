"""Check hierarchy edits, real native controls, and application events."""
import ctypes as ct
from ctypes import wintypes as win
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time

from verify import CLI, ROOT, cli, user, send
from verify_layout import rect

user.GetMenu.argtypes = (win.HWND,)
user.GetMenu.restype = win.HMENU
user.GetSubMenu.argtypes = (win.HMENU, ct.c_int)
user.GetSubMenu.restype = win.HMENU
user.GetMenuItemID.argtypes = (win.HMENU, ct.c_int)
user.GetClassNameW.argtypes = (win.HWND, win.LPWSTR, ct.c_int)
user.GetDpiForWindow.argtypes = (win.HWND,)
user.GetWindowLongW.argtypes = (win.HWND, ct.c_int)
user.GetForegroundWindow.restype = win.HWND


def control(parent, index, expected):
    child = user.GetDlgItem(parent, 100 + index)
    name = ct.create_unicode_buffer(128)
    assert child and user.GetClassNameW(child, name, 128), index
    assert name.value.lower() == expected.lower(), (name.value, expected)
    return child


def window_test(command, title, preview):
    with subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.PIPE) as app:
        window = None
        try:
            deadline = time.monotonic() + 20
            while time.monotonic() < deadline and app.poll() is None:
                window = user.FindWindowW("ThreeUI.Form", title)
                if window and user.IsWindowVisible(window) and user.GetDlgItem(window, 103):
                    break
                time.sleep(.05)
            send(window, 0)
            assert user.GetWindowLongW(window,-20) & 0x08000000  # WS_EX_NOACTIVATE
            assert rect(window)[0] < -10000 and window != user.GetForegroundWindow()
            tools = control(window, 1, "ToolbarWindow32")
            status = control(window, 2, "msctls_statusbar32")
            tabs = control(window, 3, "SysTabControl32")
            group = control(tabs, 4, "Button")
            entry = control(group, 5, "Edit")
            run = control(tabs, 7, "Button")
            panel = control(tabs, 8, "ThreeUI.Panel")
            output = control(panel, 9, "Edit")
            menu = user.GetMenu(window)
            view = user.GetSubMenu(menu, 1)
            assert menu and view and user.IsWindowVisible(entry) and not user.IsWindowVisible(output)
            assert rect(tools)[2] == rect(status)[2] == rect(window, True)[2]
            assert rect(tools)[1]+rect(tools)[3] <= rect(tabs)[1]
            assert rect(tabs)[1]+rect(tabs)[3] <= rect(status)[1]
            before = list(map(rect, (entry, run, status)))
            _, _, width, height = rect(window)
            assert user.SetWindowPos(window, None, 0, 0, width+80, height+48, 0x16)
            send(window, 0)
            for w, old, expected in zip((entry, run, status), before, [(0,0,80,48),(80,48,0,0),(0,48,80,0)]):
                delta = tuple(a-b for a,b in zip(rect(w), old))
                assert delta == expected, (delta, expected)
            # Navigate using the tab control's native keyboard procedure.
            send(tabs, 0x100, 0x27)  # VK_RIGHT
            assert user.IsWindowVisible(output) and not user.IsWindowVisible(entry)
            send(tabs, 0x100, 0x25)  # VK_LEFT
            assert user.IsWindowVisible(entry)
            if not preview:
                send(window, 0x111, user.GetMenuItemID(view, 1))
                assert user.IsWindowVisible(output)
                send(window, 0x111, user.GetMenuItemID(view, 0))
                assert user.IsWindowVisible(entry)
                # Direct mouse messages stay inside this test's native toolbar.
                pos = round(16 * user.GetDpiForWindow(window) / 96)
                send(tools, 0x201, 1, (pos << 16) | pos)
                send(tools, 0x202, 0, (pos << 16) | pos)
                send(window, 0)
                result = ct.create_unicode_buffer(512)
                send(output, 0xD, 512, ct.addressof(result))  # WM_GETTEXT on an edit control in another process
                assert user.IsWindowVisible(output) and result.value.startswith("1. "), (user.IsWindowVisible(output), result.value)
                assert window != user.GetForegroundWindow()
        finally:
            if window:
                user.PostMessageW(window, 0x10, 0, 0)
            try:
                out, err = app.communicate(timeout=10)
            except subprocess.TimeoutExpired:
                app.kill()
                raise
            assert app.returncode == 0, (out, err)


def check(folder):
    title = "Containers" + str(os.getpid())
    example = ROOT / "Examples" / "ListMaker"
    shutil.copyfile(example / "main.rs", folder / "main.rs")
    doc = json.loads((example / "project.three").read_text(encoding="utf-8"))
    doc["title"] = title
    (folder / "project.three").write_text(json.dumps(doc), encoding="utf-8")
    tested = cli("test", folder, "--steps", example / "steps.json", "--json")
    assert tested["passed"] and tested["state"]["message"].startswith("ListMaker")
    window_test([CLI, "preview", folder, "--json"], title, True)
    window_test([tested["output"]["exe"]], title, False)
    print("Nested Win32 controls, resizing, page switching, menu, toolbar and status OK", flush=True)

    def request(op, commands, fail=False):
        return cli("json", request=dict(op=op, project=str(folder), args=dict(commands=commands)), fail=fail)
    def edit(op, **args):
        return dict(op=op, args=args)

    original = cli("inspect",folder,"--json")
    for invalid in [
        edit("component.set",id="tabs",properties=dict(parent="lines")),
        edit("component.set",id="input",properties=dict(parent="generate")),
        edit("component.set",id="tabs",properties=dict(text="One")),
        edit("component.set",id="menu",properties=dict(text="Empty")),
        edit("component.set",id="lines",properties=dict(page=2)),
        edit("component.add",kind="ToolBar"),
        edit("component.add",kind="Button",parent="lines",x=570),
        edit("layout.move",ids=["tabs"],parent="lines"),
        edit("layout.arrange",ids=["generate","replace"],action="left"),
        edit("layout.move",ids=["status"],dx=2)]:
        request("project.apply",[edit("form.set",title="rollback"),invalid],fail=True)
    assert cli("inspect",folder,"--json") == original
    p = request("project.check",[edit("form.set",width=760,height=398),
              edit("component.set",id="lines",properties=dict(id="newGroup"))])["candidate"]
    fields = {w["id"]:w for w in p["controls"]}
    assert fields["input"]["parent"] == "newGroup" and fields["input"]["width"] == 664
    assert fields["generate"]["y"] == 286
    cli("add-form",folder,"--id","Other","--width",660,"--height",370,"--json")
    other = cli("copy",folder,"--ids","tabs","--form","Other","--json")["project"]["forms"][0]
    copied = {w["id"]:w for w in other["controls"]}
    assert len(copied) == 8 and copied["inputCopy"]["parent"] == "linesCopy"
    assert copied["resultBoxCopy"]["page"] == 1 and copied["outputCopy"]["parent"] == "resultBoxCopy"
    cli("remove",folder,"--id","tabsCopy","--json")
    cli("add",folder,"--kind","Button","--id","newButton","--parent","tabs","--page",1,"--json")
    moved = cli("move",folder,"--ids","newButton","--parent","lines","--x",2,"--y",2,"--json")["project"]
    assert not moved["forms"][0]["controls"]
    assert moved["controls"][-1]["parent"] == "lines" and not moved["controls"][-1].get("page")
    print("Tree validation, rollback, nested anchors, reparenting, rename, copy and cascade delete OK",flush=True)


if __name__ == "__main__":
    user.SetProcessDpiAwarenessContext(ct.c_void_p(-4))
    with tempfile.TemporaryDirectory(dir=ROOT / "build",prefix="容器 ") as tmp:
        check(Path(tmp))
