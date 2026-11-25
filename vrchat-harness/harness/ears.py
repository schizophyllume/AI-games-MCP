"""Continuous ears: record what the client hears, cut it into utterances at pauses, transcribe each one.

Capture never stops while the AI is awake (not even while it speaks: VRChat doesn't play your own voice
back to you), so nothing said during a long reply is lost. Silero VAD (via faster-whisper's bundled copy)
finds where speech starts and ends; an utterance is closed after `pause` seconds of silence, or forcibly
at `max_utterance` seconds. Closed utterances go to a transcription worker so recording never waits.

Transcription backends, in order of preference:
  - whisper.cpp's `whisper-server` over HTTP (GPU through Vulkan/CUDA/Metal; large-v3-turbo is fast)
  - faster-whisper on the CPU (fallback, much weaker at the sizes that run in real time)
Audio stays in memory; nothing is written to disk or sent anywhere except the local whisper server.
"""
import io
import json
import queue
import re
import subprocess
import threading
import time
import urllib.request
import uuid
import wave

RATE = 16000
BLOCK = RATE // 4                     # read 250 ms at a time
LEAD = int(0.25 * RATE)               # keep this much audio before detected speech

# Things Whisper invents from silence, music or breathing. Matched against the whole utterance.
JUNK = re.compile(r'^\W*(\[.*?\]|\(.*?\)|thank you\.?|thanks for watching!?|you|bye\.?|'
                  r'please subscribe.*|subtitles by.*|\.+|♪+.*)\W*$', re.I)


