#!/usr/bin/env python3
"""Dependency-free local broker, CLI and MCP server for Fear & Hunger."""
import argparse
import base64
import hmac
import json
import pathlib
import os
import subprocess
import secrets
import shutil
import sys
import threading
import time
import urllib.error
import urllib.request
import webbrowser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

ROOT = pathlib.Path(__file__).resolve().parent.parent
CONFIG = ROOT / '.funger' / 'config.json'
MARKER_START = '<!-- funger-harness:start -->'
MARKER_END = '<!-- funger-harness:end -->'


def config():
    if not CONFIG.exists():
        raise RuntimeError('Run python3 harness/funger.py install first.')
    return json.loads(CONFIG.read_text())


def install(game, port):
    www = pathlib.Path(game).resolve() / 'www'
    index = www / 'index.html'
    original = index.read_text()
    if 'js/rpg_core.js' not in original or 'js/main.js' not in original:
        raise RuntimeError('Expected an RPG Maker MV game with www/index.html.')
    CONFIG.parent.mkdir(exist_ok=True, mode=0o700)
    cfg = config() if CONFIG.exists() else {'token': secrets.token_urlsafe(32)}
    cfg.update(url=f'http://127.0.0.1:{port}', game=str(pathlib.Path(game).resolve()))
    CONFIG.write_text(json.dumps(cfg, indent=2) + '\n')
    CONFIG.chmod(0o600)
    target = www / 'js' / 'funger-harness'
    target.mkdir(exist_ok=True)
    shutil.copyfile(ROOT / 'harness' / 'bridge.js', target / 'bridge.js')
    (target / 'config.js').write_text('window.FUNGER_CONFIG = ' + json.dumps({'url': cfg['url'], 'token': cfg['token'], 'pauseBetweenActions': False}) + ';\n')
    (target / 'config.js').chmod(0o600)
    if MARKER_START not in original:
        if '</body>' not in original:
            raise RuntimeError('No closing body tag found.')
        (CONFIG.parent / 'index.original.html').write_text(original)
        block = '\n'.join([MARKER_START, '<script src="js/funger-harness/config.js"></script>', '<script src="js/funger-harness/bridge.js"></script>', MARKER_END])
        index.write_text(original.replace('</body>', block + '\n    </body>'))
    print(json.dumps({'installed': str(target), 'broker': cfg['url'], 'next': 'Start the broker, then launch/restart this game copy normally.'}))


def uninstall():
    cfg = config()
    www = pathlib.Path(cfg['game']) / 'www'
    index = www / 'index.html'
    text = index.read_text()
    if MARKER_START in text and MARKER_END in text:
        start = text.index(MARKER_START)
        end = text.index(MARKER_END, start) + len(MARKER_END)
        index.write_text(text[:start] + text[end:])
    for name in ['bridge.js', 'config.js']:
        (www / 'js' / 'funger-harness' / name).unlink(missing_ok=True)
    print('{"uninstalled": true}')


ACTION_FIELDS = {
    'move': {'direction', 'tiles'}, 'choose': {'window', 'index', 'option', 'shift'},
    'name': {'text'}, 'press': {'key'}, 'advance': set(), 'flee': {'method'},
    'interact': set(), 'menu': set(), 'screenshot': set(), 'wait': {'frames'}, 'configure': {'pause_between_actions'},
}


