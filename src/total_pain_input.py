"""Foreground-gated keyboard/mouse routing, F10 overlay coordination, and input-mode tracking.

No global keyboard hooks (no SetWindowsHookEx) and no keystroke logging:
we only poll specific navigation/activity virtual keys via GetAsyncKeyState
while the target game window (or its overlay) is the Windows foreground window.
"""
import ctypes
from ctypes import wintypes
import json
import math
import os
from pathlib import Path
import threading
import time

# GameInput gamepad button bits (matching total_pain_panel.py / TpPadState)
PAD_A = 0x4
PAD_B = 0x8
PAD_X = 0x10
PAD_Y = 0x20
PAD_UP = 0x40
PAD_DOWN = 0x80
PAD_LEFT = 0x100
PAD_RIGHT = 0x200
PAD_LB = 0x400
PAD_RB = 0x800
PAD_LS = 0x1000
PAD_RS = 0x2000

# Internal bitmask for menu/activity/overlay keys polled when game window is focused
KB_F3 = 1 << 0
KB_UP = 1 << 1
KB_DOWN = 1 << 2
KB_LEFT = 1 << 3
KB_RIGHT = 1 << 4
KB_ENTER = 1 << 5
KB_BACK = 1 << 6
KB_ALT = 1 << 7
KB_ACTIVITY = 1 << 8  # WASD / Space / Q / Tab / C / LMB / RMB
KB_F10 = 1 << 9       # Runner built-in settings overlay (LarpCity & Vodka)
KB_ESC = 1 << 10      # Escape closes/backs out of runner overlays

# Win32 virtual key codes
VK_LBUTTON = 0x01
VK_RBUTTON = 0x02
VK_MBUTTON = 0x04
VK_XBUTTON1 = 0x05
VK_XBUTTON2 = 0x06
VK_BACK = 0x08
VK_TAB = 0x09
VK_RETURN = 0x0D
VK_SHIFT = 0x10
VK_CONTROL = 0x11
VK_MENU = 0x12
VK_ESCAPE = 0x1B
VK_SPACE = 0x20
VK_LEFT = 0x25
VK_UP = 0x26
VK_RIGHT = 0x27
VK_DOWN = 0x28
VK_A = 0x41
VK_C = 0x43
VK_D = 0x44
VK_E = 0x45
VK_F = 0x46
VK_Q = 0x51
VK_R = 0x52
VK_S = 0x53
VK_W = 0x57
VK_X = 0x58
VK_F3 = 0x72
VK_F10 = 0x79

_NAV_VKS = (
    (VK_F3, KB_F3),
    (VK_UP, KB_UP),
    (VK_DOWN, KB_DOWN),
    (VK_LEFT, KB_LEFT),
    (VK_RIGHT, KB_RIGHT),
    (VK_RETURN, KB_ENTER),
    (VK_BACK, KB_BACK),
    (VK_MENU, KB_ALT),
    (VK_F10, KB_F10),
    (VK_ESCAPE, KB_ESC),
)
_ACTIVITY_VKS = (
    VK_W, VK_A, VK_S, VK_D, VK_SPACE, VK_Q, VK_C, VK_TAB,
    VK_R, VK_E, VK_F, VK_X, VK_SHIFT, VK_CONTROL,
    VK_LBUTTON, VK_RBUTTON, VK_MBUTTON, VK_XBUTTON1, VK_XBUTTON2,
)
_ALT_BLOCKED_BITS = KB_F3 | KB_ENTER | KB_F10 | KB_ESC | KB_BACK

# Map keyboard menu bits to the runner-emulated pad bits they can also raise
_KB_TO_PAD = (
    (KB_UP, PAD_UP, "up"),
    (KB_DOWN, PAD_DOWN, "down"),
    (KB_LEFT, PAD_LEFT, "left"),
    (KB_RIGHT, PAD_RIGHT, "right"),
    (KB_ENTER, PAD_A, "confirm"),
    (KB_BACK, PAD_B, "back"),
)


