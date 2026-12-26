#pragma once

#ifdef __cplusplus
extern "C" {
#endif

// UI thread only. Strings are UTF-8. Copy borrowed text before the next ui_get_text call.
typedef void (*ui_event)(int index);
int ui_run(ui_event handler);
const char *ui_get_text(const char *id);
void ui_set_text(const char *id, const char *text);
int ui_value(const char *id);
void ui_set_value(const char *id, int value);
void ui_enable(const char *id, int enabled);
void ui_focus(const char *id);
void ui_message(const char *text);
void ui_close(void);
// Coordinates are device-independent pixels, colours are 0xRRGGBB.
void ui_clear(const char *id);
void ui_line(const char *id, int x, int y, int x2, int y2, int rgb);
void ui_rect(const char *id, int x, int y, int width, int height, int rgb);

#ifdef __cplusplus
}
#endif
