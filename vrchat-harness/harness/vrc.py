"""vrchat-harness: an AI plays VRChat in person, on its own desktop client, through MCP tools.

    harness/vrc.py [--port 8791] [--whisper-url http://127.0.0.1:8792 | --whisper-server BIN --whisper-model FILE]
                   [--voice-model en_US-ryan-medium.onnx] [--hands] [--read-chat] ...

Body:   OSC (/input/* to walk, turn, tilt, jump, use; avatar parameters for emotes and GoGo Loco poses).
Senses: one pool of everything heard (continuous, whole sentences), felt (touch sensors on the avatar)
        and read (other people's chatbox bubbles, by OCR), handed over in order and only once.
Voice:  piper TTS into a virtual mic, mirrored into the chatbox.
Eyes:   a screenshot of the client window.
"""
import argparse
import json
import asyncio
import os
import re
import socket
import subprocess
import sys
import tempfile
import threading
import time
import urllib.request
import wave
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import osc                                     # noqa: E402
from avatar import EMOTES, POSE_RESET, POSES, Avatar   # noqa: E402
from ears import Ears, FasterWhisper, WhisperServer   # noqa: E402
from pool import Pool                          # noqa: E402

import uvicorn                                 # noqa: E402
from mcp.server.mcpserver import Image, MCPServer   # noqa: E402
from mcp.server.mcpserver.exceptions import ToolError   # noqa: E402

MAX_LINE = 400
PAGE = 144                                     # chatbox page length (VRChat's limit is 144 chars)
AXES = ('Vertical', 'Horizontal', 'LookHorizontal', 'LookVertical')
TOUCH = re.compile(r'headpat|touch|poke|grabbed|squish|stretch|boop', re.I)
NOT_TOUCH = re.compile(r'_IsPosed$|_Angle$|^Go/|^VF ', re.I)

ARGS = None
state = {'awake_until': 0.0, 'epoch': 0, 'player': None, 'speaking_until': 0.0}
lock = threading.Lock()
pool = Pool()
ears = None
avatar = None
chat = None
hands = None
body = None
say_lock = None


def now():
    return time.time()


def touch():
    with lock:
        state['awake_until'] = now() + ARGS.awake_seconds


def awake():
    return now() < state['awake_until']


# ------------------------------------------------------------------ body (OSC out)
class Body:
    def __init__(self, port):
        self.port = port
        self.live = True
        self.lock = threading.RLock()
        self.closed = threading.Event()
        self.move_deadline = 0
        self.follow = None
        self.seen = {}                 # every avatar parameter value VRChat has told us
        self.last_packet = 0.0
        self.udp = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        threading.Thread(target=self.watchdog, daemon=True).start()

    def send(self, address, *values):
        self.udp.sendto(osc.packet(address, *values), ('127.0.0.1', self.port))

    def release(self):
        for name in AXES:
            self.send('/input/' + name, 0.)
        self.send('/input/Jump', 0)
        self.send('/input/Run', 0)

    def watchdog(self):
        """Axes stick until reset, so anything held is released if its holder stops refreshing it."""
        while not self.closed.wait(.05):
            with self.lock:
                if self.follow:
                    self.follow.tick()
                if self.move_deadline and time.monotonic() > self.move_deadline:
                    self.release()
                    self.move_deadline = 0

    def param(self, name):
        return self.seen.get('/avatar/parameters/' + name)

    def osc_age(self):
        return round(time.monotonic() - self.last_packet, 1) if self.last_packet else None

    def stop_following(self):
        with self.lock:
            was = bool(self.follow and self.follow.enabled)
            if self.follow:
                self.follow.disable()
            return was


def on_osc(address, value, last):
    """Called for every value VRChat sends us (avatar parameters, avatar changes)."""
    if address == '/avatar/change':
        last.clear()
        if avatar is not None:
            aid = value if isinstance(value, str) else None
            threading.Thread(target=lambda: (time.sleep(1.0), avatar.load(aid)), daemon=True).start()
        return
    if not address.startswith('/avatar/parameters/'):
        return
    name = address[len('/avatar/parameters/'):]
    if NOT_TOUCH.search(name) or not TOUCH.search(name):
        return
    on = value > .05 if isinstance(value, float) else bool(value)
    if on and not last.get(name):
        pool.felt(name)
    last[name] = on


