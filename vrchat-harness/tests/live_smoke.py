"""Smoke test against a running harness (no VRChat needed for most of it).

    .venv/bin/python tests/live_smoke.py [http://127.0.0.1:8795/mcp] [osc_out_port] [test_sink]

Fakes avatar touches by sending OSC to the harness's listen port, plays a speech sample into the
listen source while the harness speaks, and checks it all comes back through vrc_listen in order.
"""
import asyncio
import os
import socket
import subprocess
import sys
import threading
import time

sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'harness'))
import osc  # noqa: E402
from mcp import ClientSession  # noqa: E402
from mcp.client.streamable_http import streamable_http_client  # noqa: E402

URL = sys.argv[1] if len(sys.argv) > 1 else 'http://127.0.0.1:8795/mcp'
LISTEN_PORT = int(sys.argv[2]) if len(sys.argv) > 2 else 9031
SINK = sys.argv[3] if len(sys.argv) > 3 else 'opi_test'
SAMPLE = os.environ.get('SAMPLE', 'samples/jfk.wav')   # any short speech wav (whisper.cpp ships jfk.wav)


def text(res):
    return res.content[0].text if res.content else str(res)


async def main():
    async with streamable_http_client(URL) as streams:
        async with ClientSession(streams[0], streams[1]) as s:
            await s.initialize()
            print([t.name for t in (await s.list_tools()).tools])
            print('status:', text(await s.call_tool('vrc_status', {})))
            print('avatar:', text(await s.call_tool('vrc_avatar', {}))[:300])
            u = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
            for v in (True, False, True):
                u.sendto(osc.packet('/avatar/parameters/Ear_L_IsGrabbed', v), ('127.0.0.1', LISTEN_PORT))
                time.sleep(.1)
            u.sendto(osc.packet('/avatar/parameters/Tail_Squish', 0.6), ('127.0.0.1', LISTEN_PORT))
            u.sendto(osc.packet('/avatar/parameters/Go/Locomotion', True), ('127.0.0.1', LISTEN_PORT))
            time.sleep(1.5)
            threading.Thread(target=lambda: (time.sleep(1), subprocess.run(['paplay', f'--device={SINK}', SAMPLE]))).start()
            print('say:', text(await s.call_tool('vrc_say', {'text': 'Hello skizy, this is a test of my new ears.'})))
            print('listen1:', text(await s.call_tool('vrc_listen', {'wait_seconds': 15})))
            print('listen2:', text(await s.call_tool('vrc_listen', {'wait_seconds': 8})))
            print('emote:', text(await s.call_tool('vrc_emote', {'name': 'wave'})))
            print('pose:', text(await s.call_tool('vrc_pose', {'name': 'cross_legged'})))
            print('status:', text(await s.call_tool('vrc_status', {})))


asyncio.run(main())
