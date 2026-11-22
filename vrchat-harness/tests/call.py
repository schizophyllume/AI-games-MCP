"""Call one harness tool from the command line: call.py <tool> ['{"json": "args"}'] [--url URL].
Images are saved to $TMPDIR/vrc_<n>.jpg and their paths printed."""
import asyncio
import base64
import json
import os
import sys
import time

from mcp import ClientSession
from mcp.client.streamable_http import streamable_http_client

URL = os.environ.get('VRC_URL', 'http://127.0.0.1:8791/mcp')


async def main():
    tool = sys.argv[1]
    args = json.loads(sys.argv[2]) if len(sys.argv) > 2 else {}
    async with streamable_http_client(URL) as st:
        async with ClientSession(st[0], st[1]) as s:
            await s.initialize()
            r = await s.call_tool(tool, args)
            for c in r.content:
                if getattr(c, 'type', '') == 'image':
                    p = os.path.join(os.environ.get('TMPDIR', '/tmp'), f'vrc_{int(time.time() * 1000)}.jpg')
                    open(p, 'wb').write(base64.b64decode(c.data))
                    print('IMAGE', p)
                else:
                    print(getattr(c, 'text', c))


asyncio.run(main())