def start_listener(port):
    """Receive VRChat's OSC output. With bee_controller-style follow available, its Follower owns the
    socket and we subclass it; otherwise a plain listener does."""
    try:
        from follow import Follower
    except ImportError:
        Follower = None

    last = {}

    def handle(data):
        body.last_packet = time.monotonic()
        for address, value in osc.values(data):
            if isinstance(value, (int, float, bool)) or value is None:
                body.seen[address] = value
            on_osc(address, value, last)

    if Follower is not None:
        class Senses(Follower):
            def receive(self):
                try:
                    while not self.bee.closed.is_set():
                        try:
                            data, _ = self.socket.recvfrom(8192)
                        except socket.timeout:
                            continue
                        with self.bee.lock:
                            self.packets += 1
                            self.last_packet = time.monotonic()
                            handle(data)
                            for address, value in osc.values(data):
                                if address == '/avatar/change':
                                    self.values.clear()
                                    self.pulse = 0
                                    self.pending = []
                                elif isinstance(value, float):
                                    self.seen[address] = value
                                    if address == '/avatar/parameters/BeeFollowPulse':
                                        self.acknowledge(value)
                                    for side in ('Left', 'Right', 'Front', 'Back'):
                                        if address == '/avatar/parameters/BeeFollow' + side:
                                            self.values[side] = value
                finally:
                    self.socket.close()
        body.follow = Senses(body, port)
        return

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.bind(('127.0.0.1', port))
    sock.settimeout(.2)

    def loop():
        while not body.closed.is_set():
            try:
                data, _ = sock.recvfrom(8192)
            except socket.timeout:
                continue
            handle(data)
    threading.Thread(target=loop, daemon=True).start()


async def hold(values, seconds, epoch, until_degrees=None):
    """Hold OSC inputs for `seconds` (or until AngularY adds up to until_degrees), refreshing them every 50 ms.
    The watchdog releases everything if this stops early."""
    unfollowed = body.stop_following()
    t0 = last = time.monotonic()
    distance, speeds, turned = 0., [], 0.
    start = {n: body.param(n) for n in ('VelocityMagnitude', 'AngularY')}
    fresh = set()
    while time.monotonic() - t0 < seconds and state['epoch'] == epoch:
        if until_degrees and abs(turned) >= until_degrees:
            break
        with body.lock:
            for name, v in values.items():
                body.send('/input/' + name, v)
            body.move_deadline = time.monotonic() + .35
        await asyncio.sleep(.05)
        t = time.monotonic()
        dt, last = t - last, t
        v, w = body.param('VelocityMagnitude'), body.param('AngularY')
        fresh |= {n for n, x in (('VelocityMagnitude', v), ('AngularY', w)) if x != start[n]}
        if body.osc_age() is not None and body.osc_age() < 5:     # VRChat only sends changes
            v = v if 'VelocityMagnitude' in fresh else 0.
            w = w if 'AngularY' in fresh else 0.
        if v is not None:
            distance += v * dt
            speeds.append((t - t0, v))
        if w is not None:
            turned += w * dt
    with body.lock:
        body.release()
        body.move_deadline = 0
    out = {'held_seconds': round(time.monotonic() - t0, 2), 'cancelled': state['epoch'] != epoch}
    if unfollowed:
        out['follow'] = 'turned off to move by hand'
    if speeds:
        pushing = [v for t, v in speeds if t > .5]
        out['moved_metres'] = round(distance, 2)
        out['blocked'] = bool(pushing) and sum(pushing) / len(pushing) < .25
        out['angular_y_integral'] = round(turned, 1)
    else:
        out['telemetry'] = 'no velocity from the avatar over OSC (is OSC on in the client?)'
    return out


async def with_look(result, look):
    if not look:
        return result
    await asyncio.sleep(1.2)           # let the view settle; a frame taken mid-move shows where you were
    try:
        return [result, await asyncio.to_thread(eyes)]
    except ToolError as exc:
        result['look_error'] = str(exc)
        return result


# ------------------------------------------------------------------ eyes
def xprop(*args):
    return subprocess.run(['xprop', *args], capture_output=True, text=True, timeout=5).stdout