class _XInputGamepad(ctypes.Structure):
    _fields_ = [
        ("wButtons", wintypes.WORD),
        ("bLeftTrigger", ctypes.c_ubyte),
        ("bRightTrigger", ctypes.c_ubyte),
        ("sThumbLX", ctypes.c_short),
        ("sThumbLY", ctypes.c_short),
        ("sThumbRX", ctypes.c_short),
        ("sThumbRY", ctypes.c_short),
    ]


class _XInputState(ctypes.Structure):
    _fields_ = [
        ("dwPacketNumber", wintypes.DWORD),
        ("Gamepad", _XInputGamepad),
    ]


class _CursorInfo(ctypes.Structure):
    _fields_ = [
        ("cbSize", wintypes.DWORD),
        ("flags", wintypes.DWORD),
        ("hCursor", wintypes.HANDLE),
        ("ptScreenPos", wintypes.POINT),
    ]


def _load_xinput():
    for name in ("xinput1_4", "xinput1_3", "xinput9_1_0"):
        try:
            lib = ctypes.WinDLL(name)
            fn = lib.XInputGetState
            fn.argtypes = [wintypes.DWORD, ctypes.POINTER(_XInputState)]
            fn.restype = wintypes.DWORD
            return fn
        except OSError:
            continue
    return None


