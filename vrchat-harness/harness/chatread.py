"""Read other people's chatbox bubbles off the screen.

VRChat never sends anyone else's chatbox text over OSC, so the only way in is the picture: grab the client
window, find the dark rounded chatbox panels (near-black, low saturation, with light text), and OCR them
with tesseract. Each distinct line is reported once. Nameplates (which have a coloured avatar icon and gold
text) are skipped. It only sees bubbles that are on screen, so turn toward people to read them.
"""
import re
import subprocess
import tempfile
from pathlib import Path


def bubbles(img):
    """Boxes of dark, low-saturation panels that contain light pixels (the chatbox style)."""
    import numpy as np
    a = np.asarray(img).astype(np.int16)
    dark = (a.max(-1) < 45) & ((a.max(-1) - a.min(-1)) < 14)
    h, w = dark.shape
    cs = 8
    gh, gw = h // cs, w // cs
    g = dark[:gh * cs, :gw * cs].reshape(gh, cs, gw, cs).mean((1, 3)) > 0.55
    lab = np.zeros(g.shape, int)
    n = 0
    boxes = []
    for y in range(gh):
        for x in range(gw):
            if g[y, x] and not lab[y, x]:
                n += 1
                st = [(y, x)]
                lab[y, x] = n
                ys, xs = [], []
                while st:
                    cy, cx = st.pop()
                    ys.append(cy)
                    xs.append(cx)
                    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < gh and 0 <= nx < gw and g[ny, nx] and not lab[ny, nx]:
                            lab[ny, nx] = n
                            st.append((ny, nx))
                y0, y1, x0, x1 = min(ys), max(ys) + 1, min(xs), max(xs) + 1
                bw, bh = (x1 - x0) * cs, (y1 - y0) * cs
                fill = len(ys) / ((y1 - y0) * (x1 - x0))
                if 60 <= bw <= w * 0.8 and 24 <= bh <= h * 0.5 and fill > 0.5:
                    boxes.append((max(0, x0 * cs - cs), max(0, y0 * cs - cs), min(w, x1 * cs + cs), min(h, y1 * cs + cs)))
    return boxes


def ocr(crop, tessdata=None):
    import numpy as np
    from PIL import Image
    rgb = np.asarray(crop).astype(np.int16)
    hh, ww = rgb.shape[:2]
    inner = rgb[hh // 5: hh - hh // 5, ww // 6: ww - ww // 6]
    if inner.size and ((inner.max(-1) - inner.min(-1)) > 60).mean() > 0.02:   # nameplate, not a chatbox
        return ''
    a = np.asarray(crop.convert('L')).astype(np.uint8)
    if (a > 170).mean() < 0.01:
        return ''
    inv = Image.fromarray(255 - a).resize((crop.width * 2, crop.height * 2), Image.Resampling.LANCZOS)
    with tempfile.NamedTemporaryFile(suffix='.png') as f:
        inv.save(f.name)
        cmd = ['tesseract', f.name, '-', '--psm', '6', '-l', 'eng']
        if tessdata:
            cmd += ['--tessdata-dir', str(tessdata)]
        r = subprocess.run(cmd, capture_output=True, text=True, timeout=20)
    t = ' '.join(r.stdout.split())
    t = re.sub(r'\s*•{2,}\s*|\s*\.{3}\s*$', '', t)
    letters = len(re.findall(r'[A-Za-z]', t))
    words = re.findall(r'[A-Za-z]{2,}', t)
    # OCR of dark scenery (night sky, shadows) gives symbol soup; real chat is mostly letters and words
    if letters < 0.6 * len(t.replace(' ', '')) or sum(len(w) for w in words) < 0.5 * letters or len(words) < 1:
        return ''
    return t if len(re.sub(r'[^A-Za-z]', '', t)) >= 2 else ''


def norm(s):
    return re.sub(r'[^a-z0-9]', '', s.lower())


_WORDS = None


def wordlist():
    """A plain English word list, if the system has one (cracklib-small on Arch, words on Debian)."""
    global _WORDS
    if _WORDS is None:
        _WORDS = set()
        for p in ('/usr/share/dict/words', '/usr/share/dict/cracklib-small', '/usr/share/dict/american-english'):
            try:
                _WORDS = {w.strip().lower() for w in open(p, errors='ignore') if w.strip()}
                break
            except OSError:
                pass
        _WORDS |= {'im', 'lol', 'omg', 'ok', 'u', 'ur', 'ya', 'yeah', 'hi', 'hey', 'pls', 'idk', 'brb', 'tho', 'gonna', 'wanna', 'yay', 'ty', 'thx', 'haha', 'hehe', 'lmao', 'lmfao', 'uwu', 'owo', 'bzz', 'glub', 'claub', 'claube', 'opi', 'skizy', 'skiba', 'vrchat'}
    return _WORDS


def looks_like_words(t):
    """Posters, signs and scenery OCR into strings like 'WEES Cervera ay ORTRM STOSE'. Real chat is mostly
    real words, so require at least half the 2+ letter tokens to be real 3+ letter words (skipped if the system
    has no word list). Stretched words ('exploreee', 'claubbb') count if they shrink to a real one."""
    words = wordlist()
    toks = [w.lower().strip("'") for w in re.findall(r"[A-Za-z']{2,}", t)]
    if len(words) < 1000 or not toks:
        return True

    def real(w):
        if len(w) < 3:
            return False
        return w in words or re.sub(r'(.)\1+$', r'\1', w) in words or re.sub(r'(.)\1{2,}', r'\1', w) in words
    return sum(real(w) for w in toks) >= 0.5 * len(toks)


def near_dup(k, seen):
    """OCR of the same bubble varies a little from frame to frame; treat 80%-similar lines as the same line."""
    import difflib
    return any(difflib.SequenceMatcher(None, k, s).ratio() > 0.8 for s in seen[-60:] if abs(len(s) - len(k)) < 0.4 * max(len(k), 1))


class ChatReader:
    def __init__(self, tessdata=None):
        self.seen = []
        self.noise = []                # OCR'd lines rejected as scenery, so near-copies of them stay rejected
        self.mine = []                 # what we said ourselves (our own bubble is on screen too)
        self.tessdata = tessdata if tessdata and Path(tessdata).exists() else None

    def said(self, text):
        self.mine = (self.mine + [norm(text)])[-10:]

    def read(self, jpeg_or_png_bytes):
        """New chatbox lines in this frame (each line only ever reported once)."""
        import io
        from PIL import Image
        img = Image.open(io.BytesIO(jpeg_or_png_bytes)).convert('RGB')
        new = []
        w, h = img.size
        for box in bubbles(img):
            # skip VRChat's desktop HUD (menu hints top-left, mic/self-view icons top-right)
            if box[1] < h * 0.13 and (box[0] < w * 0.22 or box[2] > w * 0.78):
                continue
            text = ocr(img.crop(box), self.tessdata)
            if re.search(r'\b(Escape|Tab)\b', text) or re.search(r'^\W*(Connecting|Initializing World)', text):
                continue
            if not text:
                continue
            k = norm(text)
            if not looks_like_words(text):
                self.noise = (self.noise + [k])[-60:]     # a poster read differently each frame stays noise
                continue
            if k in self.seen or near_dup(k, self.seen) or near_dup(k, self.noise):
                continue
            self.seen = (self.seen + [k])[-300:]
            if any(k in m or (len(k) > 12 and k[:12] in m) for m in self.mine):
                continue
            new.append(text)
        return new
