#!/usr/bin/env python3
"""One-time Twitch sign-in for the streaming AI's account (device code flow, no client secret needed).

    python3 tools/twitch_auth.py <client_id>
    SDV_TWITCH_CONFIG=~/.config/<name>-twitch/twitch.json python3 tools/twitch_auth.py <client_id>

Make the app at https://dev.twitch.tv/console/apps while logged in as the stream's account:
Client Type "Public", OAuth Redirect URL "http://localhost" (unused here). Then run this, open the
link it prints, enter the code, and approve. Tokens go to SDV_TWITCH_CONFIG (default
~/.config/opi-twitch/twitch.json, readable only by you); the MCP server refreshes them after that.
"""
import json
import os
import pathlib
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

SCOPES = 'chat:read chat:edit moderator:manage:banned_users moderator:manage:chat_messages'
CONFIG = pathlib.Path(os.environ.get('SDV_TWITCH_CONFIG', pathlib.Path.home() / '.config' / 'opi-twitch' / 'twitch.json'))


def post(url, fields):
    req = urllib.request.Request(url, data=urllib.parse.urlencode(fields).encode(), method='POST')
    try:
        with urllib.request.urlopen(req, timeout=15) as r:
            return json.load(r)
    except urllib.error.HTTPError as e:
        return json.loads(e.read() or b'{}') | {'_status': e.code}


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    client_id = sys.argv[1].strip()
    dev = post('https://id.twitch.tv/oauth2/device', {'client_id': client_id, 'scopes': SCOPES})
    if 'device_code' not in dev:
        sys.exit('Twitch refused the request: %s' % dev)
    print('\nOpen %s and enter the code:  %s' % (dev['verification_uri'], dev['user_code']))
    print('(log in as the stream\'s account, then approve)\n')
    interval = dev.get('interval', 5)
    deadline = time.time() + dev.get('expires_in', 1800)
    while time.time() < deadline:
        time.sleep(interval)
        tok = post('https://id.twitch.tv/oauth2/token', {
            'client_id': client_id, 'scopes': SCOPES, 'device_code': dev['device_code'],
            'grant_type': 'urn:ietf:params:oauth:grant-type:device_code'})
        if 'access_token' in tok:
            break
        if tok.get('message') not in ('authorization_pending', 'slow_down'):
            sys.exit('Sign-in failed: %s' % tok)
    else:
        sys.exit('The code expired; run this again.')

    req = urllib.request.Request('https://id.twitch.tv/oauth2/validate', headers={'Authorization': 'OAuth ' + tok['access_token']})
    with urllib.request.urlopen(req, timeout=15) as r:
        who = json.load(r)
    CONFIG.parent.mkdir(parents=True, exist_ok=True)
    os.chmod(CONFIG.parent, 0o700)
    data = {'client_id': client_id, 'login': who['login'], 'user_id': who['user_id'], 'channel': who['login'],
            'access_token': tok['access_token'], 'refresh_token': tok['refresh_token']}
    fd = os.open(CONFIG, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    with os.fdopen(fd, 'w') as f:
        json.dump(data, f, indent=1)
    print('Signed in as %s. Saved to %s' % (who['login'], CONFIG))


if __name__ == '__main__':
    main()
