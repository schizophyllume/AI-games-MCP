"""The senses pool: everything the AI hears, feels and reads, in order, handed over once.

Speech arrives as whole utterances (the ears wait for a pause before transcribing), so reading never
splits a sentence: a sentence that is still being spoken simply isn't in the pool yet, and `still_talking`
says so. Touches go into the same timeline; a burst of the same touch folds into one event with a count.
"""
import threading
import time

TOUCH_MERGE_SECONDS = 3.0


class Pool:
    def __init__(self, keep=500):
        self.keep = keep
        self.events = []
        self.n = 0
        self.cursor = 0
        self.lock = threading.Lock()
        self.changed = threading.Condition(self.lock)

    def _add(self, event):
        self.n += 1
        event['n'] = self.n
        self.events.append(event)
        del self.events[:-self.keep]
        self.changed.notify_all()

    def heard(self, text, started, ended, source='voice'):
        with self.lock:
            self._add({'kind': 'heard', 'text': text, 'source': source, 't': ended, 'started': started})

    def felt(self, what, when=None):
        when = when or time.time()
        with self.lock:
            last = self.events[-1] if self.events else None
            if (last and last['n'] > self.cursor and last['kind'] == 'felt' and last['what'] == what
                    and when - last['t'] < TOUCH_MERGE_SECONDS):
                last['times'] += 1
                last['t'] = when
                self.changed.notify_all()
                return
            self._add({'kind': 'felt', 'what': what, 'times': 1, 't': when, 'started': when})

    def chat(self, text):
        with self.lock:
            now = time.time()
            self._add({'kind': 'chat', 'text': text, 't': now, 'started': now})

    def unread(self):
        with self.lock:
            return self.n - self.cursor

    def wait(self, seconds, busy=lambda: False):
        """Block until something unread arrives or `seconds` pass. While `busy()` (someone mid-sentence,
        a line being transcribed) keep waiting a little past the deadline, up to 8 s, so a reply isn't cut off."""
        deadline = time.time() + seconds
        hard = deadline + 8
        with self.lock:
            while self.n == self.cursor:
                now = time.time()
                if now >= hard or (now >= deadline and not busy()):
                    break
                self.changed.wait(timeout=0.25)

    def read(self):
        """Everything since the last read, oldest first; reading empties it."""
        now = time.time()
        with self.lock:
            new = [e for e in self.events if e['n'] > self.cursor]
            self.cursor = self.n
        out = []
        for e in new:
            item = {'kind': e['kind'], 'seconds_ago': round(now - e['t'], 1)}
            if e['kind'] == 'felt':
                item['what'] = e['what']
                if e['times'] > 1:
                    item['times'] = e['times']
            else:
                item['text'] = e['text']
            out.append(item)
        return out
