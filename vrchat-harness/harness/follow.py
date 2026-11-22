"""Short-range contact following. No movement without a live avatar heartbeat."""
import math
import secrets
import socket
import struct
import threading
import time

NAMES = ('Left', 'Right', 'Front', 'Back')

def messages(data):
    if data.startswith(b'#bundle\0'):
        pos = 16
        while pos + 4 <= len(data):
            size = struct.unpack_from('>I', data, pos)[0]; pos += 4
            if not size or pos + size > len(data): return
            yield from messages(data[pos:pos+size]); pos += size
        return
    def string(pos):
        end = data.index(b'\0', pos)
        return data[pos:end].decode(), (end + 4) & ~3
    try:
        address, pos = string(0); tags, pos = string(pos)
        if address == '/avatar/change':
            yield address, None
        elif tags == ',f' and pos + 4 <= len(data):
            value = struct.unpack_from('>f', data, pos)[0]
            if math.isfinite(value): yield address, value
    except (ValueError, UnicodeError, struct.error): return

def target_distance(values):
    if any(name not in values or not 0 < values[name] <= 1 for name in NAMES):
        return None
    d = {name: (1-values[name])*3 + .02 for name in NAMES}
    return math.hypot((d['Left']**2-d['Right']**2)/1.6,
                      (d['Back']**2-d['Front']**2)/1.6)

def sprint_needed(values, forward, turn, was_sprinting=False):
    distance = target_distance(values)
    return (distance is not None and forward > .8 and abs(turn) < .42
            and distance > (1.45 if was_sprinting else 1.9))

def steering(values, previous_turn=0.):
    if any(name not in values or not 0 < values[name] <= 1 for name in NAMES):
        return 0., 0., 'Marker out of range'
    distances = {name: (1-values[name])*3 + .02 for name in NAMES}
    x = (distances['Left']**2-distances['Right']**2)/1.6
    z = (distances['Back']**2-distances['Front']**2)/1.6
    distance = math.hypot(x, z)
    if distance < .85: return 0., 0., 'Close enough'
    angle = math.atan2(x, z)
    # Keep a consistent turn direction directly behind instead of jittering at +/- pi.
    if z < 0 and abs(x) < .2 and previous_turn:
        angle = math.copysign(abs(angle), previous_turn)
    turn = max(-.9, min(.9, angle*1.2)) if abs(angle) > .06 else 0.
    forward = min(1., (distance-.85)*1.6)*max(0., math.cos(angle)) if abs(angle)<.65 else 0.
    return forward, turn, 'Following'

class Follower:
    def __init__(self, bee, port=9011):
        self.packets=0; self.last_packet=0.; self.seen={}; self.bee=bee; self.enabled=False; self.values={}; self.pulse=0.; self.status='Off'
        self.pending=[]; self.last_ping=0.; self.last_turn=0.
        self.socket=socket.socket(socket.AF_INET,socket.SOCK_DGRAM)
        self.socket.bind(('127.0.0.1',port)); self.socket.settimeout(.1)
        threading.Thread(target=self.receive,daemon=True).start()
    def receive(self):
        try:
            while not self.bee.closed.is_set():
                try: data,_=self.socket.recvfrom(8192)
                except socket.timeout: continue
                with self.bee.lock:
                    self.packets+=1; self.last_packet=time.monotonic()
                    for address,value in messages(data):
                        self.seen[address]=value
                        if address=='/avatar/change': self.values.clear(); self.pulse=0; self.pending=[]
                        elif address=='/avatar/parameters/BeeFollowPulse': self.acknowledge(value)
                        else:
                            for name in NAMES:
                                if address=='/avatar/parameters/BeeFollow'+name: self.values[name]=value
        finally: self.socket.close()
    def acknowledge(self, value):
        now=time.monotonic()
        if any(now-sent<.8 and abs(value-expected)<1e-7 for expected,sent in self.pending):
            self.pulse=now
            self.pending=[(expected,sent) for expected,sent in self.pending if abs(value-expected)>=1e-7 and now-sent<.8]
    def tick(self):
        if not self.enabled:return
        now=time.monotonic()
        if self.bee.live and now-self.last_ping>=.2:
            # Use exactly representable float32 challenges; acknowledge only fresh echoes.
            challenge=(secrets.randbelow(8000000)+1)/8388608
            self.pending=[(v,t) for v,t in self.pending if now-t<.8]
            self.pending.append((challenge,now)); self.last_ping=now
            self.bee.send('/avatar/parameters/BeeFollowPulse',challenge)
        forward=turn=0.
        if not self.bee.live:self.status='Enable Send to VRChat'
        elif time.monotonic()-self.pulse>.8:self.status='Waiting for updated swarm / OSC heartbeat'
        else:forward,turn,self.status=steering(self.values,getattr(self,'last_turn',0.))
        self.last_turn=turn
        self.sprinting = self.status == 'Following' and sprint_needed(self.values,forward,turn,getattr(self,'sprinting',False))
        if self.sprinting: self.status='Sprinting to catch up'
        self.bee.send('/input/Run',int(self.sprinting))
        self.bee.send('/input/Vertical',forward)
        self.bee.send('/input/Horizontal',0.)
        self.bee.send('/input/LookHorizontal',turn)
        self.bee.move_deadline=time.monotonic()+.25
    def disable(self):
        self.sprinting=False; self.bee.send('/input/Run',0)
        self.enabled=False; self.status='Off'; self.pending=[]; self.pulse=0.; self.last_ping=0.
        for name in ('Vertical','Horizontal','LookHorizontal'):self.bee.send('/input/'+name,0.)
