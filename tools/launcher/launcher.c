#define UNICODE
#define _UNICODE
#include <windows.h>

static WCHAR path[32768];

static int Launch(void)
{
    PWSTR args = GetCommandLineW();
    if (*args == L'"') { ++args; while (*args && *args != L'"') ++args; if (*args) ++args; }
    else { while (*args && *args != L' ' && *args != L'\t') ++args; }
    while (*args == L' ' || *args == L'\t') ++args;
    DWORD count = GetModuleFileNameW(NULL, path, ARRAYSIZE(path));
    if (!count || count >= ARRAYSIZE(path)) goto failed;
    while (count && path[count - 1] != L'\\' && path[count - 1] != L'/') --count;
    if (!count || count + 24 >= ARRAYSIZE(path)) goto failed;
    path[count] = 0;
    lstrcatW(path, L"app\\HorizonArchive.exe");
    SIZE_T length = (SIZE_T)lstrlenW(path) + (SIZE_T)lstrlenW(args) + 5;
    if (length > 32767) goto failed;
    WCHAR *command = HeapAlloc(GetProcessHeap(), 0, length * sizeof(WCHAR));
    if (!command) goto failed;
    lstrcpyW(command, L"\""); lstrcatW(command, path); lstrcatW(command, L"\"");
    if (*args) { lstrcatW(command, L" "); lstrcatW(command, args); }
    STARTUPINFOW startup = { sizeof(startup) }, parent = { sizeof(parent) };
    PROCESS_INFORMATION process = { 0 };
    GetStartupInfoW(&parent);
    if (parent.dwFlags & STARTF_USESHOWWINDOW) { startup.dwFlags = STARTF_USESHOWWINDOW; startup.wShowWindow = parent.wShowWindow; }
    BOOL started = CreateProcessW(path, command, NULL, NULL, FALSE, 0, NULL, NULL, &startup, &process);
    HeapFree(GetProcessHeap(), 0, command);
    if (!started) goto failed;
    CloseHandle(process.hThread); CloseHandle(process.hProcess);
    return 0;
failed:
    MessageBoxW(NULL, L"Не удалось запустить приложение. Проверьте, что папка app находится рядом с этим файлом и архив распакован полностью.\n\nCould not start the application. Ensure the app folder is next to this file and the archive was fully extracted.", L"Horizon Archive", MB_OK | MB_ICONERROR);
    return 1;
}

void WINAPI LauncherEntry(void) { ExitProcess((UINT)Launch()); }
