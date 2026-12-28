"""Check designer operations via the public interface and measure actual Win32 rectangles."""
import ctypes as ct
from ctypes import wintypes as win
import os
from pathlib import Path
import subprocess
import tempfile
import time

from verify import CLI, ROOT, cli, user, send

user.GetWindowRect.argtypes = [win.HWND, ct.POINTER(win.RECT)]
user.GetClientRect.argtypes = [win.HWND, ct.POINTER(win.RECT)]
user.SetWindowPos.argtypes = [win.HWND, win.HWND, ct.c_int, ct.c_int, ct.c_int, ct.c_int, win.UINT]
user.IsWindowVisible.argtypes = [win.HWND]


def rect(hwnd, client=False):
    r = win.RECT()
    assert hwnd and (user.GetClientRect if client else user.GetWindowRect)(hwnd, ct.byref(r))
    return r.left, r.top, r.right-r.left, r.bottom-r.top


def check_window(command, title):
    with subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.PIPE) as app:
        window = None
        try:
            end = time.monotonic() + 20
            while time.monotonic() < end and app.poll() is None:
                window = user.FindWindowW("ThreeUI.Form",title)
                if window and user.IsWindowVisible(window) and user.GetDlgItem(window,104):
                    break
                time.sleep(.04)
            send(window,0)  # Wait for the app to finish its startup messages.
            original = rect(window)
            client = rect(window,True)
            children = [user.GetDlgItem(window,100+i) for i in range(5)]
            initial = [rect(child) for child in children]
            for dw, dh in [(123,75), (-41,-31), (44,60), (0,0)]:
                assert user.SetWindowPos(window,None,0,0,original[2]+dw,original[3]+dh,0x16)
                send(window,0)
                actual = rect(window,True)
                dx, dy = actual[2]-client[2], actual[3]-client[3]
                assert (dx,dy) == (dw,dh), (dx,dy,dw,dh)
                height_change = max(2,initial[3][3]+dy)-initial[3][3]
                expected = [(0,0,0,0), (dx,dy,0,0), (int(dx/2),int(dy/2),0,0),
                            (0,0,dx,height_change), (0,0,dx,0)]
                for child, before, delta in zip(children,initial,expected):
                    now = rect(child)
                    assert tuple(a-b for a,b in zip(now,before)) == delta, (now,before,delta)
        finally:
            if window:
                user.PostMessageW(window,0x10,0,0)
            out, err = app.communicate(timeout=10)
            assert app.returncode == 0, (out,err)


def edit(op, **args):
    return dict(op=op, args=args)


def verify(folder):
    title = "Layout" + str(os.getpid())
    cli("new", folder, "--name", title, "--lang", "cpp", "--json")

    def batch(*commands, check=False, fail=False):
        op = "project.check" if check else "project.apply"
        return cli("json", request=dict(project=str(folder), op=op, args=dict(commands=commands)), fail=fail)

    def button(id, x, y, width, **kw):
        return edit("component.add", kind="Button", id=id, x=x, y=y, width=width, height=30, **kw)

    ids = ["one","two","three"]
    saved = batch(button("one",32,24,60,targetForm="More"), button("two",168,96,100),
                  button("three",355,202,81), button("four",40,275,464,anchorX="stretch",anchorY="stretch"),
                  button("old",40,320,464,stretchX=True), edit("form.add",id="More",width=520),
                  edit("component.add", form="More", kind="Button", id="back", targetForm="@hide"))
    assert "anchorX" not in saved["project"]["controls"][-1]
    for x, y in (("right","bottom"), ("center","center")):
        name = "two" if x == "right" else "three"
        cli("anchor", folder, "--ids", name, "--anchorX", x, "--anchorY", y, "--json")

    preview = batch(edit("form.set",width=703,height=455),check=True)["candidate"]["controls"]
    assert [(c["x"],c["y"],c["width"],c["height"]) for c in preview] == [
        (32,24,60,30),(291,171,100,30),(416,239,81,30),(40,275,587,105),(40,320,587,30)]
    check_window([CLI,"preview",folder,"--json"], title)
    exe = cli("build",folder,"--json")["exe"]
    check_window([exe],title)
    print("F4 preview and built app: grow, shrink and restore with all anchors and legacy stretch OK",flush=True)

    layout = cli("arrange",folder,"--ids","three,one,two","--action","spaceX","--json")["project"]["controls"]
    a,b,c = layout[:3]
    assert (a["x"],c["x"]) == (32,355)
    assert abs(b["x"]-a["x"]-a["width"]-(c["x"]-b["x"]-b["width"])) == 1
    commands = [edit("layout.arrange",ids=ids,action=key) for key in ("spaceY","width","right")]
    check = batch(*commands,check=True)["candidate"]["controls"][:3]
    assert [w["y"] for w in check] == [24,113,202]
    assert all((w["x"],w["width"]) == (32,60) for w in check)
    aligned = cli("arrange",folder,"--ids","two,one,three","--action","top","--json")["project"]["controls"]
    assert all(w["y"] == 96 for w in aligned[:3])
    moved = cli("move",folder,"--ids","one,two,three","--dx",-500,"--dy",8,"--json")["project"]["controls"]
    assert [w["x"] for w in moved[:3]] == [w["x"]-32 for w in aligned[:3]]
    assert all(w["y"] == 104 for w in moved[:3])
    copied = cli("copy",folder,"--ids","one,two","--form","More","--x",20,"--y",70,"--json")
    first,second = copied["project"]["forms"][0]["controls"][1:]
    assert first["id"] == "oneCopy" and "targetForm" not in first and first["x"] == 20
    assert second["anchorX"] == "right" and second["x"]-first["x"] == moved[1]["x"]
    more = batch(edit("layout.copy",ids=["back"],form="MainForm"), edit("layout.copy",ids=["one","two"]))
    assert "targetForm" not in more["project"]["controls"][-3]
    assert more["project"]["controls"][-2]["id"] == "oneCopy2"
    cli("remove",folder,"--ids","oneCopy2,twoCopy2","--json")
    transfer = cli("move",folder,"--ids","oneCopy,twoCopy","--form","MainForm","--x",8,"--y",160,"--json")["project"]
    assert [w["id"] for w in transfer["forms"][0]["controls"]] == ["back"]
    first,second = transfer["controls"][-2:]
    assert (first["id"],first["x"],second["id"],second["y"]) == ("oneCopy",8,"twoCopy",160)
    assert second["anchorY"] == "bottom" and second["x"]-first["x"] == moved[1]["x"]
    before = cli("inspect",folder,"--json")
    for bad in [edit("layout.arrange",ids=ids[:2],action="spaceX"), edit("layout.arrange",ids=ids,action="spaceY"),
                edit("layout.move",ids=["one","one"],dx=4), edit("layout.remove",ids=["one","back"]),
                edit("layout.move",ids=["one","two"],form="More",x=499,y=10),
                edit("layout.move",ids=["back"],form="MainForm",dx=40),
                edit("layout.remove",ids=["one"],id="two"),edit("layout.copy",ids=ids,x=10),
                edit("layout.anchor",ids=ids,anchorX="bottom"),edit("layout.copy",ids=ids,x=400,y=20)]:
        batch(edit("form.set",title="rollback"),bad,fail=True)
    assert cli("inspect",folder,"--json") == before
    print("Group geometry, distribution, copies, target links, duplicate ID checks and rollback OK",flush=True)


if __name__ == "__main__":
    user.SetProcessDpiAwarenessContext(ct.c_void_p(-4))
    with tempfile.TemporaryDirectory(dir=ROOT / "build", prefix="布局 ") as tmp:
        verify(Path(tmp))
