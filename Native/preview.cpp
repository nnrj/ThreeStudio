#include <windows.h>
#include "ThreeUI.h"

static void ignoreEvent(int) {}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    return ui_run(ignoreEvent);
}
