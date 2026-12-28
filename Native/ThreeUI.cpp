#define NOMINMAX
#include <windows.h>
#include <commctrl.h>
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstdlib>
#include <string>
#include <vector>
#include "ThreeUI.h"

#pragma comment(lib, "user32.lib")
#pragma comment(lib, "gdi32.lib")
#pragma comment(lib, "comctl32.lib")
#pragma comment(linker, "/manifestdependency:\"type='win32' name='Microsoft.Windows.Common-Controls' version='6.0.0.0' processorArchitecture='*' publicKeyToken='6595b64144ccf1df' language='*'\"")

namespace {
struct Shape {
    int x, y, a, b;
    COLORREF color;
    bool rect;
};
struct Segment { float a[3], b[3]; };
struct Form {
    std::string id;
    std::wstring caption;
    int width{}, height{}, first{}, end{};
    HWND window{};
    HFONT font{};
    UINT dpi{96};
    bool visible{};
    int px(int n) const { return MulDiv(n, dpi, 96); }
};
struct Widget {
    Form *owner{};
    std::string kind, id, handler, target;
    std::wstring text;
    int x, y, w, h, value, flags;
    HWND window{};
    std::vector<Shape> shapes;
    std::vector<Segment> mesh;
    float angle = 0.45f;
    int lastX{};
};
struct Reader {
    const BYTE *data;
    size_t remaining;
    const BYTE *take(size_t n) {
        if (n > remaining) throw 1;
        const BYTE *p = data;
        data += n;
        remaining -= n;
        return p;
    }
    int number() {
        int n;
        memcpy(&n, take(sizeof(n)), sizeof(n));
        return n;
    }
    std::string text() {
        int n = number();
        return std::string(reinterpret_cast<const char *>(take(n)), n);
    }
};
std::wstring wide(const char *s) {
    if (!s || !*s) return {};
    int n = MultiByteToWideChar(CP_UTF8, 0, s, -1, nullptr, 0);
    std::wstring out(n, 0);
    MultiByteToWideChar(CP_UTF8, 0, s, -1, out.data(), n);
    if (n) out.pop_back();
    return out;
}
std::string utf8(const std::wstring &s) {
    int n = WideCharToMultiByte(CP_UTF8, 0, s.data(), (int)s.size(), nullptr, 0, nullptr, nullptr);
    std::string out(n, 0);
    WideCharToMultiByte(CP_UTF8, 0, s.data(), (int)s.size(), out.data(), n, nullptr, nullptr);
    return out;
}
std::vector<Form> forms;
std::vector<Widget> widgets;
Form *primary{};
ui_event callback;
HANDLE debugPipe = INVALID_HANDLE_VALUE;
bool testing = false;
std::string lastMessage;
bool ready = false;

Widget *find(const char *id) {
    for (auto &c : widgets) if (id && c.id == id) return &c;
    return nullptr;
}
Form *formById(const char *id) {
    if (id) for (auto &f : forms) if (f.id == id) return &f;
    return nullptr;
}
void showForm(Form &f) {
    f.visible = true;
    if (testing) return;
    ShowWindow(f.window, IsIconic(f.window) ? SW_RESTORE : SW_SHOW);
    SetActiveWindow(f.window);
    if (auto first = GetNextDlgTabItem(f.window, nullptr, FALSE)) SetFocus(first);
}
void hideForm(Form &f) {
    // Closing the startup form in a secondary-form preview ends the preview.
    if (&f == primary) {
        if (primary != &forms.front()) PostMessageW(f.window, WM_CLOSE, 0, 0);
        return;
    }
    f.visible = false;
    if (!testing) ShowWindow(f.window, SW_HIDE);
}
void loadForm() {
    HMODULE module{};
    GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                       reinterpret_cast<LPCWSTR>(&forms), &module);
    auto res = FindResourceW(module, MAKEINTRESOURCEW(501), RT_RCDATA);
    if (!res) throw 1;
    Reader r{(const BYTE *)LockResource(LoadResource(module, res)), SizeofResource(module, res)};
    if (r.number() != 2) throw 1;
    int count = r.number();
    int start = r.number();
    if (count < 1 || count > 32 || start < 0 || start >= count) throw 1;
    forms.resize(count);
    primary = &forms[start];
    for (auto &f : forms) {
        f.id = r.text();
        f.caption = wide(r.text().c_str());
        f.width = r.number();
        f.height = r.number();
        int n = r.number();
        f.first = (int)widgets.size();
        if (n < 0 || n > 1024 - f.first) throw 1;
        f.end = f.first + n;
        for (int i = f.first; i < f.end; ++i) {
            auto &c = widgets.emplace_back();
            c.owner = &f;
            c.kind = r.text();
            c.id = r.text();
            c.handler = r.text();
            c.target = r.text();
            c.text = wide(r.text().c_str());
            c.x = r.number();
            c.y = r.number();
            c.w = r.number();
            c.h = r.number();
            c.value = r.number();
            c.flags = r.number();
            int lines = r.number();
            if (lines < 0 || lines > 200000) throw 1;
            if (lines) {
                size_t size = lines * sizeof(Segment);
                auto bytes = r.take(size);
                c.mesh.resize(lines);
                memcpy(c.mesh.data(), bytes, size);
            }
        }
    }
}
std::string quoted(const std::string &text) {
    std::string out = "\"";
    for (unsigned char c : text) {
        if (c == '"' || c == '\\') out += '\\';
        if (c < 32) {
            char escaped[8];
            sprintf_s(escaped, "\\u%04x", c);
            out += escaped;
        } else out += c;
    }
    return out + "\"";
}
std::string snapshot() {
    std::string msg = "\"forms\":{";
    for (const auto &f : forms) {
        if (&f != &forms[0]) msg += ',';
        msg += quoted(f.id) + ":{\"visible\":" + (f.visible ? "true" : "false")
            + ",\"title\":" + quoted(utf8(f.caption)) + "}";
    }
    msg += "},\"controls\":{";
    for (const auto &w : widgets) {
        if (&w != &widgets[0]) msg += ',';
        msg += quoted(w.id) + ":{\"text\":" + quoted(ui_get_text(w.id.c_str()))
            + ",\"value\":" + std::to_string(ui_value(w.id.c_str()))
            + ",\"enabled\":" + (IsWindowEnabled(w.window) ? "true" : "false") + "}";
    }
    return msg + "},\"message\":" + quoted(lastMessage);
}
void debugEvent(const Widget &c, const char *phase) {
    if (debugPipe == INVALID_HANDLE_VALUE || testing) return;
    std::string msg = "{\"phase\":\"" + std::string(phase) + "\",\"id\":" + quoted(c.id)
        + ",\"form\":" + quoted(c.owner->id) + ",\"handler\":" + quoted(c.handler) + "," + snapshot() + "}\n";
    DWORD n;
    char command;
    if (!WriteFile(debugPipe, msg.data(), (DWORD)msg.size(), &n, nullptr) ||
        !ReadFile(debugPipe, &command, 1, &n, nullptr) || n != 1) {
        CloseHandle(debugPipe);
        debugPipe = INVALID_HANDLE_VALUE;
    }
}
// A test session controls only the newly launched form. No system mouse, clipboard or global hooks.
bool receive(void *buffer, DWORD count) {
    BYTE *next = (BYTE *)buffer;
    while (count) {
        DWORD n = 0;
        if (!ReadFile(debugPipe, next, count, &n, nullptr) || !n) return false;
        count -= n;
        next += n;
    }
    return true;
}
void fire(int index);
void testForm() {
    while (true) {
        std::string state = "{" + snapshot() + "}\n";
        DWORD written;
        if (!WriteFile(debugPipe, state.data(), (DWORD)state.size(), &written, nullptr)) break;
        int action = 0, index = -1, arg = 0;
        if (!receive(&action,4) || !action || !receive(&index,4) || !receive(&arg,4)) break;
        if (action == 4) {
            if (index < 0 || index >= (int)forms.size() || &forms[index] == primary) break;
            SendMessageW(forms[index].window, WM_CLOSE, 0, 0);
            continue;
        }
        if (index < 0 || index >= (int)widgets.size() || !widgets[index].owner->visible) break;
        auto &c = widgets[index];
        if (action == 1) {
            if (arg < 0 || arg > 4*1024*1024) break;
            std::string text(arg, 0);
            if (!receive(text.data(), arg)) break;
            // Simulate a user edit so multiline controls also send EN_CHANGE.
            if (IsWindowEnabled(c.window)) {
                SendMessageW(c.window, EM_SETSEL, 0, -1);
                const auto input = wide(text.c_str());
                SendMessageW(c.window, EM_REPLACESEL, TRUE, (LPARAM)input.c_str());
            }
        } else if (action == 2) {
            if (IsWindowEnabled(c.window)) SendMessageW(c.window, BM_CLICK, 0, 0);
        } else if (action == 3) {
            if (IsWindowEnabled(c.window)) {
                ui_set_value(c.id.c_str(),arg);
                fire(index);
            }
        } else break;
    }
}
void fire(int index) {
    if (!ready || index < 0 || index >= (int)widgets.size()) return;
    const auto &c = widgets[index];
    if (c.handler.empty() && c.target.empty()) return;
    static int depth = 0;
    if (depth >= 32) return;
    ++depth;
    debugEvent(c, "before");
    if (!c.handler.empty()) callback(index);
    if (c.target == "@hide") hideForm(*c.owner);
    else if (!c.target.empty()) ui_show_form(c.target.c_str());
    debugEvent(c, "after");
    --depth;
}
LRESULT CALLBACK surface(HWND window, UINT msg, WPARAM wp, LPARAM lp) {
    auto c = reinterpret_cast<Widget *>(GetWindowLongPtrW(window, GWLP_USERDATA));
    if (msg == WM_NCCREATE) {
        c = static_cast<Widget *>(reinterpret_cast<CREATESTRUCTW *>(lp)->lpCreateParams);
        SetWindowLongPtrW(window, GWLP_USERDATA, (LONG_PTR)c);
    }
    if (!c) return DefWindowProcW(window, msg, wp, lp);
    switch (msg) {
    case WM_LBUTTONDOWN:
        SetCapture(window);
        c->lastX = (short)LOWORD(lp);
        return 0;
    case WM_MOUSEMOVE:
        if (GetCapture() == window && !c->mesh.empty()) {
            int x = (short)LOWORD(lp);
            c->angle += (x - c->lastX) * 0.012f;
            c->lastX = x;
            InvalidateRect(window, nullptr, FALSE);
        }
        return 0;
    case WM_LBUTTONUP:
        if (GetCapture() == window) {
            ReleaseCapture();
            fire(GetDlgCtrlID(window) - 100);
        }
        return 0;
    case WM_PAINT: {
        PAINTSTRUCT ps{};
        auto dc = BeginPaint(window, &ps);
        RECT r{};
        GetClientRect(window, &r);
        FillRect(dc, &r, GetSysColorBrush(COLOR_WINDOW));
        auto old = SelectObject(dc, GetStockObject(DC_PEN));
        auto oldBrush = SelectObject(dc, GetStockObject(DC_BRUSH));
        SetDCPenColor(dc, RGB(25, 105, 185));
        const float cs = cosf(c->angle), sn = sinf(c->angle);
        float scale = (float)std::min(r.right, r.bottom) * .28f;
        auto project = [&](const float *p) {
            auto x = p[0] * cs - p[2] * sn, z = p[0] * sn + p[2] * cs;
            return POINT{r.right / 2 + (LONG)(x * scale), r.bottom / 2 - (LONG)((.92f * p[1] + .38f * z) * scale)};
        };
        for (const auto &edge : c->mesh) {
            auto a = project(edge.a), b = project(edge.b);
            MoveToEx(dc, a.x, a.y, nullptr);
            LineTo(dc, b.x, b.y);
        }
        for (const auto &s : c->shapes) {
            SetDCPenColor(dc, s.color);
            if (s.rect) {
                SetDCBrushColor(dc, s.color);
                Rectangle(dc, c->owner->px(s.x), c->owner->px(s.y), c->owner->px(s.x + s.a), c->owner->px(s.y + s.b));
            } else {
                MoveToEx(dc, c->owner->px(s.x), c->owner->px(s.y), nullptr);
                LineTo(dc, c->owner->px(s.a), c->owner->px(s.b));
            }
        }
        SelectObject(dc, oldBrush);
        SelectObject(dc, old);
        EndPaint(window, &ps);
        return 0;
    }
    }
    return DefWindowProcW(window, msg, wp, lp);
}
void makeControl(Widget &c, int index) {
    auto &k = c.kind;
    const wchar_t *cls = L"STATIC";
    DWORD style = WS_CHILD | WS_VISIBLE | WS_TABSTOP, ex = 0;
    if (!(c.flags & 1)) style |= WS_DISABLED;
    if (k == "Button" || k == "CheckBox" || k == "RadioButton") {
        cls = L"BUTTON";
        if (k == "CheckBox") style |= BS_AUTOCHECKBOX;
        if (k == "RadioButton") style |= BS_AUTORADIOBUTTON;
    } else if (k == "TextBox" || k == "TextArea") {
        cls = L"EDIT";
        ex = WS_EX_CLIENTEDGE;
        style |= k == "TextArea" ? ES_MULTILINE | ES_AUTOVSCROLL | ES_WANTRETURN | WS_VSCROLL : ES_AUTOHSCROLL;
    } else if (k == "ListBox") {
        cls = L"LISTBOX";
        style |= LBS_NOTIFY | LBS_NOINTEGRALHEIGHT | WS_VSCROLL;
        ex = WS_EX_CLIENTEDGE;
    } else if (k == "ComboBox") {
        cls = L"COMBOBOX";
        style |= CBS_DROPDOWNLIST | WS_VSCROLL;
    } else if (k == "Slider") {
        cls = TRACKBAR_CLASSW;
        style |= TBS_NOTICKS;
    } else if (k == "ProgressBar") {
        cls = PROGRESS_CLASSW;
        style &= ~WS_TABSTOP;
    } else if (k == "DatePicker") {
        cls = DATETIMEPICK_CLASSW;
        style |= DTS_SHORTDATEFORMAT;
    } else if (k == "Canvas" || k == "Model3D") {
        cls = L"ThreeUI.Surface";
        ex = WS_EX_CLIENTEDGE;
    } else {
        style &= ~WS_TABSTOP;
        style |= k == "Separator" ? SS_ETCHEDHORZ : SS_NOPREFIX | SS_NOTIFY | SS_CENTERIMAGE;
    }
    c.window = CreateWindowExW(ex, cls, c.text.c_str(), style, 0, 0, 1, 1, c.owner->window,
                               (HMENU)(INT_PTR)(100 + index), GetModuleHandleW(nullptr), &c);
    if (!c.window) throw 1;
    if (k == "TextArea" || k == "TextBox") SendMessageW(c.window, EM_SETLIMITTEXT, 0, 0);
    if (k == "ListBox" || k == "ComboBox") {
        size_t start = 0;
        while (start < c.text.size()) {
            auto end = c.text.find(L'|', start);
            auto item = c.text.substr(start, end - start);
            SendMessageW(c.window, k == "ListBox" ? LB_ADDSTRING : CB_ADDSTRING, 0, (LPARAM)item.c_str());
            if (end == std::wstring::npos) break;
            start = end + 1;
        }
    }
    ui_set_value(c.id.c_str(), c.value);
}
void resize(Form &f) {
    RECT client{};
    GetClientRect(f.window, &client);
    // Always reflow from the original 96-DPI layout to avoid rounding drift.
    int dx = client.right - f.px(f.width);
    int dy = client.bottom - f.px(f.height);
    for (int i = f.first; i < f.end; ++i) {
        auto &c = widgets[i];
        int x = f.px(c.x) + ((c.flags & 8) ? dx : (c.flags & 16) ? dx / 2 : 0);
        int y = f.px(c.y) + ((c.flags & 32) ? dy : (c.flags & 64) ? dy / 2 : 0);
        int w = f.px(c.w) + ((c.flags & 2) ? dx : 0);
        int h = f.px(c.h) + ((c.flags & 4) ? dy : 0);
        if (c.kind == "ComboBox") h += f.px(180);
        MoveWindow(c.window, std::max(0,x), std::max(0,y), std::max(2,w), std::max(2,h), TRUE);
    }
}
void updateFont(Form &f) {
    auto old = f.font;
    f.font = CreateFontW(-f.px(14), 0, 0, 0, FW_NORMAL, FALSE, FALSE, FALSE, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS,
                         CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY, DEFAULT_PITCH, L"Segoe UI");
    for (int i = f.first; i < f.end; ++i) SendMessageW(widgets[i].window, WM_SETFONT, (WPARAM)f.font, TRUE);
    if (old) DeleteObject(old);
}
LRESULT CALLBACK mainProc(HWND w, UINT msg, WPARAM wp, LPARAM lp) {
    auto f = reinterpret_cast<Form *>(GetWindowLongPtrW(w, GWLP_USERDATA));
    if (msg == WM_NCCREATE) {
        f = static_cast<Form *>(reinterpret_cast<CREATESTRUCTW *>(lp)->lpCreateParams);
        SetWindowLongPtrW(w, GWLP_USERDATA, (LONG_PTR)f);
    }
    if (!f) return DefWindowProcW(w, msg, wp, lp);
    switch (msg) {
    case WM_COMMAND: {
        int index = LOWORD(wp) - 100;
        if (index < f->first || index >= f->end) break;
        const auto &k = widgets[index].kind;
        int n = HIWORD(wp);
        if (k == "TextBox" || k == "TextArea") {
            if (n == EN_CHANGE) fire(index);
        } else if (k == "ListBox" || k == "ComboBox") {
            if (n == LBN_SELCHANGE) fire(index);
        } else if (n == BN_CLICKED) fire(index);
        return 0;
    }
    case WM_NOTIFY: {
        auto hdr = reinterpret_cast<NMHDR *>(lp);
        if (hdr && hdr->code == DTN_DATETIMECHANGE) fire((int)hdr->idFrom - 100);
        break;
    }
    case WM_HSCROLL:
        if (lp) fire(GetDlgCtrlID((HWND)lp) - 100);
        return 0;
    case WM_SIZE:
        if (ready && wp != SIZE_MINIMIZED) resize(*f);
        return 0;
    case WM_DPICHANGED:
        if (ready) {
            f->dpi = HIWORD(wp);
            updateFont(*f);
            auto r = reinterpret_cast<RECT *>(lp);
            SetWindowPos(w, nullptr, r->left, r->top, r->right - r->left, r->bottom - r->top, SWP_NOZORDER);
            resize(*f);
        }
        return 0;
    case WM_CLOSE:
        if (f != primary) {
            hideForm(*f);
            return 0;
        }
        ready = false;
        break;
    case WM_DESTROY:
        if (f == primary) {
            ready = false;
            PostQuitMessage(0);
        }
        return 0;
    }
    return DefWindowProcW(w, msg, wp, lp);
}
void createForm(Form &f, HINSTANCE instance) {
    f.dpi = primary == &f ? GetDpiForSystem() : primary->dpi;
    RECT r{0, 0, f.px(f.width), f.px(f.height)};
    DWORD style = WS_OVERLAPPEDWINDOW | WS_CLIPCHILDREN;
    AdjustWindowRectExForDpi(&r, style, FALSE, 0, f.dpi);
    int x = CW_USEDEFAULT, y = CW_USEDEFAULT;
    if (&f != primary) {
        RECT owner{};
        GetWindowRect(primary->window, &owner);
        x = (owner.left + owner.right - (r.right-r.left)) / 2;
        y = (owner.top + owner.bottom - (r.bottom-r.top)) / 2;
        MONITORINFO monitor{};
        monitor.cbSize = sizeof(monitor);
        if (GetMonitorInfoW(MonitorFromWindow(primary->window,MONITOR_DEFAULTTONEAREST),&monitor)) {
            const RECT &work = monitor.rcWork;
            x = (int)std::max(work.left, std::min((LONG)x, work.right - (r.right-r.left)));
            y = (int)std::max(work.top, std::min((LONG)y, work.bottom - (r.bottom-r.top)));
        }
    }
    f.window = CreateWindowExW(0, L"ThreeUI.Form", f.caption.c_str(), style, x, y, r.right-r.left, r.bottom-r.top,
                               &f == primary ? nullptr : primary->window, nullptr, instance, &f);
    if (!f.window) throw 1;
    f.dpi = GetDpiForWindow(f.window);
    for (int i = f.first; i < f.end; ++i) makeControl(widgets[i], i);
    updateFont(f);
    resize(f);
}
} // namespace

