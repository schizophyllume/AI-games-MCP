import json
import threading
import time
import unittest
import urllib.error
import urllib.request

from harness.funger import Broker, make_server, validate_action


class BrokerTests(unittest.TestCase):
    def setUp(self):
        self.broker = Broker()
        self.broker.exchange({'session': 'test', 'state': {'revision': 1, 'context': 'test:1'}})

    def test_action_delivered_once_and_result_has_new_state(self):
        results = []
        worker = threading.Thread(target=lambda: results.append(self.broker.act({'type': 'press', 'key': 'ok', 'context': 'test:1'})))
        worker.start()
        for _ in range(100):
            if self.broker.pending:
                break
            time.sleep(.001)
        cmd = self.broker.exchange({'session': 'test', 'state': {'revision': 1, 'context': 'test:1'}})['command']
        self.assertEqual(cmd['action']['key'], 'ok')
        self.assertIsNone(self.broker.exchange({'session': 'test', 'state': {'revision': 1, 'context': 'test:1'}})['command'])
        with self.assertRaisesRegex(ValueError, 'Another action'):
            self.broker.act({'type': 'advance', 'context': 'test:1'})
        self.broker.exchange({'session': 'test', 'state': {'revision': 2, 'context': 'test:2'}, 'completed': {'id': cmd['id'], 'ok': True}})
        worker.join(1)
        self.assertFalse(worker.is_alive())
        self.assertEqual(results[0]['state']['revision'], 2)

    def test_disconnected_actions_rejected(self):
        self.broker.seen = 0
        with self.assertRaisesRegex(ValueError, 'not connected'):
            self.broker.act({'type': 'advance', 'context': 'test:1'})

    def test_second_game_rejected(self):
        with self.assertRaisesRegex(ValueError, 'Another game'):
            self.broker.exchange({'session': 'other', 'state': {'revision': 1, 'context': 'test:1'}})

    def test_wait_wakes_on_state_change(self):
        results = []
        worker = threading.Thread(target=lambda: results.append(self.broker.observe(1, 1)))
        worker.start()
        self.broker.exchange({'session': 'test', 'state': {'revision': 2, 'context': 'test:2'}})
        worker.join(2)
        self.assertEqual(results[0]['state']['revision'], 2)

    def test_stale_context_rejected_before_delivery(self):
        with self.assertRaisesRegex(ValueError, 'Stale context'):
            self.broker.act({'type': 'interact', 'context': 'old:1'})
        self.assertIsNone(self.broker.pending)

    def test_wait_returns_immediately_when_simulation_is_paused(self):
        self.broker.state['timing'] = {'paused': True}
        start = time.monotonic()
        self.broker.observe(after=1, timeout=10)
        self.assertLess(time.monotonic() - start, .2)

    def test_invalid_action_payloads_rejected(self):
        bad = [
            {'type': 'interact'},
            {'type': 'move', 'context': 'test:1', 'direction': 8, 'tiles': True},
            {'type': 'choose', 'context': 'test:1', 'index': 0},
            {'type': 'choose', 'context': 'test:1', 'index': 0, 'option': 'Run'},
            {'type': 'wait', 'context': 'test:1', 'frames': 1000},
            {'type': 'configure', 'pause_between_actions': 'false'},
            {'type': 'flee', 'context': 'test:1', 'method': 'cheat'},
        ]
        for action in bad:
            with self.subTest(action=action), self.assertRaises(ValueError):
                validate_action(action)

    def test_notes_block_even_stale_actions_and_ack_preserves_later_notes(self):
        self.broker.tell('Try the left door')
        with self.assertRaisesRegex(ValueError, 'ack_messages'):
            self.broker.act({'type': 'interact', 'context': 'old'})
        self.assertTrue(self.broker.exchange({'session': 'test', 'state': {'revision': 1}})['hold'])
        self.broker.tell('Second note', False)
        result = self.broker.acknowledge(1, 'I will try the left door.')
        self.assertFalse(result['steering']['hold'])
        self.assertEqual([m['id'] for m in result['steering']['unread']], [2])
        self.assertEqual(self.broker.messages[0]['reply'], 'I will try the left door.')

    def test_messages_persist_and_wake_waiters(self):
        import tempfile
        import pathlib
        with tempfile.TemporaryDirectory() as directory:
            path = pathlib.Path(directory) / 'notes.json'
            broker = Broker(path)
            broker.tell('Stop looping')
            broker = Broker(path)
            self.assertTrue(broker.steering()['hold'])
            broker.acknowledge(1)
            self.assertEqual(Broker(path).steering()['unread'], [])
        self.broker.tell('Look at the map', False)
        start = time.monotonic()
        self.assertTrue(self.broker.observe(1, 10)['steering']['unread'])
        self.assertLess(time.monotonic() - start, .2)

    def test_interrupt_running_action_returns_note_and_new_state(self):
        results = []
        worker = threading.Thread(target=lambda: results.append(self.broker.act({'type': 'move', 'direction': 6, 'tiles': 10, 'context': 'test:1'})))
        worker.start()
        for _ in range(100):
            if self.broker.pending:
                break
            time.sleep(.001)
        packet = {'session': 'test', 'state': {'revision': 1, 'context': 'test:1'}}
        command = self.broker.exchange(packet)['command']
        self.broker.tell('Stop and check inventory')
        self.assertTrue(self.broker.exchange(packet)['hold'])
        self.broker.exchange({**packet, 'completed': {'id': command['id'], 'ok': False, 'reason': 'interrupted_by_user'}})
        worker.join(1)
        self.assertFalse(worker.is_alive())
        self.assertEqual(results[0]['steering']['unread'][0]['text'], 'Stop and check inventory')
        self.assertFalse(results[0]['result']['ok'])

    def test_coach_http_page_notes_errors_and_acknowledgement(self):
        server = make_server({'url': 'http://127.0.0.1:0', 'token': 'coach-test'}, self.broker)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        url = 'http://127.0.0.1:' + str(server.server_port)
        def post(endpoint, data):
            req = urllib.request.Request(url + endpoint, json.dumps(data).encode(), {'Authorization': 'Bearer coach-test'})
            with urllib.request.urlopen(req) as response:
                return json.load(response)
        try:
            with urllib.request.urlopen(url + '/coach') as response:
                self.assertIn(b'Coach the adventurer', response.read())
            post('/tell', {'text': '<script>plain text note</script>'})
            self.assertEqual(post('/messages', {})['messages'][0]['text'], '<script>plain text note</script>')
            with self.assertRaises(urllib.error.HTTPError) as error:
                post('/act', {'type': 'interact', 'context': 'test:1'})
            self.assertEqual(json.load(error.exception)['steering']['unread'][0]['id'], 1)
            post('/ack', {'through': 1, 'reply': 'Read it'})
            self.assertFalse(post('/messages', {})['steering']['hold'])
        finally:
            server.shutdown()
            server.server_close()

    def test_http_requires_authentication(self):
        server = make_server({'url': 'http://127.0.0.1:0', 'token': 'test-token'}, self.broker)
        worker = threading.Thread(target=server.serve_forever, daemon=True)
        worker.start()
        url = 'http://127.0.0.1:' + str(server.server_port) + '/observe'
        try:
            with self.assertRaises(urllib.error.HTTPError) as error:
                urllib.request.urlopen(urllib.request.Request(url, b'{}'))
            self.assertEqual(error.exception.code, 401)
            request = urllib.request.Request(url, b'{}', {'Authorization': 'Bearer test-token'})
            with urllib.request.urlopen(request) as response:
                self.assertTrue(json.load(response)['connected'])
        finally:
            server.shutdown()
            server.server_close()


