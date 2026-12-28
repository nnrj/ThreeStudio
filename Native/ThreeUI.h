#pragma once

#ifdef __cplusplus
extern "C" {
#endif

// UI thread only. Strings are UTF-8. Copy borrowed text before the next ui_get_text call.
typedef void (*ui_event)(int index);
int ui_run(ui_event handler);
const char *ui_get_text(const char *id);
// ui_get_text also returns the current tab or last command caption.
// Set a StatusBar's message with ui_set_text.
void ui_set_text(const char *id, const char *text);
// TabControl uses a zero-based page. MenuBar and ToolBar return the last
// command index, including separators in the count (-1 before first use).
// Model3D uses 0 for wireframe, 1 for solid, 2 for solid with edges.
int ui_value(const char *id);
// A programmatic page change does not invoke its selection handler.
void ui_set_value(const char *id, int value);
void ui_enable(const char *id, int enabled);
int ui_enabled(const char *id);
void ui_focus(const char *id);
void ui_message(const char *text);
void ui_close(void);
// Forms are modeless. Hiding a secondary window preserves its controls.
void ui_show_form(const char *id);
void ui_hide_form(const char *id);
int ui_form_visible(const char *id);
// Coordinates are device-independent pixels, colours are 0xRRGGBB.
void ui_clear(const char *id);
void ui_line(const char *id, int x, int y, int x2, int y2, int rgb);
void ui_rect(const char *id, int x, int y, int width, int height, int rgb);
void ui_ellipse(const char *id, int x, int y, int width, int height, int rgb);
void ui_draw_text(const char *id, int x, int y, const char *text, int rgb);

#ifdef __cplusplus
}
#endif
