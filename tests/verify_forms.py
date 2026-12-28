"""Cross-window integration checks with the public CLI and each language binding."""
import ctypes as ct
from ctypes import wintypes as win
import os
from pathlib import Path
import subprocess
import tempfile
import time

from verify import CLI, ROOT, LANGUAGES, cli, user, send

HANDLERS = {
    "cpp": """
void on_apply() {
    if (ui_form_visible("Prefs")) ui_set_text("output", ui_get_text("entry"));
    ui_hide_form("Prefs");
    ui_show_form("Done");
}
""",
    "rust": """
fn on_apply() {
    if form_visible("Prefs") { set_text("output", &text("entry")); }
    hide_form("Prefs");
    show_form("Done");
}
""",
    "python": """
def on_apply():
    if form_visible("Prefs"): set_text("output", text("entry"))
    hide_form("Prefs")
    show_form("Done")
""",
    "java": """
static void on_apply() throws Throwable {
    if (formVisible("Prefs")) setText("output", text("entry"));
    hideForm("Prefs");
    showForm("Done");
}
""",
    "csharp": """
static void on_apply() {
    if (FormVisible("Prefs")) SetText("output", TextOf("entry"));
    HideForm("Prefs");
    ShowForm("Done");
}
""",
    "vb6": """
Private Sub on_apply()
    If Me.Visible Then output.Caption = Me.entry.Text
    Unload Me
    Done.Show
End Sub
""",
    "vbnet": """
Private Sub on_apply()
    If FormVisible("Prefs") Then SetText("output", TextOf("entry"))
    HideForm("Prefs")
    ShowForm("Done")
End Sub
""",
    "asm": """
.data
    prefsId db 'Prefs',0
    doneId db 'Done',0
    entryId db 'entry',0
.code
on_apply PROC
    sub rsp, 40
    lea rcx, prefsId
    call ui_form_visible
    test eax, eax
    jz skip_read
    lea rcx, entryId
    call ui_get_text
    mov rdx, rax
    lea rcx, outputId
    call ui_set_text
skip_read:
    lea rcx, prefsId
    call ui_hide_form
    lea rcx, doneId
    call ui_show_form
    add rsp, 40
    ret
on_apply ENDP
"""
}
HANDLERS["c"] = HANDLERS["cpp"].replace("on_apply()", "on_apply(void)")

def check_preview(folder, name, form):
    user.IsWindowVisible.argtypes = [win.HWND]
    with subprocess.Popen([CLI, "preview", folder, "--form", form, "--json"],
                          stdout=subprocess.PIPE, stderr=subprocess.PIPE) as proc:
        startup = None
        try:
            end = time.monotonic() + 15
            while time.monotonic() < end and proc.poll() is None:
                main = user.FindWindowW("ThreeUI.Form", name)
                prefs = user.FindWindowW("ThreeUI.Form", name + " Prefs")
                startup = main if form == "MainForm" else prefs
                if main and prefs and user.IsWindowVisible(startup):
                    break
                time.sleep(.03)
            assert startup and user.IsWindowVisible(startup), (name, form)
            if form == "MainForm":
                assert not user.IsWindowVisible(prefs)
                send(user.GetDlgItem(main, 106), 0x00F5)
                assert user.IsWindowVisible(prefs)
                send(prefs, 0x0010)
                assert not user.IsWindowVisible(prefs) and user.IsWindowVisible(main)
            else:
                assert not user.IsWindowVisible(main)
        finally:
            if startup:
                user.PostMessageW(startup, 0x0010, 0, 0)
            stdout, stderr = proc.communicate(timeout=10)
            assert proc.returncode == 0, (stdout, stderr)

