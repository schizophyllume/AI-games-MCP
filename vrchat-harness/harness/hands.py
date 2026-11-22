"""Hands: keyboard (and, where it works, mouse) input into the client window, through ydotool.

OSC covers walking, turning, jumping, Use and the quick menu, but some things only exist as keys on
desktop VRChat: crouch (C), prone (Z), the action menu (R). ydotool injects through the kernel's uinput,
so it works under Wayland too, but the keys go to whichever window has focus. So every press first
focuses the client window (a KWin script on KDE Plasma, xdotool elsewhere) and refuses to type at all
while the screen is locked.

This needs a running `ydotoold` whose socket you can write to (YDOTOOL_SOCKET). It types into whatever is
focused, so it's opt-in (--hands) and the focus change is visible to whoever is using the desktop.
"""
import os
import shutil
import subprocess
import tempfile
import time
import uuid

# Linux input event codes (linux/input-event-codes.h)
KEYS = {'crouch': 46, 'prone': 44, 'action_menu': 19, 'escape': 1, 'enter': 28, 'tab': 15,
        'up': 103, 'down': 108, 'left': 105, 'right': 106, 'v': 47}


def _run(cmd, env=None, timeout=5):
    return subprocess.run(cmd, capture_output=True, text=True, timeout=timeout, env=env)


class Hands:
    def __init__(self, window_title='VRChat', socket=None):
        self.title = window_title
        self.env = dict(os.environ)
        if socket:
            self.env['YDOTOOL_SOCKET'] = socket
        self.kde = bool(shutil.which('qdbus6'))

    def available(self):
        if not shutil.which('ydotool'):
            return 'ydotool is not installed'
        sock = self.env.get('YDOTOOL_SOCKET', '/tmp/.ydotool_socket')
        if not os.path.exists(sock) or _run(['pgrep', '-x', 'ydotoold']).returncode:
            return f'ydotoold is not running (socket {sock})'
        return None

    def locked(self):
        if not self.kde:
            return False
        r = _run(['qdbus6', 'org.freedesktop.ScreenSaver', '/ScreenSaver',
                  'org.freedesktop.ScreenSaver.GetActive'], env=self.env)
        return r.stdout.strip() == 'true'

    def focus(self):
        if self.kde:
            name = 'vrchat_focus_' + uuid.uuid4().hex[:8]
            script = ('for (const w of workspace.windowList()) '
                      f'if (w.caption && w.caption.indexOf({self.title!r}) >= 0) workspace.activeWindow = w;')
            with tempfile.NamedTemporaryFile('w', suffix='.js', delete=False) as f:
                f.write(script)
            try:
                base = ['qdbus6', 'org.kde.KWin', '/Scripting']
                _run(base + ['org.kde.kwin.Scripting.loadScript', f.name, name], env=self.env)
                _run(base + ['org.kde.kwin.Scripting.start'], env=self.env)
                time.sleep(0.3)
                _run(base + ['org.kde.kwin.Scripting.unloadScript', name], env=self.env)
            finally:
                os.unlink(f.name)
        elif shutil.which('xdotool'):
            _run(['xdotool', 'search', '--name', self.title, 'windowactivate', '--sync'], env=self.env)
        time.sleep(0.15)

    def _ready(self):
        problem = self.available()
        if problem:
            return problem
        if self.locked():
            return 'the screen is locked; not typing into anything'
        self.focus()
        return None

    def tap(self, key, hold=0.08):
        code = KEYS.get(key)
        if code is None:
            return {'ok': False, 'error': f'unknown key {key!r}; known: {sorted(KEYS)}'}
        problem = self._ready()
        if problem:
            return {'ok': False, 'error': problem}
        _run(['ydotool', 'key', f'{code}:1'], env=self.env)
        time.sleep(hold)
        _run(['ydotool', 'key', f'{code}:0'], env=self.env)
        return {'ok': True, 'key': key}

    def mouse(self, dx, dy):
        """Relative mouse motion (experimental: under Proton + XWayland it may not reach the game)."""
        problem = self._ready()
        if problem:
            return {'ok': False, 'error': problem}
        _run(['ydotool', 'mousemove', '-x', str(int(dx)), '-y', str(int(dy))], env=self.env)
        return {'ok': True}

    def click(self, right=False):
        problem = self._ready()
        if problem:
            return {'ok': False, 'error': problem}
        _run(['ydotool', 'click', '0xC1' if right else '0xC0'], env=self.env)
        return {'ok': True}
