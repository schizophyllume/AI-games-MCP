"""Dedicated PipeWire/PulseAudio devices. Never changes system defaults.

Each body gets its own trio, named by a prefix (default 'bee'):
  <prefix>_voice  null sink our TTS plays into
  <prefix>_mic    remap of <prefix>_voice.monitor; the VRChat client records from it
  <prefix>_world  null sink the VRChat client plays into; the ears listen to its monitor
"""
import json
import subprocess

PREFIX = 'bee'

def pactl(*args):
    return subprocess.check_output(['pactl', *args], text=True).strip()

def devices(kind):
    return json.loads(pactl('--format=json', 'list', kind))

def names(prefix=None):
    p = prefix or PREFIX
    label = p.capitalize()
    return {'voice_sink': f'{p}_voice', 'mic': f'{p}_mic', 'world_sink': f'{p}_world',
            'mic_label': f'{label}_Mic', 'voice_label': f'{label}_Voice', 'world_label': f'{label}_World'}

def setup(prefix=None):
    n = names(prefix)
    sinks = {s['name'] for s in devices('sinks')}
    sources = {s['name'] for s in devices('sources')}
    if n['voice_sink'] not in sinks:
        pactl('load-module', 'module-null-sink', f"sink_name={n['voice_sink']}",
              f"sink_properties=device.description={n['voice_label']}", 'rate=24000')
    if n['mic'] not in sources:
        pactl('load-module', 'module-remap-source', f"master={n['voice_sink']}.monitor",
              f"source_name={n['mic']}", f"source_properties=device.description={n['mic_label']}")
    if n['world_sink'] not in sinks:
        pactl('load-module', 'module-null-sink', f"sink_name={n['world_sink']}",
              f"sink_properties=device.description={n['world_label']}")
    # Some pactl JSON versions omit module IDs; the short listing includes them.
    for line in pactl('list', 'short', 'modules').splitlines():
        fields = line.split('\t')
        if len(fields) >= 3 and fields[1] == 'module-loopback' and f"source={n['world_sink']}.monitor" in fields[2]:
            pactl('unload-module', fields[0])
    return {'mic': n['mic_label'], 'voice_sink': n['voice_sink'], 'world_sink': n['world_sink']}

def streams():
    def describe(s):
        p = s.get('properties', {})
        return {'id': s['index'], 'name': p.get('application.name', ''),
                'media': p.get('media.name', ''), 'binary': p.get('application.process.binary', '')}
    return {'playback': [describe(s) for s in devices('sink-inputs')],
            'recording': [describe(s) for s in devices('source-outputs')]}

def route(playback=None, recording=None, prefix=None):
    n = names(prefix)
    if playback is not None:
        pactl('move-sink-input', str(int(playback)), n['world_sink'])
    if recording is not None:
        pactl('move-source-output', str(int(recording)), n['mic'])
