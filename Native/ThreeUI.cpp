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
#include "Graphics.h"

#pragma comment(lib, "user32.lib")
#pragma comment(lib, "gdi32.lib")
#pragma comment(lib, "comctl32.lib")
#pragma comment(linker, "/manifestdependency:\"type='win32' name='Microsoft.Windows.Common-Controls' version='6.0.0.0' processorArchitecture='*' publicKeyToken='6595b64144ccf1df' language='*'\"")

namespace {
enum class Drawing { Line, Rect, Ellipse, Text };
struct Shape {
    int x, y, a, b;
    COLORREF color;
    Drawing kind;
    std::wstring label;
};
struct Form {
    std::string id;
    std::wstring caption;
    int width{}, height{}, first{}, end{};
    HWND window{};
    HFONT font{};
    int menu{-1}, tools{-1}, status{-1};
    std::vector<int> order;
    UINT dpi{96};
    bool visible{};
    int px(int n) const { return MulDiv(n, dpi, 96); }
};
struct Widget {
    Form *owner{};
    std::string kind, id, handler, target;
    std::wstring text;
    int x, y, w, h, value, flags;
    int parent{-1}, page{}, left{}, top{};
    int deltaX{}, deltaY{};
    std::vector<std::wstring> entries;
    HWND window{};
    std::vector<Shape> shapes;
    graphics::Mesh mesh;
    int lastX{}, lastY{};
    bool dragged{};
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
bool offscreen = false;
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
    if (offscreen) {
        SetWindowPos(f.window,nullptr,-24000,-24000,0,0,SWP_NOACTIVATE | SWP_NOZORDER | SWP_NOSIZE | SWP_SHOWWINDOW);
        return;
    }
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
    if (r.number() != 4) throw 1;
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
            c.parent = r.number();
            c.page = r.number();
            c.left = r.number();
            c.top = r.number();
            if (c.parent != -1 && (c.parent < f.first || c.parent >= f.end)) throw 1;
            if (c.kind == "MenuBar") f.menu = i;
            if (c.kind == "ToolBar") f.tools = i;
            if (c.kind == "StatusBar") f.status = i;
            if (c.kind == "MenuBar" || c.kind == "ToolBar" || c.kind == "TabControl") {
                size_t startAt = 0;
                while (startAt < c.text.size()) {
                    auto end = c.text.find(L'|',startAt);
                    c.entries.push_back(c.text.substr(startAt,end-startAt));
                    if (c.entries.size() > 128) throw 1;
                    if (end == std::wstring::npos) break;
                    startAt = end+1;
                }
                if (c.kind != "TabControl") c.value = -1;
            }
            int vertices = r.number();
            if (vertices < 0 || vertices > 200000) throw 1;
            if (vertices) {
                int lines = r.number(), faces = r.number();
                if (lines < 1 || lines > 600000 || faces < 0 || faces > 200000) throw 1;
                auto load = [&](auto &items, int count) {
                    auto size = count * sizeof(items[0]);
                    auto bytes = r.take(size);
                    if (size) {
                        items.resize(count);
                        memcpy(items.data(),bytes,size);
                    }
                };
                load(c.mesh.points,vertices);
                load(c.mesh.edges,lines);
                load(c.mesh.faces,faces);
                auto valid = [vertices](int i) { return i >= 0 && i < vertices; };
                for (auto p : c.mesh.points)
                    if (!(fabsf(p.x) <= 1.001f && fabsf(p.y) <= 1.001f && fabsf(p.z) <= 1.001f)) throw 1;
                for (auto e : c.mesh.edges) if (!valid(e.a) || !valid(e.b)) throw 1;
                for (auto t : c.mesh.faces) if (!valid(t.a) || !valid(t.b) || !valid(t.c)) throw 1;
            }
        }
        // Parent windows must exist first. Event indices still follow the source list.
        std::vector<bool> added(n,false);
        while (f.order.size() < (size_t)n) {
            auto before = f.order.size();
            for (int i = f.first; i < f.end; ++i) {
                int parent = widgets[i].parent;
                if (added[i-f.first] || (parent != -1 && !added[parent-f.first])) continue;
                f.order.push_back(i);
                added[i-f.first] = true;
            }
            if (before == f.order.size()) throw 1;
        }
    }
}
constexpr int menuBase = 2000, toolBase = 2200;
bool activePage(const Widget &c) {
    if (c.parent < 0) return true;
    const auto &p = widgets[c.parent];
    return p.kind != "TabControl" || p.value == c.page;
}
bool visible(const Widget &c) {
    if (!c.owner->visible) return false;
    for (auto p = &c; p; p = p->parent >= 0 ? &widgets[p->parent] : nullptr)
        if (!activePage(*p)) return false;
    return true;
}
bool enabled(const Widget &c) {
    for (auto p = &c; p; p = p->parent >= 0 ? &widgets[p->parent] : nullptr)
        if (!(p->flags & 1)) return false;
    return true;
}
void selectPage(Widget &tabs, int page) {
    if (page < 0 || page >= (int)tabs.entries.size()) return;
    tabs.value = page;
    if (TabCtrl_GetCurSel(tabs.window) != page) TabCtrl_SetCurSel(tabs.window,page);
    for (int i : tabs.owner->order) {
        auto &child = widgets[i];
        if (child.window && child.parent >= 0 && &widgets[child.parent] == &tabs)
            ShowWindow(child.window,child.page == page ? SW_SHOWNA : SW_HIDE);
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
            + ",\"visible\":" + (visible(w) ? "true" : "false")
            + ",\"enabled\":" + (enabled(w) ? "true" : "false") + "}";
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
        if (index < 0 || index >= (int)widgets.size() || !visible(widgets[index])) break;
        auto &c = widgets[index];
        if (action == 1) {
            if (arg < 0 || arg > 4*1024*1024) break;
            std::string text(arg, 0);
            if (!receive(text.data(), arg)) break;
            // Simulate a user edit so multiline controls also send EN_CHANGE.
            if (enabled(c)) {
                SendMessageW(c.window, EM_SETSEL, 0, -1);
                const auto input = wide(text.c_str());
                SendMessageW(c.window, EM_REPLACESEL, TRUE, (LPARAM)input.c_str());
            }
        } else if (action == 2) {
            if (enabled(c)) {
                if (c.kind == "Canvas" || c.kind == "Model3D") fire(index);
                else SendMessageW(c.window,BM_CLICK,0,0);
            }
        } else if (action == 3) {
            if (enabled(c)) {
                ui_set_value(c.id.c_str(),arg);
                if (c.kind != "Model3D") fire(index);
            }
        } else if (action == 5 && (c.kind == "MenuBar" || c.kind == "ToolBar")) {
            if (arg < 0 || arg >= (int)c.entries.size()) break;
            const int base = c.kind == "MenuBar" ? menuBase : toolBase;
            SendMessageW(c.owner->window, WM_COMMAND, base+arg, 0);
        } else break;
    }
}
void fire(int index) {
    if (!ready || index < 0 || index >= (int)widgets.size()) return;
    const auto &c = widgets[index];
    if ((c.handler.empty() && c.target.empty()) || !enabled(c)) return;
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
        c->lastY = (short)HIWORD(lp);
        c->dragged = false;
        return 0;
    case WM_MOUSEMOVE:
        if (GetCapture() == window && !c->mesh.points.empty()) {
            int x = (short)LOWORD(lp), y = (short)HIWORD(lp);
            if (!c->dragged && abs(x-c->lastX)+abs(y-c->lastY) < 3) return 0;
            c->dragged = true;
            c->mesh.yaw -= (x-c->lastX)*.012f;
            c->mesh.pitch -= (y-c->lastY)*.012f;
            c->lastX = x;
            c->lastY = y;
            InvalidateRect(window,nullptr,FALSE);
        }
        return 0;
    case WM_MOUSEWHEEL:
        if (c->mesh.points.empty()) break;
        c->mesh.zoom = std::clamp(c->mesh.zoom*powf(1.13f,GET_WHEEL_DELTA_WPARAM(wp)/120.f),.25f,5.f);
        InvalidateRect(window,nullptr,FALSE);
        return 0;
    case WM_RBUTTONUP:
        c->mesh.reset();
        InvalidateRect(window,nullptr,FALSE);
        return 0;
    case WM_LBUTTONUP:
        if (GetCapture() == window) {
            ReleaseCapture();
            if (!c->dragged) fire(GetDlgCtrlID(window) - 100);
        }
        return 0;
    case WM_ERASEBKGND: return 1;
    case WM_PRINTCLIENT:
    case WM_PAINT: {
        PAINTSTRUCT ps{};
        auto target = msg == WM_PAINT ? BeginPaint(window,&ps) : reinterpret_cast<HDC>(wp);
        RECT r{};
        GetClientRect(window,&r);
        auto buffer = CreateCompatibleDC(target);
        auto image = CreateCompatibleBitmap(target,r.right,r.bottom);
        auto dc = buffer && image ? buffer : target;
        auto saved = SaveDC(dc);
        if (dc == buffer) SelectObject(dc,image);
        FillRect(dc,&r,GetSysColorBrush(COLOR_WINDOW));
        SelectObject(dc,GetStockObject(DC_PEN));
        SelectObject(dc,GetStockObject(DC_BRUSH));
        SelectObject(dc,c->owner->font);
        SetBkMode(dc,TRANSPARENT);
        graphics::render(dc,r.right,r.bottom,c->mesh,c->value);
        for (const auto &s : c->shapes) {
            SetDCPenColor(dc,s.color);
            SetDCBrushColor(dc,s.color);
            int x = c->owner->px(s.x), y = c->owner->px(s.y);
            int a = c->owner->px(s.a), b = c->owner->px(s.b);
            switch (s.kind) {
                case Drawing::Rect: Rectangle(dc,x,y,x+a,y+b); break;
                case Drawing::Ellipse: Ellipse(dc,x,y,x+a,y+b); break;
                case Drawing::Line: MoveToEx(dc,x,y,nullptr); LineTo(dc,a,b); break;
                case Drawing::Text:
                    SetTextColor(dc,s.color);
                    TextOutW(dc,x,y,s.label.c_str(),(int)s.label.size());
                    break;
            }
        }
        if (dc == buffer) BitBlt(target,0,0,r.right,r.bottom,dc,0,0,SRCCOPY);
        RestoreDC(dc,saved);
        if (buffer) DeleteDC(buffer);
        if (image) DeleteObject(image);
        if (msg == WM_PAINT) EndPaint(window,&ps);
        return 0;
    }
    }
    return DefWindowProcW(window, msg, wp, lp);
}
// Child notifications stay on the form's normal dispatch path, including
// controls several levels deep. The window ID is the global event index + 100.
LRESULT CALLBACK containerProc(HWND w, UINT message, WPARAM wp, LPARAM lp, UINT_PTR id, DWORD_PTR data) {
    if (message == WM_COMMAND || message == WM_NOTIFY || message == WM_HSCROLL)
        return SendMessageW(reinterpret_cast<HWND>(data),message,wp,lp);
    if (message == WM_NCDESTROY) RemoveWindowSubclass(w,containerProc,id);
    return DefSubclassProc(w,message,wp,lp);
}
HMENU buildMenu(const Widget &c) {
    HMENU bar = CreateMenu();
    if (!bar) throw 1;
    std::vector<std::wstring> captions;
    for (int i = 0; i < (int)c.entries.size(); ++i) {
        const auto &entry = c.entries[i];
        auto pos = entry.find(L'>');
        auto heading = entry.substr(0,pos), text = entry.substr(pos+1);
        auto it = std::find(captions.begin(),captions.end(),heading);
        int group = (int)(it-captions.begin());
        if (it == captions.end()) {
            HMENU popup = CreatePopupMenu();
            if (!popup || !AppendMenuW(bar,MF_POPUP | (enabled(c) ? 0 : MF_GRAYED),(UINT_PTR)popup,heading.c_str())) {
                if (popup) DestroyMenu(popup);
                DestroyMenu(bar);
                throw 1;
            }
            captions.push_back(heading);
        }
        AppendMenuW(GetSubMenu(bar,group),text == L"-" ? MF_SEPARATOR : MF_STRING,menuBase+i,text.c_str());
    }
    return bar;
}
void buildTools(Widget &c) {
    SendMessageW(c.window,TB_BUTTONSTRUCTSIZE,sizeof(TBBUTTON),0);
    for (int i = 0; i < (int)c.entries.size(); ++i) {
        TBBUTTON button{};
        const auto &label = c.entries[i];
        if (label == L"-") button.fsStyle = BTNS_SEP;
        else {
            button.fsState = TBSTATE_ENABLED;
            button.fsStyle = BTNS_BUTTON | BTNS_AUTOSIZE | BTNS_SHOWTEXT;
            button.iBitmap = I_IMAGENONE;
            button.idCommand = toolBase+i;
            button.iString = (INT_PTR)label.c_str();
        }
        if (!SendMessageW(c.window,TB_ADDBUTTONSW,1,(LPARAM)&button)) throw 1;
    }
}
void makeControl(Widget &c, int index) {
    auto &k = c.kind;
    const wchar_t *cls = L"STATIC";
    DWORD style = WS_CHILD | WS_VISIBLE | WS_TABSTOP, ex = 0;
    if (k == "MenuBar") return;
    if (!(c.flags & 1)) style |= WS_DISABLED;
    if (!activePage(c)) style &= ~WS_VISIBLE;
    if (k == "GroupBox" || k == "Panel" || k == "TabControl") {
        ex = WS_EX_CONTROLPARENT;
        style |= WS_CLIPCHILDREN;
        if (k == "TabControl") cls = WC_TABCONTROLW;
        else {
            style &= ~WS_TABSTOP;
            if (k == "GroupBox") { cls = L"BUTTON"; style |= BS_GROUPBOX; }
            else { cls = L"ThreeUI.Panel"; }
        }
    } else if (k == "ToolBar" || k == "StatusBar") {
        style = (style & ~WS_TABSTOP) | CCS_NORESIZE | CCS_NOPARENTALIGN | CCS_NODIVIDER;
        if (k == "ToolBar") { cls = TOOLBARCLASSNAMEW; style |= TBSTYLE_FLAT | TBSTYLE_LIST; }
        else { cls = STATUSCLASSNAMEW; style |= SBARS_SIZEGRIP; }
    } else if (k == "Button" || k == "CheckBox" || k == "RadioButton") {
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
    HWND parent = c.parent < 0 ? c.owner->window : widgets[c.parent].window;
    c.window = CreateWindowExW(ex, cls, c.entries.empty() ? c.text.c_str() : L"", style, 0, 0, 1, 1, parent,
                               (HMENU)(INT_PTR)(100 + index), GetModuleHandleW(nullptr), &c);
    if (!c.window) throw 1;
    if (c.top && !SetWindowSubclass(c.window,containerProc,1,(DWORD_PTR)c.owner->window)) throw 1;
    if (k == "ToolBar") buildTools(c);
    if (k == "TabControl") {
        for (int i = 0; i < (int)c.entries.size(); ++i) {
            TCITEMW item{};
            item.mask = TCIF_TEXT;
            item.pszText = c.entries[i].data();
            if (TabCtrl_InsertItem(c.window,i,&item) == -1) throw 1;
        }
    }
    if (k == "StatusBar") SendMessageW(c.window,SB_SETTEXTW,0,(LPARAM)c.text.c_str());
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
int toolHeight(const Form &f) { return f.tools < 0 ? 0 : f.px(36); }
int statusHeight(const Form &f) { return f.status < 0 ? 0 : f.px(24); }
void resize(Form &f) {
    RECT client{};
    GetClientRect(f.window, &client);
    int top = toolHeight(f), bottom = statusHeight(f);
    // Deltas are measured from each container's original design size.
    for (int i : f.order) {
        auto &c = widgets[i];
        if (i == f.menu) continue;
        if (i == f.tools || i == f.status) {
            MoveWindow(c.window,0,i == f.tools ? 0 : client.bottom-bottom,client.right,i == f.tools ? top : bottom,TRUE);
            continue;
        }
        auto p = c.parent >= 0 ? &widgets[c.parent] : nullptr;
        int dx = p ? p->deltaX : client.right-f.px(f.width);
        int dy = p ? p->deltaY : client.bottom-top-bottom-f.px(f.height);
        int x = f.px(c.x) + ((c.flags & 8) ? dx : (c.flags & 16) ? dx / 2 : 0);
        int y = f.px(c.y) + ((c.flags & 32) ? dy : (c.flags & 64) ? dy / 2 : 0);
        int w = std::max(2,f.px(c.w) + ((c.flags & 2) ? dx : 0));
        int h = std::max(2,f.px(c.h) + ((c.flags & 4) ? dy : 0));
        c.deltaX = w-f.px(c.w);
        c.deltaY = h-f.px(c.h);
        if (c.kind == "ComboBox") h += f.px(180);
        MoveWindow(c.window,std::max(0,x)+(p ? f.px(p->left) : 0),std::max(0,y)+(p ? f.px(p->top) : top),w,h,TRUE);
    }
}
void updateFont(Form &f) {
    auto old = f.font;
    f.font = CreateFontW(-f.px(14), 0, 0, 0, FW_NORMAL, FALSE, FALSE, FALSE, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS,
                         CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY, DEFAULT_PITCH, L"Segoe UI");
    for (int i : f.order) {
        if (i != f.menu) SendMessageW(widgets[i].window, WM_SETFONT, (WPARAM)f.font, TRUE);
        if (i == f.tools) SendMessageW(widgets[i].window,TB_SETBUTTONSIZE,0,MAKELPARAM(f.px(44),f.px(30)));
    }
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
        int command = LOWORD(wp);
        if (command >= menuBase) {
            bool tool = command >= toolBase;
            int index = tool ? f->tools : f->menu;
            int entry = command-(tool ? toolBase : menuBase);
            if (index < 0) break;
            auto &c = widgets[index];
            if (entry >= (int)c.entries.size() || !enabled(c)) break;
            const auto &label = c.entries[entry];
            if (tool ? label == L"-" : label.ends_with(L">-")) break;
            c.value = entry;
            fire(index);
            return 0;
        }
        int index = command - 100;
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
        if (hdr && hdr->idFrom >= (UINT_PTR)(100+f->first) && hdr->idFrom < (UINT_PTR)(100+f->end)) {
            int index = (int)hdr->idFrom-100;
            auto &c = widgets[index];
            if (hdr->hwndFrom != c.window) break;
            if (hdr->code == DTN_DATETIMECHANGE) fire(index);
            if (hdr->code == TCN_SELCHANGE && c.kind == "TabControl") {
                selectPage(c,TabCtrl_GetCurSel(c.window));
                fire(index);
            }
        }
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
            SetWindowPos(w, nullptr, r->left, r->top, r->right - r->left, r->bottom - r->top, SWP_NOZORDER | SWP_NOACTIVATE);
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
    HMENU menu = f.menu < 0 ? nullptr : buildMenu(widgets[f.menu]);
    RECT r{0, 0, f.px(f.width), f.px(f.height)+toolHeight(f)+statusHeight(f)};
    DWORD style = WS_OVERLAPPEDWINDOW | WS_CLIPCHILDREN;
    AdjustWindowRectExForDpi(&r, style, menu != nullptr, 0, f.dpi);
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
    DWORD ex = offscreen ? WS_EX_NOACTIVATE : 0;
    f.window = CreateWindowExW(ex, L"ThreeUI.Form", f.caption.c_str(), style, x, y, r.right-r.left, r.bottom-r.top,
                               &f == primary ? nullptr : primary->window, menu, instance, &f);
    if (!f.window) throw 1;
    f.dpi = GetDpiForWindow(f.window);
    for (int i : f.order) makeControl(widgets[i], i);
    updateFont(f);
    resize(f);
}
} // namespace

int ui_run(ui_event handler) {
    try {
        callback = handler;
        offscreen = GetEnvironmentVariableW(L"THREESTUDIO_UI_TEST",nullptr,0) != 0;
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
        wc.lpfnWndProc = DefWindowProcW;
        wc.lpszClassName = L"ThreeUI.Panel";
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
    if (!c->entries.empty()) {
        if (c->value < 0 || c->value >= (int)c->entries.size()) return "";
        s = c->entries[c->value];
        if (c->kind == "MenuBar") s = s.substr(s.find(L'>')+1);
    } else if (c->kind == "StatusBar") s = c->text;
    else if (c->kind == "ListBox") {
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
    if (auto c = find(id)) {
        if (c->kind == "StatusBar") {
            c->text = wide(text);
            SendMessageW(c->window,SB_SETTEXTW,0,(LPARAM)c->text.c_str());
        } else if (c->entries.empty()) SetWindowTextW(c->window, wide(text).c_str());
    }
}
int ui_value(const char *id) {
    auto c = find(id);
    if (!c) return 0;
    auto &k = c->kind;
    if (!c->entries.empty() || k == "Model3D") return c->value;
    UINT msg = k == "Slider" ? TBM_GETPOS : k == "ProgressBar" ? PBM_GETPOS :
               k == "ListBox" ? LB_GETCURSEL : k == "ComboBox" ? CB_GETCURSEL :
               (k == "CheckBox" || k == "RadioButton") ? BM_GETCHECK : 0;
    return msg ? (int)SendMessageW(c->window, msg, 0, 0) : 0;
}
void ui_set_value(const char *id, int value) {
    auto c = find(id);
    if (!c) return;
    auto &k = c->kind;
    if (k == "Model3D" && value >= 0 && value <= 2) {
        c->value = value;
        InvalidateRect(c->window,nullptr,FALSE);
    }
    if (k == "TabControl") selectPage(*c,value);
    if (k == "Slider") SendMessageW(c->window, TBM_SETPOS, TRUE, value);
    if (k == "ProgressBar") SendMessageW(c->window, PBM_SETPOS, value, 0);
    if (k == "CheckBox" || k == "RadioButton") SendMessageW(c->window, BM_SETCHECK, value != 0, 0);
    if (k == "ComboBox") SendMessageW(c->window, CB_SETCURSEL, value, 0);
    if (k == "ListBox") SendMessageW(c->window, LB_SETCURSEL, value, 0);
}
int ui_enabled(const char *id) {
    auto c = find(id);
    return c && enabled(*c);
}
void ui_enable(const char *id, int on) {
    auto c = find(id);
    if (!c) return;
    c->flags = (c->flags & ~1) | (on ? 1 : 0);
    if (c->kind == "MenuBar") {
        auto menu = GetMenu(c->owner->window);
        for (int i = 0; i < GetMenuItemCount(menu); ++i)
            EnableMenuItem(menu,i,MF_BYPOSITION | (on ? MF_ENABLED : MF_GRAYED));
        DrawMenuBar(c->owner->window);
    } else EnableWindow(c->window,on);
}
void ui_focus(const char *id) {
    if (testing || offscreen) return;
    if (auto c = find(id); c && c->window && visible(*c)) SetFocus(c->window);
}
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
static void shape(const char *id, int x, int y, int a, int b, int rgb, Drawing kind, const char *text = nullptr) {
    if (auto c = find(id); c && c->shapes.size() < 100000 && (c->kind == "Canvas" || c->kind == "Model3D")) {
        auto coord = [](int n) { return std::clamp(n,-1000000,1000000); };
        c->shapes.push_back({coord(x),coord(y),coord(a),coord(b),RGB((rgb>>16)&255,(rgb>>8)&255,rgb&255),kind,wide(text)});
        InvalidateRect(c->window,nullptr,FALSE);
    }
}
void ui_line(const char *id, int x, int y, int a, int b, int rgb) { shape(id,x,y,a,b,rgb,Drawing::Line); }
void ui_rect(const char *id, int x, int y, int w, int h, int rgb) { shape(id,x,y,w,h,rgb,Drawing::Rect); }
void ui_ellipse(const char *id, int x, int y, int w, int h, int rgb) { shape(id,x,y,w,h,rgb,Drawing::Ellipse); }
void ui_draw_text(const char *id, int x, int y, const char *text, int rgb) { shape(id,x,y,0,0,rgb,Drawing::Text,text); }
