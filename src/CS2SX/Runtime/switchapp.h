#pragma once
#include <switch.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <limits.h>
#include <float.h>
#include <math.h>
#include "switchforms.h"
#include "cs2sx_gfx.h"   // 2D graphics on the GPU (deko3d) — src/rt_gfx.c

// Forward-declare the global pad state so stub headers can call padGetStyleSet.
// The actual definition lives in switchforms.c (emitted alongside SwitchApp_Run).
extern PadState g_cs2sx_pad;

#include "AudioStub.h"
#include "VibrationStub.h"
#include "MotionStub.h"
#include "SwkbdStub.h"
#include "SaveDataStub.h"
#include "HttpStub.h"
#include "FtpStub.h"

// ============================================================================
// Farb-Hilfsmakros (RGBA8888)
// ============================================================================

#define CS2SX_RGBA(r,g,b,a) (((u32)(a) << 24) | ((u32)(b) << 16) | ((u32)(g) << 8) | (u32)(r))
#define CS2SX_RGB(r,g,b)    CS2SX_RGBA(r,g,b,255)

#define COLOR_BLACK   CS2SX_RGB(0,   0,   0  )
#define COLOR_WHITE   CS2SX_RGB(255, 255, 255)
#define COLOR_RED     CS2SX_RGB(255, 0,   0  )
#define COLOR_GREEN   CS2SX_RGB(0,   200, 0  )
#define COLOR_BLUE    CS2SX_RGB(0,   0,   255)
#define COLOR_YELLOW  CS2SX_RGB(255, 255, 0  )
#define COLOR_CYAN    CS2SX_RGB(0,   255, 255)
// Fix 9: COLOR_MAGENTA war schon definiert, aber Color.Magenta fehlte im TypeRegistry-Mapping
#define COLOR_MAGENTA CS2SX_RGB(255, 0,   255)
#define COLOR_GRAY    CS2SX_RGB(128, 128, 128)
#define COLOR_DGRAY   CS2SX_RGB(64,  64,  64 )
#define COLOR_LGRAY   CS2SX_RGB(192, 192, 192)
#define COLOR_ORANGE  CS2SX_RGB(255, 165, 0  )

// Fix 9: Fehlende Farben
#define COLOR_PINK    CS2SX_RGB(255, 105, 180)
#define COLOR_PURPLE  CS2SX_RGB(128, 0,   128)
#define COLOR_BROWN   CS2SX_RGB(139, 69,  19 )
#define COLOR_TEAL    CS2SX_RGB(0,   128, 128)
#define COLOR_LIME    CS2SX_RGB(0,   255, 0  )
#define COLOR_NAVY    CS2SX_RGB(0,   0,   128)
#define COLOR_SILVER  CS2SX_RGB(192, 192, 192)
#define COLOR_MAROON  CS2SX_RGB(128, 0,   0  )
#define COLOR_OLIVE   CS2SX_RGB(128, 128, 0  )

// ============================================================================
// Fix 2: Math-Hilfsmakros
// ============================================================================

#ifndef MIN
#define MIN(a, b) ((a) < (b) ? (a) : (b))
#endif

#ifndef MAX
#define MAX(a, b) ((a) > (b) ? (a) : (b))
#endif

#ifndef CLAMP
#define CLAMP(v, lo, hi) ((v) < (lo) ? (lo) : ((v) > (hi) ? (hi) : (v)))
#endif

static inline int CS2SX_Sign(int x) { return (x > 0) - (x < 0); }

// ============================================================================
// String construction helpers (new string(char, count) / new string(char[], start, count))
// ============================================================================

static inline const char* CS2SX_RepeatChar(char c, int count)
{
    if (count <= 0) return "";
    int n = count;
    char* buf = CS2SX_StrAlloc((size_t)n);
    memset(buf, (unsigned char)c, (size_t)n);
    buf[n] = '\0';
    return buf;
}

static inline const char* CS2SX_SubstrFromChars(const char* arr, int start, int count)
{
    if (!arr || count <= 0) return "";
    int n = count;
    char* buf = CS2SX_StrAlloc((size_t)n);
    memcpy(buf, arr + start, (size_t)n);
    buf[n] = '\0';
    return buf;
}

// ============================================================================
// NULL-safe string comparison (CS2SX_strcmp_safe)
// ============================================================================

static inline int CS2SX_strcmp_safe(const char* a, const char* b) {
    if (!a && !b) return 0;
    if (!a) return -1;
    if (!b) return 1;
    return strcmp(a, b);
}