class Win32InputProbe:
    """Foreground-HWND-gated Win32 keyboard/mouse + physical XInput probe."""

    def __init__(self):
        self._u32 = ctypes.WinDLL("user32", use_last_error=True)
        self._u32.GetForegroundWindow.restype = wintypes.HWND
        self._u32.IsIconic.argtypes = [wintypes.HWND]
        self._u32.IsWindowVisible.argtypes = [wintypes.HWND]
        self._u32.GetWindowThreadProcessId.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.DWORD)]
        self._u32.GetWindowThreadProcessId.restype = wintypes.DWORD
        self._u32.GetAsyncKeyState.argtypes = [ctypes.c_int]
        self._u32.GetAsyncKeyState.restype = ctypes.c_short
        self._u32.GetCursorPos.argtypes = [ctypes.POINTER(wintypes.POINT)]
        self._u32.GetCursorPos.restype = wintypes.BOOL
        self._u32.GetCursorInfo.argtypes = [ctypes.POINTER(_CursorInfo)]
        self._u32.GetCursorInfo.restype = wintypes.BOOL
        self._xinput = _load_xinput()
        self._poll_lock = threading.Lock()
        self._poll_stop = threading.Event()
        self._poll_thread = None
        self._poll_focused = False
        self._poll_prev = 0
        self._poll_down = 0
        self._poll_edges = 0

    def start_poller(self, hwnd_provider, hz=120):
        """Start a lightweight foreground-HWND-gated edge-latching keyboard poller (no hooks)."""
        if self._poll_thread is not None and self._poll_thread.is_alive():
            return
        self._poll_stop.clear()
        interval = max(0.004, 1.0 / float(hz))

        def _loop():
            while not self._poll_stop.is_set():
                try:
                    game_hwnd, ov_hwnd = hwnd_provider()
                    focused = self.is_focused(game_hwnd, ov_hwnd)
                    if not focused:
                        with self._poll_lock:
                            self._poll_focused = False
                            self._poll_prev = 0
                            self._poll_down = 0
                            self._poll_edges = 0
                    else:
                        cur = self.poll_keyboard()
                        with self._poll_lock:
                            if not self._poll_focused:
                                # Absorb keys already held when window gains focus
                                self._poll_focused = True
                                self._poll_prev = cur
                                self._poll_down = cur
                                self._poll_edges = 0
                            else:
                                rising = cur & ~self._poll_prev
                                if cur & KB_ALT:
                                    rising &= ~_ALT_BLOCKED_BITS
                                self._poll_edges |= rising
                                self._poll_prev = cur
                                self._poll_down = cur
                except Exception:
                    # The panel can still use the synchronous keyboard path.
                    return
                time.sleep(interval)

        self._poll_thread = threading.Thread(target=_loop, daemon=True, name="tp_kb_poll")
        self._poll_thread.start()

    def stop_poller(self):
        self._poll_stop.set()

    def consume_keyboard(self, game_hwnd, overlay_hwnd=None):
        """Return (focused, kb_down, kb_edges). Uses latched edges when poller is active."""
        if self._poll_thread is not None and self._poll_thread.is_alive():
            live_focused = self.is_focused(game_hwnd, overlay_hwnd)
            with self._poll_lock:
                if not live_focused:
                    self._poll_focused = False
                    self._poll_prev = 0
                    self._poll_down = 0
                    self._poll_edges = 0
                    return False, 0, 0
                if not self._poll_focused:
                    cur = self.poll_keyboard()
                    self._poll_focused = True
                    self._poll_prev = cur
                    self._poll_down = cur
                    self._poll_edges = 0
                    return True, cur, 0
                down = self._poll_down
                edges = self._poll_edges
                self._poll_edges = 0
                return True, down, edges
        focused = self.is_focused(game_hwnd, overlay_hwnd)
        return focused, (self.poll_keyboard() if focused else 0), None

    def is_focused(self, game_hwnd, overlay_hwnd=None):
        if not game_hwnd or self._u32.IsIconic(game_hwnd) or not self._u32.IsWindowVisible(game_hwnd):
            return False
        fg = self._u32.GetForegroundWindow()
        if not fg:
            return False
        if fg == game_hwnd or (bool(overlay_hwnd) and fg == overlay_hwnd):
            return True
        # Also accept sibling windows owned by the same game process (e.g. ultrawide
        # backdrop / secondary viewport windows created by Vodka or LarpCity).
        gp = wintypes.DWORD()
        fp = wintypes.DWORD()
        self._u32.GetWindowThreadProcessId(game_hwnd, ctypes.byref(gp))
        self._u32.GetWindowThreadProcessId(fg, ctypes.byref(fp))
        return bool(gp.value) and fp.value == gp.value

    def poll_keyboard(self):
        mask = 0
        for vk, bit in _NAV_VKS:
            if self._u32.GetAsyncKeyState(vk) & 0x8000:
                mask |= bit
        for vk in _ACTIVITY_VKS:
            if self._u32.GetAsyncKeyState(vk) & 0x8000:
                mask |= KB_ACTIVITY
                break
        return mask

    def cursor_pos(self):
        pt = wintypes.POINT()
        if self._u32.GetCursorPos(ctypes.byref(pt)):
            return (int(pt.x), int(pt.y))
        return None

    def cursor_visible(self):
        ci = _CursorInfo()
        ci.cbSize = ctypes.sizeof(_CursorInfo)
        if self._u32.GetCursorInfo(ctypes.byref(ci)):
            return bool(ci.flags & 0x1)  # CURSOR_SHOWING
        return None

    def poll_xinput(self, deadzone=0.35):
        """Return (connected, active_deliberate) across physical XInput slots 0..3."""
        if self._xinput is None:
            return False, False
        connected = False
        active = False
        st = _XInputState()
        for slot in range(4):
            if self._xinput(slot, ctypes.byref(st)) != 0:
                continue
            connected = True
            gp = st.Gamepad
            if gp.wButtons:
                active = True
                break
            if gp.bLeftTrigger > int(255 * deadzone) or gp.bRightTrigger > int(255 * deadzone):
                active = True
                break
            lx, ly = gp.sThumbLX / 32767.0, gp.sThumbLY / 32767.0
            rx, ry = gp.sThumbRX / 32767.0, gp.sThumbRY / 32767.0
            if max(math.hypot(lx, ly), math.hypot(rx, ry)) > deadzone:
                active = True
                break
        return connected, active


def write_input_mode(path, mode):
    """Atomically publish the active input mode ('kbm' or 'pad') for wheel_presenter."""
    target = Path(path)
    tmp = target.with_suffix(".tmp")
    payload = json.dumps({"mode": mode, "updated": round(time.time(), 3)})
    try:
        tmp.write_text(payload, encoding="utf-8")
        os.replace(tmp, target)
        return True
    except OSError:
        return False