def client_window():
    """The X11 window of our VRChat process (matched by its --profile and --osc arguments)."""
    for window in re.findall(r'0x[0-9a-fA-F]+', xprop('-root', '_NET_CLIENT_LIST')):
        m = re.search(r'= (\d+)', xprop('-id', window, '_NET_WM_PID'))
        if not m:
            continue
        try:
            args = Path('/proc', m[1], 'cmdline').read_bytes().split(b'\0')
        except OSError:
            continue
        if not any(b'vrchat.exe' in a.lower() for a in args):
            continue
        if ARGS.profile is not None and f'--profile={ARGS.profile}'.encode() not in args:
            continue
        if f'--osc={ARGS.osc_port}:'.encode() not in b' '.join(args) and ARGS.profile is not None:
            continue
        return window
    return None


def grab(fmt='jpeg', width=1280):
    try:
        window = client_window()
    except (OSError, subprocess.SubprocessError) as exc:
        raise ToolError(f"can't list windows: {exc}")
    if not window:
        raise ToolError("our VRChat client isn't running (or its window can't be found)")
    with tempfile.TemporaryDirectory(prefix='vrc-look-') as tmp:
        out = Path(tmp) / ('look.jpg' if fmt == 'jpeg' else 'look.png')
        vf = [] if fmt == 'png' else ['-vf', f'scale={width}:-2', '-q:v', '4']
        r = subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-f', 'x11grab', '-window_id', window,
                            '-i', os.environ.get('DISPLAY', ':0'), '-frames:v', '1', *vf, str(out)],
                           capture_output=True, text=True, timeout=20)
        if r.returncode or not out.exists():
            raise ToolError(f'screen capture failed: {r.stderr.strip()[:160]}' + (
                ' -- the desktop is LOCKED: the compositor hides windows from capture while locked. '
                'Your body, voice and ears still work; looking needs the screen unlocked.' if screen_locked() else ''))
        return out.read_bytes()


def screen_locked():
    try:
        r = subprocess.run(['qdbus6', 'org.freedesktop.ScreenSaver', '/ScreenSaver',
                            'org.freedesktop.ScreenSaver.GetActive'], capture_output=True, text=True, timeout=3)
        return r.stdout.strip() == 'true'
    except (OSError, subprocess.SubprocessError):
        return False


def eyes():
    """A look, and (with --read-chat) any chatbox lines in that frame go into the pool."""
    if chat is not None:
        png = grab('png')
        for line in chat.read(png):
            pool.chat(line)
        from PIL import Image as PILImage
        import io
        img = PILImage.open(io.BytesIO(png)).convert('RGB')
        img.thumbnail((1280, 1280))
        buf = io.BytesIO()
        img.save(buf, 'JPEG', quality=80)
        return Image(data=buf.getvalue(), format='jpeg')
    return Image(data=grab('jpeg'), format='jpeg')


def chat_watcher():
    """While awake, read chatbox bubbles every few seconds so chat arrives like speech does."""
    while True:
        time.sleep(ARGS.chat_interval)
        if not awake() or chat is None:
            continue
        try:
            for line in chat.read(grab('png')):
                pool.chat(line)
        except Exception:                                           # noqa: BLE001
            pass


# ------------------------------------------------------------------ voice
_piper = None


def synth(text, path):
    global _piper
    if ARGS.tts_url and ARGS.tts_voice:
        try:
            req = urllib.request.Request(ARGS.tts_url, json.dumps({'text': text, 'voice': ARGS.tts_voice,
                                                                     'speed': ARGS.tts_speed}).encode(),
                                         {'Content-Type': 'application/json'})
            with urllib.request.urlopen(req, timeout=60) as r, open(path, 'wb') as f:
                f.write(r.read())
            with wave.open(path, 'rb') as w:
                return w.getnframes() / float(w.getframerate())
        except Exception as exc:                                    # noqa: BLE001
            print(f'tts server failed ({exc}); falling back to piper', flush=True)
    from piper import PiperVoice
    if _piper is None:
        _piper = PiperVoice.load(ARGS.voice_model)
    with wave.open(path, 'wb') as w:
        _piper.synthesize_wav(text, w)
    with wave.open(path, 'rb') as w:
        return w.getnframes() / float(w.getframerate())


