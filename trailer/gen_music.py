# -*- coding: utf-8 -*-
"""Генерация трека для трейлера Arena Rift 3D (30 c, 120 BPM, Am-F-C-G)."""
import sys
import wave
import numpy as np

SR = 44100
DUR = 30.0
N = int(SR * DUR)
rng = np.random.default_rng(7)
L = np.zeros(N)
R = np.zeros(N)


def add(sig, t0, pan=0.0, gain=1.0):
    i0 = int(t0 * SR)
    if i0 >= N or i0 < 0:
        return
    n = min(len(sig), N - i0)
    L[i0:i0 + n] += sig[:n] * gain * np.sqrt(0.5 * (1.0 - pan))
    R[i0:i0 + n] += sig[:n] * gain * np.sqrt(0.5 * (1.0 + pan))


def env(n, a=0.005, d=0.0, s=1.0, r=0.03):
    e = np.ones(n)
    ia = min(n, int(a * SR))
    idc = min(n - ia, int(d * SR))
    ir = min(n - ia - idc, int(r * SR))
    if ia > 0:
        e[:ia] = np.linspace(0, 1, ia, endpoint=False)
    if idc > 0:
        e[ia:ia + idc] = np.linspace(1, s, idc, endpoint=False)
    if ia + idc < n - ir:
        e[ia + idc:n - ir] = s
    if ir > 0:
        e[n - ir:] = np.linspace(1, 0, ir)
    return e


def tone(freq, dur, kind='sine', amp=0.2, a=0.005, d=0.0, s=1.0, r=0.03):
    n = int(dur * SR)
    t = np.arange(n) / SR
    ph = 2 * np.pi * freq * t
    if kind == 'sine':
        w = np.sin(ph)
    elif kind == 'saw':
        w = 2.0 * ((freq * t) % 1.0) - 1.0
    elif kind == 'square':
        w = np.where(np.sin(ph) >= 0, 1.0, -1.0)
    elif kind == 'tri':
        w = 2.0 * np.abs(2.0 * ((freq * t) % 1.0) - 1.0) - 1.0
    else:
        w = np.sin(ph)
    return w * env(n, a, d, s, r) * amp


def hp(n, order=1):
    x = rng.standard_normal(n)
    for _ in range(order):
        x = np.diff(x, prepend=[0.0])
    return x


def kick(t0, amp=0.6):
    n = int(0.32 * SR)
    t = np.arange(n) / SR
    f = 130.0 * np.exp(-t * 26.0) + 42.0
    w = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 9.0)
    add(w * amp, t0, 0.0)


def snare(t0, amp=0.28):
    n = int(0.22 * SR)
    t = np.arange(n) / SR
    w = (hp(n, 1) * 0.25 + np.sin(2 * np.pi * 190.0 * t) * 0.3) * np.exp(-t * 22.0)
    add(w * amp, t0, 0.05)


def hat(t0, amp=0.12, dur=0.05):
    n = int(dur * SR)
    t = np.arange(n) / SR
    w = hp(n, 2) * 0.06 * np.exp(-t * 90.0)
    add(w * amp, t0, -0.25)


def crash(t0, amp=0.32, dur=1.3):
    n = int(dur * SR)
    t = np.arange(n) / SR
    w = hp(n, 2) * 0.05 * np.exp(-t * 3.2)
    add(w * amp, t0, 0.0)


def riser(t0, dur=1.6, amp=0.28):
    n = int(dur * SR)
    t = np.arange(n) / SR
    nz = hp(n, 2) * 0.05
    f = 200.0 + 1400.0 * (t / dur) ** 2
    w = (np.sin(2 * np.pi * np.cumsum(f) / SR) * 0.4 + nz * 0.6) * (t / dur) ** 2.2
    add(w * amp, t0, 0.0)


def whoosh(t0, dur=0.35, amp=0.22):
    n = int(dur * SR)
    t = np.arange(n) / SR
    nz = hp(n, 2) * 0.05
    e = np.exp(-((t - dur * 0.5) / (dur * 0.22)) ** 2)
    add(nz * e * amp, t0, 0.0)


CHORD = {
    'Am': [220.0, 261.63, 329.63],
    'F': [174.61, 220.0, 261.63],
    'C': [261.63, 329.63, 392.0],
    'G': [196.0, 246.94, 293.66],
}
ROOT = {'Am': 110.0, 'F': 87.31, 'C': 130.81, 'G': 98.0}
PROG = ['Am', 'F', 'C', 'G']
BEAT = 0.5
BAR = 2.0