def wav_bytes(samples):
    import numpy as np
    pcm = (np.clip(samples, -1, 1) * 32767).astype('<i2').tobytes()
    out = io.BytesIO()
    with wave.open(out, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(pcm)
    return out.getvalue()


class WhisperServer:
    """Client for whisper.cpp's examples/server (POST multipart to /inference)."""

    def __init__(self, url, prompt=''):
        self.url = url.rstrip('/')
        self.prompt = prompt
        self.name = f'whisper.cpp server at {self.url}'

    def alive(self):
        try:
            urllib.request.urlopen(self.url + '/', timeout=2).read(64)
            return True
        except Exception:                                           # noqa: BLE001
            return False

    def transcribe(self, samples):
        boundary = uuid.uuid4().hex
        fields = {'response_format': 'json', 'language': 'en', 'temperature': '0.0', 'no_timestamps': 'true'}
        if self.prompt:
            fields['prompt'] = self.prompt
        body = b''
        for k, v in fields.items():
            body += (f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n').encode()
        body += (f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="u.wav"\r\n'
                 'Content-Type: audio/wav\r\n\r\n').encode() + wav_bytes(samples) + f'\r\n--{boundary}--\r\n'.encode()
        req = urllib.request.Request(self.url + '/inference', data=body,
                                     headers={'Content-Type': f'multipart/form-data; boundary={boundary}'})
        with urllib.request.urlopen(req, timeout=60) as r:
            return json.loads(r.read()).get('text', '').strip()


class FasterWhisper:
    def __init__(self, model='small.en', prompt=''):
        from faster_whisper import WhisperModel
        self.model = WhisperModel(model, device='cpu', compute_type='int8')
        self.prompt = prompt
        self.name = f'faster-whisper {model} (CPU)'

    def transcribe(self, samples):
        segments, _ = self.model.transcribe(samples, language='en', beam_size=1,
                                            initial_prompt=self.prompt or None)
        return ' '.join(s.text.strip() for s in segments if s.no_speech_prob < 0.6).strip()


class Ears:
    def __init__(self, pool, source, backend_factory, awake, pause=0.7, max_utterance=20.0):
        self.pool = pool
        self.source = source
        self.backend_factory = backend_factory
        self.backend = None
        self.awake = awake
        self.pause = pause
        self.max_utterance = max_utterance
        self.status = 'off'
        self.speaking = False         # someone is mid-utterance right now
        self.jobs = queue.Queue()
        self._inflight = 0
        self._count_lock = threading.Lock()
        self.recent = []              # (timestamp, latency seconds) of the last transcriptions
        self.last_sound = 0.0         # wall time the world audio last had any signal in it
        self.listening_since = 0.0

    @property
    def inflight(self):
        return self._inflight

    def _count(self, delta):
        with self._count_lock:
            self._inflight += delta

    def silent_for(self):
        """Seconds the world audio has been completely silent while listening (0 if there is signal).
        A game always has some ambience, so long digital silence usually means the client is muted
        or its audio is going to the wrong device."""
        if not self.listening_since or not self.status.startswith('listening'):
            return 0.0
        return time.time() - max(self.last_sound, self.listening_since)

    def looks_muted(self):
        """True when the silence looks like a muted client rather than a quiet world.
        Some worlds have no ambience at all, so the gaps between people talking are digital silence too.
        Only warn when nothing at all has come through since the ears started listening (after 15 s),
        or when it has been dead silent for 5 minutes."""
        quiet = self.silent_for()
        never_heard = self.last_sound < self.listening_since
        return (never_heard and quiet > 15) or quiet > 300

    def busy(self):
        """Someone is talking, or a finished line hasn't been transcribed yet."""
        return self.speaking or self._inflight > 0

    def start(self):
        threading.Thread(target=self._record, daemon=True, name='ears-record').start()
        threading.Thread(target=self._transcribe, daemon=True, name='ears-transcribe').start()
        return self

    # ---------------------------------------------------------------- transcription worker
    def _transcribe(self):
        while True:
            samples, started, ended = self.jobs.get()
            try:
                if self.backend is None:
                    self.status = 'loading transcriber'
                    self.backend = self.backend_factory()
                t0 = time.time()
                text = self.backend.transcribe(samples)
                self.recent = (self.recent + [(time.time(), round(time.time() - t0, 2))])[-20:]
                text = re.sub(r'\s+', ' ', text).strip()
                if len(text) > 1 and not JUNK.match(text):
                    self.pool.heard(text[:600], started, ended)
            except Exception as exc:                                # noqa: BLE001
                self.status = f'transcriber error: {exc}'
                print('ears: transcribe failed:', exc, flush=True)
            finally:
                self._count(-1)

    # ---------------------------------------------------------------- recorder
    @staticmethod
    def _pump(proc, chunks):
        """Move audio from ffmpeg into a queue, so the recorder can notice when it stops coming."""
        while True:
            raw = proc.stdout.read(BLOCK * 2)
            chunks.put(raw)
            if not raw:
                return

    def _record(self):
        import numpy as np
        try:
            from faster_whisper.vad import VadOptions, get_speech_timestamps
        except ImportError as exc:
            self.status = f'off: faster-whisper (for its VAD) is not installed: {exc}'
            return
        vad = VadOptions(min_silence_duration_ms=int(self.pause * 1000), speech_pad_ms=150)
        cmd = ['ffmpeg', '-nostdin', '-v', 'error', '-f', 'pulse', '-i', self.source,
               '-ar', str(RATE), '-ac', '1', '-f', 's16le', '-']
        proc = None
        chunks = queue.Queue()
        buf = np.zeros(0, np.float32)
        buf_t0 = 0.0                  # wall-clock time of buf[0]
        while True:
            try:
                if not self.awake():
                    if proc:
                        proc.kill()
                        proc.wait()
                        proc = None
                    buf = np.zeros(0, np.float32)
                    self.speaking = False
                    self.status = 'resting (asleep)'
                    time.sleep(0.25)
                    continue
                if proc is None:
                    proc = subprocess.Popen(cmd, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)
                    chunks = queue.Queue()
                    threading.Thread(target=self._pump, args=(proc, chunks), daemon=True).start()
                    buf, buf_t0 = np.zeros(0, np.float32), time.time()
                    self.listening_since = time.time()
                    self.status = 'listening'
                try:
                    raw = chunks.get(timeout=0.4)
                except queue.Empty:
                    # A suspended/idle source sends nothing at all; treat the gap as silence so a
                    # sentence that ended right before it still gets closed and transcribed.
                    raw = bytes(BLOCK * 2) if len(buf) else None
                    if raw is None:
                        continue
                if not raw:
                    proc = None
                    self.status = f'capture from {self.source} ended; retrying'
                    time.sleep(1)
                    continue
                if not len(buf):
                    buf_t0 = time.time() - (len(raw) // 2) / RATE
                block_audio = np.frombuffer(raw, np.int16).astype(np.float32) / 32768.0
                if len(block_audio) and float(np.abs(block_audio).max()) > 1e-4:
                    self.last_sound = time.time()
                buf = np.concatenate([buf, block_audio])
                if self.status != 'listening' and not self.status.startswith('transcriber error'):
                    self.status = 'listening'
                spans = get_speech_timestamps(buf, vad)
                if not spans:
                    self.speaking = False
                    if len(buf) > RATE:                             # keep 1 s of lead-in, drop the rest
                        cut = len(buf) - RATE
                        buf, buf_t0 = buf[cut:], buf_t0 + cut / RATE
                    continue
                tail_silence = (len(buf) - spans[-1]['end']) / RATE
                too_long = (len(buf) - spans[0]['start']) / RATE >= self.max_utterance
                self.speaking = tail_silence < self.pause
                if self.speaking and not too_long:
                    continue
                start = max(0, spans[0]['start'] - LEAD)
                end = spans[-1]['end'] if not too_long else len(buf)
                speech = buf[start:end]
                started, ended = buf_t0 + start / RATE, buf_t0 + end / RATE
                buf, buf_t0 = buf[end:], buf_t0 + end / RATE            # keep whatever came after
                self.speaking = too_long
                if len(speech) >= int(0.3 * RATE):
                    self._count(1)
                    self.jobs.put((speech, started, ended))
            except Exception as exc:                                # noqa: BLE001
                self.status = f'off: {exc}'
                print('ears stopped:', exc, flush=True)
                if proc:
                    proc.kill()
                    proc = None
                time.sleep(2)