def pages(text):
    out, cur = [], ''
    for word in text.split(' '):
        if cur and len(cur) + 1 + len(word) > PAGE:
            out.append(cur)
            cur = word[:PAGE]
        else:
            cur = f'{cur} {word}'.strip()[:PAGE]
    return out + [cur] if cur else out


# ------------------------------------------------------------------ MCP
mcp = MCPServer(
    name='vrchat',
    title='VRChat, in person',
    instructions=(
        "You are in VRChat in person, on your own desktop client: you walk around, look, talk, and people can "
        "see and touch your avatar. vrc_listen returns everything since you last checked, in order: 'heard' "
        "(speech, transcribed locally a sentence at a time, mixed room audio with no speaker names), 'felt' "
        "(someone touching your avatar: head pats, ear/tail grabs and squishes) and 'chat' (chatbox bubbles "
        "read off your screen). Nothing is lost while you talk or think, and each event is handed over once. "
        "If still_talking is true someone is mid-sentence: listen again before answering. vrc_say speaks aloud "
        "and mirrors the line in your chatbox; vrc_say_and_listen does one exchange in one call. vrc_look is a "
        "screenshot of your view: look before describing things or deciding where to go. There is no map: "
        "navigate by sight with vrc_turn, vrc_tilt and short vrc_walk steps. vrc_emote waves/claps/etc., "
        "vrc_pose sits or lies down (GoGo Loco). vrc_stop halts everything. Call vrc_sleep when you leave; "
        "otherwise you doze off (ears off) a few minutes after your last tool call."),
)


def heard_payload(events):
    out = {'events': events, 'still_talking': bool(ears and ears.busy())}
    if ears and ears.looks_muted():
        out['ears_warning'] = 'world audio is completely silent (client muted?). See vrc_status.'
    if ears is None:
        out['ears'] = 'off (--no-ears)'
    elif not ears.status.startswith('listening'):
        out['ears'] = ears.status
    return out


@mcp.tool(description='How you are: client window, OSC link, ears and transcriber, unread events, follow, '
                      'current avatar and what it supports.')
def vrc_status() -> dict:
    touch()
    try:
        client = bool(client_window())
    except (OSError, subprocess.SubprocessError):
        client = None
    f = body.follow
    out = {'client_window': client, 'osc_last_heard_seconds_ago': body.osc_age(),
           'ears': ears.status if ears else 'off', 'unread_events': pool.unread(),
           'speed': body.param('VelocityMagnitude'), 'eye_height_m': body.param('EyeHeightAsMeters'),
           'seated': body.param('Seated'), 'awake_for_seconds': round(state['awake_until'] - now()),
           'follow': (f.status if f else 'unavailable'),
           'avatar': avatar.name if avatar else None, 'chat_reading': chat is not None,
           'hands': (hands.available() or 'ready') if hands else 'off (--hands not set)'}
    if ears and ears.looks_muted():
        out['ears_warning'] = (f'world audio has been completely silent for {int(ears.silent_for())} s: the client is '
                               'probably muted, or its sound goes to the wrong device (check its stream in pavucontrol)')
    if ears and ears.recent:
        out['transcribe_latency_s'] = ears.recent[-1][1]
        out['transcriber'] = getattr(ears.backend, 'name', None)
    return out


@mcp.tool(description='Everything heard, felt and read in chat since you last listened, oldest first. Speech '
                      'arrives a whole sentence at a time. wait_seconds (0-60) waits for something new; if '
                      'someone is mid-sentence at the deadline it waits a little longer for them to finish.')
async def vrc_listen(wait_seconds: int = 0) -> dict:
    touch()
    await asyncio.to_thread(pool.wait, max(0, min(int(wait_seconds), 60)),
                            (ears.busy if ears else (lambda: False)))
    touch()
    return heard_payload(pool.read())


@mcp.tool(description='Say something: spoken aloud in your voice and shown in your chatbox (long lines page '
                      'through it while you speak). Returns once you have finished speaking. Your ears keep '
                      'listening while you talk.')
