import json
import os
from pathlib import Path

HOME_SETTINGS = ("enabled", "duration", "god", "ammo", "rapid")
HOME_PAGES = {"Camera": "camera", "Give weapons": "weapons", "Guide & controls": "guide"}
ROWS = ("Enable mode", "Dive slow-mo", "God mode", "Infinite ammo", "Rapid fire",
        "Camera", "Give weapons", "Guide & controls")
GUIDE_PAD = (
    ("First steps", "Open the menu", "Hold L1 / LB and click both sticks (or press F3 on keyboard)."),
    ("First steps", "Enable Mode", "Enable Mode starts on. Press Cross / A to switch it off or back on. Your choice is saved."),
    ("First steps", "Adjust a setting", "D-pad up or down selects a row. Left or right changes it."),
    ("Movement", "Dive", "Move the left stick and double-tap Cross / A."),
    ("Movement", "Get up", "Hold the left stick in the direction you want to move."),
    ("Movement", "Roll or take cover", "Double-tap R1 / RB to roll. Tap once for cover."),
    ("Camera", "Swap shoulders", "Click R3 / RS. Adjust distance and height in Camera."),
    ("Akimbo", "Choose a pair", "Equip the first item. Reopen the wheel, highlight a compatible second item and press D-pad up."),
    ("Akimbo", "In cover", "The second item is stowed until you leave cover with the same pair selected."),
    ("Options", "Rapid fire", "On by default for snappy trigger timing during dives and ground aim. Turn off for slower game-time pacing."),
    ("Options", "Dive slow-mo", "Choose how long time slows during a dive. Set it to OFF for normal speed."),
    ("Options", "Exit the menu", "Circle / B goes back one page. Press it on the main page to return to the game."),
)
GUIDE_KBM = (
    ("First steps", "Open the menu", "Press F3 at any time, even with no controller connected."),
    ("First steps", "Enable Mode", "Enable Mode starts on. Press Enter to switch it off or back on. Your choice is saved."),
    ("First steps", "Adjust a setting", "Arrow keys select and adjust rows. Enter confirms, Backspace goes back."),
    ("Movement", "Dive", "Move with WASD on foot and double-tap Space."),
    ("Movement", "Get up", "Hold WASD in the direction you want to stand up."),
    ("Movement", "Roll or take cover", "Double-tap Q to roll. Tap Q once for cover (Middle Mouse on LarpCity, Mouse5 on Vodka)."),
    ("Camera", "Swap shoulders", "Press C (R3; Middle Mouse also works on Vodka). Adjust distance and height in Camera."),
    ("Akimbo", "Choose a pair", "Equip a sidearm. Hold Tab, aim at a compatible pistol with the mouse and press Up Arrow."),
    ("Akimbo", "Dual firing", "When paired, Right Mouse fires the left gun and Left Mouse fires the right. Unpaired aim is unchanged."),
    ("Akimbo", "Ground reload", "Press R on Vodka or Ctrl on LarpCity while standing or prone."),
    ("Options", "Dive slow-mo", "Choose how long time slows during a dive. Set it to OFF for normal speed."),
    ("Options", "Exit the menu", "Press Backspace or F3 to close. F10 closes Total Pain before opening runner settings."),
)
GUIDE = GUIDE_PAD
CAMERA_ROWS = ("Camera mode", "Distance offset", "Height offset", "Ease time")
WEAPON_ROWS = ("Military pistols ×2", "K17 automatics ×2", "Pump shotgun")
MODES = ("Off", "From landing", "From take-off", "Always on")
TIMES = (0, 10, 15, 20, 22, 25, 30, 35, 40, 45, 50, 60, 70, 80)
OPTIONS = dict(range_cm=range(-100,201,10), height_cm=range(-100,101,10), duration=TIMES, mode=range(4), distance=(0,17,20,25,30,35,39,40,45,49,55,60), ease=(0,10,20,35,50,75,100,150))
DEFAULT = dict(enabled=True, duration=35, god=False, ammo=False, rapid=True, range_cm=0, height_cm=0, mode=1, distance=0, ease=0)


