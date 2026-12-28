#!/usr/bin/env python3
"""Generate synthesized placeholder tones (our own creation, no rights issue).

These are NOT adhan recordings. They ship only so the app always has a
bundled fallback sound until rights-cleared Makkah/Madinah recordings are
added through the sound catalog. See docs/sound-rights.md.
"""
import math, os, struct, wave, hashlib, json

OUT = os.path.join(os.path.dirname(__file__), "..", "catalog", "sounds")
os.makedirs(OUT, exist_ok=True)
SR = 44100

def tone(freq, dur, vol=0.5, fade=0.08):
    n = int(SR * dur)
    out = []
    for i in range(n):
        t = i / SR
        env = min(1.0, i / (SR * fade), (n - i) / (SR * fade))
        # fundamental + soft harmonic, gentle bell-like decay
        s = math.sin(2 * math.pi * freq * t) + 0.35 * math.sin(2 * math.pi * freq * 2 * t)
        out.append(vol * env * math.exp(-1.6 * t / dur) * s / 1.35)
    return out

def silence(dur):
    return [0.0] * int(SR * dur)

def write_wav(name, samples):
    path = os.path.join(OUT, name)
    frames = b"".join(struct.pack("<h", max(-32767, min(32767, int(s * 32767))))
                       for s in samples)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(frames)
    data = open(path, "rb").read()
    return {"file": f"sounds/{name}", "sha256": hashlib.sha256(data).hexdigest(),
            "size": len(data), "durationSec": round(len(samples) / SR, 2)}

sounds = []
# Gentle two-note chime for notifications / reminders / iqamah.
for sid, cat, notes in [
    ("builtin-notification-chime", "notification", [(880.0, 0.7), (659.25, 1.0)]),
    ("builtin-reminder-soft", "reminder", [(659.25, 0.8), (523.25, 1.1)]),
    ("builtin-iqamah-tone", "iqamah", [(783.99, 0.6), (783.99, 0.6), (1046.5, 1.2)]),
    # Placeholder standing in for the full adhan until a rights-cleared
    # recording is added via the catalog. Clearly labelled as placeholder.
    ("builtin-adhan-placeholder", "adhan",
     [(440.0, 1.2), (523.25, 1.2), (587.33, 1.2), (523.25, 1.6)]),
    ("builtin-fajr-adhan-placeholder", "fajr-adhan",
     [(392.0, 1.2), (440.0, 1.2), (523.25, 1.6)]),
]:
    samples = []
    for freq, dur in notes:
        samples += tone(freq, dur) + silence(0.12)
    info = write_wav(sid + ".wav", samples)
    sounds.append((sid, cat, info))
    print(sid, info)

json.dump([{"id": s, "category": c, **i} for s, c, i in sounds],
          open(os.path.join(OUT, "builtin-tones.json"), "w"), indent=2)