int ui_run(ui_event handler) {
    try {
        callback = handler;
        loadForm();
        SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        INITCOMMONCONTROLSEX cc{sizeof(cc), ICC_WIN95_CLASSES | ICC_DATE_CLASSES};
        InitCommonControlsEx(&cc);
        WNDCLASSW wc{};
        wc.hInstance = GetModuleHandleW(nullptr);
        wc.hCursor = LoadCursorW(nullptr, IDC_ARROW);
        wc.hbrBackground = GetSysColorBrush(COLOR_BTNFACE);
        wc.lpfnWndProc = surface;
        wc.lpszClassName = L"ThreeUI.Surface";
        RegisterClassW(&wc);
        wc.lpfnWndProc = mainProc;
        wc.lpszClassName = L"ThreeUI.Form";
        RegisterClassW(&wc);
        createForm(*primary, wc.hInstance);
        for (auto &f : forms) if (&f != primary) createForm(f, wc.hInstance);
        wchar_t pipe[160]{};
        auto n = GetEnvironmentVariableW(L"THREESTUDIO_DEBUG_PIPE", pipe, ARRAYSIZE(pipe));
        if (n > 0 && n < ARRAYSIZE(pipe) && std::wstring(pipe).starts_with(L"ThreeStudio-")) {
            std::wstring address = L"\\\\.\\pipe\\" + std::wstring(pipe);
            debugPipe = CreateFileW(address.c_str(), GENERIC_READ|GENERIC_WRITE, 0, nullptr, OPEN_EXISTING, 0, nullptr);
        }
        ready = true;
        testing = debugPipe != INVALID_HANDLE_VALUE && GetEnvironmentVariableW(L"THREESTUDIO_TEST", nullptr, 0) != 0;
        showForm(*primary);
        if (testing) {
            testForm();
            DestroyWindow(primary->window);
        }
        MSG m{};
        while (GetMessageW(&m, nullptr, 0, 0) > 0) {
            HWND root = GetAncestor(m.hwnd, GA_ROOT);
            if (!root || !IsDialogMessageW(root, &m)) {
                TranslateMessage(&m);
                DispatchMessageW(&m);
            }
        }
        if (debugPipe != INVALID_HANDLE_VALUE) CloseHandle(debugPipe);
        for (auto &f : forms) DeleteObject(f.font);
        return (int)m.wParam;
    } catch (...) {
        MessageBoxW(nullptr, L"Cannot load the ThreeUI form.", L"ThreeUI", MB_ICONERROR);
        return 1;
    }
}
const char *ui_get_text(const char *id) {
    static std::string copy;
    auto c = find(id);
    if (!c) return "";
    auto w = c->window;
    std::wstring s;
    if (c->kind == "ListBox") {
        int i = ui_value(id);
        if (i < 0) return "";
        int length = (int)SendMessageW(w, LB_GETTEXTLEN, i, 0);
        if (length < 0) return "";
        s.resize(length + 1);
        SendMessageW(w, LB_GETTEXT, i, (LPARAM)s.data());
        s.resize(length);
    } else {
        s.resize(GetWindowTextLengthW(w) + 1);
        s.resize(GetWindowTextW(w, s.data(), (int)s.size()));
    }
    copy = utf8(s);
    return copy.c_str();
}
void ui_set_text(const char *id, const char *text) {
    if (auto c = find(id)) SetWindowTextW(c->window, wide(text).c_str());
}
int ui_value(const char *id) {
    auto c = find(id);
    if (!c) return 0;
    auto &k = c->kind;
    UINT msg = k == "Slider" ? TBM_GETPOS : k == "ProgressBar" ? PBM_GETPOS :
               k == "ListBox" ? LB_GETCURSEL : k == "ComboBox" ? CB_GETCURSEL :
               (k == "CheckBox" || k == "RadioButton") ? BM_GETCHECK : 0;
    return msg ? (int)SendMessageW(c->window, msg, 0, 0) : 0;
}
void ui_set_value(const char *id, int value) {
    auto c = find(id);
    if (!c) return;
    auto &k = c->kind;
    if (k == "Slider") SendMessageW(c->window, TBM_SETPOS, TRUE, value);
    if (k == "ProgressBar") SendMessageW(c->window, PBM_SETPOS, value, 0);
    if (k == "CheckBox" || k == "RadioButton") SendMessageW(c->window, BM_SETCHECK, value != 0, 0);
    if (k == "ComboBox") SendMessageW(c->window, CB_SETCURSEL, value, 0);
    if (k == "ListBox") SendMessageW(c->window, LB_SETCURSEL, value, 0);
}
void ui_enable(const char *id, int enabled) { if (auto c = find(id)) EnableWindow(c->window, enabled); }
void ui_focus(const char *id) { if (auto c = find(id)) SetFocus(c->window); }
void ui_message(const char *text) {
    if (testing) lastMessage = text ? text : "";
    else {
        auto owner = GetActiveWindow();
        if (!owner) owner = primary->window;
        MessageBoxW(owner, wide(text).c_str(), primary->caption.c_str(), MB_OK);
    }
}
void ui_close() { PostMessageW(primary->window, WM_CLOSE, 0, 0); }
void ui_show_form(const char *id) { if (auto f = formById(id)) showForm(*f); }
void ui_hide_form(const char *id) { if (auto f = formById(id)) hideForm(*f); }
int ui_form_visible(const char *id) {
    auto f = formById(id);
    return f && f->visible;
}
void ui_clear(const char *id) {
    if (auto c = find(id)) {
        c->shapes.clear();
        InvalidateRect(c->window, nullptr, TRUE);
    }
}
static void shape(const char *id, int x, int y, int a, int b, int rgb, bool rect) {
    if (auto c = find(id)) {
        c->shapes.push_back({x, y, a, b, RGB((rgb>>16)&255, (rgb>>8)&255, rgb&255), rect});
        InvalidateRect(c->window, nullptr, FALSE);
    }
}
void ui_line(const char *id, int x, int y, int a, int b, int rgb) { shape(id, x, y, a, b, rgb, false); }
void ui_rect(const char *id, int x, int y, int w, int h, int rgb) { shape(id, x, y, w, h, rgb, true); }