class LearningTests(unittest.TestCase):
    def test_journal_persists_searches_and_preserves_corrections(self):
        import tempfile
        from pathlib import Path
        with tempfile.TemporaryDirectory() as d:
            b = Broker(Path(d) / 'messages.json')
            first = b.journal('write', text='Wolves might stop after fleeing', source='hypothesis', author='Sol')['entry']
            b.journal('write', text='Wolves re-engaged after fleeing', supersedes=first['id'])
            b = Broker(Path(d) / 'messages.json')
            result = b.journal(query='wolves fleeing')
            self.assertEqual(result['total'], 2)
            self.assertTrue(result['entries'][1]['superseded'])
            self.assertFalse(result['entries'][0]['superseded'])
            with self.assertRaises(ValueError): b.journal('write', text='Fake human', source='human')
            with self.assertRaises(ValueError): b.journal('write', text='Correction', supersedes=999)

    def test_question_answer_hold_and_persistence(self):
        import tempfile
        from pathlib import Path
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / 'messages.json'
            b = Broker(path)
            b.ask(question='How can I avoid the wolves?')
            b = Broker(path)
            self.assertTrue(b.steering()['hold'])
            with self.assertRaises(ValueError): b.ask(id=1, acknowledge=True)
            with self.assertRaises(ValueError): b.ask(question='Another question')
            with self.assertRaisesRegex(ValueError, 'coach answer'):
                b.act({'type': 'interact', 'context': 'unused'})
            b.answer(1, 'Try an alternate entrance.')
            b = Broker(path)
            self.assertEqual(b.ask(id=1)['question']['answer'], 'Try an alternate entrance.')
            self.assertTrue(b.steering()['hold'])
            self.assertEqual(b.journal()['entries'][0]['source'], 'human')
            with self.assertRaises(ValueError): b.answer(1, 'Duplicate')
            b.tell('Still stop')
            b.ask(id=1, acknowledge=True)
            self.assertTrue(b.steering()['hold'])
            b.acknowledge(1)
            self.assertFalse(Broker(path).steering()['hold'])
            self.assertEqual(len(b.journal()['entries']), 1)

    def test_learning_http_endpoints(self):
        b = Broker()
        server = make_server({'url': 'http://127.0.0.1:0', 'token': 'test'}, b)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        def post(endpoint, data):
            req = urllib.request.Request('http://127.0.0.1:' + str(server.server_port) + endpoint,
                                         json.dumps(data).encode(), {'Authorization': 'Bearer test'})
            with urllib.request.urlopen(req) as r: return json.load(r)
        try:
            post('/journal', {'operation': 'write', 'text': 'A useful lesson'})
            self.assertEqual(post('/journal', {'query': 'useful'})['total'], 1)
            post('/ask', {'question': '<script>Help?</script>'})
            self.assertEqual(post('/questions', {})['questions'][0]['status'], 'pending')
            post('/answer', {'id': 1, 'text': 'Human advice'})
            self.assertTrue(post('/messages', {})['steering']['hold'])
            post('/ask', {'id': 1, 'acknowledge': True})
            self.assertFalse(post('/messages', {})['steering']['hold'])
        finally:
            server.shutdown()
            server.server_close()