static inline int String_CompareIgnoreCase(const char* a, const char* b) {
    if (!a && !b) return 0;
    if (!a) return -1;
    if (!b) return 1;
    return strcasecmp(a, b);
}

// ============================================================================
// String_IsNullOrWhiteSpace — NULL + leer + nur Whitespace
// ============================================================================

static inline int String_IsNullOrWhiteSpace(const char* s) {
    if (!s) return 1;
    while (*s) {
        if ((unsigned char)*s > 0x20) return 0;
        s++;
    }
    return 1;
}

// ============================================================================
// Fix 3: Pseudo-Zufallszahlengenerator
// ============================================================================

extern unsigned int _cs2sx_rand_state;

static inline void CS2SX_Rand_Seed(unsigned int seed)
{
    _cs2sx_rand_state = seed ? seed : 12345u;
}

static inline int CS2SX_Rand_Next(int min_val, int max_val)
{
    if (max_val <= min_val) return min_val;
    _cs2sx_rand_state = _cs2sx_rand_state * 1664525u + 1013904223u;
    unsigned int r = (_cs2sx_rand_state >> 16) & 0x7FFFu;
    return min_val + (int)(r % (unsigned int)(max_val - min_val));
}

static inline int CS2SX_Rand_NextMax(int max_val)
{
    return CS2SX_Rand_Next(0, max_val);
}

static inline long long CS2SX_Rand_NextInt64(void)
{
    // Combine four 15-bit LCG outputs for a ~60-bit random value
    _cs2sx_rand_state = _cs2sx_rand_state * 1664525u + 1013904223u;
    long long a = (long long)((_cs2sx_rand_state >> 16) & 0x7FFF);
    _cs2sx_rand_state = _cs2sx_rand_state * 1664525u + 1013904223u;
    long long b = (long long)((_cs2sx_rand_state >> 16) & 0x7FFF);
    _cs2sx_rand_state = _cs2sx_rand_state * 1664525u + 1013904223u;
    long long c = (long long)((_cs2sx_rand_state >> 16) & 0x7FFF);
    _cs2sx_rand_state = _cs2sx_rand_state * 1664525u + 1013904223u;
    long long d = (long long)((_cs2sx_rand_state >> 16) & 0x7FFF);
    return (a << 45) | (b << 30) | (c << 15) | d;
}

static inline float CS2SX_Rand_Float(void)
{
    _cs2sx_rand_state = _cs2sx_rand_state * 1664525u + 1013904223u;
    return (float)(_cs2sx_rand_state & 0xFFFFu) / 65535.0f;
}

// ============================================================================
// Fix 15: Environment.Exit
// ============================================================================

static inline void Environment_Exit(int code)
{
    exit(code);
}

#define System_Exit(code) Environment_Exit(code)

// ============================================================================
// Fix 17: Color.WithAlpha
// ============================================================================

static inline u32 Color_WithAlpha(u32 color, u8 alpha)
{
    return (color & 0x00FFFFFFu) | ((u32)alpha << 24);
}

// ============================================================================
// SwitchApp
// ============================================================================

typedef struct SwitchApp SwitchApp;
struct SwitchApp
{
    Form form;
    u64  kDown;
    u64  kHeld;

    void (*OnInit) (SwitchApp* self);
    void (*OnFrame)(SwitchApp* self);
    void (*OnExit) (SwitchApp* self);
};

static inline void SwitchApp_Add(SwitchApp* self, Control* control)
{
    if (!self || !control) return;
    control->context = self;
    Form_Add(&self->form, control);
}

// ============================================================================
// Input / app state (defined in the generated switchforms.c)
// ============================================================================

extern PadState    g_cs2sx_pad;
extern u64         g_cs2sx_kDown;
extern u64         g_cs2sx_kHeld;
extern u64         g_cs2sx_kUp;
extern int         g_cs2sx_want_exit;   // set to break the main loop (clean exit)
extern int         g_cs2sx_has_romfs;   // 1 when the .nro embeds a romfs (build-time)
extern int         g_cs2sx_test_output; // 1: mirror stdout to svcOutputDebugString (runtime tests)
void CS2SX_InstallTestOutput(int console_active);

// Requests a clean exit of the app (the main loop breaks after the current frame;
// OnExit + cleanup still run). App.Quit() in C#.
// Vibration (rt_VibrationStub.c, linked only when the app rumbles).
__attribute__((weak)) void CS2SX_Vibration_Tick(void);
__attribute__((weak)) void CS2SX_Vibration_Stop(void);