class Settings:
    def __init__(self, path):
        self.path = Path(path)
        self.values = DEFAULT.copy()
        try:
            saved = json.loads(self.path.read_text(encoding="utf-8-sig"))
        except (OSError, ValueError, RecursionError):
            saved = {}
        if isinstance(saved, dict):
            for key, default in DEFAULT.items():
                value = saved.get(key)
                if type(value) is type(default) and (key not in OPTIONS or value in OPTIONS[key]):
                    self.values[key] = value
        self.row = 0
        self.page = "home"
        self.return_row = 0
        self.always_live = False

    def rows(self, input_mode="pad"):
        guide = GUIDE_KBM if input_mode == "kbm" else GUIDE_PAD
        return {"home": ROWS, "camera": CAMERA_ROWS, "weapons": WEAPON_ROWS, "guide": guide}[self.page]

    def enter(self,page):
        self.return_row = self.row
        self.page, self.row = page, 0

    def back(self):
        self.page, self.row = "home", self.return_row

    def word(self):
        v = self.values
        return (0x10000 | v["duration"] << 8 | int(not v["enabled"]) |
                int(v["god"]) << 1 | int(v["ammo"]) << 2 | int(v["rapid"] and v["enabled"]) << 3)

    def selected_page(self):
        return HOME_PAGES.get(ROWS[self.row]) if self.page == "home" else None

    def adjustable(self):
        return self.page == "camera" or (self.page == "home" and self.row < len(HOME_SETTINGS))

    def change(self, direction, apply):
        if not self.adjustable():
            return
        keys = ("mode", "range_cm", "height_cm", "ease") if self.page=="camera" else HOME_SETTINGS
        key = keys[self.row]
        if key != "enabled" and not self.values["enabled"]:
            return
        old = self.values[key]
        if key in OPTIONS:
            choices = OPTIONS[key]
            i = min(len(choices)-1, max(0, choices.index(old)+direction))
            self.values[key] = choices[i]
        else:
            self.values[key] = direction > 0
        if self.values[key] == old:
            return
        temp = self.path.with_suffix(".tmp")
        try:
            temp.write_text(json.dumps(self.values, indent=2), encoding="utf-8")
            apply(self.word())
            os.replace(temp, self.path)
        except Exception:
            self.values[key] = old
            apply(self.word())
            raise


    def confirm(self, apply):
        """Toggle boolean settings or advance option settings on Enter / A."""
        if not self.adjustable():
            return
        keys = ("mode", "range_cm", "height_cm", "ease") if self.page == "camera" else HOME_SETTINGS
        key = keys[self.row]
        if key != "enabled" and not self.values["enabled"]:
            return
        if key in OPTIONS:
            choices = OPTIONS[key]
            idx = choices.index(self.values[key])
            direction = 1 if idx + 1 < len(choices) else -idx
            self.change(direction, apply)
        else:
            self.change(-1 if self.values[key] else 1, apply)


def picture(settings, note="", view=None, input_mode="pad"):
    from total_pain_ui import render_menu
    v = settings.values
    if settings.page == "camera":
        mode = MODES[v["mode"]]
        if v["mode"] == 3 and not settings.always_live:
            mode = "Always · next launch"
        values = [mode, f'{v["range_cm"]/100:+.1f} m', f'{v["height_cm"]/100:+.1f} m',
                  f'{v["ease"]/100:.2f} s' if v["ease"] else "Default · 0.35 s"]
    elif settings.page == "weapons":
        values = ["GIVE"] * len(WEAPON_ROWS)
    else:
        values = ["ON" if v["enabled"] else "OFF",
                  f'{v["duration"]/10:.1f} s' if v["duration"] else "OFF",
                  "ON" if v["god"] else "OFF", "ON" if v["ammo"] else "OFF",
                  "ON" if v["rapid"] else "OFF", None, None, None]
    return render_menu(settings, values, note, view, input_mode=input_mode)