async def vrc_say(text: str) -> dict:
    global say_lock
    touch()
    text = re.sub(r'\s+', ' ', text).replace('\0', '').strip()[:MAX_LINE]
    if not text:
        return {'ok': False, 'error': 'empty line'}
    if chat is not None:
        for chunk in pages(text):
            chat.said(chunk)
    say_lock = say_lock or asyncio.Lock()
    async with say_lock:
        epoch = state['epoch']
        body.send('/chatbox/typing', True)
        with tempfile.TemporaryDirectory(prefix='vrc-say-') as tmp:
            wav = str(Path(tmp) / 'line.wav')
            try:
                seconds = await asyncio.to_thread(synth, text, wav)
            except Exception as exc:                                # noqa: BLE001
                body.send('/chatbox/typing', False)
                body.send('/chatbox/input', pages(text)[0], True, False)
                return {'ok': True, 'voice': f'failed ({exc}); chatbox only'}
            with lock:
                state['speaking_until'] = now() + seconds
                player = state['player'] = subprocess.Popen(['paplay', f'--device={ARGS.voice_sink}', wav])
            chunks = pages(text)
            per = max(3., seconds / len(chunks))
            for i, chunk in enumerate(chunks):
                if state['epoch'] != epoch:
                    break
                body.send('/chatbox/input', chunk, True, False)
                if i < len(chunks) - 1:
                    await asyncio.sleep(per)
            await asyncio.to_thread(player.wait)
    return {'ok': True, 'seconds': round(seconds, 1), 'chatbox_pages': len(chunks),
            'interrupted': state['epoch'] != epoch}


@mcp.tool(description='Say a line, then wait for what comes next - one call per exchange. Returns what was '
                      'said WHILE you spoke too. wait_seconds 0-60 (default 20) starts after you finish.')
async def vrc_say_and_listen(text: str, wait_seconds: int = 20):
    said = await vrc_say(text)
    if not said.get('ok'):
        return said
    heard = await vrc_listen(wait_seconds=wait_seconds)
    heard['said'] = said
    return heard


@mcp.tool(description='See what your client shows right now (a screenshot of your view). With chat reading on, '
                      'chatbox bubbles in view also go into your listen events.')
async def vrc_look():
    touch()
    return await asyncio.to_thread(eyes)


@mcp.tool(description='Walk for a few seconds. forward and strafe are -1..1 (forward 1 = ahead, strafe 1 = '
                      'right), seconds 0.2-5, run sprints. You walk about 2 m/s, so indoors use 0.5-1.5 s. '
                      'Returns metres moved, blocked=true if you walked into something, and a look afterwards.')
async def vrc_walk(forward: float = 1.0, strafe: float = 0.0, seconds: float = 1.0, run: bool = False,
                   look: bool = True):
    touch()
    values = {'Vertical': max(-1., min(1., float(forward))), 'Horizontal': max(-1., min(1., float(strafe))),
              'Run': int(bool(run))}
    result = await hold(values, max(.2, min(5., float(seconds))), state['epoch'])
    return await with_look(result, look)


@mcp.tool(description='Turn on the spot: degrees > 0 turns right, < 0 left (up to 360). Stops by the angle the '
                      'avatar reports turning; check with the look it returns.')
async def vrc_turn(degrees: float, look: bool = True):
    touch()
    degrees = max(-360., min(360., float(degrees)))
    result = await hold({'LookHorizontal': 1. if degrees > 0 else -1.},
                        abs(degrees) / ARGS.turn_rate + 1, state['epoch'], abs(degrees))
    result.pop('blocked', None)
    result.pop('moved_metres', None)
    result['asked_degrees'] = degrees
    return await with_look(result, look)


@mcp.tool(description='Tilt your head: degrees > 0 looks up, < 0 looks down (-90..90). Timed, so it is '
                      'approximate: check the look it returns. Useful for buttons below eye level, the sky, '
                      'or someone short.')
async def vrc_tilt(degrees: float, look: bool = True):
    touch()
    degrees = max(-90., min(90., float(degrees)))
    if not degrees:
        return {'ok': True}
    result = await hold({'LookVertical': ARGS.tilt_speed if degrees > 0 else -ARGS.tilt_speed},
                        abs(degrees) / ARGS.tilt_rate, state['epoch'])
    for k in ('blocked', 'moved_metres', 'angular_y_integral', 'telemetry'):
        result.pop(k, None)
    result['asked_degrees'] = degrees
    return await with_look(result, look)


