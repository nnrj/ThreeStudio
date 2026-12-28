"""Check local API, one-process debug control, and review-only AI with a loopback fake."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import threading
import time

from verify import CLI, ROOT, cli, user

sys.path.insert(0,str(ROOT / "Sdk"))
from three_client import Studio, StudioError


class Model(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_POST(self):
        if self.headers.get("Transfer-Encoding") == "chunked":
            chunks = []
            while True:
                size = int(self.rfile.readline().split(b";")[0],16)
                if not size:
                    self.rfile.readline()
                    break
                chunks.append(self.rfile.read(size))
                self.rfile.readline()
            raw = b"".join(chunks)
        else:
            raw = self.rfile.read(int(self.headers["Content-Length"]))
        body = json.loads(raw)
        assert self.headers.get("Authorization") == "Bearer local-fixture"
        assert body["model"] == "sample"
        assert "on_go" in body["messages"][0]["content"]
        command = body["messages"][1]["content"]
        if command == "fail":
            edits = [{"op":"settings.set","args":{"locale":"fr"}}]
        else:
            assert command == "新标题"
            edits = [{"op":"form.set","args":{"title":"Reviewed 🌐"}},
                     {"op":"code.replace","args":{"oldText":"Hello, ","newText":"Hi, "}}]
        content = json.dumps(edits,ensure_ascii=False)
        result = json.dumps(dict(choices=[dict(message=dict(content=content))])).encode()
        self.send_response(200)
        self.send_header("Content-Type","application/json")
        self.send_header("Content-Length",str(len(result)))
        self.end_headers()
        self.wfile.write(result)


def reject(fn,expected=""):
    try:
        fn()
    except StudioError as error:
        assert expected in str(error), error
    else:
        raise AssertionError("expected rejection")


def verify(root):
    profile = root / "profile"
    os.environ["THREESTUDIO_PROFILE"] = str(profile)
    os.environ["THREESTUDIO_TEST_TOKEN"] = "local-fixture"
    lines = '{bad}\n{"op":"discover","id":"a"}\n{"op":"no_such_request","id":5}\n'
    result = subprocess.run([CLI,"serve"],input=lines,capture_output=True,encoding="utf8",check=True,timeout=15)
    first,second,third = [json.loads(line) for line in result.stdout.splitlines()]
    assert not first["ok"] and second["ok"] and second["id"] == "a" and third["id"] == 5 and not third["ok"]
    folder = root / "events"
    service = ThreadingHTTPServer(("127.0.0.1",0),Model)
    worker = threading.Thread(target=service.serve_forever,daemon=True)
    worker.start()
    try:
        with Studio(CLI) as api:
            registry = api.call("discover")
            assert {"debug.start","settings.set","assistant.propose","code.replace"} <= registry["operations"].keys()
            assert api.call("settings.get")["locale"] == "auto"
            reject(lambda: api.call("settings.set",locale="unsupported"))
            reject(lambda: api.call("settings.set",endpoint="http://example.invalid/"))
            config = api.call("settings.set",locale="ja",endpoint=f"http://127.0.0.1:{service.server_port}/test",
                              model="sample",keyVariable="THREESTUDIO_TEST_TOKEN")
            assert config["locale"] == "ja" and "local-fixture" not in (profile/"settings.json").read_text(encoding="utf8")
            original = api.call("project.create",folder,language="csharp",name="ApiCheck",sample=True)
            info = api.call("code.analyze",folder,prefix="SetT")
            assert info["events"][0]["location"]["file"] == "main.cs" and "SetText" in info["suggestions"]
            assert len(info["folds"]) == 1 and len(info["brackets"]) >= 2
            reject(lambda: api.call("code.replace",folder,oldText='"',newText="'"),"Ambiguous")
            reject(lambda: api.call("assistant.propose",folder,prompt="fail"),"settings.set")
            proposal = api.call("assistant.propose",folder,prompt="新标题")
            assert proposal["baseRevision"] == api.call("project.get",folder)["revision"] == original["revision"]
            saved = api.request(proposal)
            assert saved["project"]["title"] == "Reviewed 🌐" and "Hi, " in saved["code"]
            reject(lambda: api.request(proposal),"Revision conflict")
            reject(lambda: api.call("project.restore",folder,snapshot=original),"baseRevision")
            restored = api.call("project.restore",folder,snapshot=original,revision=saved["revision"])
            assert restored["revision"] == original["revision"]
            redone = api.call("project.restore",folder,snapshot=saved,revision=restored["revision"])
            assert redone["revision"] == saved["revision"]
            assert api.call("settings.get")["locale"] == "ja"
    finally:
        service.shutdown()
        service.server_close()
        worker.join(timeout=5)
    print("JSON Lines request recovery, settings, source analysis, AI review, revisions and rejection OK",flush=True)

    title = "ApiCheck"+str(os.getpid())
    cli("form",folder,"--title",title,"--json")
    assert cli("settings","--json")["model"] == "sample"
    with Studio(CLI) as api:
        reject(lambda: api.call("debug.start",folder,ids=["name"]),"No event")
        start = api.call("debug.start",folder,ids=["go"])
        assert start["status"]["state"] == "running" and start["status"]["ids"] == ["go"]
        until = time.monotonic()+15
        hwnd = 0
        while time.monotonic() < until:
            hwnd = user.FindWindowW("ThreeUI.Form",title)
            if hwnd and user.GetDlgItem(hwnd,104):
                break
            time.sleep(.04)
        assert hwnd and user.PostMessageW(hwnd,0x111,104,0)
        first = api.call("debug.status",waitMs=6000)
        assert first["state"] == "paused" and first["snapshot"]["phase"] == "before", first
        assert first["location"]["file"] == "main.cs"
        second = api.call("debug.step",waitMs=6000)
        assert second["snapshot"]["phase"] == "after" and second["sequence"] == first["sequence"]+1
        assert second["snapshot"]["controls"]["output"]["text"] == "Hi, World"
        assert not api.call("debug.breakpoints",ids=[])["ids"]
        assert api.call("debug.continue")["state"] == "running"
        api.call("debug.pause")
        assert user.PostMessageW(hwnd,0x111,104,0)
        assert api.call("debug.status",waitMs=6000)["state"] == "paused"
        assert api.call("debug.stop")["state"] == "stopped"
        reject(lambda: api.call("debug.status"),"debug.start")
        assert not user.FindWindowW("ThreeUI.Form",title)
        api.call("debug.start",folder)
        until = time.monotonic()+15
        while time.monotonic() < until:
            hwnd = user.FindWindowW("ThreeUI.Form",title)
            if hwnd and user.GetDlgItem(hwnd,104):
                break
            time.sleep(.04)
        assert hwnd and user.PostMessageW(hwnd,0x111,104,0)
        assert api.call("debug.status",waitMs=6000)["state"] == "paused"
        # Closing stdin must also release an attached process at a breakpoint.
    assert not user.FindWindowW("ThreeUI.Form",title)
    print("Live debug breakpoint, source, watch, step, continue, pause and stop OK",flush=True)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(dir=ROOT/"build",prefix="API 会话 ") as tmp:
        verify(Path(tmp))
