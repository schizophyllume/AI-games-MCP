#!/usr/bin/env python3
"""Give one VRChat client's X11 window a fixed title (so --hands can focus it).

  title_window.py --profile 2 --osc 9020 --title "MIRA VRCHAT"
"""
import argparse
import pathlib
import re
import subprocess
import time


def xprop(*args):
    return subprocess.run(['xprop', *args], capture_output=True, text=True, timeout=5)


def matches(window, profile, osc):
    m = re.search(r'= (\d+)', xprop('-id', window, '_NET_WM_PID').stdout)
    if not m:
        return False
    try:
        args = pathlib.Path('/proc', m[1], 'cmdline').read_bytes().split(b'\0')
    except OSError:
        return False
    return (any(b'vrchat.exe' in a.lower() for a in args) and f'--profile={profile}'.encode() in args
            and any(a.startswith(f'--osc={osc}:'.encode()) for a in args))


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--profile', type=int, required=True)
    p.add_argument('--osc', type=int, required=True)
    p.add_argument('--title', required=True)
    a = p.parse_args()
    deadline, found = time.monotonic() + 180, False
    while True:
        windows = re.findall(r'0x[0-9a-fA-F]+', xprop('-root', '_NET_CLIENT_LIST').stdout)
        hits = [w for w in windows if matches(w, a.profile, a.osc)]
        if hits:
            found = True
            for w in hits:
                for prop in ('_NET_WM_NAME', 'WM_NAME'):
                    if f'= "{a.title}"' not in xprop('-id', w, prop).stdout:
                        xprop('-id', w, '-f', prop, '8u', '-set', prop, a.title)
        elif found or time.monotonic() > deadline:
            return
        time.sleep(3)


if __name__ == '__main__':
    main()
