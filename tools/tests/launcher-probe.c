#define UNICODE
#include <windows.h>
static WCHAR target[32768], cwd[32768];
void WINAPI LauncherEntry(void)
{
    DWORD n=GetEnvironmentVariableW(L"HA_TEST_PROBE_OUTPUT",target,ARRAYSIZE(target));
    if (!n || n>=ARRAYSIZE(target)) ExitProcess(2);
    HANDLE f=CreateFileW(target,GENERIC_WRITE,FILE_SHARE_READ,NULL,CREATE_ALWAYS,FILE_ATTRIBUTE_NORMAL,NULL);
    if(f==INVALID_HANDLE_VALUE) ExitProcess(3);
    DWORD wrote; LPCWSTR args=GetCommandLineW();
    WriteFile(f,args,(DWORD)(lstrlenW(args)*sizeof(WCHAR)),&wrote,NULL);
    WriteFile(f,L"\n",sizeof(WCHAR),&wrote,NULL);
    n=GetCurrentDirectoryW(ARRAYSIZE(cwd),cwd);
    if(n && n<ARRAYSIZE(cwd)) WriteFile(f,cwd,n*sizeof(WCHAR),&wrote,NULL);
    CloseHandle(f); ExitProcess(0);
}
