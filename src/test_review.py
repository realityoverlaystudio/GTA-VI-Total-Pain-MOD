"""Offline R61 checks. No runner, live inputs or game files required."""
from hashlib import sha256
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

import check_install
import total_pain_input as keys
from total_pain_settings import Settings, picture
from total_pain_ui import render_ready_toast


class ReviewTests(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve()

    def test_file_check(self):
        path = self.root / "sample"
        path.write_bytes(b"R61")
        manifest = {"sample": sha256(b"R61").hexdigest()}
        self.assertEqual(check_install.verify_files(self.root, manifest), [])
        path.write_bytes(b"changed")
        self.assertTrue(check_install.verify_files(self.root, manifest))
        path.unlink()
        self.assertTrue(check_install.verify_files(self.root, manifest))
        with self.assertRaises(ValueError):
            check_install.verify_files(self.root, {"../sample": manifest["sample"]})

    def test_settings(self):
        path = self.root / "settings.json"
        path.write_text(json.dumps({"duration": -1, "enabled": "false"}), encoding="utf-8")
        state = Settings(path)
        self.assertIs(state.values["enabled"], True)
        self.assertEqual(state.values["duration"], 35)
        applied = []
        state.confirm(applied.append)
        self.assertIs(Settings(path).values["enabled"], False)
        self.assertEqual(applied, [state.word()])

    def test_keyboard_focus_and_overlay(self):
        route = keys.MenuInputRouter()
        def tap(t, mask, **kw):
            return route.step(t, focused=True, kb_mask=mask, **kw)

        self.assertFalse(tap(0, keys.KB_F3)["toggle"])
        tap(0.1, 0)
        self.assertTrue(tap(0.2, keys.KB_F3)["toggle"])
        self.assertFalse(tap(0.3, keys.KB_F3)["toggle"])
        self.assertTrue(tap(0.4, keys.KB_F10, menu_open=True)["close_for_overlay"])
        self.assertFalse(tap(0.5, keys.KB_F3)["toggle"])
        self.assertFalse(tap(0.6, keys.KB_ESC)["runner_overlay"])
        self.assertFalse(route.step(0.7, focused=False, kb_mask=keys.KB_F3)["toggle"])
        self.assertFalse(tap(0.8, keys.KB_F3)["toggle"])

    def test_menu_chord(self):
        route = keys.MenuInputRouter()
        sticks = keys.PAD_LS | keys.PAD_RS
        def pad(t, buttons):
            return route.step(t, focused=True, pad_src="pad", pad_buttons=buttons)["toggle_pad"]

        pad(0, 0)
        self.assertFalse(pad(0.1, sticks))
        self.assertFalse(pad(0.2, keys.PAD_LB))
        self.assertTrue(pad(0.3, keys.PAD_LB | sticks))
        self.assertFalse(pad(0.4, keys.PAD_LB | sticks))

    def test_menu_pages(self):
        state = Settings(self.root / "settings.json")
        for mode in ("kbm", "pad"):
            for page in ("home", "camera", "weapons", "guide"):
                with self.subTest(page=page, mode=mode):
                    state.enter(page)
                    for row in (0, len(state.rows(mode)) - 1):
                        state.row = row
                        image = picture(state, view=(1920, 1080), input_mode=mode)
                        self.assertEqual(image.mode, "RGBA")
                        self.assertIsNotNone(image.getbbox())
            self.assertIsNotNone(render_ready_toast(input_mode=mode, enabled=True).getbbox())


if __name__ == "__main__":
    unittest.main()