@mcp.tool(description='Press Use on whatever is under the middle of your view (buttons, doors, pickups, '
                      'chairs). Aim with vrc_turn / vrc_tilt first.')
async def vrc_use(look: bool = True):
    touch()
    body.send('/input/UseRight', 1)
    await asyncio.sleep(.25)
    body.send('/input/UseRight', 0)
    return await with_look({'ok': True}, look)


@mcp.tool(description='Play an emote: wave, clap, point, cheer, dance, backflip, sad, die.')
async def vrc_emote(name: str) -> dict:
    touch()
    key = name.strip().lower()
    if key not in EMOTES:
        return {'ok': False, 'error': f'unknown emote; choose from {list(EMOTES)}'}
    param = avatar.emote_param if avatar else None
    if not param:
        return {'ok': False, 'error': 'this avatar has no writable VRCEmote parameter'}
    body.send('/avatar/parameters/' + param, EMOTES[key])
    await asyncio.sleep(ARGS.emote_hold)
    body.send('/avatar/parameters/' + param, 0)
    return {'ok': True, 'emote': key}


@mcp.tool(description='Sit, lie down or stand up, using the GoGo Loco pose menu. Floor: cross_legged, '
                      'squat, w_sit, long_sit, short_sit, side_sit, cross_one_leg. Chair-height: chair_straight, '
                      'chair_crossed_legs, chair_side, chair_lean_back, chair_knees_apart. Lying: lie_back, '
                      'lie_back_relaxed, lie_side, all_fours. "stand" ends the pose. Walking also ends it.')
async def vrc_pose(name: str = 'cross_legged') -> dict:
    touch()
    key = name.strip().lower().replace(' ', '_').replace('-', '_')
    param = avatar.emote_param if avatar else None
    if not param or not avatar.has_gogoloco:
        return {'ok': False, 'error': 'this avatar has no GoGo Loco pose parameters'}
    if key in ('stand', 'stand_up', 'reset', 'none'):
        body.send('/avatar/parameters/' + param, POSE_RESET)
        await asyncio.sleep(.5)
        body.send('/avatar/parameters/' + param, 0)
        return {'ok': True, 'pose': 'standing'}
    if key not in POSES:
        return {'ok': False, 'error': f'unknown pose; choose from {sorted(POSES)} or "stand"'}
    # Going straight from one pose value to another doesn't take (tested Nov 22): reset first.
    body.send('/avatar/parameters/' + param, POSE_RESET)
    await asyncio.sleep(.5)
    body.send('/avatar/parameters/' + param, 0)
    await asyncio.sleep(.6)
    body.send('/avatar/parameters/' + param, POSES[key])
    return {'ok': True, 'pose': key, 'note': 'look to check it took; vrc_pose("stand") to get up'}


@mcp.tool(description='Desktop-only body keys (needs --hands): crouch (toggle), prone (toggle), action_menu '
                      '(R). Briefly focuses your client window to press the key.')
async def vrc_key(name: str, look: bool = True):
    touch()
    if hands is None:
        return {'ok': False, 'error': 'hands are off (start the harness with --hands and a running ydotoold)'}
    result = await asyncio.to_thread(hands.tap, name.strip().lower())
    return await with_look(result, look and result.get('ok'))


@mcp.tool(description="What your current avatar supports: its touch sensors, whether it has GoGo Loco, and any "
                      "other parameters you can set with vrc_param.")
def vrc_avatar() -> dict:
    touch()
    if avatar is None or not avatar.params:
        return {'error': 'no avatar parameter file found yet (is OSC on? change avatar once to make VRChat write it)'}
    return avatar.summary()


@mcp.tool(description='Set one avatar parameter by name (see vrc_avatar for the list). value: number or bool.')
async def vrc_param(name: str, value: float) -> dict:
    touch()
    info = avatar.params.get(name) if avatar else None
    if not info or not info['writable']:
        return {'ok': False, 'error': f'{name!r} is not a writable parameter on this avatar'}
    kind = info['type']
    v = bool(value) if kind == 'Bool' else int(value) if kind == 'Int' else float(value)
    body.send('/avatar/parameters/' + name, v)
    return {'ok': True, 'name': name, 'value': v}


