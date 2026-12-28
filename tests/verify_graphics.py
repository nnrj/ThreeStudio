"""Exercise the native paint path in a real offscreen window with no GPU dependency."""
import base64
from collections import Counter
from contextlib import contextmanager
import ctypes as ct
from ctypes import wintypes as win
import json
import os
from pathlib import Path
import shutil
import struct
import subprocess
import tempfile
import time

from verify import ROOT, cli, user, send

gdi = ct.WinDLL("gdi32", use_last_error=True)
gdi.CreateCompatibleDC.argtypes = [win.HDC]
gdi.CreateCompatibleDC.restype = win.HDC
gdi.CreateDIBSection.argtypes = [win.HDC, ct.c_void_p, win.UINT, ct.POINTER(ct.c_void_p), win.HANDLE, win.DWORD]
gdi.CreateDIBSection.restype = win.HBITMAP
gdi.SelectObject.argtypes = [win.HDC,win.HANDLE]
gdi.SelectObject.restype = win.HANDLE
gdi.DeleteObject.argtypes = [win.HANDLE]
gdi.DeleteDC.argtypes = [win.HDC]
user.GetClientRect.argtypes = [win.HWND,ct.POINTER(win.RECT)]
user.PrintWindow.argtypes = [win.HWND,win.HDC,win.UINT]


def capture(window):
    rect = win.RECT()
    assert user.GetClientRect(window, ct.byref(rect))
    w, h = rect.right, rect.bottom
    assert w > 0 and h > 0
    header = struct.pack("<IiiHHIIiiII", 40,w,-h,1,32,0,0,0,0,0,0)
    dc = gdi.CreateCompatibleDC(None)
    bits = ct.c_void_p()
    bitmap = gdi.CreateDIBSection(dc, header, 0, ct.byref(bits), None, 0)
    assert bitmap and bits.value
    old = gdi.SelectObject(dc, bitmap)
    try:
        assert user.PrintWindow(window, dc, 1)
        gdi.GdiFlush()
        return [pixel & 0xffffff for pixel in (ct.c_uint32 * (w*h)).from_address(bits.value)]
    finally:
        gdi.SelectObject(dc, old)
        gdi.DeleteObject(bitmap)
        gdi.DeleteDC(dc)


@contextmanager
def standalone(folder):
    title = "ShapeLab_" + str(os.getpid())
    cli("form", folder, "--title", title, "--json")
    product = cli("build", folder, "--json")
    isolated = folder.parent / "standalone"
    isolated.mkdir(exist_ok=True)
    executable = isolated / "ShapeLab.exe"
    shutil.copyfile(product["exe"],executable)
    with tempfile.TemporaryDirectory(dir=folder.parent) as cwd, subprocess.Popen([executable],cwd=cwd) as proc:
        handle = None
        try:
            until = time.monotonic()+12
            while time.monotonic() < until and proc.poll() is None:
                handle = user.FindWindowW("ThreeUI.Form",title)
                if handle and user.GetDlgItem(handle,106):
                    break
                time.sleep(.05)
            assert handle and user.GetDlgItem(handle,106), proc.poll()
            yield lambda index: user.GetDlgItem(handle,index+100)
        finally:
            if handle:
                user.PostMessageW(handle,0x10,0,0)
            try:
                proc.wait(timeout=4)
            except subprocess.TimeoutExpired:
                proc.kill()


def graphics(folder):
    with standalone(folder) as control:
        model, chart = control(0), control(1)
        initial = capture(model)
        assert len(set(initial)) > 3, Counter(initial).most_common(6)
        send(model,0x201,1,40 | (40 << 16))
        send(model,0x200,1,100 | (110 << 16))
        send(model,0x202,0,100 | (110 << 16))
        rotated = capture(model)
        assert initial != rotated, "two-axis rotation"
        send(model,0x20a,120 << 16,0)
        assert capture(model) != rotated, "zoom"
        send(model,0x205)
        assert capture(model) == initial, "reset"
        send(control(4),0xf5)
        assert capture(model) != initial, "overlay edges"
        send(control(4),0xf5)
        assert 0x1969b9 in capture(model), "wireframe"
        send(control(2),0xf5)
        colors = Counter(capture(chart))
        assert colors[0x345fe0] > 1500 and colors[0x139672] > 150, colors.most_common(5)
        assert colors[0x263857] > 276, "axis and text"
        send(control(3),0xf5)
        assert 0x345fe0 not in capture(chart)
    print("Win32 canvas pixels, orbit, zoom, reset and three rendering modes OK",flush=True)


