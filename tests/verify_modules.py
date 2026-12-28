"""Exercise multi-file projects and real compiler diagnostics via the public CLI."""
import json
from pathlib import Path
import subprocess
import tempfile

from verify import CLI, ROOT, LANGUAGES, cli


INVALID = {
    "cpp": "#error Intentional",
    "c": "#error Intentional",
    "asm": ".ERR",
    "rust": '    compile_error!("Intentional");',
    "csharp": "#error Intentional",
    "vbnet": "Private broken As Integer = )",
    "vb6": "Private broken As Integer = )",
    "java": "static int broken = ;",
    "python": "def broken(:",
}


def storage(folder):
    cli("new", folder, "--lang", "rust", "--template", "forms", "--json")

    def command(op, **args):
        return {"op": op, "args": args}

    def batch(*edits, fail=False, op="project.apply", **extra):
        return cli("json", request=dict(op=op, project=str(folder), args=dict(commands=edits), **extra), fail=fail)

    def inspect():
        return cli("inspect", folder, "--json")

    old = inspect()
    primary = (folder / "main.rs").read_bytes()
    for invalid in ("../outside.rs", "C:/Other.rs", r"dir\module.rs", "a.py", "MAIN.rs", "CON.rs", "empty..rs", "a:b.rs"):
        batch(command("module.add", file=invalid), fail=True)
    add = command("module.add", file="Options.rs", form="ResultForm", code="// 来源 🌐")
    batch(add, command("module.add", file="options.rs"), fail=True)
    batch(add, command("module.add", file="Another.rs", form="ResultForm"), fail=True)
    batch(add, command("code.set", file="Unknown.rs", code="missing"), fail=True)
    preview = batch(add, command("event.bind", id="back"), op="project.check")
    assert "fn on_back" in preview["moduleCode"]["Options.rs"] and inspect() == old
    # A blocked destination fails after main.rs was replaced. Its original
    # contents and the original layout must be restored.
    (folder / "Blocked.rs").mkdir()
    batch(command("code.set", code="discarded"), add, command("module.add", file="Blocked.rs"), fail=True)
    assert inspect() == old and not (folder / "Options.rs").exists()
    assert (folder / "main.rs").read_bytes() == primary
    target = folder / "Options.rs"
    target.write_text("// existing", encoding="utf-8")
    batch(add, fail=True)
    assert target.read_text(encoding="utf-8") == "// existing"
    attached = cli("add-module", folder, "--source", target.name, "--form", "ResultForm", "--file", target, "--json")
    assert attached["moduleCode"][target.name] == "// existing"
    target.write_text("// changed", encoding="utf-8")
    batch(command("code.set", file=target.name, code="stale"), fail=True, baseRevision=attached["revision"])
    assert target.read_text(encoding="utf-8") == "// changed"
    renamed = batch(command("form.set", form="ResultForm", id="Options"))
    assert renamed["project"]["modules"][0]["form"] == "Options"
    detached = batch(command("form.remove", id="Options"))
    assert detached["project"]["modules"] == [{"file": "Options.rs"}]
    removed = cli("remove-module", folder, "--source", target.name, "--json")
    assert "modules" not in removed["project"] and target.read_text(encoding="utf-8") == "// changed"
    assert not list(folder.glob(".three-tmp-*"))
    print("Module validation, revision conflicts, rollback, form links and safe exclusion OK", flush=True)


def exercise(folder, language, extension):
    cli("new", folder, "--name", "TwoFiles", "--lang", language, "--template", "forms", "--json")
    file = "Result." + extension
    cli("add-module", folder, "--source", file, "--form", "ResultForm", "--json")
    saved = cli("bind", folder, "--id", "back", "--json")
    event = "back_Click" if language == "vb6" else "on_back"
    assert event in saved["moduleCode"][file] and event not in saved["code"]
    again = cli("bind", folder, "--id", "back", "--json")
    assert again["revision"] == saved["revision"]
    steps = [{"op": "click", "id": "go"}, {"op": "click", "id": "back"},
             {"op": "expectForm", "id": "ResultForm", "visible": False}]
    result = cli("json", request=dict(op="app.test", project=str(folder), args=dict(steps=steps)))
    assert result["passed"] and result["state"]["message"] == "Hello!"
    faulty = "Broken." + extension
    cli("add-module", folder, "--source", faulty, "--json")
    code = "\r\n" + INVALID[language] + "\r\n"
    text = folder / "test.txt"
    text.write_bytes(code.encode())
    updated = cli("code", folder, "--source", faulty, "--file", text, "--json")
    assert updated["moduleCode"][faulty] == code and updated["code"] == saved["code"]
    failure = subprocess.run([CLI, "build", folder, "--json"], capture_output=True, timeout=120, encoding="utf-8")
    response = json.loads(failure.stdout)
    assert failure.returncode and not response["ok"]
    assert any(d["file"] == faulty and d["line"] == 2 and d["column"] >= 1
               for d in response.get("diagnostics", [])), (language, response)
    if language == "rust":
        issue = response["diagnostics"][0]
        assert issue["column"] == 5 and "Intentional" in issue["message"], response
    print(language, "multi-file native events and source line mapping OK", flush=True)


if __name__ == "__main__":
    extensions = {item["id"]: item["extension"] for item in cli("discover", "--json")["languages"]}
    with tempfile.TemporaryDirectory(dir=ROOT / "build", prefix="源码 modules ") as tmp:
        storage(Path(tmp) / "storage")
        for lang in LANGUAGES:
            exercise(Path(tmp) / lang, lang, extensions[lang])
