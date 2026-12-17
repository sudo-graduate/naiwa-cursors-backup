#define UNICODE
#define _UNICODE
#include <windows.h>
#include <cwchar>
#include "CursorFingerprint.hpp"

// Loaded only into application threads selected by the companion process.
// Unrecognized cursors are left to the application.
namespace {

enum ExtraRole {
    OfficeMove, OfficeRotate, FormatPainter, Eraser, Eyedropper, Copy,
    Grabbing, ZoomIn, ZoomOut, RowSelect, ColumnSelect, VerticalText, Alias,
    Grab, Cell, ColumnResize, RowResize, SelectionBar, AutoScrollBoth, Up, Unavailable,
    ScrollLeft, ScrollNorthwest, ScrollNortheast, ScrollSouthwest, ScrollSoutheast,
    CellSelect, WordHideWhitespace, WordShowWhitespace, LinkSelect,
    Count
};

constexpr const wchar_t* kFiles[] = {
    L"extras\\office-move.cur", L"extras\\office-rotate.cur", L"extras\\format-painter.cur",
    L"extras\\eraser.cur", L"extras\\eyedropper.cur", L"extras\\copy.cur",
    L"extras\\grabbing.cur", L"extras\\zoom-in.cur", L"extras\\zoom-out.cur",
    L"extras\\row-select.cur", L"extras\\column-select.cur", L"extras\\vertical-text.cur",
    L"extras\\alias-link.cur", L"move.cur", L"precision_select.cur", L"horizontal_resize.cur",
    L"vertical_resize.cur", L"normal_select.cur", L"extras\\office-move.cur",
    L"alternate_select.cur", L"unavailable.cur", L"extras\\scroll-left.cur",
    L"extras\\scroll-northwest.cur", L"extras\\scroll-northeast.cur",
    L"extras\\scroll-southwest.cur", L"extras\\scroll-southeast.cur",
    L"extras\\cell-select.cur", L"extras\\word-hide-whitespace.cur",
    L"extras\\word-show-whitespace.cur", L"link_select.cur"
};
static_assert(ARRAYSIZE(kFiles) == Count);

struct CachedCursor { int role, width, height; HCURSOR cursor; };
CachedCursor g_cursors[128]{};
size_t g_cursorCount;
SRWLOCK g_cursorLock = SRWLOCK_INIT;

bool NaiwaActive() {
    wchar_t value[64]{};
    DWORD bytes = sizeof(value);
    return RegGetValueW(HKEY_CURRENT_USER, L"Control Panel\\Cursors", nullptr,
                        RRF_RT_REG_SZ, nullptr, value, &bytes) == ERROR_SUCCESS &&
           wcscmp(value, L"NaiwaCursors") == 0;
}

void DeleteIconBitmaps(ICONINFOEXW& icon) {
    if (icon.hbmMask) DeleteObject(icon.hbmMask);
    if (icon.hbmColor) DeleteObject(icon.hbmColor);
}

bool CursorDimensions(const ICONINFOEXW& icon, int& width, int& height) {
    BITMAP bitmap{};
    const HBITMAP pixels = icon.hbmColor ? icon.hbmColor : icon.hbmMask;
    if (!pixels || !GetObjectW(pixels, sizeof(bitmap), &bitmap)) return false;
    width = bitmap.bmWidth;
    height = icon.hbmColor ? bitmap.bmHeight : bitmap.bmHeight / 2;
    return width > 0 && height > 0 && width <= 256 && height <= 256;
}

bool IsStandardCursor(HCURSOR cursor) {
    constexpr WORD ids[] = {32512,32513,32514,32515,32516,32631,32642,32643,32644,
                            32645,32646,32648,32649,32650,32651,32671,32672};
    for (WORD id : ids)
        if (cursor == LoadCursorW(nullptr, MAKEINTRESOURCEW(id))) return true;
    return false;
}

int AutoScrollRole(HCURSOR cursor) {
    constexpr struct { WORD id; int role; } mapping[] = {
        {32652, RowResize}, {32653, ColumnResize}, {32654, AutoScrollBoth},
        {32655, Up}, {32656, ColumnSelect}, {32657, ScrollLeft}, {32658, RowSelect},
        {32659, ScrollNorthwest}, {32660, ScrollNortheast},
        {32661, ScrollSouthwest}, {32662, ScrollSoutheast}
    };
    for (const auto& entry : mapping)
        if (cursor == LoadCursorW(nullptr, MAKEINTRESOURCEW(entry.id))) return entry.role;
    return -1;
}

int OartRole(WORD id) {
    switch (id) {
        case 2014: return SelectionBar;
        case 2026: return Unavailable;
        case 2048: case 2049: case 2050: return OfficeMove;
        case 2054: return RowResize;
        case 2053: return ColumnResize;
        case 2030: case 2031: case 2032: return OfficeRotate;
        case 2027: case 2028: case 2029: return FormatPainter;
        case 2041: case 2055: return Eraser;
        case 2066: return Eyedropper;
        case 2025: return Copy;
        default: return -1;
    }
}

int WordRole(WORD id) {
    switch (id) {
        case 1010: return ColumnSelect;
        case 1020: return Copy;
        case 1030: case 1340: case 1427: case 1428: return OfficeMove;
        case 1140: case 1423: return SelectionBar;
        case 1150: return RowResize;
        case 1151: return ColumnResize;
        case 1190: return LinkSelect;
        case 1200: case 1210: case 1220: case 1225: case 1380: case 1440: return FormatPainter;
        case 1270: return ZoomIn;
        case 1310: return ZoomOut;
        case 1370: return VerticalText;
        case 1424: case 1425: case 1426: return OfficeRotate;
        case 1449: return Eraser;
        case 1460: return CellSelect;
        case 1461: return WordShowWhitespace;
        case 1462: return WordHideWhitespace;
        case 1464: return Grab;
        case 1465: return Grabbing;
        case 1471: return Eyedropper;
        default: return -1;
    }
}

bool OfficeProcess() {
    wchar_t test[2];
    if (GetEnvironmentVariableW(L"NAIWA_CURSOR_EXTRAS_TEST", test, ARRAYSIZE(test))) return true;
    wchar_t path[MAX_PATH]{};
    if (!GetModuleFileNameW(nullptr, path, ARRAYSIZE(path))) return false;
    const wchar_t* base = wcsrchr(path, L'\\');
    base = base ? base + 1 : path;
    return !_wcsicmp(base, L"POWERPNT.EXE") || !_wcsicmp(base, L"WINWORD.EXE") ||
           !_wcsicmp(base, L"EXCEL.EXE") || !_wcsicmp(base, L"OUTLOOK.EXE");
}

bool MatchesOfficeResource(HCURSOR cursor, const ICONINFOEXW& icon, bool wordResource) {
    int width, height;
    if (!CursorDimensions(icon, width, height)) return false;
    HMODULE module = GetModuleHandleW(wordResource ? L"wwlib.dll" : L"oart.dll");
    bool mustFree = false;
    if (!module) {
        // The isolated test opens the same signed Office resource as data.
        wchar_t test[2];
        if (!GetEnvironmentVariableW(L"NAIWA_CURSOR_EXTRAS_TEST", test, ARRAYSIZE(test))) return false;
        const wchar_t* path = wordResource
            ? L"C:\\Program Files\\Microsoft Office\\Root\\Office16\\wwlib.dll"
            : L"C:\\Program Files\\Microsoft Office\\Root\\Office16\\oart.dll";
        module = LoadLibraryExW(path, nullptr, LOAD_LIBRARY_AS_DATAFILE);
        mustFree = module != nullptr;
    }
    if (!module) return false;
    HCURSOR expected = static_cast<HCURSOR>(LoadImageW(module, MAKEINTRESOURCEW(icon.wResID),
                                                       IMAGE_CURSOR, width, height, 0));
    Fingerprint a, b;
    const bool matches = expected && GetFingerprint(cursor, a) && GetFingerprint(expected, b) && a == b;
    if (expected) DestroyCursor(expected);
    if (mustFree) FreeLibrary(module);
    return matches;
}

int RecognizedExtra(HCURSOR cursor, const ICONINFOEXW& icon) {
    if (OfficeProcess() && icon.wResID) {
        const int wordRole = WordRole(icon.wResID);
        if (wordRole >= 0 && MatchesOfficeResource(cursor, icon, true)) return wordRole;
        const int oartRole = OartRole(icon.wResID);
        if (oartRole >= 0 && MatchesOfficeResource(cursor, icon, false)) return oartRole;
    }

    Fingerprint fingerprint;
    Role role = Role::Unknown;
    if (icon.szModName[0] && (icon.wResID || icon.szResName[0])) {
        HMODULE module = nullptr;
        if (GetModuleHandleExW(0, icon.szModName, &module)) {
            const wchar_t* name = icon.wResID ? MAKEINTRESOURCEW(icon.wResID) : icon.szResName;
            HCURSOR normalized = static_cast<HCURSOR>(LoadImageW(module, name, IMAGE_CURSOR, 32, 32, 0));
            if (normalized && GetFingerprint(normalized, fingerprint)) role = RecognizeFingerprint(fingerprint);
            if (normalized) DestroyCursor(normalized);
            FreeLibrary(module);
        }
    }
    if (role == Role::Unknown && GetFingerprint(cursor, fingerprint)) role = RecognizeFingerprint(fingerprint);
    if (role == Role::Unknown && GetColorBitmapFingerprint(cursor, fingerprint)) role = RecognizeColorFingerprint(fingerprint);
    switch (role) {
        case Role::Grab: return Grab;
        case Role::Grabbing: return Grabbing;
        case Role::Cell: return Cell;
        case Role::Copy: return Copy;
        case Role::Alias: return Alias;
        case Role::ZoomIn: return ZoomIn;
        case Role::ZoomOut: return ZoomOut;
        case Role::ColResize: return ColumnResize;
        case Role::RowResize: return RowResize;
        case Role::VerticalText: return VerticalText;
        case Role::SelectionBar: return SelectionBar;
        case Role::RowSelect: return RowSelect;
        case Role::ColSelect: return ColumnSelect;
        case Role::DragMove: return OfficeMove;
        default: return -1;
    }
}

HCURSOR Replacement(int role) {
    HCURSOR arrow = LoadCursorW(nullptr, IDC_ARROW);
    ICONINFOEXW info{};
    info.cbSize = sizeof(info);
    int width = GetSystemMetrics(SM_CXCURSOR), height = GetSystemMetrics(SM_CYCURSOR);
    if (arrow && GetIconInfoExW(arrow, &info)) {
        CursorDimensions(info, width, height);
        DeleteIconBitmaps(info);
    }
    if (width < 1 || height < 1 || width > 256 || height > 256) return nullptr;
    wchar_t root[MAX_PATH]{};
    const DWORD test = GetEnvironmentVariableW(L"NAIWA_CURSOR_ROOT_TEST", root, ARRAYSIZE(root));
    if (!test || test >= ARRAYSIZE(root)) {
        wchar_t local[MAX_PATH]{};
        if (!GetEnvironmentVariableW(L"LOCALAPPDATA", local, ARRAYSIZE(local))) return nullptr;
        if (swprintf(root, ARRAYSIZE(root), L"%ls\\Microsoft\\Windows\\Cursors\\NaiwaCursors", local) < 0)
            return nullptr;
    }
    wchar_t file[MAX_PATH]{};
    if (swprintf(file, ARRAYSIZE(file), L"%ls\\%ls", root, kFiles[role]) < 0) return nullptr;

    AcquireSRWLockExclusive(&g_cursorLock);
    HCURSOR result = nullptr;
    for (size_t index = 0; index < g_cursorCount; ++index)
        if (g_cursors[index].role == role && g_cursors[index].width == width &&
            g_cursors[index].height == height) result = g_cursors[index].cursor;
    if (!result && g_cursorCount < ARRAYSIZE(g_cursors)) {
        result = static_cast<HCURSOR>(LoadImageW(nullptr, file, IMAGE_CURSOR, width, height, LR_LOADFROMFILE));
        if (result) g_cursors[g_cursorCount++] = {role, width, height, result};
    }
    ReleaseSRWLockExclusive(&g_cursorLock);
    return result;
}

} // namespace