# ---------- интро 0..3 c ----------
for i in range(2):
    ch = PROG[i]
    for f in CHORD[ch]:
        add(tone(f * 0.5, BAR, 'sine', 0.055, 0.4, 0.0, 1.0, 0.4), i * BAR, 0.0)
        add(tone(f, BAR, 'tri', 0.035, 0.6, 0.0, 1.0, 0.4), i * BAR, 0.2)
        add(tone(f * 2.0, BAR, 'sine', 0.012, 0.8, 0.0, 1.0, 0.4), i * BAR, -0.2)
riser(1.25, 1.75, 0.3)
kick(2.0, 0.35)
kick(2.5, 0.45)
whoosh(0.0, 0.4, 0.16)
whoosh(2.9, 0.4, 0.2)

# ---------- основной грув 3..27.4 c ----------
t = 3.0
bar_i = 0
while t < 27.3:
    ch = PROG[bar_i % 4]
    root = ROOT[ch]
    for f in CHORD[ch]:
        add(tone(f, BAR * 0.97, 'sine', 0.035, 0.12, 0.0, 0.9, 0.25), t, -0.15)
        add(tone(f * 1.005, BAR * 0.97, 'saw', 0.018, 0.12, 0.0, 0.9, 0.25), t, 0.25)
    for e in range(8):
        f = root * (1.5 if e in (3, 7) else 1.0)
        add(tone(f, BEAT * 0.46, 'saw', 0.2, 0.004, 0.12, 0.5, 0.04), t + e * BEAT * 0.5, 0.0)
        add(tone(f * 0.5, BEAT * 0.46, 'sine', 0.17, 0.004, 0.1, 0.6, 0.04), t + e * BEAT * 0.5, 0.0)
    for s in range(16):
        f = CHORD[ch][s % 3] * 2.0
        add(tone(f, BEAT * 0.22, 'tri', 0.07, 0.004, 0.05, 0.5, 0.03), t + s * BEAT * 0.25,
            0.32 if s % 2 else -0.32)
    for b in range(4):
        tb = t + b * BEAT
        kick(tb, 0.6)
        if b % 2 == 1:
            snare(tb, 0.27)
        hat(tb, 0.09)
        hat(tb + BEAT * 0.25, 0.06)
        hat(tb + BEAT * 0.5, 0.09)
        hat(tb + BEAT * 0.75, 0.06)
    t += BAR
    bar_i += 1

# ---------- переходы и акценты ----------
for tr in (3.03, 5.03, 7.2, 9.03, 11.03, 17.37, 21.37):
    whoosh(tr - 0.15, 0.45, 0.22)

for hit in (13.03, 17.37, 21.37):
    crash(hit, 0.3, 1.4)
    kick(hit, 0.8)

# победа 25.37 — яркий аккорд
for f in (523.25, 659.25, 783.99):
    add(tone(f, 1.6, 'tri', 0.06, 0.01, 0.3, 0.6, 0.5), 25.37, 0.25)
crash(25.37, 0.32, 1.5)

# ---------- финал 27.4..30 c ----------
crash(27.7, 0.36, 1.6)
kick(27.7, 0.8)
for f in CHORD['Am']:
    add(tone(f, 2.2, 'sine', 0.05, 0.25, 0.2, 0.8, 0.9), 27.7, 0.1)
    add(tone(f * 2.0, 1.9, 'tri', 0.035, 0.2, 0.2, 0.6, 0.9), 27.8, -0.2)
for k, f in enumerate((880.0, 659.25, 523.25, 440.0)):
    add(tone(f, 0.5, 'tri', 0.06, 0.005, 0.1, 0.4, 0.2), 28.25 + k * 0.22, 0.2 if k % 2 else -0.2)

# ---------- мастер ----------
mix = np.stack([L, R], axis=1)
# короткий фейд-ин и длинный фейд-аут
fi = int(0.05 * SR)
mix[:fi] *= np.linspace(0, 1, fi)[:, None]
fo = int(1.1 * SR)
mix[-fo:] *= np.linspace(1, 0, fo)[:, None] ** 1.5
# мягкое ограничение
peak = np.max(np.abs(mix))
if peak > 1e-6:
    mix = np.tanh(mix / peak * 1.25) / np.tanh(1.25) * 0.92

out = (mix * 32767.0).astype(np.int16)
path = sys.argv[1]
with wave.open(path, 'wb') as w:
    w.setnchannels(2)
    w.setsampwidth(2)
    w.setframerate(SR)
    w.writeframes(out.tobytes())
print("ok", path, "dur", DUR, "peak", float(np.max(np.abs(mix))))