static inline void CS2SX_App_Quit(void) { g_cs2sx_want_exit = 1; }

// Queues another homebrew .nro to be launched after this app exits (via the
// hbloader), then requests a clean exit. App.LaunchNro(path) in C#. The path is
// passed as argv[0]. No-op exit only if next-load isn't available (e.g. not run
// through the hbmenu) — then it just quits.
static inline void CS2SX_App_LaunchNro(const char* path)
{
    if (path && envHasNextLoad())
        envSetNextLoad(path, path);
    g_cs2sx_want_exit = 1;
}

// ============================================================================
// Extension Input
// ============================================================================

#define CS2SX_STICK_DEADZONE 3000

typedef struct { int x; int y; } CS2SX_StickPos;
typedef struct { int count; int x[10]; int y[10]; u32 id[10]; } CS2SX_TouchState;

static inline CS2SX_StickPos CS2SX_Input_GetStickLeft(PadState* pad)
{
    HidAnalogStickState raw = padGetStickPos(pad, 0);
    CS2SX_StickPos pos;
    pos.x = (raw.x > -CS2SX_STICK_DEADZONE && raw.x < CS2SX_STICK_DEADZONE) ? 0 : raw.x;
    pos.y = (raw.y > -CS2SX_STICK_DEADZONE && raw.y < CS2SX_STICK_DEADZONE) ? 0 : raw.y;
    return pos;
}

static inline CS2SX_StickPos CS2SX_Input_GetStickRight(PadState* pad)
{
    HidAnalogStickState raw = padGetStickPos(pad, 1);
    CS2SX_StickPos pos;
    pos.x = (raw.x > -CS2SX_STICK_DEADZONE && raw.x < CS2SX_STICK_DEADZONE) ? 0 : raw.x;
    pos.y = (raw.y > -CS2SX_STICK_DEADZONE && raw.y < CS2SX_STICK_DEADZONE) ? 0 : raw.y;
    return pos;
}

static inline CS2SX_StickPos _cs2sx_get_stick_left(void) { return CS2SX_Input_GetStickLeft(&g_cs2sx_pad); }
static inline CS2SX_StickPos _cs2sx_get_stick_right(void) { return CS2SX_Input_GetStickRight(&g_cs2sx_pad); }

// ── Several players (Input.IsDown(player, button), …) ───────────────────────────
// Player 0 … 7 = player 1 … 8 of the console; player 0 also reads the handheld
// controllers. Input.IsDown(button) without a player reads all of them together.
#define CS2SX_MAX_PLAYERS 8
extern PadState g_cs2sx_pads[CS2SX_MAX_PLAYERS];
extern u64      g_cs2sx_pDown[CS2SX_MAX_PLAYERS], g_cs2sx_pHeld[CS2SX_MAX_PLAYERS], g_cs2sx_pUp[CS2SX_MAX_PLAYERS];

static inline int CS2SX_PlayerOk(int p) { return p >= 0 && p < CS2SX_MAX_PLAYERS; }
static inline int CS2SX_Input_DownOf(int p, u64 b) { return CS2SX_PlayerOk(p) && (g_cs2sx_pDown[p] & b) != 0; }
static inline int CS2SX_Input_HeldOf(int p, u64 b) { return CS2SX_PlayerOk(p) && (g_cs2sx_pHeld[p] & b) != 0; }
static inline int CS2SX_Input_UpOf(int p, u64 b)   { return CS2SX_PlayerOk(p) && (g_cs2sx_pUp[p] & b) != 0; }
static inline CS2SX_StickPos CS2SX_Input_StickLeftOf(int p)
{
    CS2SX_StickPos none = { 0, 0 };
    return CS2SX_PlayerOk(p) ? CS2SX_Input_GetStickLeft(&g_cs2sx_pads[p]) : none;
}
static inline CS2SX_StickPos CS2SX_Input_StickRightOf(int p)
{
    CS2SX_StickPos none = { 0, 0 };
    return CS2SX_PlayerOk(p) ? CS2SX_Input_GetStickRight(&g_cs2sx_pads[p]) : none;
}
static inline int CS2SX_Input_IsConnected(int p) { return CS2SX_PlayerOk(p) && padIsConnected(&g_cs2sx_pads[p]); }
static inline int CS2SX_Input_ConnectedCount(void)
{
    int n = 0;
    for (int i = 0; i < CS2SX_MAX_PLAYERS; i++) n += padIsConnected(&g_cs2sx_pads[i]) ? 1 : 0;
    return n;
}