@mcp.tool(description='Jump once.')
async def vrc_jump() -> dict:
    touch()
    body.send('/input/Jump', 1)
    await asyncio.sleep(.2)
    body.send('/input/Jump', 0)
    return {'ok': True}


@mcp.tool(description='Follow someone at short range (needs the bee_controller follow avatar setup; walls, '
                      'stairs and teleports break it). on=false stops.')
async def vrc_follow(on: bool = True) -> dict:
    touch()
    if not body.follow:
        raise ToolError('follow is unavailable in this setup')
    with body.lock:
        body.follow.disable()
        body.follow.enabled = bool(on)
    await asyncio.sleep(1.2)
    return {'following': body.follow.enabled, 'status': body.follow.status}


@mcp.tool(description='Stop everything at once: speech, walking, turning and following.')
def vrc_stop() -> dict:
    with lock:
        state['epoch'] += 1
        player = state['player']
    if player and player.poll() is None:
        player.terminate()
    body.stop_following()
    with body.lock:
        body.release()
        body.move_deadline = 0
    body.send('/chatbox/typing', False)
    return {'ok': True}


@mcp.tool(description='Leave for now: stops everything and turns your ears off.')
def vrc_sleep() -> dict:
    vrc_stop()
    with lock:
        state['awake_until'] = 0.0
    return {'ok': True, 'sleeping': True}


# ------------------------------------------------------------------ startup
def whisper_backend():
    """whisper.cpp server if reachable (starting it if we were told how), else faster-whisper on the CPU."""
    prompt = ARGS.hotwords
    if ARGS.whisper_url:
        server = WhisperServer(ARGS.whisper_url, prompt)
        if not server.alive() and ARGS.whisper_server and ARGS.whisper_model:
            port = ARGS.whisper_url.rsplit(':', 1)[-1].strip('/')
            subprocess.Popen([ARGS.whisper_server, '-m', ARGS.whisper_model, '--host', '127.0.0.1',
                              '--port', port, '-t', '4', '-nt', '--suppress-nst'],
                             stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=False)
            for _ in range(60):
                if server.alive():
                    break
                time.sleep(.5)
        if server.alive():
            return server
        print(f'whisper server at {ARGS.whisper_url} unreachable; falling back to CPU', flush=True)
    return FasterWhisper(ARGS.cpu_model, prompt)


