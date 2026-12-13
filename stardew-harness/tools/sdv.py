#!/usr/bin/env python3
"""Poke the SdvHarness mod by hand.

    sdv.py state
    sdv.py look radius=8
    sdv.py goto place=pierre
    sdv.py use tile=[64,15] item=hoe
    sdv.py --port 51791 title action=status
    sdv.py events            # print events as they arrive (ctrl-c to stop)

Values are parsed as JSON when they can be ([1,2], 5, true), else kept as text.
"""
import json
import os
import socket
import sys

port = int(os.environ.get('SDV_HARNESS_PORT', '51790'))
args = sys.argv[1:]
if args[:1] == ['--port']:
    port = int(args[1])
    args = args[2:]
if not args:
    sys.exit(__doc__)

sock = socket.create_connection(('127.0.0.1', port), timeout=5)
sock.settimeout(None)
f = sock.makefile('rwb')

if args[0] == 'events':
    for line in f:
        print(line.decode().strip(), flush=True)
    sys.exit()

req = {'id': 1, 'cmd': args[0]}
for a in args[1:]:
    k, _, v = a.partition('=')
    try:
        req[k] = json.loads(v)
    except ValueError:
        req[k] = v
f.write((json.dumps(req) + '\n').encode())
f.flush()
for line in f:
    msg = json.loads(line)
    if msg.get('id') != 1:
        print('event:', json.dumps(msg), file=sys.stderr)
        continue
    if msg.get('ok'):
        data = msg.get('data')
        if isinstance(data, dict) and 'map' in data and isinstance(data['map'], dict):
            print('\n'.join(data['map'].pop('rows')))
            data['map'].pop('legend', None)
        if isinstance(data, dict) and data.get('jpeg_b64'):
            import base64
            out = os.environ.get('SDV_SHOT', 'sdv-shot.jpg')
            open(out, 'wb').write(base64.b64decode(data.pop('jpeg_b64')))
            data['saved'] = out
        print(json.dumps(data, indent=1))
    else:
        print('ERROR:', msg.get('error'))
        sys.exit(1)
    break
