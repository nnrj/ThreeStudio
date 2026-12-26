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
struct Widget {
    std::string kind, id, handler;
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
std::wstring caption;
std::vector<Widget> widgets;
HWND mainWindow;
HFONT font;
UINT dpi;
int formWidth, formHeight;
ui_event callback;
HANDLE debugPipe = INVALID_HANDLE_VALUE;
bool testing = false;
std::string lastMessage;
bool ready = false;

int px(int n) { return MulDiv(n, dpi, 96); }
Widget *find(const char *id) {
    for (auto &c : widgets) if (id && c.id == id) return &c;
    return nullptr;
}
void loadForm() {
    HMODULE module{};
    GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                       reinterpret_cast<LPCWSTR>(&mainWindow), &module);
    auto res = FindResourceW(module, MAKEINTRESOURCEW(501), RT_RCDATA);
    if (!res) throw 1;
    Reader r{(const BYTE *)LockResource(LoadResource(module, res)), SizeofResource(module, res)};
    if (r.number() != 1) throw 1;
    caption = wide(r.text().c_str());
    formWidth = r.number();
    formHeight = r.number();
    int count = r.number();
    if (count < 0 || count > 1024) throw 1;
    widgets.resize(count);
    for (auto &c : widgets) {
        c.kind = r.text();
        c.id = r.text();
        c.handler = r.text();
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
    std::string msg = "\"controls\":{";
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
        + ",\"handler\":" + quoted(c.handler) + "," + snapshot() + "}\n";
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
        if (index < 0 || index >= (int)widgets.size()) break;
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
    if (c.handler.empty()) return;
    static int depth = 0;
    if (depth >= 32) return;
    ++depth;
    debugEvent(c, "before");
    callback(index);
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
                Rectangle(dc, px(s.x), px(s.y), px(s.x + s.a), px(s.y + s.b));
            } else {
                MoveToEx(dc, px(s.x), px(s.y), nullptr);
                LineTo(dc, px(s.a), px(s.b));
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
    c.window = CreateWindowExW(ex, cls, c.text.c_str(), style, 0, 0, 1, 1, mainWindow,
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
void resize() {
    RECT client{};
    GetClientRect(mainWindow, &client);
    for (auto &c : widgets) {
        int dx = (c.flags & 2) ? client.right - px(formWidth) : 0;
        int dy = (c.flags & 4) ? client.bottom - px(formHeight) : 0;
        int h = px(c.kind == "ComboBox" ? c.h + 180 : c.h);
        MoveWindow(c.window, px(c.x), px(c.y), std::max(2, px(c.w) + dx), std::max(2, h + dy), TRUE);
    }
}
void updateFont() {
    auto old = font;
    font = CreateFontW(-px(14), 0, 0, 0, FW_NORMAL, FALSE, FALSE, FALSE, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS,
                       CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY, DEFAULT_PITCH, L"Segoe UI");
    for (auto &c : widgets) SendMessageW(c.window, WM_SETFONT, (WPARAM)font, TRUE);
    if (old) DeleteObject(old);
}
LRESULT CALLBACK mainProc(HWND w, UINT msg, WPARAM wp, LPARAM lp) {
    switch (msg) {
    case WM_COMMAND: {
        int index = LOWORD(wp) - 100;
        if (index < 0 || index >= (int)widgets.size()) break;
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
        if (ready && wp != SIZE_MINIMIZED) resize();
        return 0;
    case WM_DPICHANGED:
        if (ready) {
            dpi = HIWORD(wp);
            updateFont();
            auto r = reinterpret_cast<RECT *>(lp);
            SetWindowPos(w, nullptr, r->left, r->top, r->right - r->left, r->bottom - r->top, SWP_NOZORDER);
            resize();
        }
        return 0;
    case WM_DESTROY:
        ready = false;
        PostQuitMessage(0);
        return 0;
    }
    return DefWindowProcW(w, msg, wp, lp);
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
        dpi = GetDpiForSystem();
        RECT r{0, 0, px(formWidth), px(formHeight)};
        AdjustWindowRectExForDpi(&r, WS_OVERLAPPEDWINDOW, FALSE, 0, dpi);
        mainWindow = CreateWindowExW(0, wc.lpszClassName, caption.c_str(), WS_OVERLAPPEDWINDOW | WS_CLIPCHILDREN,
                                     CW_USEDEFAULT, CW_USEDEFAULT, r.right-r.left, r.bottom-r.top,
                                     nullptr, nullptr, wc.hInstance, nullptr);
        if (!mainWindow) throw 1;
        dpi = GetDpiForWindow(mainWindow);
        for (int i = 0; i < (int)widgets.size(); ++i) makeControl(widgets[i], i);
        updateFont();
        resize();
        wchar_t pipe[160]{};
        auto n = GetEnvironmentVariableW(L"THREESTUDIO_DEBUG_PIPE", pipe, ARRAYSIZE(pipe));
        if (n > 0 && n < ARRAYSIZE(pipe) && std::wstring(pipe).starts_with(L"ThreeStudio-")) {
            std::wstring address = L"\\\\.\\pipe\\" + std::wstring(pipe);
            debugPipe = CreateFileW(address.c_str(), GENERIC_READ|GENERIC_WRITE, 0, nullptr, OPEN_EXISTING, 0, nullptr);
        }
        ready = true;
        testing = debugPipe != INVALID_HANDLE_VALUE && GetEnvironmentVariableW(L"THREESTUDIO_TEST", nullptr, 0) != 0;
        if (testing) {
            testForm();
            DestroyWindow(mainWindow);
        } else {
            ShowWindow(mainWindow, SW_SHOW);
            SetFocus(GetNextDlgTabItem(mainWindow, nullptr, FALSE));
        }
        MSG m{};
        while (GetMessageW(&m, nullptr, 0, 0) > 0) {
            if (!IsDialogMessageW(mainWindow, &m)) {
                TranslateMessage(&m);
                DispatchMessageW(&m);
            }
        }
        if (debugPipe != INVALID_HANDLE_VALUE) CloseHandle(debugPipe);
        DeleteObject(font);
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
    else MessageBoxW(mainWindow, wide(text).c_str(), caption.c_str(), MB_OK);
}
void ui_close() { PostMessageW(mainWindow, WM_CLOSE, 0, 0); }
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
