"""Twitch chat + moderation for the streaming AI's channel (copied from the PEAK harness). Stdlib only.

Chat comes in over IRC (irc.chat.twitch.tv, TLS) and is handed to on_event as
{"event": "twitch", ...}; moderation uses the Helix API. Credentials live in
SDV_TWITCH_CONFIG (default ~/.config/opi-twitch/twitch.json), written by tools/twitch_auth.py;
access tokens are refreshed here (the refresh token rotates, so the file is rewritten each time).
"""
import collections
import json
import os
import pathlib
import socket
import ssl
import threading
import time
import urllib.error
import urllib.parse
import urllib.request

CONFIG = pathlib.Path(os.environ.get('SDV_TWITCH_CONFIG', pathlib.Path.home() / '.config' / 'opi-twitch' / 'twitch.json'))
MODLOG = pathlib.Path(__file__).resolve().parent.parent / 'twitch' / 'modlog.md'
IRC_HOST, IRC_PORT = 'irc.chat.twitch.tv', 6697
HELIX = 'https://api.twitch.tv/helix'


def _unescape_tag(v):
    return v.replace('\\s', ' ').replace('\\:', ';').replace('\\\\', '\\').replace('\\r', '').replace('\\n', '')


def parse_irc(line):
    """'@tags :prefix COMMAND params :trailing' -> (tags, prefix, command, params, trailing)."""
    tags = {}
    if line.startswith('@'):
        raw, line = line[1:].split(' ', 1)
        for kv in raw.split(';'):
            k, _, v = kv.partition('=')
            tags[k] = _unescape_tag(v)
    prefix = ''
    if line.startswith(':'):
        prefix, line = line[1:].split(' ', 1)
    trailing = None
    if ' :' in line:
        line, trailing = line.split(' :', 1)
    parts = line.split()
    return tags, prefix, (parts[0] if parts else ''), parts[1:], trailing


