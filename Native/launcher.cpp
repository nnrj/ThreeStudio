#include <windows.h>
#include <string>

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    wchar_t path[32768]{};
    GetModuleFileNameW(nullptr, path, ARRAYSIZE(path));
    std::wstring dir(path);
    dir.resize(dir.find_last_of(L'\\'));
#ifdef PYTHON
    std::wstring command = L"pythonw.exe -I \"" + dir + L"\\app.py\"";
    auto missing = L"Python 3 x64 (pythonw.exe) is required.";
#else
    std::wstring command = L"javaw.exe --enable-native-access=ALL-UNNAMED -cp \"" + dir + L"\" App";
    auto missing = L"Java 22+ x64 (javaw.exe) is required.";
#endif
    STARTUPINFOW si{sizeof(si)};
    PROCESS_INFORMATION pi{};
    if (!CreateProcessW(nullptr, command.data(), nullptr, nullptr, FALSE, 0, nullptr,
                        dir.c_str(), &si, &pi)) {
        MessageBoxW(nullptr, missing, L"ThreeUI", MB_ICONERROR);
        return 1;
    }
    CloseHandle(pi.hThread);
    WaitForSingleObject(pi.hProcess, INFINITE);
    DWORD result = 1;
    GetExitCodeProcess(pi.hProcess, &result);
    CloseHandle(pi.hProcess);
    return (int)result;
}
