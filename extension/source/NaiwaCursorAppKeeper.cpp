#ifndef UNICODE
#define UNICODE
#endif
#ifndef _UNICODE
#define _UNICODE
#endif
#include <windows.h>
#include <shellapi.h>
#include <cwchar>
#include <map>
#include <set>
#include <string>

// The Windows cursor scheme has 17 slots. This companion recognizes a small,
// fixed set of extra cursor images only in the selected Office and browser apps.
namespace {
struct HookedThread { DWORD process; HHOOK hook; };
std::map<DWORD, HookedThread> g_hooks;
std::map<DWORD, bool> g_processes;
std::map<DWORD, DWORD> g_seen;
HINSTANCE g_module;
HOOKPROC g_callback;
DWORD g_session;
DWORD g_testThread;
DWORD g_testProcess;

bool IsAllowedProcess(DWORD pid) {
    if (g_testProcess && pid != g_testProcess) return false;
    auto cached = g_processes.find(pid);
    if (cached != g_processes.end()) return cached->second;
    bool allowed = false;
    DWORD session = 0;
    HANDLE process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
    if (process && ProcessIdToSessionId(pid, &session) && session == g_session) {
        BOOL wow64 = FALSE;
        wchar_t filename[MAX_PATH]{};
        DWORD length = ARRAYSIZE(filename);
        if (IsWow64Process(process, &wow64) && !wow64 &&
            QueryFullProcessImageNameW(process, 0, filename, &length)) {
            const wchar_t* base = wcsrchr(filename, L'\\');
            base = base ? base + 1 : filename;
            constexpr const wchar_t* names[] = {
                L"POWERPNT.EXE", L"WINWORD.EXE", L"EXCEL.EXE", L"OUTLOOK.EXE",
                L"chrome.exe", L"msedge.exe",
                L"Weixin.exe", L"WeChat.exe", L"WeChatAppEx.exe"
            };
            if (g_testProcess) allowed = true;
            for (const wchar_t* name : names)
                if (!_wcsicmp(base, name)) { allowed = true; break; }
        }
    }
    if (process) CloseHandle(process);
    g_processes[pid] = allowed;
    return allowed;
}

void AddWindow(HWND window) {
    DWORD process = 0;
    const DWORD thread = GetWindowThreadProcessId(window, &process);
    if (thread && process && IsAllowedProcess(process)) g_seen[thread] = process;
}
BOOL CALLBACK ChildWindow(HWND window, LPARAM) { AddWindow(window); return TRUE; }
BOOL CALLBACK TopWindow(HWND window, LPARAM) {
    AddWindow(window);
    EnumChildWindows(window, ChildWindow, 0);
    return TRUE;
}

void Refresh() {
    g_seen.clear();
    g_processes.clear(); // PIDs may be reused after a process exits.
    if (g_testThread) g_seen[g_testThread] = 0;
    else EnumWindows(TopWindow, 0);
    for (auto it = g_hooks.begin(); it != g_hooks.end();) {
        const auto found = g_seen.find(it->first);
        if (found == g_seen.end() || found->second != it->second.process) {
            UnhookWindowsHookEx(it->second.hook);
            it = g_hooks.erase(it);
        } else ++it;
    }
    for (const auto& item : g_seen) {
        if (g_hooks.contains(item.first)) continue;
        HHOOK hook = SetWindowsHookExW(WH_CALLWNDPROCRET, g_callback, g_module, item.first);
        if (hook) g_hooks[item.first] = {item.second, hook};
    }
}
} // namespace

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    int count = 0;
    wchar_t** args = CommandLineToArgvW(GetCommandLineW(), &count);
    if (args && count == 3 && !wcscmp(args[1], L"--test-thread"))
        g_testThread = wcstoul(args[2], nullptr, 10);
    if (args && count == 3 && !wcscmp(args[1], L"--test-pid"))
        g_testProcess = wcstoul(args[2], nullptr, 10);
    if (args) LocalFree(args);
    if (!ProcessIdToSessionId(GetCurrentProcessId(), &g_session)) return 2;

    HANDLE mutex = nullptr;
    if (!g_testThread && !g_testProcess) {
        mutex = CreateMutexW(nullptr, FALSE, L"Local\\NaiwaCursorAppKeeper-v1");
        if (!mutex || GetLastError() == ERROR_ALREADY_EXISTS) {
            if (mutex) CloseHandle(mutex);
            return 0;
        }
    }
    wchar_t dll[MAX_PATH]{};
    const DWORD length = GetModuleFileNameW(nullptr, dll, ARRAYSIZE(dll));
    if (!length || length >= ARRAYSIZE(dll)) return 3;
    wchar_t* slash = wcsrchr(dll, L'\\');
    if (!slash || static_cast<size_t>(slash - dll) + 20 >= ARRAYSIZE(dll)) return 3;
    wcscpy(slash + 1, L"NaiwaAppHook64.dll");
    g_module = LoadLibraryW(dll);
    if (!g_module) return 4;
    g_callback = reinterpret_cast<HOOKPROC>(GetProcAddress(g_module, "NaiwaAppCursorHook"));
    if (!g_callback) { FreeLibrary(g_module); return 5; }

    // A message queue is required for cross-process hooks on Windows.
    MSG message{};
    PeekMessageW(&message, nullptr, WM_USER, WM_USER, PM_NOREMOVE);
    bool running = true;
    while (running) {
        Refresh();
        const DWORD wait = MsgWaitForMultipleObjects(0, nullptr, FALSE, 3000, QS_ALLINPUT);
        if (wait == WAIT_OBJECT_0) {
            while (PeekMessageW(&message, nullptr, 0, 0, PM_REMOVE)) {
                if (message.message == WM_QUIT) { running = false; break; }
                TranslateMessage(&message);
                DispatchMessageW(&message);
            }
        }
    }
    for (const auto& item : g_hooks) UnhookWindowsHookEx(item.second.hook);
    FreeLibrary(g_module);
    if (mutex) CloseHandle(mutex);
    return 0;
}