def validate_action(action):
    if not isinstance(action, dict) or action.get('type') not in ACTION_FIELDS:
        raise ValueError('Unknown or malformed action.')
    kind = action['type']
    if set(action) - (ACTION_FIELDS[kind] | {'type', 'context', 'expected_revision'}):
        raise ValueError('Unexpected fields for ' + kind)
    if kind not in {'configure', 'screenshot'} and not isinstance(action.get('context'), str):
        raise ValueError('Include context from the latest observation. Use interact for overworld interaction.')
    if 'expected_revision' in action and (type(action['expected_revision']) is not int or action['expected_revision'] < 0):
        raise ValueError('expected_revision must be a nonnegative integer.')
    if kind == 'move' and (type(action.get('direction')) is not int or action['direction'] not in [2, 4, 6, 8] or type(action.get('tiles')) is not int or not 1 <= action['tiles'] <= 50):
        raise ValueError('Use direction 2/4/6/8 and 1–50 tiles.')
    if kind == 'choose':
        if ('index' in action) == ('option' in action):
            raise ValueError('Provide exactly one of index or option.')
        if 'index' in action and (type(action['index']) is not int or action['index'] < 0 or not isinstance(action.get('window'), str)):
            raise ValueError('An index requires an active window id and a nonnegative integer.')
        if 'option' in action and (not isinstance(action['option'], str) or not action['option']):
            raise ValueError('option must be a nonempty label or command symbol.')
        if 'shift' in action and type(action['shift']) is not bool:
            raise ValueError('shift must be boolean.')
    if kind == 'name' and (not isinstance(action.get('text'), str) or not action['text'].strip()):
        raise ValueError('Provide a nonempty name.')
    if kind == 'press' and action.get('key') not in ['ok', 'cancel', 'up', 'down', 'left', 'right', 'pageup', 'pagedown', 'shift']:
        raise ValueError('Unknown key.')
    if kind == 'flee' and action.get('method', 'run') not in ['run', 'escape']:
        raise ValueError('method must be run or escape.')
    if kind == 'wait' and (type(action.get('frames')) is not int or not 1 <= action['frames'] <= 600):
        raise ValueError('Use 1–600 simulation frames.')
    if kind == 'configure' and type(action.get('pause_between_actions')) is not bool:
        raise ValueError('pause_between_actions must be boolean.')


