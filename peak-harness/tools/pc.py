#!/usr/bin/env python3
"""Tiny bridge client for poking the plugin by hand: pc.py <cmd> [json-args]"""
import json, socket, sys

def call(cmd, wait=40, **args):
    s = socket.create_connection(('127.0.0.1', 51777), timeout=wait)
    s.sendall((json.dumps({'id': 1, 'cmd': cmd, **args}) + '\n').encode())
    f = s.makefile('rb')
    while True:
        msg = json.loads(f.readline())
        if msg.get('id') == 1:
            return msg

if __name__ == '__main__':
    args = json.loads(sys.argv[2]) if len(sys.argv) > 2 else {}
    reply = call(sys.argv[1], **args)
    data = reply.get('data')
    if isinstance(data, dict) and data.get('jpeg_b64'):
        import base64
        out = args.get('out', '/tmp/peak.jpg')
        open(out, 'wb').write(base64.b64decode(data.pop('jpeg_b64')))
        data['saved'] = out
    print(json.dumps(reply, indent=1))
