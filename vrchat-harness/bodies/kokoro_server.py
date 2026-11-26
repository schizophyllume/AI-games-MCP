#!/usr/bin/env python3
"""Tiny local Kokoro TTS server shared by all bodies. Run it with a Python that has `kokoro` installed.

  POST /tts  {"text": "...", "voice": "bm_fable", "speed": 1.0}  ->  audio/wav (24 kHz mono)

The language pipeline is picked from the voice prefix (a = American, b = British). Loads once, stays warm.
Listens on 127.0.0.1 only.
"""
import argparse, io, json, threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import numpy as np
import soundfile as sf
from kokoro import KPipeline

PIPES = {}
LOCK = threading.Lock()

def pipe(lang):
    if lang not in PIPES:
        PIPES[lang] = KPipeline(lang_code=lang, repo_id='hexgrad/Kokoro-82M')
    return PIPES[lang]

def synth(text, voice, speed):
    with LOCK:
        parts = [r[2] for r in pipe(voice[0])(text, voice=voice, speed=speed)]
    audio = np.concatenate([np.asarray(p) for p in parts]) if parts else np.zeros(2400, dtype=np.float32)
    buf = io.BytesIO()
    sf.write(buf, audio, 24000, format='WAV', subtype='PCM_16')
    return buf.getvalue()

class H(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass
    def do_GET(self):
        self.send_response(200); self.end_headers(); self.wfile.write(b'ok')
    def do_POST(self):
        try:
            body = json.loads(self.rfile.read(int(self.headers.get('Content-Length', 0))) or b'{}')
            wav = synth(str(body['text']), body.get('voice', 'af_heart'), float(body.get('speed', 1.0)))
        except Exception as exc:
            self.send_response(500); self.end_headers(); self.wfile.write(repr(exc).encode()); return
        self.send_response(200)
        self.send_header('Content-Type', 'audio/wav'); self.send_header('Content-Length', str(len(wav)))
        self.end_headers(); self.wfile.write(wav)

if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('--port', type=int, default=8794)
    ap.add_argument('--warm', default='a,b', help='language pipelines to load at start')
    a = ap.parse_args()
    for lang in a.warm.split(','):
        if lang: pipe(lang)
    print(f'kokoro tts on http://127.0.0.1:{a.port}/tts', flush=True)
    ThreadingHTTPServer(('127.0.0.1', a.port), H).serve_forever()
