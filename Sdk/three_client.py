"""Synchronous Python 3 client for a local ThreeStudio JSON Lines session."""
import json
from pathlib import Path
import subprocess
from threading import Lock


class StudioError(RuntimeError):
    def __init__(self, response):
        super().__init__(response["error"])
        self.diagnostics = response.get("diagnostics", [])


class Studio:
    """Use with Studio() as api. An attached debugger stops when the session closes."""

    def __init__(self, executable=None):
        exe = executable or Path(__file__).resolve().parent.parent / "three.exe"
        self._process = subprocess.Popen(
            [str(exe), "serve"], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
            text=True, encoding="utf-8", bufsize=1, creationflags=subprocess.CREATE_NO_WINDOW,
        )
        self._lock = Lock()
        self._id = 0

    def request(self, request):
        with self._lock:
            self._id += 1
            payload = dict(request, id=self._id)
            self._process.stdin.write(json.dumps(payload, ensure_ascii=False, allow_nan=False) + "\n")
            self._process.stdin.flush()
            line = self._process.stdout.readline()
            if not line:
                raise EOFError("ThreeStudio closed the session.")
            response = json.loads(line)
            if response.get("id") != self._id:
                raise RuntimeError("Unexpected response ID.")
            if not response["ok"]:
                raise StudioError(response)
            return response["result"]

    def call(self, op, project=None, *, revision=None, **args):
        body = {"op": op, "args": args}
        if project is not None:
            body["project"] = str(project)
        if revision is not None:
            body["baseRevision"] = revision
        return self.request(body)

    def close(self):
        with self._lock:
            if not self._process.stdin.closed:
                self._process.stdin.close()
            self._process.wait(timeout=15)
            self._process.stdout.close()

    def __enter__(self):
        return self

    def __exit__(self, *exc):
        self.close()