/// The console's controller screen (assign controllers to players). Returns the
/// number of players afterwards, or -1 when it could not be shown.
static inline int CS2SX_Input_ShowControllerSupport(int minPlayers, int maxPlayers)
{
    HidLaControllerSupportArg arg;
    hidLaCreateControllerSupportArg(&arg);
    if (maxPlayers < 1) maxPlayers = 1;
    if (maxPlayers > CS2SX_MAX_PLAYERS) maxPlayers = CS2SX_MAX_PLAYERS;
    if (minPlayers < 0) minPlayers = 0;
    if (minPlayers > maxPlayers) minPlayers = maxPlayers;
    arg.hdr.player_count_min = (s8)minPlayers;
    arg.hdr.player_count_max = (s8)maxPlayers;
    arg.hdr.enable_single_mode = maxPlayers == 1;
    HidLaControllerSupportResultInfo info = { 0 };
    // The console shows the dialog only when it is needed: when fewer than
    // minPlayers controllers are connected (otherwise it returns at once).
    Result rc = hidLaShowControllerSupport(&info, &arg);
    if (R_FAILED(rc)) return -1;
    return info.player_count;
}

static inline void CS2SX_Input_UpdatePlayers(void)
{
    for (int i = 0; i < CS2SX_MAX_PLAYERS; i++)
    {
        padUpdate(&g_cs2sx_pads[i]);
        g_cs2sx_pDown[i] = padGetButtonsDown(&g_cs2sx_pads[i]);
        g_cs2sx_pHeld[i] = padGetButtons(&g_cs2sx_pads[i]);
        g_cs2sx_pUp[i]   = padGetButtonsUp(&g_cs2sx_pads[i]);
    }
}

static inline int CS2SX_StickNorm(int raw)
{
    if (raw < 0)raw = -raw;
    if (raw < CS2SX_STICK_DEADZONE)return 0;
    int v = ((raw - CS2SX_STICK_DEADZONE) * 100) / (32767 - CS2SX_STICK_DEADZONE);
    return v > 100 ? 100 : v;
}

static inline CS2SX_TouchState CS2SX_Input_GetTouch(void)
{
    CS2SX_TouchState state = {0};
    HidTouchScreenState raw = { 0 };
    if (hidGetTouchScreenStates(&raw, 1) == 0) return state;
    int count = raw.count;if (count > 10)count = 10;state.count = count;
    for (int i = 0;i < count;i++) { state.x[i] = (int)raw.touches[i].x;state.y[i] = (int)raw.touches[i].y;state.id[i] = raw.touches[i].finger_id; }
    return state;
}

static inline int CS2SX_Touch_HitRect(CS2SX_TouchState* ts, int idx, int rx, int ry, int rw, int rh)
{
    if (!ts || idx < 0 || idx >= ts->count) return 0;
    return ts->x[idx] >= rx && ts->x[idx] < rx + rw && ts->y[idx] >= ry && ts->y[idx] < ry + rh;
}

// ============================================================================
// Extension System — Battery
// ============================================================================

typedef struct { int percent; bool charging; bool connected; } CS2SX_BatteryInfo;

static inline CS2SX_BatteryInfo CS2SX_GetBattery(void)
{
    CS2SX_BatteryInfo info = { 0, false, false };
    u32 chargePercent = 0;
    if (R_SUCCEEDED(psmGetBatteryChargePercentage(&chargePercent))) {
        info.percent = (int)chargePercent;
    } else {
        // psmGetBatteryChargePercentage can silently fail on some firmware/libnx versions;
        // psmGetRawBatteryChargePercentage is the more reliable alternative.
        double rawPercent = 0.0;
        if (R_SUCCEEDED(psmGetRawBatteryChargePercentage(&rawPercent))) {
            info.percent = (int)(rawPercent + 0.5);
            chargePercent = (u32)info.percent;
        }
    }
    PsmChargerType chargerType = PsmChargerType_Unconnected;
    if (R_SUCCEEDED(psmGetChargerType(&chargerType))) {
        info.connected = chargerType != PsmChargerType_Unconnected;
        info.charging = info.connected && chargePercent < 100;
    }
    return info;
}

// ============================================================================
// Extension System — Time
// ============================================================================

typedef struct { int hour; int minute; int second; } CS2SX_TimeInfo;