class Twitch:
    def __init__(self, on_event):
        self.on_event = on_event
        self.cfg = None
        self.sock = None
        self.send_lock = threading.Lock()
        self.cfg_lock = threading.Lock()
        self.connected = False
        self.last_error = None
        self.last_say = 0.0
        self.chatters = {}                                   # login -> user_id
        self.recent = collections.deque(maxlen=300)          # (msg_id, login, text)

    @property
    def configured(self):
        return CONFIG.exists()

    def start(self):
        if not self.configured:
            return False
        threading.Thread(target=self._run, daemon=True, name='twitch-irc').start()
        return True

    # ---- credentials ----

    def _load(self):
        with self.cfg_lock:
            self.cfg = json.loads(CONFIG.read_text())
            return self.cfg

    def _save(self):
        # Only the tokens change here; keep anything else edited in the file meanwhile (e.g. "protected").
        try:
            on_disk = json.loads(CONFIG.read_text())
        except (OSError, ValueError):
            on_disk = {}
        on_disk.update(access_token=self.cfg['access_token'], refresh_token=self.cfg['refresh_token'])
        self.cfg = dict(on_disk, **{k: v for k, v in self.cfg.items() if k not in on_disk})
        fd = os.open(CONFIG, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
        with os.fdopen(fd, 'w') as f:
            json.dump(on_disk, f, indent=1)

    def _refresh(self):
        with self.cfg_lock:
            body = urllib.parse.urlencode({'grant_type': 'refresh_token', 'refresh_token': self.cfg['refresh_token'],
                                           'client_id': self.cfg['client_id']}).encode()
            try:
                with urllib.request.urlopen(urllib.request.Request('https://id.twitch.tv/oauth2/token', data=body, method='POST'), timeout=15) as r:
                    tok = json.load(r)
            except urllib.error.HTTPError as e:
                raise RuntimeError('token refresh failed (%s); run tools/twitch_auth.py again' % e.code)
            self.cfg['access_token'] = tok['access_token']
            self.cfg['refresh_token'] = tok.get('refresh_token', self.cfg['refresh_token'])
            self._save()

    def _token_ok(self):
        req = urllib.request.Request('https://id.twitch.tv/oauth2/validate', headers={'Authorization': 'OAuth ' + self.cfg['access_token']})
        try:
            with urllib.request.urlopen(req, timeout=15):
                return True
        except urllib.error.HTTPError as e:
            if e.code == 401:
                return False
            raise

    # ---- IRC ----

    def _run(self):
        backoff = 2
        while True:
            try:
                self._load()
                if not self._token_ok():
                    self._refresh()
                self._irc_session()
                backoff = 2
            except Exception as e:   # keep trying; the game session shouldn't die with chat
                self.last_error = str(e)
            self.connected = False
            time.sleep(backoff)
            backoff = min(backoff * 2, 60)

    def _irc_session(self):
        ctx = ssl.create_default_context()
        raw = socket.create_connection((IRC_HOST, IRC_PORT), timeout=30)
        sock = ctx.wrap_socket(raw, server_hostname=IRC_HOST)
        sock.settimeout(360)   # Twitch PINGs about every 5 minutes
        self.sock = sock
        chan = '#' + self.cfg['channel'].lower()
        self._send('CAP REQ :twitch.tv/tags twitch.tv/commands')
        self._send('PASS oauth:' + self.cfg['access_token'])
        self._send('NICK ' + self.cfg['login'].lower())
        self._send('JOIN ' + chan)
        buf = b''
        try:
            while True:
                data = sock.recv(65536)
                if not data:
                    return
                buf += data
                while b'\r\n' in buf:
                    line, buf = buf.split(b'\r\n', 1)
                    self._handle(line.decode('utf-8', 'replace'), chan)
        finally:
            self.sock = None
            try:
                sock.close()
            except OSError:
                pass

    def _send(self, line):
        with self.send_lock:
            if self.sock is None:
                raise RuntimeError('not connected to Twitch chat')
            self.sock.sendall((line + '\r\n').encode())

    def _handle(self, line, chan):
        tags, prefix, cmd, params, trailing = parse_irc(line)
        if cmd == 'PING':
            self._send('PONG :' + (trailing or 'tmi.twitch.tv'))
        elif cmd == 'NOTICE' and trailing and 'authentication failed' in trailing.lower():
            self._refresh()
            raise RuntimeError('chat login failed, refreshed token')
        elif cmd == 'RECONNECT':
            raise RuntimeError('Twitch asked us to reconnect')
        elif cmd == 'ROOMSTATE' or (cmd == 'JOIN' and prefix.startswith(self.cfg['login'].lower() + '!')):
            if not self.connected:
                self.connected = True
                self.last_error = None
                self.on_event({'event': 'twitch_status', 'connected': True, 'channel': chan})
        elif cmd == 'PRIVMSG' and trailing is not None:
            login = prefix.split('!', 1)[0]
            uid = tags.get('user-id')
            if uid:
                self.chatters[login] = uid
            msg_id = tags.get('id')
            self.recent.append((msg_id, login, trailing))
            badges = [b.split('/')[0] for b in tags.get('badges', '').split(',') if b]
            evt = {'event': 'twitch', 'untrusted': True, 'user': login, 'display': tags.get('display-name') or login,
                   'text': trailing, 'msg_id': msg_id, 'badges': badges, 'time': time.strftime('%H:%M:%S')}
            if tags.get('first-msg') == '1':
                evt['first_message'] = True
            self.on_event(evt)

    def say(self, text):
        text = ' '.join(text.split())[:450]
        if not text:
            raise ValueError('empty message')
        wait = 1.2 - (time.time() - self.last_say)
        if wait > 0:
            time.sleep(wait)
        self._send('PRIVMSG #%s :%s' % (self.cfg['channel'].lower(), text))
        self.last_say = time.time()

    # ---- moderation (Helix) ----

    def _helix(self, method, path, params, body=None, retry=True):
        url = HELIX + path + '?' + urllib.parse.urlencode(params)
        headers = {'Authorization': 'Bearer ' + self.cfg['access_token'], 'Client-Id': self.cfg['client_id']}
        data = None
        if body is not None:
            data = json.dumps(body).encode()
            headers['Content-Type'] = 'application/json'
        try:
            with urllib.request.urlopen(urllib.request.Request(url, data=data, headers=headers, method=method), timeout=15) as r:
                raw = r.read()
                return json.loads(raw) if raw else {}
        except urllib.error.HTTPError as e:
            if e.code == 401 and retry:
                self._refresh()
                return self._helix(method, path, params, body, retry=False)
            detail = e.read().decode('utf-8', 'replace')
            raise RuntimeError('Twitch said %s: %s' % (e.code, detail[:300]))

    def _user_id(self, login):
        login = login.lstrip('@').lower()
        if login in self.chatters:
            return self.chatters[login]
        res = self._helix('GET', '/users', {'login': login})
        if not res.get('data'):
            raise RuntimeError('no Twitch user %r' % login)
        self.chatters[login] = res['data'][0]['id']
        return self.chatters[login]

    def moderate(self, action, user=None, seconds=None, reason=None, message_id=None):
        if self.cfg is None:
            self._load()
        me = self.cfg['user_id']
        base = {'broadcaster_id': me, 'moderator_id': me}
        # Read fresh so edits to the protected list apply without a restart.
        try:
            listed = json.loads(CONFIG.read_text()).get('protected', [])
        except (OSError, ValueError):
            listed = self.cfg.get('protected', [])
        protected = {p.lower() for p in listed} | {self.cfg['login'].lower()}
        login = user.lstrip('@').lower() if user else None
        if login in protected and action in ('timeout', 'ban', 'delete'):
            raise RuntimeError('%s is protected (the channel or a friend); not acting on them' % login)

        if action == 'delete':
            if not message_id and login:
                message_id = next((m for m, u, _ in reversed(self.recent) if u == login and m), None)
            if not message_id:
                raise RuntimeError('delete needs message_id (or a user with a recent message)')
            self._helix('DELETE', '/moderation/chat', dict(base, message_id=message_id))
            result = 'deleted message %s' % message_id
        elif action in ('timeout', 'ban'):
            if not login:
                raise RuntimeError('%s needs a user' % action)
            if not reason:
                raise RuntimeError('%s needs a reason (it is logged and shown to the user)' % action)
            data = {'user_id': self._user_id(login), 'reason': reason[:500]}
            if action == 'timeout':
                data['duration'] = int(max(1, min(int(seconds or 600), 1209600)))
            self._helix('POST', '/moderation/bans', base, {'data': data})
            result = ('timed out %s for %ss' % (login, data['duration'])) if action == 'timeout' else 'banned %s' % login
        elif action == 'unban':
            if not login:
                raise RuntimeError('unban needs a user')
            self._helix('DELETE', '/moderation/bans', dict(base, user_id=self._user_id(login)))
            result = 'unbanned %s' % login
        else:
            raise RuntimeError('unknown action %r' % action)

        self._log(action, login, seconds, reason, message_id, result)
        return {'result': result}

    def _log(self, action, login, seconds, reason, message_id, result):
        MODLOG.parent.mkdir(exist_ok=True)
        said = ''
        if login:
            last = next((t for _, u, t in reversed(self.recent) if u == login), None)
            if last:
                said = ' | their last message: %r' % last[:200]
        with MODLOG.open('a') as f:
            f.write('- %s %s %s%s%s: %s%s\n' % (time.strftime('%Y-%m-%d %H:%M:%S'), action, login or '-',
                                                ' %ss' % seconds if action == 'timeout' else '',
                                                ' (msg %s)' % message_id if message_id else '', reason or result, said))

    def status(self):
        return {'configured': self.configured, 'connected': self.connected,
                'channel': (self.cfg or {}).get('channel'), 'error': self.last_error}
