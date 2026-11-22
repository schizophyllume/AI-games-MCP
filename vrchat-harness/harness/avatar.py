"""What the current avatar can do over OSC: its parameter list, GoGo Loco poses and the standard emotes.

VRChat writes one JSON file per avatar into its OSC folder (LocalLow/VRChat/VRChat/OSC/usr_*/Avatars/),
listing every expression parameter and whether OSC may write it. When the avatar changes, VRChat sends
`/avatar/change <avatar id>`, so the harness re-reads that file and knows what this body has.

Pose/emote values come from GoGo Loco's own expression menus (GoMenuPoseSit, GoMenuPoseFloor,
GoMenuPoseProne, GoMenuEmotesDefault). Avatars without GoGo Loco usually still have VRCEmote 1-8.
"""
import json
from pathlib import Path

# VRCEmote values, read from GoGo Loco's menu assets (icon names in brackets)
EMOTES = {'wave': 1, 'clap': 2, 'point': 3, 'cheer': 4, 'dance': 5, 'backflip': 6, 'sad': 7, 'die': 8}

POSES = {
    # chair sits (GoMenuPoseSit / GoMenuPoseSit+)
    'chair_straight': 253, 'chair_crossed_legs': 252, 'chair_ankle_lock': 251, 'chair_side': 249,
    'chair_lean_back': 227, 'chair_layback_one_leg': 238, 'chair_crossed_legs_2': 248,
    'chair_one_leg_crossed': 228, 'chair_knees_apart': 250,
    # floor sits (GoMenuPoseFloor / GoMenuPoseFloor+)
    'squat': 247, 'cross_legged': 246, 'w_sit': 245, 'long_sit': 244, 'short_sit': 232,
    'w_sit_up': 233, 'cross_one_leg': 231, 'cross_one_leg_2': 230, 'side_sit': 229,
    # lying down (GoMenuPoseProne)
    'all_fours': 240, 'lie_back': 241, 'lie_back_relaxed': 242, 'lie_side': 243,
}
POSE_RESET = 255                       # GoGo Loco's "back to normal" button in every pose menu

LOCAL_LOW = 'drive_c/users/steamuser/AppData/LocalLow/VRChat/VRChat/OSC'


class Avatar:
    def __init__(self, osc_dirs):
        self.osc_dirs = [Path(d) for d in osc_dirs if d]
        self.id = None
        self.name = None
        self.params = {}               # name -> {'type': 'Int'|'Float'|'Bool', 'writable': bool}

    def load(self, avatar_id=None):
        """Read the parameter file for avatar_id (or the most recently written one)."""
        files = []
        for d in self.osc_dirs:
            files += d.glob(f'usr_*/Avatars/{avatar_id}.json' if avatar_id else 'usr_*/Avatars/*.json')
        if not files:
            return False
        f = max(files, key=lambda p: p.stat().st_mtime)
        try:
            data = json.loads(f.read_text(encoding='utf-8-sig'))
        except (OSError, ValueError):
            return False
        self.id, self.name = data.get('id'), data.get('name')
        self.params = {}
        for p in data.get('parameters', []):
            io = p.get('input') or p.get('output') or {}
            self.params[p['name']] = {'type': io.get('type'), 'writable': bool(p.get('input'))}
        return True

    def find(self, *names):
        """The first of these parameter names the avatar has and OSC may write (handles 'Go/' prefixes)."""
        for n in names:
            if self.params.get(n, {}).get('writable'):
                return n
        return None

    @property
    def emote_param(self):
        return self.find('Go/VRCEmote', 'VRCEmote')

    @property
    def has_gogoloco(self):
        return any(n.startswith('Go/') for n in self.params)

    def touch_params(self):
        """Contact/PhysBone parameters that mean someone is touching us."""
        keys = ('_IsGrabbed', '_Squish', '_Stretch', 'Headpat', 'headpat', 'Touch', 'touch', 'Boop', 'Poke')
        return sorted(n for n in self.params if any(k in n for k in keys))

    def summary(self):
        return {'name': self.name, 'id': self.id, 'gogoloco': self.has_gogoloco,
                'emote_parameter': self.emote_param,
                'touch_sensors': self.touch_params(),
                'other_writable': sorted(n for n, p in self.params.items()
                                         if p['writable'] and not n.startswith('Go/') and n not in self.touch_params())}
