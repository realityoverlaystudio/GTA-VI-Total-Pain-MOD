"""Verify the private PC folder offline, without opening the game or its helpers."""
import hashlib
import importlib.metadata
import json
import os
from pathlib import Path
import struct
import sys
import tempfile

BUILD = 'pc-private-r61'
EXTERNAL = {
    'game_scarlett_master.exe': 'e95020b2fa4a721db3df59fdecf75621730ac559d8835252f6c3b658d5a08993',
}
RUNTIME = Path('runtime/pcport_slowmo')
PYTHON = Path('runtime/python')
GAME = next(iter(EXTERNAL))


def digest(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def game_root(root):
    """The local path belongs to the tester, never to the package manifest."""
    if '--game-root' in sys.argv:
        i = sys.argv.index('--game-root') + 1
        if i >= len(sys.argv):
            raise ValueError('Choose a configured Larp folder')
        folder = sys.argv[i]
    else:
        folder = str(root.parent)
    if not folder or not Path(folder).is_absolute():
        raise ValueError('Choose a configured Larp folder in Setup')
    return Path(folder).resolve()


def verify_files(root, files):
    if not isinstance(files, dict) or not files:
        raise ValueError('Empty file list')
    errors = []
    for name, expected in files.items():
        p = root / name
        if not p.resolve().is_relative_to(root) or name != Path(name).as_posix() or '..' in Path(name).parts:
            raise ValueError(f'Unsafe file name in manifest {name}')
        if not p.is_file():
            errors.append(f'Missing {name}')
        elif digest(p) != expected:
            errors.append(f'Different version or damaged file {name}')
    return errors


"""Shared file-layout checks for the installed, private player package."""
import json
import os
from pathlib import Path


def checked_config(config, limit):
    if (not config.is_file() or config.is_symlink() or
            config.stat().st_size > limit):
        raise ValueError('Start the runner once and select your game folder.')
    return config.read_text(encoding='utf-8-sig')


def local(path):
    if not isinstance(path, str) or not path.strip():
        raise ValueError('No game folder configured.')
    p = Path(path.strip().strip('"'))
    if not p.is_absolute() or len(p.drive) != 2 or ':' in str(p)[2:]:
        raise ValueError('Choose a local game folder.')
    return p.resolve(strict=True)


def runner_file(game):
    candidates = [rel for rel in ('bin/larp.exe','vodka.exe') if (game / rel).is_file()]
    if len(candidates) != 1:
        raise ValueError('Choose one runner per folder.')
    return candidates[0]


def americas_root(game, runner, link):
    # This pointer belongs to this mod install. Recheck the launcher's current
    # selection on each start without copying its other settings or save paths.
    import ctypes

    def direct(value):
        if not isinstance(value, str):
            raise ValueError('Missing Americas Launcher path.')
        path = Path(value.strip().strip('"'))
        if (not path.is_absolute() or len(path.drive) != 2 or ':' in str(path)[2:] or
                ctypes.windll.kernel32.GetDriveTypeW(str(path.anchor)) != 3):
            raise ValueError('Americas Launcher needs a local drive.')
        if any(p.is_symlink() or p.is_junction() for p in (path, *path.parents)):
            raise ValueError('Choose an unlinked launcher path.')
        return path.resolve(strict=True)

    config = direct(checked_config(link, 2048))
    home = config.parent
    if config.name.lower() != 'config.json' or home.name.lower() != 'americaslauncher':
        raise ValueError('Wrong Americas Launcher configuration.')
    data = json.loads(checked_config(config, 2097152))
    if not isinstance(data, dict):
        raise ValueError('Invalid Americas Launcher configuration.')
    title = direct(data.get('GameFolder'))
    if data.get('GameExe') and direct(data['GameExe']) != title / GAME:
        raise ValueError('Game selection changed in Americas Launcher.')
    if runner == 'bin/larp.exe':
        expected = direct(data.get('CnfCommunityFolder') or str(home.parent / 'CNF-Larp-Community'))
        cfg = game / 'game-dir.txt'
        if direct(checked_config(cfg, 8192)) != title:
            raise ValueError('Different game selected in LarpCity.')
    else:
        raw_rel = data.get('VodkaInstallDir') or str(Path(os.environ['LOCALAPPDATA']) / 'vodka')
        rel_dir = direct(raw_rel) if Path(raw_rel).is_dir() else None
        rel_active = False
        if rel_dir and (rel_dir / '.al-release.txt').is_file():
            state = {}
            for ln in checked_config(rel_dir / '.al-release.txt', 4096).splitlines():
                key, eq, val = ln.partition('=')
                if eq:
                    state[key.strip().lower()] = val.strip()
            rel_active = bool(state.get('exe')) and state.get('active') != '0'
        raw_src = data.get('CustomRunnersDir') or str(home)
        sources = (direct(raw_src) / 'sources' / 'vodka') if Path(raw_src).is_dir() else None
        src_dir = (sources / 'target' / 'release') if sources else None
        if rel_active and rel_dir and (rel_dir / 'vodka.exe').is_file():
            expected = rel_dir
        elif src_dir and (src_dir / 'vodka.exe').is_file():
            expected = src_dir
        elif rel_dir and (rel_dir / 'vodka.exe').is_file():
            expected = rel_dir
        else:
            expected = src_dir or rel_dir
        linked = data.get('LinkedRunners') or {}
        if not isinstance(linked, dict) or (linked.get('vodka') and direct(linked['vodka']) != game / runner):
            raise ValueError('Different Vodka selected.')
        if sources and expected == src_dir:
            marker = sources / '.al-exe.txt'
            if marker.exists() and direct(str(sources / checked_config(marker, 2048).strip())) != game / runner:
                raise ValueError('Custom Vodka executable selected.')
        override = os.environ.get('LARP_MODS_DIR')
        if os.environ.get('LARP_NO_MODS') == '1' or (override and direct(override) != game / 'mods'):
            raise ValueError('Use the standard Vodka mods directory.')
    if expected != game:
        raise ValueError('Runner selection changed in Americas Launcher.')
    return title


def lmb_content(game):
    """Read LMB's quoted Windows path without changing the runner's settings."""
    import re
    value = None
    meta = False
    cfg = game / 'lmb.toml'
    if cfg.exists():
        for raw in checked_config(cfg, 2 * 1024 * 1024).split('\n'):
            line = raw.strip()
            if line.startswith('['):
                meta = bool(re.fullmatch(r'\[\s*meta\s*\]\s*([#;].*)?', line))
                continue
            key, eq, field = line.partition('=')
            if not meta or not eq or key.strip() != 'game_dir':
                continue
            field = field.strip()
            if value is not None or len(field) < 2 or field[0] not in ("'", '"'):
                raise ValueError('Select the game in LMB first.')
            value, end, tail = field[1:].partition(field[0])
            if not end or (tail.strip() and not tail.strip().startswith(('#', ';'))):
                raise ValueError('Invalid LMB game folder.')
            if field[0] == '"':
                value = value.replace('\\\\', '\\')
    return local(value if value and value.strip() else checked_config(game / 'game-dir.txt', 8192))


def content_root(game):
    runner = runner_file(game)
    link = Path(__file__).parent / 'americas.txt'
    if link.exists():
        return americas_root(game, runner, link)
    if runner == 'bin/larp.exe':
        if (game / 'lmb.toml').exists() or (game / 'bin/larp-znver5.exe').exists():
            return lmb_content(game)
        return local(checked_config(game / 'game-dir.txt', 8192))
    cfg = game / 'launcher-config.json'
    if not cfg.is_file() and not (game / 'vodka-portable.txt').exists():
        cfg = Path(os.environ['APPDATA']) / 'app.skuza.vodka' / 'launcher-config.json'
    data = json.loads(checked_config(cfg, 2 * 1024 * 1024))
    if not isinstance(data, dict) or not isinstance(data.get('paths'), dict):
        raise ValueError('Select the game in Vodka first.')
    paths = data['paths']
    if paths.get('larpExe') and local(paths['larpExe']) != (game / 'vodka.exe').resolve():
        raise ValueError('Vodka points to a different runner.')
    return local(paths.get('gameDir'))


def _valid_pe64(path):
    try:
        if not path.is_file() or path.is_symlink():
            return False
        with path.open('rb') as f:
            hdr = f.read(4096)
        if len(hdr) < 0x100 or hdr[:2] != b'MZ':
            return False
        pe = int.from_bytes(hdr[0x3C:0x40], 'little')
        if pe + 24 > len(hdr) or hdr[pe:pe + 4] != b'PE\0\0':
            return False
        return int.from_bytes(hdr[pe + 4:pe + 6], 'little') == 0x8664
    except OSError:
        return False


def verify_game(game):
    file = runner_file(game)
    exe = game / file
    if not _valid_pe64(exe):
        return ['Invalid runner executable']
    return verify_files(content_root(game), {GAME: EXTERNAL[GAME]})


def dependencies(root):
    home = root / PYTHON
    if (Path(sys.executable).resolve().parent != home or sys.version_info[:2] != (3,12)
            or struct.calcsize('P') != 8 or sys.platform != 'win32' or not sys.flags.isolated
            or not sys.flags.no_site):
        raise ValueError('Open Total Pain Setup and choose Verify install')
    for line in (root / 'requirements.txt').read_text(encoding='ascii').splitlines():
        name, pinned = line.split('==')
        dist = importlib.metadata.distribution(name)
        if dist.version != pinned or not dist.locate_file('').resolve().is_relative_to(home):
            raise ValueError(f'Incorrect bundled dependency {name}')
    # Native imports catch a missing runtime DLL before any connection to the game.
    import capstone
    import numpy
    import PIL.Image
    import PIL.ImageFont
    import scipy.spatial.transform
    for module in (capstone, numpy, PIL.Image, PIL.ImageFont, scipy.spatial.transform):
        if not Path(module.__file__).resolve().is_relative_to(home):
            raise ValueError(f'External module found {module.__name__}')


def validate(root, game):
    record = json.loads((root / 'manifest.json').read_text(encoding='utf-8'))
    if record.get('build') != BUILD:
        raise ValueError('The manifest belongs to a different Total Pain build')
    files = record['files']
    errors = verify_files(root, files)
    required = ('launch_local.py', 'runtime/pcport_slowmo/total_pain_panel.py',
                'runtime/pcport_slowmo/total_pain_ui.py', 'runtime/pcport_slowmo/total_pain_settings.py',
                'runtime/dive-contact/wheel_presenter.py', 'runtime/pcport_slowmo/playmode.py',
                'runtime/python/python.exe', 'runtime/python/pythonw.exe',
                'runtime/python/python312.zip', 'runtime/python/python312._pth', 'requirements.txt')
    if not set(required).issubset(files):
        errors.append('Incomplete Total Pain manifest')
    if len(list((root / RUNTIME / 'bake').glob('owner_layer_rifle_d*.npz'))) != 12:
        errors.append('Expected exactly twelve recorded layers')
    if errors:
        raise ValueError('\n'.join(errors[:14]))
    dependencies(root)
    for folder in (root, root / RUNTIME, root / 'runtime/dive-contact'):
        with tempfile.TemporaryFile(dir=folder):
            pass
    errors = verify_game(game) if game else []
    if errors:
        raise ValueError('\n'.join(errors + ['Open Total Pain Setup and choose Verify install.']))
    return len(files)


def configure(root):
    try:
        game = None if '--check-runtime' in sys.argv else game_root(root)
        count = validate(root, game)
    except (OSError, ValueError, KeyError, TypeError, ImportError) as exc:
        raise SystemExit(f'Total Pain could not verify this installation.\n{exc}') from None
    if game is None:
        print(f'{BUILD} verified {count} packaged files and the bundled runtime. Game check skipped.')
        return
    os.environ.update(TOTAL_PAIN_PLAYER='1', TOTAL_PAIN_GAME_EXE=str(content_root(game) / GAME))
    print(f'{BUILD} verified {count} packaged files, bundled runtime, game and runner.', flush=True)


if __name__ == '__main__':
    configure(Path(__file__).resolve().parent)
