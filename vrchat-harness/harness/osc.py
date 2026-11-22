"""Minimal OSC 1.0 encode/decode: just what VRChat sends and accepts (ints, floats, bools, strings, bundles)."""
import math
import struct


def _string(s):
    raw = s.encode('utf-8') + b'\0'
    return raw + b'\0' * (-len(raw) % 4)


def packet(address, *args):
    """One OSC message. bool -> T/F, float -> f, int -> i, anything else -> s."""
    tags, payload = ',', b''
    for value in args:
        if isinstance(value, bool):
            tags += 'T' if value else 'F'
        elif isinstance(value, float):
            tags += 'f'
            payload += struct.pack('>f', value)
        elif isinstance(value, int):
            tags += 'i'
            payload += struct.pack('>i', value)
        else:
            tags += 's'
            payload += _string(str(value))
    return _string(address) + _string(tags) + payload


def values(data):
    """Yield (address, first argument) for every message in a packet or bundle. Empty messages yield None."""
    if data.startswith(b'#bundle\0'):
        pos = 16
        while pos + 4 <= len(data):
            size = struct.unpack_from('>I', data, pos)[0]
            pos += 4
            if not size or pos + size > len(data):
                return
            yield from values(data[pos:pos + size])
            pos += size
        return

    def string(pos):
        end = data.index(b'\0', pos)
        return data[pos:end].decode(), (end + 4) & ~3

    try:
        address, pos = string(0)
        tags, pos = string(pos) if pos < len(data) else (',', pos)
        tag = tags[1:2]
        if not tag:
            yield address, None
        elif tag in 'TF':
            yield address, tag == 'T'
        elif tag in 'fi' and pos + 4 <= len(data):
            v = struct.unpack_from('>f' if tag == 'f' else '>i', data, pos)[0]
            if tag == 'i' or math.isfinite(v):
                yield address, v
        elif tag == 's':
            yield address, string(pos)[0]
    except (ValueError, UnicodeError, struct.error, IndexError):
        return
