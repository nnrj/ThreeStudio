#include <windows.h>
#include "ThreeUI.h"

extern "C" void dispatch(int index);

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    return ui_run(dispatch);
}