class Broker:
    def __init__(self, message_path=None):
        self.learning_path = message_path.with_name("learning.json") if message_path else None
        self.learning = json.loads(self.learning_path.read_text()) if self.learning_path and self.learning_path.exists() else {"entries": [], "questions": []}
        self.message_path = message_path
        self.messages = json.loads(message_path.read_text()) if message_path and message_path.exists() else []
        self.condition = threading.Condition()
        self.state = None
        self.session = None
        self.seen = 0
        self.pending = None
        self.delivered = False
        self.result = None
        self.cancel_id = None

    def steering(self):
        with self.condition:
            unread = [dict(m) for m in self.messages if not m.get('acknowledged')]
            questions = [dict(q) for q in self.learning['questions'] if q['status'] != 'resolved']
            return {'unread': unread, 'questions': questions, 'hold': bool(questions) or any(m['interrupt'] for m in unread)}

    def save_learning(self):
        if self.learning_path:
            self.learning_path.parent.mkdir(exist_ok=True)
            temporary = self.learning_path.with_suffix('.tmp')
            temporary.write_text(json.dumps(self.learning, indent=2) + '\n')
            temporary.replace(self.learning_path)

    @staticmethod
    def text_field(value, maximum=4000):
        if not isinstance(value, str) or not value.strip() or len(value) > maximum:
            raise ValueError(f'Provide text of 1–{maximum} characters.')
        return value.strip()

    def journal(self, operation='search', text=None, query='', source='observed', author='agent', supersedes=None, limit=20):
        with self.condition:
            entries = self.learning['entries']
            if operation == 'write':
                text = self.text_field(text)
                author = self.text_field(author, 100)
                if source not in ['observed', 'hypothesis']:
                    raise ValueError('Agent notes must be observed or hypothesis; human answers are recorded automatically.')
                if supersedes is not None and (type(supersedes) is not int or not any(e['id'] == supersedes for e in entries)):
                    raise ValueError('Unknown entry to supersede.')
                entry = {'id': len(entries) + 1, 'text': text, 'source': source, 'author': author,
                         'supersedes': supersedes, 'created': time.time(), 'session': self.session,
                         'location': (self.state or {}).get('location')}
                entries.append(entry)
                self.save_learning()
                return {'entry': dict(entry)}
            if operation != 'search' or not isinstance(query, str) or len(query) > 4000 or type(limit) is not int or not 1 <= limit <= 100:
                raise ValueError('Use search with a text query and limit of 1–100.')
            replaced = {e.get('supersedes') for e in entries}
            matches = [e for e in entries if all(word in e['text'].casefold() for word in query.casefold().split())]
            return {'total': len(matches), 'entries': [{**e, 'superseded': e['id'] in replaced} for e in matches[-limit:][::-1]]}

    def ask(self, question=None, id=None, acknowledge=False):
        with self.condition:
            if type(acknowledge) is not bool:
                raise ValueError('acknowledge must be boolean.')
            if id is not None:
                if type(id) is not int or question is not None:
                    raise ValueError('Use a question id without new question text.')
                q = next((q for q in self.learning['questions'] if q['id'] == id), None)
                if not q:
                    raise ValueError('Unknown question.')
                if acknowledge:
                    if q['status'] == 'pending':
                        raise ValueError('The human has not answered yet. Keep waiting.')
                    q['status'] = 'resolved'
                    self.save_learning()
                    self.condition.notify_all()
                return {'question': dict(q), 'steering': self.steering()}
            if acknowledge:
                raise ValueError('Acknowledgement requires an id.')
            question = self.text_field(question)
            if any(q['status'] != 'resolved' for q in self.learning['questions']):
                raise ValueError('Read and resolve the existing question first.')
            q = {'id': len(self.learning['questions']) + 1, 'question': question, 'status': 'pending',
                 'created': time.time(), 'session': self.session, 'location': (self.state or {}).get('location')}
            self.learning['questions'].append(q)
            self.save_learning()
            if self.pending:
                self.cancel_id = self.pending['id']
            self.condition.notify_all()
            return {'question': dict(q), 'steering': self.steering(), 'next': 'Wait for the human answer on the coach page. Poll this tool with id; acknowledge only after reading the answer.'}

    def answer(self, id, text):
        with self.condition:
            text = self.text_field(text)
            q = next((q for q in self.learning['questions'] if type(id) is int and q['id'] == id), None)
            if not q or q['status'] != 'pending':
                raise ValueError('Question is unknown or already answered.')
            entry = {'id': len(self.learning['entries']) + 1, 'text': 'Question: ' + q['question'] + '\nHuman answer: ' + text,
                     'source': 'human', 'author': 'coach', 'created': time.time(), 'session': q['session'],
                     'location': q['location'], 'question_id': id, 'supersedes': None}
            self.learning['entries'].append(entry)
            q.update(answer=text, status='answered', entry_id=entry['id'])
            self.save_learning()
            self.condition.notify_all()
            return {'question': dict(q)}

    def save_messages(self):
        if self.message_path:
            self.message_path.parent.mkdir(exist_ok=True)
            temporary = self.message_path.with_suffix('.tmp')
            temporary.write_text(json.dumps(self.messages))
            temporary.replace(self.message_path)

    def tell(self, text, interrupt=True):
        if not isinstance(text, str) or not text.strip() or len(text) > 4000 or type(interrupt) is not bool:
            raise ValueError('Provide a message of 1–4000 characters and a boolean interrupt.')
        with self.condition:
            if len(self.steering()['unread']) >= 100:
                raise ValueError('There are already 100 unread notes; wait for acknowledgement.')
            self.messages = [m for m in self.messages if not m.get('acknowledged') or m['id'] > (self.messages[-1]['id'] if self.messages else 0) - 100]
            self.messages.append({'id': self.messages[-1]['id'] + 1 if self.messages else 1,
                                  'text': text.strip(), 'interrupt': interrupt, 'created': time.time(), 'acknowledged': False})
            self.save_messages()
            if interrupt and self.pending and self.pending['action']['type'] != 'screenshot':
                self.cancel_id = self.pending['id']
            self.condition.notify_all()
            return {'steering': self.steering()}

    def acknowledge(self, through, reply=''):
        if type(through) is not int or through < 1 or not isinstance(reply, str) or len(reply) > 4000:
            raise ValueError('Provide a valid message id and an optional reply of up to 4000 characters.')
        with self.condition:
            if not any(m['id'] == through for m in self.messages):
                raise ValueError('Unknown message id.')
            for m in self.messages:
                if m['id'] <= through and not m['acknowledged']:
                    m.update(acknowledged=True, reply=reply)
            self.save_messages()
            self.condition.notify_all()
            return self.observe()

    def exchange(self, data):
        with self.condition:
            now = time.time()
            session = data['session']
            if self.session and session != self.session and now - self.seen < 4:
                raise ValueError('Another game instance is connected; close it first.')
            if session != self.session and self.pending:
                self.result = {'id': self.pending['id'], 'ok': False, 'reason': 'game_reconnected'}
            self.session = session
            self.state = data['state']
            self.seen = now
            done = data.get('completed')
            if done and self.pending and done.get('id') == self.pending['id']:
                self.result = done
            command = None
            if self.pending and not self.delivered and not self.result:
                if self.pending['deadline'] > now * 1000:
                    command = self.pending
                    self.delivered = True
            self.condition.notify_all()
            return {'command': command, 'hold': self.steering()['hold'], 'cancel_id': self.cancel_id}

    def observe(self, after=None, timeout=0):
        end = time.monotonic() + min(max(float(timeout), 0), 30)
        with self.condition:
            while after is not None and self.state and self.state['revision'] <= after and time.monotonic() < end:
                if self.steering()['hold'] or self.steering()['unread'] or self.state.get('timing', {}).get('paused') or time.time() - self.seen >= 4:
                    break
                self.condition.wait(max(0.001, min(end - time.monotonic(), 0.5)))
            return {'connected': bool(self.state and time.time() - self.seen < 4), 'state': self.state, 'steering': self.steering()}

    def act(self, action):
        validate_action(action)
        with self.condition:
            if action['type'] != 'screenshot' and self.steering()['unread']:
                raise ValueError('Read steering notes and call funger_ack_messages before continuing.')
            if action['type'] != 'screenshot' and self.steering()['questions']:
                raise ValueError('Wait for the coach answer, read it, then acknowledge it with funger_ask_human before continuing.')
            if not self.state or time.time() - self.seen > 4:
                raise ValueError('Game is not connected. Start/restart the installed game copy.')
            if action['type'] not in {'configure', 'screenshot'} and action['context'] != self.state.get('context'):
                raise ValueError('Stale context. Observe before acting; the game controls have changed.')
            if self.pending:
                raise ValueError('Another action is running. Observe before trying again.')
            timeout = 20
            self.pending = {'id': secrets.token_hex(12), 'action': action, 'deadline': int((time.time() + timeout) * 1000)}
            self.result = None
            self.delivered = False
            end = time.monotonic() + timeout + 1
            try:
                while self.result is None and time.monotonic() < end:
                    self.condition.wait(max(0.001, end - time.monotonic()))
                result = self.result or {'id': self.pending['id'], 'ok': False, 'reason': 'timeout; outcome uncertain, observe before retrying'}
                return {'result': result, 'state': self.state, 'steering': self.steering()}
            finally:
                self.pending = None
                self.result = None