class MCPTests(unittest.TestCase):
    def test_screenshot_returns_an_image_and_context_without_base64_in_text(self):
        import io
        from contextlib import redirect_stdout
        from unittest.mock import patch
        from harness.funger import mcp
        state = {'context': 'test:1', 'revision': 1, 'scene': 'Scene_Map', 'mode': 'overworld', 'timing': {'paused': True}}
        messages = [
            {'jsonrpc': '2.0', 'id': 1, 'method': 'initialize'},
            {'jsonrpc': '2.0', 'method': 'notifications/initialized'},
            {'jsonrpc': '2.0', 'id': 2, 'method': 'tools/list'},
            {'jsonrpc': '2.0', 'id': 3, 'method': 'tools/call', 'params': {'name': 'funger_screenshot', 'arguments': {}}},
        ]
        def fake_call(endpoint, data):
            if endpoint == '/observe':
                return {'connected': True, 'state': state}
            self.assertEqual(data, {'type': 'screenshot'})
            return {'result': {'ok': True, 'image': 'aW1hZ2U='}, 'state': state}
        output = io.StringIO()
        with patch('harness.funger.call', side_effect=fake_call), patch('sys.stdin', io.StringIO('\n'.join(json.dumps(m) for m in messages))), redirect_stdout(output):
            mcp()
        replies = [json.loads(line) for line in output.getvalue().splitlines()]
        self.assertEqual(len(replies), 3)
        self.assertEqual(len(replies[1]['result']['tools']), 7)
        content = replies[2]['result']['content']
        self.assertEqual(content[0], {'type': 'image', 'mimeType': 'image/png', 'data': 'aW1hZ2U='})
        self.assertEqual(json.loads(content[1]['text'])['context'], 'test:1')
        self.assertNotIn('aW1hZ2U=', content[1]['text'])


if __name__ == '__main__':
    unittest.main()