extern "C" __declspec(dllexport) LRESULT CALLBACK NaiwaAppCursorHook(int code, WPARAM wparam, LPARAM lparam) {
    const LRESULT next = CallNextHookEx(nullptr, code, wparam, lparam);
    if (code < 0 || !lparam) return next;
    // Chromium sometimes sets its cursor after WM_SETCURSOR returns. Observe
    // subsequent messages as well, but do expensive identification only when
    // this thread's cursor changes and the pointer is over this thread.
    static thread_local HCURSOR lastSeen = nullptr;
    static thread_local bool inHook = false;
    if (inHook) return next;
    struct Guard { bool& flag; explicit Guard(bool& value) : flag(value) { flag = true; }
                   ~Guard() { flag = false; } } guard(inHook);
    HCURSOR current = GetCursor();
    if (!current) { lastSeen = nullptr; return next; }
    if (current == lastSeen) return next;
    wchar_t hiddenTest[2];
    if (!GetEnvironmentVariableW(L"NAIWA_CURSOR_ALLOW_HIDDEN_TEST", hiddenTest, ARRAYSIZE(hiddenTest))) {
        POINT point{};
        if (!GetCursorPos(&point)) return next;
        const HWND hovered = WindowFromPoint(point);
        if (!hovered || GetWindowThreadProcessId(hovered, nullptr) != GetCurrentThreadId()) {
            lastSeen = nullptr;
            return next;
        }
    }
    lastSeen = current;
    if (IsStandardCursor(current)) return next;
    int role = AutoScrollRole(current);
    if (role < 0) {
        ICONINFOEXW icon{};
        icon.cbSize = sizeof(icon);
        if (!GetIconInfoExW(current, &icon)) return next;
        if (!icon.fIcon) role = RecognizedExtra(current, icon);
        DeleteIconBitmaps(icon);
    }
    if (role >= 0 && NaiwaActive()) {
        HCURSOR replacement = Replacement(role);
        if (replacement) { SetCursor(replacement); lastSeen = replacement; }
    }
    return next;
}

BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID reserved) {
    (void)instance; (void)reason; (void)reserved;
    return TRUE;
}
