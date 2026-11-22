import asyncio, sys
from mcp import ClientSession
from mcp.client.streamable_http import streamable_http_client
async def main():
    async with streamable_http_client(sys.argv[1]) as st:
        async with ClientSession(st[0], st[1]) as s:
            await s.initialize()
            r = await s.call_tool(sys.argv[2], {'wait_seconds': int(sys.argv[3])} if len(sys.argv) > 3 else {})
            print(r.content[0].text if r.content else r)
asyncio.run(main())
