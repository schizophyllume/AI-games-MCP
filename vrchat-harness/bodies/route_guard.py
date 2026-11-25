#!/usr/bin/env python3
"""Keep one VRChat client's audio on its own body devices.

The client is recognised by its Wine prefix and --profile number. Its playback goes to
<device-prefix>_world and its recording to <device-prefix>_mic, checked once a second.
Other VRChat clients are never touched, so one guard per body can run side by side.

  route_guard.py --wine-prefix ~/vrc-bodies/mira/pfx --profile 2 --device-prefix mira [--dry-run]
"""
import argparse
import fcntl
import json
import os
from pathlib import Path
import subprocess
import tempfile
import time


def pactl(*args):
    return subprocess.check_output(['pactl', *args], text=True, timeout=4).strip()


def ours(pid, prefix, profile):
    try:
        proc = Path('/proc', str(int(pid)))
        args = (proc/'cmdline').read_bytes().split(b'\0')
        if not any(a.lower().endswith(b'vrchat.exe') for a in args):
            return False
        env = dict(v.split(b'=', 1) for v in (proc/'environ').read_bytes().split(b'\0') if b'=' in v)
        wine = Path(os.fsdecode(env.get(b'WINEPREFIX', b'/nonexistent'))).resolve()
        return wine == prefix and f'--profile={profile}'.encode() in args
    except (OSError, ValueError):
        return False


def repair(prefix, profile, dev, dry=False):
    sinks = {s['index']: s['name'] for s in json.loads(pactl('-f', 'json', 'list', 'sinks'))}
    sources = {s['index']: s['name'] for s in json.loads(pactl('-f', 'json', 'list', 'sources'))}
    cache = {}
    defaults = {'sink': pactl('get-default-sink'), 'source': pactl('get-default-source')}
    for kind, key, table, move, target in [('sink-inputs', 'sink', sinks, 'move-sink-input', f'{dev}_world'),
                                           ('source-outputs', 'source', sources, 'move-source-output', f'{dev}_mic')]:
        if target not in table.values():
            continue
        for stream in json.loads(pactl('-f', 'json', 'list', kind)):
            props = stream.get('properties', {})
            if props.get('application.name') != 'VRChat.exe':
                continue
            pid = props.get('application.process.id')
            if pid not in cache:
                cache[pid] = ours(pid, prefix, profile)
            current = table.get(stream.get(key), '')
            dest = None
            if cache[pid] and current != target:
                dest = target
            elif not cache[pid] and current.startswith(f'{dev}_'):
                # Another VRChat client (e.g. the human's) landed on this body's devices: send it home.
                home = defaults['sink' if key == 'sink' else 'source']
                if not home.startswith(f'{dev}_') and not home.endswith('.monitor'):
                    dest = home
            if dest:
                print(f'{dev} {kind} {stream["index"]}: {current} -> {dest}', flush=True)
                if not dry:
                    pactl(move, str(stream['index']), dest)


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--wine-prefix', required=True, help='the client\'s WINEPREFIX (the .../pfx folder)')
    p.add_argument('--profile', type=int, required=True)
    p.add_argument('--device-prefix', required=True)
    p.add_argument('--dry-run', action='store_true')
    a = p.parse_args()
    prefix = Path(a.wine_prefix).expanduser().resolve()
    if a.dry_run:
        return repair(prefix, a.profile, a.device_prefix, True)
    lock = open(Path(tempfile.gettempdir())/f'vrc-route-{a.device_prefix}.lock', 'w')
    try:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except BlockingIOError:
        raise SystemExit(f'route guard for {a.device_prefix} already running')
    try:
        while True:
            try:
                repair(prefix, a.profile, a.device_prefix)
            except (OSError, ValueError, subprocess.SubprocessError) as exc:
                print(type(exc).__name__ + ': retrying audio routing', flush=True)
            time.sleep(1)
    except KeyboardInterrupt:
        pass


if __name__ == '__main__':
    main()