static inline CS2SX_TimeInfo CS2SX_GetTime(void)
{
    CS2SX_TimeInfo t = { 0, 0, 0 };
    time_t now = time(NULL);
    struct tm* lt = localtime(&now);
    if (lt) { t.hour = lt->tm_hour; t.minute = lt->tm_min; t.second = lt->tm_sec; }
    return t;
}

// ============================================================================
// Test bundle hook (rt_switchforms.c): non-null only in the test harness's bundle,
// where it ends one case's frame loop.
extern int (*g_cs2sx_bundle_hook)(void);

// SwitchApp_Run
// ============================================================================

static inline void SwitchApp_Run(SwitchApp* self)
{
    if (!self) return;

    // Mount romfs:/ only when the .nro embeds one. Calling romfsInit() without one is
    // harmless on hardware (error code) but crashes some emulators (Ryujinx).
    if (g_cs2sx_has_romfs) romfsInit();
    psmInitialize(); // battery service — must stay open for the app lifetime

    PadState pad;
    padConfigureInput(CS2SX_MAX_PLAYERS, HidNpadStyleSet_NpadStandard);
    padInitializeDefault(&pad);
    padInitialize(&g_cs2sx_pads[0], HidNpadIdType_No1, HidNpadIdType_Handheld);
    for (int i = 1; i < CS2SX_MAX_PLAYERS; i++)
        padInitialize(&g_cs2sx_pads[i], (HidNpadIdType)(HidNpadIdType_No1 + i));

    // The text console is up before OnInit, so Console.WriteLine there is visible.
    // An app that calls Graphics.Init() in OnInit switches to the GPU afterwards.
    consoleInit(NULL);
    CS2SX_InstallTestOutput(1);
    if (self->OnInit)
        self->OnInit(self);

    // Graphics mode: GPU swapchain at the output resolution (the console releases the
    // window first). If the GPU can't be brought up, fall back to the text console.
    int use_gfx = 0;
    if (g_gfx_init)
    {
        consoleExit(NULL);
        CS2SX_InstallTestOutput(0);   // no console behind stdout any more
        use_gfx = CS2SX_Gfx_Start();
        if (!use_gfx)
        {
            consoleInit(NULL);
            CS2SX_InstallTestOutput(1);
            printf("[cs2sx] GPU initialisation failed - running in text mode\n");
        }
    }
    if (!use_gfx)
        Form_InitFocus(&self->form);

    while (appletMainLoop())
    {
        cs2sx_frame_begin();
        if (CS2SX_Vibration_Tick) CS2SX_Vibration_Tick();   // ends Vibration.Pulse
        padUpdate(&pad);
        g_cs2sx_pad  = pad;
        self->kDown  = padGetButtonsDown(&pad);
        self->kHeld  = padGetButtons(&pad);
        g_cs2sx_kDown = self->kDown;
        g_cs2sx_kHeld = self->kHeld;
        g_cs2sx_kUp   = padGetButtonsUp(&pad);
        CS2SX_Input_UpdatePlayers();

        if (use_gfx)
        {
            CS2SX_Gfx_BeginFrame();          // clears to black
            Form_UpdateAll(&self->form, self->kDown, self->kHeld);
            if (self->OnFrame)
                self->OnFrame(self);
            Form_DrawAll(&self->form);
            CS2SX_Gfx_EndFrame();            // submit + present
        }
        else
        {
            // Forms controls are redrawn every frame; without controls the console
            // is a log and keeps what the app printed (also in OnInit).
            if (self->form.count > 0)
            {
                consoleClear();
                printf("\033[H\033[2J");
            }

            Form_UpdateAll(&self->form, self->kDown, self->kHeld);

            if (self->OnFrame)
                self->OnFrame(self);

            Form_DrawAll(&self->form);
            consoleUpdate(NULL);
        }

        if (self->kDown & HidNpadButton_Plus)
            break;
        if (g_cs2sx_want_exit)
            break;
        if (g_cs2sx_bundle_hook && g_cs2sx_bundle_hook())
            break;
    }

    if (self->OnExit)
        self->OnExit(self);

    // no rumble left running after the app
    if (CS2SX_Vibration_Stop) CS2SX_Vibration_Stop();

    Form_Free(&self->form);

    if (use_gfx)
        CS2SX_Gfx_Shutdown();
    else
        consoleExit(NULL);

    psmExit();
    if (g_cs2sx_has_romfs) romfsExit();   // paired with romfsInit() at startup — avoids leaking the mount
}