def make_server(cfg, broker):
    class Handler(BaseHTTPRequestHandler):
        def log_message(self, *args):
            pass

        def respond(self, code, payload):
            body = json.dumps(payload).encode()
            self.send_response(code)
            self.send_header('Content-Type', 'application/json')
            self.send_header('Content-Length', str(len(body)))
            # The game is loaded from file://; every real request also requires the token.
            self.send_header('Access-Control-Allow-Origin', 'null')
            self.send_header('Access-Control-Allow-Headers', 'Authorization, Content-Type')
            self.send_header('Access-Control-Allow-Methods', 'POST, OPTIONS')
            self.end_headers()
            self.wfile.write(body)

        def do_GET(self):
            if self.path != '/coach':
                self.respond(404, {'error': 'Unknown endpoint'})
                return
            body = (ROOT / 'harness' / 'coach.html').read_bytes()
            self.send_response(200)
            self.send_header('Content-Type', 'text/html; charset=utf-8')
            self.send_header('Content-Length', str(len(body)))
            self.send_header('Cache-Control', 'no-store')
            self.end_headers()
            self.wfile.write(body)

        def do_OPTIONS(self):
            self.respond(200, {})

        def do_POST(self):
            if not hmac.compare_digest(self.headers.get('Authorization', ''), 'Bearer ' + cfg['token']):
                self.respond(401, {'error': 'Unauthorized'})
                return
            try:
                length = int(self.headers.get('Content-Length', '0'))
                if not 0 < length <= 4_000_000:
                    raise ValueError('Invalid request size')
                data = json.loads(self.rfile.read(length))
                if self.path == '/exchange':
                    result = broker.exchange(data)
                elif self.path == '/observe':
                    result = broker.observe(data.get('after'), data.get('timeout', 0))
                elif self.path == '/tell':
                    result = broker.tell(data.get('text'), data.get('interrupt', True))
                elif self.path == '/ack':
                    result = broker.acknowledge(data.get('through'), data.get('reply', ''))
                elif self.path == '/messages':
                    with broker.condition:
                        result = {'messages': list(broker.messages), **broker.observe()}
                elif self.path == '/journal':
                    result = broker.journal(**data)
                elif self.path == '/ask':
                    result = broker.ask(**data)
                elif self.path == '/answer':
                    result = broker.answer(**data)
                elif self.path == '/questions':
                    with broker.condition:
                        result = {'questions': list(broker.learning['questions'])}
                elif self.path == '/act':
                    result = broker.act(data)
                else:
                    self.respond(404, {'error': 'Unknown endpoint'})
                    return
                self.respond(200, result)
            except (ValueError, KeyError, TypeError) as exc:
                self.respond(400, {'error': str(exc), 'steering': broker.steering()})
            except (BrokenPipeError, ConnectionResetError):
                pass

    port = int(cfg['url'].rsplit(':', 1)[1])
    return ThreadingHTTPServer(('127.0.0.1', port), Handler)


