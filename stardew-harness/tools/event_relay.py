#!/usr/bin/env python3
"""Keeps one AI's events between tool calls. Stdlib only.

Some MCP hosts (Hermes, for one) start the MCP server for each tool call and stop it afterwards, so anything said
in between (game chat, Twitch chat, game events) would be lost. This stays running next to the game copy:

  - it stays connected to the mod's bridge and appends every event to ~/.cache/sdv-events/<port>.jsonl
  - with SDV_STREAM=1 and Twitch signed in (tools/twitch_auth.py), it holds the Twitch chat connection, appends
    viewer messages to the same file, and sends the AI's Twitch replies (from the MCP server, over a local socket)

    python3 tools/event_relay.py 51791        # port of the game copy's bridge

The MCP server reads new lines from that file on every call (it remembers how far it got).
"""
import json
import os
import pathlib
import socket
import sys
import threading
import time

ROOT = pathlib.Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / 'mcp'))
import twitch  # noqa: E402

PORT = int(sys.argv[1] if len(sys.argv) > 1 else os.environ.get('SDV_HARNESS_PORT', '51790'))
DIR = pathlib.Path.home() / '.cache' / 'sdv-events'
LOG = DIR / ('%d.jsonl' % PORT)
SAY_PORT = PORT + 200          # the MCP server sends Twitch replies here
LOCK = threading.Lock()


def append(evt):
    evt = dict(evt)
    evt.setdefault('at', time.strftime('%H:%M:%S'))
    with LOCK, LOG.open('a') as f:
        f.write(json.dumps(evt) + '\n')


def bridge_loop():
    # Stay connected to the game; reconnect when it restarts.
    while True:
        try:
            with socket.create_connection(('127.0.0.1', PORT), timeout=5) as s:
                s.settimeout(None)
                append({'event': 'relay', 'text': 'connected to the game'})
                buf = b''
                while True:
                    data = s.recv(1 << 20)
                    if not data:
                        break
                    buf += data
                    while b'\n' in buf:
                        line, buf = buf.split(b'\n', 1)
                        try:
                            msg = json.loads(line)
                        except ValueError:
                            continue
                        if 'event' in msg:
                            append(msg)
        except OSError:
            pass
        time.sleep(3)


def say_server(tw):
    # One JSON line per connection: {"say": "..."} -> {"ok": true} / {"ok": false, "error": "..."}
    srv = socket.create_server(('127.0.0.1', SAY_PORT))
    while True:
        conn, _ = srv.accept()
        with conn:
            try:
                req = json.loads(conn.makefile('rb').readline())
                tw.say(req['say'])
                reply = {'ok': True}
            except Exception as e:   # report, keep serving
                reply = {'ok': False, 'error': str(e)}
            conn.sendall((json.dumps(reply) + '\n').encode())


def main():
    DIR.mkdir(parents=True, exist_ok=True)
    threading.Thread(target=bridge_loop, daemon=True).start()
    if os.environ.get('SDV_STREAM') == '1':
        tw = twitch.Twitch(append)
        if tw.start():
            threading.Thread(target=say_server, args=(tw,), daemon=True).start()
            append({'event': 'relay', 'text': 'Twitch chat connected for #' + tw.cfg['channel'] if tw.cfg else 'Twitch starting'})
        else:
            append({'event': 'relay', 'text': 'Twitch is not set up (tools/twitch_auth.py)'})
    while True:
        time.sleep(3600)


if __name__ == '__main__':
    main()