def check_project(folder, language):
    name = f"Forms{os.getpid()}_{language}"
    p = cli("new", folder, "--name", name, "--lang", language, "--sample", "--json")
    assert "forms" not in p["project"]
    def command(op, **args):
        return dict(op=op, args=args)

    def batch(commands, fail=False):
        return cli("json", request=dict(op="project.apply", project=str(folder), args=dict(commands=commands)), fail=fail)

    batch([
        command("form.add", id="Settings", title=name + " Prefs"),
        command("component.add", id="openPrefs", kind="Button", x=320, y=240, targetForm="Settings"),
        command("component.add", form="Settings", id="entry", kind="TextBox"),
        command("component.add", form="Settings", id="apply", kind="Button", y=70, handler="on_apply"),
        command("form.set", form="Settings", id="Prefs", width=330),
        command("form.add", id="Done", title=name + " Done"),
        # A child can precede its parent. The event index still follows file order.
        command("component.add", form="Done", id="confirm", kind="Button", targetForm="@hide",parent="tabs",page=1),
        command("component.add", form="Done", id="tabs", kind="TabControl", text="Summary|Finish", handler="on_go"),
        command("component.add", form="Done", id="menu", kind="MenuBar", text="File>Go|File>-|File>Run", handler="on_go"),
        command("component.add", form="Done", id="tools", kind="ToolBar", text="Go|Run", handler="on_go"),
        command("code.set", code=p["code"] + HANDLERS[language]),
    ])
    saved = cli("inspect", folder, "--json")
    assert saved["project"]["controls"][-1]["targetForm"] == "Prefs"
    if language == "cpp":
        for bad in [
            command("form.remove", id="MainForm"),
            command("form.add", id="pREFs"),
            command("component.add", id="go", kind="Button", form="Prefs"),
            command("component.set", id="openPrefs", properties={"targetForm":"Gone"}),
            command("component.set", id="openPrefs", properties={"targetForm":"@hide"}),
            command("form.set", form="Prefs", width=160),
        ]:
            batch([command("form.set", title="must roll back"), bad], fail=True)
        assert cli("inspect", folder, "--json")["revision"] == saved["revision"]
        check_preview(folder, name, "MainForm")
        check_preview(folder, name, "Prefs")
        print("Form validation, rollback and both native preview entry points OK", flush=True)
    steps = [
        {"op":"expectForm","id":"Prefs","visible":False},
        {"op":"click","id":"openPrefs"},
        {"op":"expectForm","id":"Prefs","visible":True},
        {"op":"setText","id":"entry","text":"跨窗口 🌐"},
        {"op":"closeForm","id":"Prefs"},
        {"op":"expectForm","id":"Prefs","visible":False},
        {"op":"click","id":"openPrefs"},
        {"op":"expect","id":"entry","properties":{"text":"跨窗口 🌐"}},
        {"op":"click","id":"apply"},
        {"op":"expect","id":"output","properties":{"text":"跨窗口 🌐"}},
        {"op":"expectForm","id":"Prefs","visible":False},
        {"op":"expectForm","id":"Done","visible":True},
        {"op":"expect","id":"confirm","properties":{"visible":False}},
    ]
    for trigger, expected in [
        ({"op":"click","id":"menu","index":2},dict(value=2,text="Run")),
        ({"op":"click","id":"tools","index":0},dict(value=0,text="Go")),
        ({"op":"setValue","id":"tabs","value":1},dict(value=1,text="Finish")),
    ]:
        source = trigger["id"]
        greeting = source if language == "asm" else "Hello, " + source
        steps.extend([
            {"op":"setText","id":"name","text":source},
            trigger,
            {"op":"expect","id":source,"properties":expected},
            {"op":"expect","id":"output","properties":{"text":greeting}},
        ])
    steps.extend([
        {"op":"expect","id":"confirm","properties":{"visible":True}},
        {"op":"click","id":"confirm"},
        {"op":"expectForm","id":"Done","visible":False},
        {"op":"expectForm","id":"MainForm","visible":True},
    ])
    assert cli("json", request=dict(op="app.test", project=str(folder), args=dict(steps=steps)))["passed"]
    if language == "python":
        cli("json", request=dict(op="app.test", project=str(folder), args=dict(steps=[steps[3]])), fail=True)
        removed = cli("remove-form",folder,"--id","Prefs","--json")
        assert "targetForm" not in removed["project"]["controls"][-1]
        assert "on_apply" in removed["code"]
        cli("add-form",folder,"--id","Options","--json")
        cli("form",folder,"--form","Options","--title","配置","--json")
        updated = cli("add",folder,"--form","Options","--kind","Button","--id","quit","--targetForm","@hide","--json")
        assert updated["project"]["forms"][-1]["controls"][0]["id"] == "quit"
    print(language, "multi-form events, reopening, shared data, tab and bar commands OK", flush=True)

if __name__ == "__main__":
    with tempfile.TemporaryDirectory(dir=ROOT / "build", prefix="多窗体 ") as tmp:
        for language in LANGUAGES:
            check_project(Path(tmp) / language, language)