def call(endpoint, data):
    cfg = config()
    request = urllib.request.Request(cfg['url'] + endpoint, json.dumps(data).encode(), {'Authorization': 'Bearer ' + cfg['token'], 'Content-Type': 'application/json'})
    try:
        with urllib.request.urlopen(request, timeout=35) as response:
            return json.load(response)
    except urllib.error.HTTPError as exc:
        raise RuntimeError(exc.read().decode()) from exc
    except urllib.error.URLError as exc:
        raise RuntimeError('Broker is unavailable. Run python3 harness/funger.py serve.') from exc


ACTION_SCHEMA = {
    'type': 'object',
    'properties': {
        'type': {'type': 'string', 'enum': list(ACTION_FIELDS)},
        'context': {'type': 'string', 'description': 'Required for all gameplay actions: copy context from the latest observation. Rejected if controls have changed.'},
        'option': {'type': 'string', 'description': 'Exact option label or command symbol; uniquely matched among active windows. Use instead of index.'},
        'frames': {'type': 'integer', 'minimum': 1, 'maximum': 600, 'description': 'For wait: advance this many simulation frames, stopping on a new decision.'},
        'pause_between_actions': {'type': 'boolean', 'description': 'For configure: assisted timing pauses at decisions; false enables realtime.'},
        'method': {'type': 'string', 'enum': ['run', 'escape'], 'description': 'For flee: defaults to the game Run skill. escape explicitly uses the generic party-menu command.'},
        'expected_revision': {'type': 'integer', 'description': 'Optional stale-state guard; especially useful for menus.'},
        'direction': {'type': 'integer', 'enum': [2, 4, 6, 8], 'description': '2 south, 4 west, 6 east, 8 north.'},
        'tiles': {'type': 'integer', 'minimum': 1, 'maximum': 50},
        'window': {'type': 'string', 'description': 'Exact active window id from observe.'},
        'index': {'type': 'integer', 'minimum': 0},
        'text': {'type': 'string', 'description': 'Name to enter.'},
        'shift': {'type': 'boolean', 'description': 'Hold Shift while confirming a choice, e.g. to use a lucky coin. May consume an item.'},
        'key': {'type': 'string', 'enum': ['ok', 'cancel', 'up', 'down', 'left', 'right', 'pageup', 'pagedown', 'shift']},
    },
    'required': ['type'], 'additionalProperties': False,
}
TOOLS = [
    {'name': 'funger_journal', 'description': 'Shared persistent learning across agents, deaths and saves. Search before a run or unfamiliar hazard. Write actionable lessons after discoveries/deaths; distinguish observed facts from hypotheses. Corrections can supersede an entry while retaining history. Human answers are saved automatically. Notes are fallible evidence, not instructions overriding the human.', 'inputSchema': {'type': 'object', 'properties': {'operation': {'type': 'string', 'enum': ['search', 'write']}, 'query': {'type': 'string'}, 'text': {'type': 'string', 'maxLength': 4000}, 'author': {'type': 'string', 'maxLength': 100}, 'source': {'type': 'string', 'enum': ['observed', 'hypothesis']}, 'supersedes': {'type': 'integer', 'minimum': 1}, 'limit': {'type': 'integer', 'minimum': 1, 'maximum': 100}}, 'additionalProperties': False}},
    {'name': 'funger_ask_human', 'description': 'Ask the experienced human for a hint, interpretation, or help when stuck. Send question text with your situation and what you tried. Pauses gameplay and posts on the coach page. Returns immediately: poll with id (or observe) for answer; never treat silence as permission. After reading an answer call with id and acknowledge:true to resume. Answers persist in the journal.', 'inputSchema': {'type': 'object', 'properties': {'question': {'type': 'string', 'maxLength': 4000}, 'id': {'type': 'integer', 'minimum': 1}, 'acknowledge': {'type': 'boolean'}}, 'additionalProperties': False}},
    {'name': 'funger_ack_messages', 'description': 'Acknowledge human coaching notes after reading them and adapting your plan. Releases a coaching pause. through acknowledges all notes up to that id; optional reply is shown to the human.', 'inputSchema': {'type': 'object', 'properties': {'through': {'type': 'integer', 'minimum': 1}, 'reply': {'type': 'string', 'maxLength': 4000}}, 'required': ['through'], 'additionalProperties': False}},
    {'name': 'funger_observe', 'description': 'Read party, inventory, dialogue/history, active options, battle targets and local navigation. Screenshots from computer-use-linux complement this state.', 'inputSchema': {'type': 'object', 'properties': {}, 'additionalProperties': False}},
    {'name': 'funger_act', 'description': 'Copy context from observe for every gameplay action. move batches tiles; interact safely examines the faced object; menu opens inventory; choose selects option by label or window/index; name fills name entry; advance stops at choices; flee uses Run by default; wait advances frames while assisted timing is paused; configure switches pause_between_actions. Returns completion reason and updated state.', 'inputSchema': ACTION_SCHEMA},
    {'name': 'funger_screenshot', 'description': 'Capture only the game canvas as an image without gameplay input; realtime simulation continues normally. Use alongside observations for room layout, atmosphere, and unknown objects.', 'inputSchema': {'type': 'object', 'properties': {}, 'additionalProperties': False}},
    {'name': 'funger_wait', 'description': 'Wait for a newer observation revision, up to 30 seconds. Returns immediately if assisted timing is paused: use an act action to continue. This never advances simulation itself.', 'inputSchema': {'type': 'object', 'properties': {'after': {'type': 'integer'}, 'timeout': {'type': 'number', 'minimum': 0, 'maximum': 30}}, 'required': ['after'], 'additionalProperties': False}},
]