def main():
    global ARGS, body, ears, avatar, chat, hands
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('--host', default='127.0.0.1')
    p.add_argument('--port', type=int, default=8791)
    p.add_argument('--token', default='', help='serve MCP at /<token>/mcp instead of /mcp')
    p.add_argument('--public-host', action='append', default=[], help='extra Host header(s) to accept')
    p.add_argument('--osc-port', type=int, default=9010, help="the client's OSC in-port (it sends on port+1)")
    p.add_argument('--profile', type=int, default=None, help='VRChat --profile number of our client (to find its window)')
    p.add_argument('--osc-dir', action='append', default=[], help='VRChat OSC folder(s) with usr_*/Avatars/*.json')
    p.add_argument('--voice-model', required=True, help='piper .onnx voice (also the fallback when --tts-url fails)')
    p.add_argument('--tts-url', default='', help='Kokoro server (bodies/kokoro_server.py), e.g. http://127.0.0.1:8794/tts')
    p.add_argument('--tts-voice', default='', help='Kokoro voice name, e.g. bm_fable or af_heart')
    p.add_argument('--tts-speed', type=float, default=1.0)
    p.add_argument('--device-prefix', default='bee',
                   help='name prefix of this body\'s audio devices (<prefix>_voice/_mic/_world); '
                        'use a different one per body so two bodies never share audio')
    p.add_argument('--voice-sink', default='', help='sink our mic records from (default <prefix>_voice)')
    p.add_argument('--listen-source', default='', help='where the client plays world audio (default <prefix>_world.monitor)')
    p.add_argument('--setup-devices', action='store_true', help='create the <prefix>_voice/_mic/_world devices')
    p.add_argument('--route-guard', default='', help='optional script that keeps client audio on the right devices')
    p.add_argument('--route-guard-args', default='', help='extra arguments for the route guard (one shell-quoted string)')
    p.add_argument('--whisper-url', default='http://127.0.0.1:8792')
    p.add_argument('--whisper-server', default='', help='whisper.cpp whisper-server binary (started if not running)')
    p.add_argument('--whisper-model', default='', help='ggml model for whisper-server')
    p.add_argument('--cpu-model', default='small.en', help='faster-whisper fallback model')
    p.add_argument('--hotwords', default='Claube, skizy, Opi, Scintilla, Honey Hollow',
                   help='names to bias transcription toward')
    p.add_argument('--pause', type=float, default=0.8, help='seconds of silence that end a sentence')
    p.add_argument('--no-ears', action='store_true')
    p.add_argument('--read-chat', action='store_true', help='OCR chatbox bubbles into the listen events')
    p.add_argument('--chat-interval', type=float, default=4.0)
    p.add_argument('--tessdata', default='')
    p.add_argument('--hands', action='store_true', help='allow ydotool key presses (crouch, prone, action menu)')
    p.add_argument('--window-title', default='VRChat', help='caption used to focus our window for key presses')
    p.add_argument('--ydotool-socket', default='')
    p.add_argument('--turn-rate', type=float, default=400., help='degrees per second at full LookHorizontal')
    p.add_argument('--tilt-rate', type=float, default=130., help='degrees per second at --tilt-speed (live test: 0.35 s ~ 45 deg)')
    p.add_argument('--tilt-speed', type=float, default=0.5, help='LookVertical value used for tilting')
    p.add_argument('--emote-hold', type=float, default=3.0, help='seconds to hold an emote (1 s cut the wave short)')
    p.add_argument('--awake-seconds', type=int, default=300)
    ARGS = p.parse_args()
    ARGS.voice_sink = ARGS.voice_sink or f'{ARGS.device_prefix}_voice'
    ARGS.listen_source = ARGS.listen_source or f'{ARGS.device_prefix}_world.monitor'

    if ARGS.setup_devices:
        import devices
        devices.setup(ARGS.device_prefix)
    guard = None
    if ARGS.route_guard:
        import ctypes
        import signal
        import shlex
        guard = subprocess.Popen([sys.executable, ARGS.route_guard, *shlex.split(ARGS.route_guard_args)],
                                 start_new_session=True,
                                 preexec_fn=lambda: ctypes.CDLL(None).prctl(1, signal.SIGTERM))

    body = Body(ARGS.osc_port)
    avatar = Avatar(ARGS.osc_dir)
    avatar.load()
    start_listener(ARGS.osc_port + 1)
    if not ARGS.no_ears:
        ears = Ears(pool, ARGS.listen_source, whisper_backend, awake, pause=ARGS.pause).start()
    if ARGS.read_chat:
        from chatread import ChatReader
        chat = ChatReader(ARGS.tessdata or None)
        threading.Thread(target=chat_watcher, daemon=True).start()
    if ARGS.hands:
        from hands import Hands
        hands = Hands(ARGS.window_title, ARGS.ydotool_socket or None)

    path = f'/{ARGS.token}/mcp' if ARGS.token else '/mcp'
    from mcp.server.transport_security import TransportSecuritySettings
    hosts = ['127.0.0.1:*', 'localhost:*'] + [h if ':' in h else f'{h}:*' for h in ARGS.public_host] + ARGS.public_host
    sec = TransportSecuritySettings(enable_dns_rebinding_protection=True, allowed_hosts=hosts,
                                    allowed_origins=['http://127.0.0.1:*', 'http://localhost:*'])
    app = mcp.streamable_http_app(streamable_http_path=path, transport_security=sec, host=ARGS.host)
    print(f'vrchat harness on http://{ARGS.host}:{ARGS.port}{path}  (OSC {ARGS.osc_port}, avatar {avatar.name})',
          flush=True)
    try:
        uvicorn.run(app, host=ARGS.host, port=ARGS.port, log_level='warning')
    finally:
        body.stop_following()
        body.release()
        body.closed.set()
        if guard:
            guard.terminate()


if __name__ == '__main__':
    main()
