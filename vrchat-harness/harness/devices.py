"""Dedicated PipeWire/PulseAudio devices. Never changes system defaults."""
import json
import subprocess

def pactl(*args):
    return subprocess.check_output(['pactl', *args], text=True).strip()

def devices(kind):
    return json.loads(pactl('--format=json', 'list', kind))

def setup():
    sinks = {s['name'] for s in devices('sinks')}
    sources = {s['name'] for s in devices('sources')}
    if 'bee_voice' not in sinks:
        pactl('load-module', 'module-null-sink', 'sink_name=bee_voice',
              'sink_properties=device.description=Bee_Voice', 'rate=24000')
    if 'bee_mic' not in sources:
        pactl('load-module', 'module-remap-source', 'master=bee_voice.monitor',
              'source_name=bee_mic', 'source_properties=device.description=Bee_Mic')
    if 'bee_world' not in sinks:
        pactl('load-module', 'module-null-sink', 'sink_name=bee_world',
              'sink_properties=device.description=Bee_World')
    # Some pactl JSON versions omit module IDs; the short listing includes them.
    for line in pactl('list', 'short', 'modules').splitlines():
        fields = line.split('\t')
        if len(fields) >= 3 and fields[1] == 'module-loopback' and 'source=bee_world.monitor' in fields[2]:
            pactl('unload-module', fields[0])
    return {'mic': 'Bee_Mic', 'voice_sink': 'bee_voice', 'world_sink': 'bee_world'}

def streams():
    def describe(s):
        p = s.get('properties', {})
        return {'id': s['index'], 'name': p.get('application.name', ''),
                'media': p.get('media.name', ''), 'binary': p.get('application.process.binary', '')}
    return {'playback': [describe(s) for s in devices('sink-inputs')],
            'recording': [describe(s) for s in devices('source-outputs')]}

def route(playback=None, recording=None):
    if playback is not None:
        pactl('move-sink-input', str(int(playback)), 'bee_world')
    if recording is not None:
        pactl('move-source-output', str(int(recording)), 'bee_mic')