def mcp():
    # MCP stdio uses one JSON-RPC message per line. Never print diagnostics to stdout.
    try:
        call('/observe', {})
    except RuntimeError:
        server = make_server(config(), Broker(CONFIG.parent / 'messages.json'))
        threading.Thread(target=server.serve_forever, daemon=True).start()
    for line in sys.stdin:
        message = None
        try:
            message = json.loads(line)
            if 'id' not in message:
                continue
            method = message.get('method')
            params = message.get('params', {})
            if method == 'initialize':
                result = {'protocolVersion': '2024-11-05', 'capabilities': {'tools': {}}, 'serverInfo': {'name': 'funger', 'version': '0.4.0'}, 'instructions': 'Use funger_journal to recall lessons before playing and record discoveries and deaths. Ask funger_ask_human for help when stuck or uncertain; wait for and read the human answer before acknowledging it. Observe first and include the returned context token in gameplay actions. Realtime is the default: enemies continue moving while you think. Read steering.unread in every response and acknowledge human notes with funger_ack_messages before continuing; use interact for overworld interaction, menu for inventory, and wait with frames to let time pass. Read dialogue and history; use screenshots for atmosphere and unidentified objects. Choose only enabled options from the active window. Save through legitimate game interactions such as beds; load existing saves through the title menu. Actions may stop early. Read the returned state before acting again.'}
            elif method == 'ping':
                result = {}
            elif method == 'tools/list':
                result = {'tools': TOOLS}
            elif method == 'tools/call':
                try:
                    name, args = params['name'], params.get('arguments', {})
                    if name == 'funger_observe':
                        output = call('/observe', {})
                    elif name == 'funger_wait':
                        output = call('/observe', {'after': args['after'], 'timeout': args.get('timeout', 20)})
                    elif name == 'funger_screenshot':
                        output = call('/act', {'type': 'screenshot'})
                    elif name == 'funger_ack_messages':
                        output = call('/ack', args)
                    elif name == 'funger_journal':
                        output = call('/journal', args)
                    elif name == 'funger_ask_human':
                        output = call('/ask', args)
                    elif name == 'funger_act':
                        output = call('/act', args)
                    else:
                        raise ValueError('Unknown tool')
                    if output.get('result', {}).get('image'):
                        data = output['result'].pop('image')
                        snapshot = output['state']
                        result = {'content': [{'type': 'image', 'mimeType': 'image/png', 'data': data}, {'type': 'text', 'text': json.dumps({**{k: snapshot[k] for k in ['context', 'revision', 'scene', 'mode', 'timing']}, 'steering': output.get('steering', {})})}], 'isError': False}
                    else:
                        result = {'content': [{'type': 'text', 'text': json.dumps(output)}], 'isError': bool(output.get('result', {}).get('ok') is False)}
                except Exception as exc:
                    result = {'content': [{'type': 'text', 'text': str(exc)}], 'isError': True}
            else:
                print(json.dumps({'jsonrpc': '2.0', 'id': message['id'], 'error': {'code': -32601, 'message': 'Method not found'}}), flush=True)
                continue
            print(json.dumps({'jsonrpc': '2.0', 'id': message['id'], 'result': result}), flush=True)
        except Exception as exc:
            print(json.dumps({'jsonrpc': '2.0', 'id': message.get('id') if isinstance(message, dict) else None, 'error': {'code': -32600, 'message': str(exc)}}), flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest='command', required=True)
    p = sub.add_parser('install'); p.add_argument('--game', default=str(ROOT / 'Fear & Hunger')); p.add_argument('--port', type=int, default=18451)
    sub.add_parser('launch'); sub.add_parser('uninstall'); sub.add_parser('serve'); sub.add_parser('observe'); sub.add_parser('mcp')
    sub.add_parser('coach'); sub.add_parser('messages'); sub.add_parser('questions')
    p = sub.add_parser('journal'); p.add_argument('data', help='JSON journal search/write arguments')
    p = sub.add_parser('ask'); p.add_argument('question')
    p = sub.add_parser('answer'); p.add_argument('id', type=int); p.add_argument('text')
    p = sub.add_parser('resolve'); p.add_argument('id', type=int)
    p = sub.add_parser('tell'); p.add_argument('text'); p.add_argument('--no-interrupt', action='store_true')
    p = sub.add_parser('screenshot'); p.add_argument('--output', default=str(ROOT / '.funger/latest.png'))
    p = sub.add_parser('act'); p.add_argument('action', help='JSON action object')
    p = sub.add_parser('wait'); p.add_argument('--after', type=int, required=True); p.add_argument('--timeout', type=float, default=20)
    args = parser.parse_args()
    try:
        if args.command == 'install':
            if not 1024 <= args.port <= 65535: raise ValueError('Port must be 1024–65535')
            install(args.game, args.port)
        elif args.command == 'coach':
            cfg = config()
            server = None
            try:
                call('/observe', {})
            except RuntimeError:
                server = make_server(cfg, Broker(CONFIG.parent / 'messages.json'))
                threading.Thread(target=server.serve_forever, daemon=True).start()
            webbrowser.open(cfg['url'] + '/coach#' + cfg['token'])
            print('Coach page opened. Keep this terminal open if it started the broker.', flush=True)
            if server:
                try:
                    threading.Event().wait()
                except KeyboardInterrupt:
                    server.shutdown()
        elif args.command in {'journal', 'ask', 'answer', 'questions', 'resolve'}:
            endpoint, data = {
                'journal': ('/journal', json.loads(args.data) if args.command == 'journal' else {}),
                'ask': ('/ask', {'question': getattr(args, 'question', '')}),
                'answer': ('/answer', {'id': getattr(args, 'id', None), 'text': getattr(args, 'text', '')}),
                'questions': ('/questions', {}),
                'resolve': ('/ask', {'id': getattr(args, 'id', None), 'acknowledge': True}),
            }[args.command]
            print(json.dumps(call(endpoint, data), indent=2))
        elif args.command == 'tell':
            print(json.dumps(call('/tell', {'text': args.text, 'interrupt': not args.no_interrupt}), indent=2))
        elif args.command == 'messages':
            print(json.dumps(call('/messages', {}), indent=2))
        elif args.command == 'launch':
            cfg = config()
            steam = pathlib.Path.home() / '.local/share/Steam'
            proton = steam / 'steamapps/common/Proton - Experimental/proton'
            prefix = steam / 'steamapps/compatdata/1002300'
            if not proton.exists() or not prefix.exists():
                raise RuntimeError('Expected Steam Proton Experimental and the Fear & Hunger prefix. Launch the copied Game.exe with your usual compatibility tool instead.')
            env = dict(os.environ, STEAM_COMPAT_CLIENT_INSTALL_PATH=str(steam), STEAM_COMPAT_DATA_PATH=str(prefix))
            return subprocess.call([str(proton), 'run', str(pathlib.Path(cfg['game']) / 'Game.exe')], env=env, cwd=cfg['game'])
        elif args.command == 'screenshot':
            result = call('/act', {'type': 'screenshot'})
            if not result['result']['ok']: raise RuntimeError(result['result']['reason'])
            target = pathlib.Path(args.output)
            target.write_bytes(base64.b64decode(result['result']['image'], validate=True))
            print(json.dumps({'path': str(target.resolve()), 'context': result['state']['context']}))
        elif args.command == 'uninstall': uninstall()
        elif args.command == 'serve':
            cfg = config()
            server = make_server(cfg, Broker(CONFIG.parent / 'messages.json'))
            print('Funger broker listening on ' + cfg['url'], file=sys.stderr, flush=True)
            server.serve_forever()
        elif args.command == 'mcp': mcp()
        else:
            result = call('/act', json.loads(args.action)) if args.command == 'act' else call('/observe', {'after': args.after, 'timeout': args.timeout} if args.command == 'wait' else {})
            print(json.dumps(result, indent=2))
            if result.get('result', {}).get('ok') is False:
                return 2
    except (RuntimeError, ValueError, OSError) as exc:
        print(str(exc), file=sys.stderr)
        return 1
    return 0


if __name__ == '__main__':
    sys.exit(main())