def read_input_mode(path, default="pad"):
    try:
        data = json.loads(Path(path).read_text(encoding="utf-8"))
        mode = data.get("mode")
        if mode in ("kbm", "pad"):
            return mode
    except (OSError, ValueError, AttributeError):
        pass
    return default


class MenuInputRouter:
    """Combines foreground-gated KB/M and pad inputs with dedup, F10 guard, and mode tracking.

    - Ignores all keyboard input when the game window is unfocused and clears
      held key state on focus loss (no stale edges on refocus).
    - Ignores Alt+F4 (Windows close) and Alt+Enter (Vodka fullscreen toggle).
    - Coordinates with runner F10 overlays (LarpCity & Vodka): pressing F10 while
      Total Pain is open closes Total Pain cleanly; while F10 is open, Total Pain
      suppresses F3/navigation and reports runner_overlay=True to the gameplay DLL.
      Clears automatically on second F10, Escape, or cursor returning to hidden.
    - Deduplicates runner-emulated pad bits against foreground keyboard keys
      so Arrows / Enter / Backspace never double-fire in the menu.
    - Tracks last deliberate input ('kbm' vs 'pad') with drift deadzone (> 0.35)
      and emulation quiet window so glyphs do not flicker.
    """

    def __init__(self, initial_mode="kbm", dedup_window=0.14, kbm_quiet=0.30,
                 stick_deadzone=0.35, mouse_threshold=12):
        self.mode = initial_mode if initial_mode in ("kbm", "pad") else "kbm"
        self.dedup_window = float(dedup_window)
        self.kbm_quiet = float(kbm_quiet)
        self.stick_deadzone = float(stick_deadzone)
        self.mouse_threshold = float(mouse_threshold)
        self.runner_overlay_open = False
        self._overlay_saw_cursor = False
        self._prev_kb = 0
        self._prev_pad = 0
        self._prev_pad_src = None
        self._was_focused = False
        self._suppress_pad_until = {}
        self._last_kbm_t = -1e9
        self._last_mouse = None

    def reset_focus(self):
        self._prev_kb = 0
        self._was_focused = False
        self._last_mouse = None

    def step(self, now, *, focused, kb_mask=0, kb_edges=None, pad_src=None, pad_buttons=0,
             pad_axes=None, xinput_active=False, xinput_connected=None, mouse_pos=None,
             menu_open=False, cursor_visible=None):
        """Process one poll tick and return a dict of menu actions & input mode."""
        axes = pad_axes if pad_axes is not None else (0.0, 0.0, 0.0, 0.0, 0.0, 0.0)

        # Pad edge detection (preserving existing panel_loop source-switch rule)
        if pad_src != self._prev_pad_src:
            self._prev_pad = pad_buttons if pad_src == "pad" else 0
            self._prev_pad_src = pad_src
        pad_hit = pad_buttons & ~self._prev_pad
        self._prev_pad = pad_buttons

        # Keyboard edge detection: strictly foreground-gated; clear on focus loss
        kb_hit = 0
        kbm_deliberate = False
        if not focused:
            self.reset_focus()
            kb_down = 0
        else:
            kb_down = int(kb_mask)
            if kb_edges is not None:
                # High-frequency poller already handled focus-gain absorption & Alt-gating
                kb_hit = int(kb_edges)
                self._prev_kb = kb_down
                self._was_focused = True
            elif not self._was_focused:
                # On refocus, absorb any already-held keys so they cannot false-edge
                self._prev_kb = kb_down
                self._was_focused = True
                self._last_mouse = mouse_pos
            else:
                kb_hit = kb_down & ~self._prev_kb
                self._prev_kb = kb_down

            if self._was_focused:
                if kb_hit & ~(KB_ALT | KB_F10):
                    kbm_deliberate = True
                elif (kb_down & ~(KB_ALT | KB_F10)) and self.mode == "kbm":
                    # Refresh quiet timer while a gameplay/nav key is actively held
                    self._last_kbm_t = now
                if mouse_pos is not None:
                    if self._last_mouse is not None:
                        dx = mouse_pos[0] - self._last_mouse[0]
                        dy = mouse_pos[1] - self._last_mouse[1]
                        if math.hypot(dx, dy) >= self.mouse_threshold:
                            kbm_deliberate = True
                            self._last_mouse = mouse_pos
                    else:
                        self._last_mouse = mouse_pos

        if kbm_deliberate:
            self._last_kbm_t = now
            self.mode = "kbm"

        # Physical controller activity -> switch to 'pad' without flicker
        if xinput_active:
            self.mode = "pad"
        elif pad_src in ("pad", "fake") and not kb_down and (now - self._last_kbm_t) >= self.kbm_quiet:
            if pad_src == "fake" or xinput_connected is not False:
                stick_mag = max(
                    math.hypot(axes[2], axes[3]) if len(axes) >= 4 else 0.0,
                    math.hypot(axes[4], axes[5]) if len(axes) >= 6 else 0.0,
                    axes[0] if len(axes) >= 1 else 0.0,
                    axes[1] if len(axes) >= 2 else 0.0,
                )
                if pad_hit or stick_mag > self.stick_deadzone:
                    self.mode = "pad"
            elif (
                (pad_buttons & (PAD_LB | PAD_LS | PAD_RS)) == (PAD_LB | PAD_LS | PAD_RS)
                and bool(pad_hit & (PAD_LS | PAD_RS))
            ):
                # Allow non-XInput HID controller chord (e.g. native DualSense) to switch to pad
                self.mode = "pad"

        alt_held = bool(kb_down & KB_ALT)

        # Coordinate with runner F10 overlays (LarpCity & Vodka).
        close_for_overlay = False
        if (kb_hit & KB_F10) and not alt_held:
            if menu_open:
                close_for_overlay = True
                self.runner_overlay_open = True
                self._overlay_saw_cursor = bool(cursor_visible)
            else:
                self.runner_overlay_open = not self.runner_overlay_open
                self._overlay_saw_cursor = bool(cursor_visible) if self.runner_overlay_open else False
        elif self.runner_overlay_open:
            # Escape can arrive before the cursor hides. Backspace may also
            # be editing a runner field, so keep its existing visibility guard.
            close_keys = KB_ESC if cursor_visible else KB_ESC | KB_BACK
            if (kb_hit & close_keys) and not alt_held:
                self.runner_overlay_open = False
                self._overlay_saw_cursor = False
            elif cursor_visible is True:
                self._overlay_saw_cursor = True
            elif self._overlay_saw_cursor and cursor_visible is False:
                # User closed F10 overlay via mouse (e.g. X button) and returned to game.
                self.runner_overlay_open = False
                self._overlay_saw_cursor = False

        # Toggle: F3 (excluding Alt+F4) or controller chord (LB held + LS/RS click)
        kb_toggle = bool(kb_hit & KB_F3) and not alt_held and not self.runner_overlay_open
        pad_chord = (
            (pad_buttons & (PAD_LB | PAD_LS | PAD_RS)) == (PAD_LB | PAD_LS | PAD_RS)
            and bool(pad_hit & (PAD_LS | PAD_RS))
            and not self.runner_overlay_open
        )

        actions = {
            "toggle": kb_toggle or pad_chord,
            "toggle_kb": kb_toggle,
            "toggle_pad": pad_chord,
            "close_for_overlay": close_for_overlay,
            "runner_overlay": self.runner_overlay_open,
            "up": False,
            "down": False,
            "left": False,
            "right": False,
            "confirm": False,
            "back": False,
            "pad_hit": pad_hit,
            "pad_buttons": pad_buttons,
            "input_mode": self.mode,
        }

        if self.runner_overlay_open:
            return actions

        for kb_bit, pad_bit, name in _KB_TO_PAD:
            kb_fired = bool(kb_hit & kb_bit)
            if kb_bit == KB_ENTER and alt_held:
                kb_fired = False
            if kb_fired:
                actions[name] = True
                self._suppress_pad_until[name] = now + self.dedup_window
                continue
            if pad_hit & pad_bit:
                # Suppress emulated pad bit if corresponding KB key is down or just fired
                if (kb_down & kb_bit) or now <= self._suppress_pad_until.get(name, -1e9):
                    continue
                actions[name] = True

        return actions