def fixtures():
    # Draw green in front of red. The second primitive is further from the
    # camera, so a renderer which simply overwrites pixels will fail this test.
    data = b"".join(struct.pack("<4f",x,y,z,0) for z in (.15,-.15)
                    for x,y in [(-1,-1),(1,-1),(0,1)]) + struct.pack("<3H",0,1,2)
    doc = dict(asset={"version":"2.0"},scene=0,scenes=[dict(nodes=[0])],
        nodes=[dict(translation=[1,2,0],children=[1]),dict(mesh=0,scale=[1,1,1],rotation=[0,0,0,1])],
        meshes=[dict(primitives=[dict(attributes=dict(POSITION=i),indices=2,material=i) for i in range(2)])],
        materials=[dict(pbrMetallicRoughness=dict(baseColorFactor=rgb)) for rgb in [[0,1,0,1],[1,0,0,1]]],
        buffers=[dict(byteLength=len(data))],
        bufferViews=[dict(buffer=0,byteLength=96,byteStride=16),dict(buffer=0,byteOffset=96,byteLength=6)],
        accessors=[dict(bufferView=0,componentType=5126,type="VEC3",count=3,byteOffset=i*48) for i in range(2)] +
                  [dict(bufferView=1,componentType=5123,type="SCALAR",count=3)])
    def chunk(content,kind,pad):
        content += pad * (-len(content) % 4)
        return struct.pack("<I4s",len(content),kind) + content
    payload = chunk(json.dumps(doc).encode(),b"JSON",b" ") + chunk(data,b"BIN\0",b"\0")
    glb = struct.pack("<4sII",b"glTF",2,12+len(payload))+payload
    return doc,data,glb


def import_models(root,folder):
    doc,data,glb = fixtures()
    models = root / "models"
    models.mkdir()
    glb_file = models / "模型.glb"
    glb_file.write_bytes(glb)
    def load(path,fail=False):
        return cli("import-model",folder,"--id","model","--path",path,"--json",fail=fail)
    loaded = load(glb_file)
    assert (folder / "模型.glb").read_bytes() == glb
    assert loaded["project"]["controls"][0]["text"] == "模型.glb"
    with standalone(folder) as control:
        pixels = capture(control(0))
        green = sum(1 for c in pixels if c & 0xff00ff == 0 and c & 0xff00)
        red = sum(1 for c in pixels if c & 0xffff == 0 and c & 0xff0000)
        assert green > red > 0, (green,red,Counter(pixels).most_common(5))
    gltf = models / "scene.gltf"
    doc["buffers"][0]["uri"] = "scene.bin"
    (models / "scene.bin").write_bytes(data)
    gltf.write_text(json.dumps(doc),encoding="utf-8")
    (folder / gltf.name).write_text("unrelated file",encoding="utf-8")
    scene = load(gltf)
    relative = scene["project"]["controls"][0]["text"]
    assert relative == "scene-2.gltf"
    embedded = json.loads((folder / relative).read_text(encoding="utf-8"))
    assert base64.b64decode(embedded["buffers"][0]["uri"].split(",")[1]) == data
    assert (folder / gltf.name).read_text(encoding="utf-8") == "unrelated file"
    dest = root / "copy"
    copy = cli("save-copy",folder,"--destination",dest,"--json")
    assert (dest / relative).is_file() and copy["code"] == scene["code"]
    assert cli("test",dest,"--steps",folder/"steps.json","--json")["passed"]
    # All failed imports leave both the project and the previous model alone.
    for uri in ("../escape.bin","https://example.invalid/model.bin","C:\\model.bin"):
        doc["buffers"][0]["uri"] = uri
        gltf.write_text(json.dumps(doc),encoding="utf-8")
        load(gltf,True)
    doc["buffers"][0]["uri"] = "scene.bin"
    doc["accessors"][1]["byteOffset"] = 100000
    gltf.write_text(json.dumps(doc),encoding="utf-8")
    load(gltf,True)
    glb_file.write_bytes(glb[:-1])
    load(glb_file,True)
    assert cli("inspect",folder,"--json")["revision"] == scene["revision"]
    print("GLB depth and base colours, indexed glTF, embedded buffers, copy and bad inputs OK",flush=True)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(dir=ROOT / "build",prefix="graphics ") as tmp:
        root = Path(tmp)
        folder = root / "ShapeLab"
        shutil.copytree(ROOT/"Examples"/"ShapeLab",folder,ignore=shutil.ignore_patterns("out"))
        graphics(folder)
        import_models(root,folder)
