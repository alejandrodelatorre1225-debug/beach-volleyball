"""Writes and plays the game's three songs. Takes about a minute.

    pip install numpy scipy        (and ffmpeg, to save them small)
    python compose.py ../../Assets/Volleyball/Resources/Music [song ...]

Every note and every instrument is made here, so there is nothing to credit or license.
"""
import subprocess
import sys

import numpy as np
from scipy.signal import butter, fftconvolve, lfilter, sosfilt

RATE = 44100
NAMES = {n: i for i, n in enumerate(['C', 'Db', 'D', 'Eb', 'E', 'F', 'Gb', 'G', 'Ab', 'A', 'Bb', 'B'])}


def key(note):
    """'A4' is 69."""
    return NAMES[note[:-1]] + 12 * (int(note[-1]) + 1)


def hertz(k):
    return 440 * 2 ** ((k - 69) / 12)


def low(x, at, order=2):
    return sosfilt(butter(order, at, 'low', fs=RATE, output='sos'), x, axis=0)


def high(x, at, order=2):
    return sosfilt(butter(order, at, 'high', fs=RATE, output='sos'), x, axis=0)


# ---------------------------------------------------------------- instruments. Each returns one note.

def guitar(k, long, hard, rng):
    """A nylon string: a burst of noise going round a loop that dulls it a little each time."""
    n = int(RATE * min(long + 0.5, 3.0))
    period = RATE / hertz(k)
    whole = int(period - 0.5)
    part = period - 0.5 - whole
    burst = low(rng.uniform(-1, 1, whole + 1), 1800 + 2600 * hard)
    burst -= np.roll(burst, int(whole * 0.18)) * 0.7      # plucked near the bridge
    burst -= burst.mean()
    start = np.zeros(n)
    start[:len(burst)] = burst
    keep = 0.996 - 0.0016 * max(0, k - 55) / 12
    a = np.zeros(whole + 3)
    a[0] = 1
    a[whole] = -keep * (1 - part) * 0.5
    a[whole + 1] = -keep * 0.5
    a[whole + 2] = -keep * part * 0.5
    x = lfilter([1], a, start)
    t = np.arange(n) / RATE
    return x / (abs(x).max() + 1e-9) * hard * np.clip((long + 0.45 - t) / 0.4, 0, 1)


def marimba(k, long, hard, rng):
    t = np.arange(int(RATE * 1.3)) / RATE
    f = hertz(k)
    x = np.sin(2 * np.pi * f * t) * np.exp(-t * (3.2 + f / 260))
    x += 0.22 * np.sin(2 * np.pi * f * 3.93 * t) * np.exp(-t * 16) * hard
    x += 0.05 * np.sin(2 * np.pi * f * 9.2 * t) * np.exp(-t * 45) * hard
    return x * hard * np.clip(t * 700, 0, 1)


def keys(k, long, hard, rng):
    """A soft electric piano."""
    t = np.arange(int(RATE * (long + 0.5))) / RATE
    f = hertz(k)
    bell = 1.1 * hard * np.exp(-t * 5) + 0.18
    x = np.sin(2 * np.pi * f * t + bell * np.sin(2 * np.pi * f * t)) + 0.10 * hard * np.sin(2 * np.pi * f * 4 * t) * np.exp(-t * 9)
    x *= np.exp(-t * (0.7 + f / 900)) * (1 + 0.10 * np.sin(2 * np.pi * 4.6 * t))
    return x * hard * np.clip(t * 250, 0, 1) * np.clip((long + 0.45 - t) / 0.4, 0, 1)


def pad(k, long, hard, rng):
    t = np.arange(int(RATE * (long + 1.2))) / RATE
    f = hertz(k)
    x = sum(np.sin(2 * np.pi * f * d * t * h + rng.uniform(0, 6)) / h ** 1.8 for d in (0.997, 1.0, 1.0035) for h in (1, 2, 3))
    return x / 4 * hard * np.clip(t / 0.7, 0, 1) * np.clip((long + 1.1 - t) / 1.0, 0, 1)


def bass(k, long, hard, rng):
    t = np.arange(int(RATE * (long + 0.12))) / RATE
    f = hertz(k)
    x = np.sin(2 * np.pi * f * t) + 0.35 * np.sin(4 * np.pi * f * t) * np.exp(-t * 5) + 0.12 * np.sin(6 * np.pi * f * t) * np.exp(-t * 9)
    return np.tanh(x * 1.2) * hard * np.exp(-t * 0.9) * np.clip(t * 180, 0, 1) * np.clip((long + 0.1 - t) / 0.08, 0, 1)


def kick(k, long, hard, rng):
    t = np.arange(int(RATE * 0.35)) / RATE
    return np.sin(2 * np.pi * (48 * t + 3.4 * (1 - np.exp(-t * 32)))) * np.exp(-t * 11) * hard * np.clip(t * 900, 0, 1)


def snap(k, long, hard, rng):
    """Finger snaps, a few hands not quite together."""
    x = np.zeros(int(RATE * 0.25))
    for late in (0, 0.006, 0.013):
        t = np.arange(len(x) - int(late * RATE)) / RATE
        x[len(x) - len(t):] += rng.standard_normal(len(t)) * np.exp(-t * 60) * np.clip(t * 1500, 0, 1)
    return low(high(x, 900), 3800) * hard


def shaker(k, long, hard, rng):
    t = np.arange(int(RATE * 0.11)) / RATE
    return low(high(rng.standard_normal(len(t)), 3500), 8000) * np.clip(t / 0.018, 0, 1) * np.exp(-t * 38) * hard


def conga(k, long, hard, rng):
    t = np.arange(int(RATE * 0.4)) / RATE
    f = hertz(k)
    return (np.sin(2 * np.pi * (f * t + 0.8 * (1 - np.exp(-t * 45)))) * np.exp(-t * 12) + low(rng.standard_normal(len(t)), 1500) * np.exp(-t * 90) * 0.4) * hard * np.clip(t * 900, 0, 1)


# ---------------------------------------------------------------- putting it together

class Song:
    def __init__(self, tempo, bars, seed, swing=0.0):
        self.beat = 60 / tempo
        self.length = int(RATE * self.beat * 4 * bars)
        self.rng = np.random.default_rng(seed)
        self.swing = swing
        self.parts = {}

    def play(self, part, instrument, at, note, long=1.0, hard=0.7):
        """at and long are in beats. note is a name or a number."""
        k = key(note) if isinstance(note, str) else note
        half = at * 2 % 1
        if abs(half - 0.5) < 0.01: at += self.swing * 0.25       # the notes in between come a little late
        hard *= self.rng.uniform(0.88, 1.06)
        x = instrument(k, long * self.beat, hard, self.rng)
        start = int(max(0, at * self.beat + self.rng.normal(0, 0.0035)) * RATE)
        track = self.parts.setdefault(part, np.zeros(self.length))
        # What rings on after the end comes back at the start, so a song can repeat.
        where = (start + np.arange(len(x))) % self.length
        np.add.at(track, where, x)

    def mix(self, levels, duck=()):
        """levels: loudness, left to right from -1 to 1, and how much echo of the room each part gets."""
        dry, wet = np.zeros((self.length, 2)), np.zeros((self.length, 2))
        pump = np.ones(self.length)
        if 'kick' in self.parts:
            hits = abs(self.parts['kick'])
            pump = 1 - 0.30 * np.clip(low(hits, 7, 1) * 5, 0, 1)
        for name, (level, side, room) in levels.items():
            x = self.parts[name]
            x = x / np.sqrt((x[x != 0] ** 2).mean()) * level
            if name in duck: x = x * pump
            both = np.stack([x * np.sqrt(0.5 - side / 2), x * np.sqrt(0.5 + side / 2)], 1)
            dry += both
            wet += both * room
        n = int(RATE * 1.9)
        t = np.arange(n) / RATE
        hall = low(high(self.rng.standard_normal((n, 2)), 250), 4200) * (np.exp(-t * 3.4) * np.clip(t / 0.012, 0, 1))[:, None]
        hall /= np.sqrt((hall ** 2).sum(0))
        rung = fftconvolve(wet, hall, axes=0)
        dry += rung[:self.length]
        dry[:n - 1] += rung[self.length:]
        # Warm, with nothing sharp in it, because it sits under a game.
        x = low(high(np.concatenate([dry[-RATE:], dry]), 38), 11000, 1)[RATE:]
        x /= np.sqrt((x ** 2).mean()) / 0.115
        return np.tanh(x * 1.15) / 1.15


def chord(text):
    return text.split()


def golden_hour():
    """The menu song: sunny and easy, a nylon guitar and a marimba over a light beat."""
    s = Song(104, 40, 5, swing=0.12)
    chords = [chord('D3 A3 D4 Gb4 E5'), chord('B2 Gb3 A3 D4 Db5'), chord('G2 D3 B3 Gb4 A4'), chord('A2 E3 B3 Db4 E4')]
    roots = ['D2', 'B1', 'G1', 'A1']
    tune = [[(0, 'Gb5', 1), (1, 'A5', .5), (1.5, 'Gb5', 1), (2.5, 'E5', 1.5)], [(0, 'D5', 1), (1.5, 'E5', .5), (2, 'Gb5', 1.5), (3.5, 'E5', .5)],
            [(0, 'D5', 1.5), (1.5, 'B4', .5), (2, 'D5', 1), (3, 'E5', 1)], [(0, 'E5', 1.5), (1.5, 'Db5', .5), (2, 'A4', 2)],
            [(0, 'Gb5', 1), (1, 'A5', .5), (1.5, 'B5', 1), (2.5, 'A5', 1.5)], [(0, 'Gb5', 1), (1.5, 'E5', .5), (2, 'D5', 2)],
            [(0, 'B4', .5), (.5, 'D5', .5), (1, 'E5', 1), (2, 'Gb5', 1), (3, 'E5', 1)], [(0, 'D5', 1), (1, 'Db5', 1), (2, 'E5', 2)]]
    for bar in range(40):
        c, at, part = chords[bar % 4], bar * 4, bar // 8
        full = 4 <= bar < 36
        # Finger-picked, low string on the beat
        for i, n in enumerate((0, 2, 3, 4, 1, 3, 2, 3)):
            s.play('guitar', guitar, at + i / 2, c[n], 1.4, 0.78 if i % 4 == 0 else 0.55)
        for n in c[1:4]: s.play('pad', pad, at, key(n) + 12, 3.9, 0.5)
        if full:
            r = roots[bar % 4]
            for b, long in ((0, 1.3), (1.5, .45), (2, .9), (3.5, .4)): s.play('bass', bass, at + b, key(r) + (12 if b == 3.5 else 0), long, 0.8)
            for b in range(4): s.play('kick', kick, at + b, 36, 1, 0.8 if b % 2 == 0 else 0.6)
            for b in (1, 3): s.play('snap', snap, at + b, 60, 1, 0.7)
        if bar >= 2:
            for i in range(8): s.play('shaker', shaker, at + i / 2, 60, 1, 0.75 if i % 2 else 0.45)
        if part in (1, 3): 
            for b, n, long in tune[bar % 8]: s.play('tune', marimba, at + b, n, long, 0.8)
        if part in (2, 3):
            for b, n in ((.5, 2), (1, 3), (2.5, 3), (3, 4)): s.play('answer', marimba, at + b, key(c[n]) + (12 if n < 4 else 0), 1, 0.5)
        if part == 2:
            for b, n, long in tune[bar % 8][::2]: s.play('soft', keys, at + b, n, long + 1, 0.55)
        if full and part >= 1:
            for b, n in ((.75, 62), (1.75, 57), (2.5, 62), (3.25, 57), (3.5, 57)): s.play('conga', conga, at + b, n, 1, 0.6)
    return s.mix({'guitar': (.085, -.25, .20), 'pad': (.030, 0, .5), 'bass': (.105, 0, 0), 'kick': (.085, 0, .02), 'snap': (.026, .1, .3), 'shaker': (.013, .35, .1),
                  'tune': (.080, .18, .35), 'answer': (.040, .5, .4), 'soft': (.060, .1, .4), 'conga': (.034, -.45, .2)}, duck=('pad', 'bass', 'guitar'))


def low_tide():
    """For matches: slow and soft, an electric piano with a lot of space."""
    s = Song(88, 32, 11, swing=0.30)
    chords = [chord('F3 A3 C4 E4 G4'), chord('E3 G3 B3 D4 G4'), chord('D3 F3 A3 C4 E4'), chord('G3 B3 D4 F4 A4')]
    roots = ['F1', 'E1', 'D2', 'G1']
    tune = [[(.5, 'C5', .5), (1, 'E5', 1.5), (2.5, 'D5', 1.5)], [(.5, 'B4', .5), (1, 'D5', 2)], [(.5, 'A4', .5), (1, 'C5', 1), (2, 'E5', .5), (2.5, 'D5', 1.5)], [(0, 'D5', 1), (1.5, 'B4', .5), (2, 'G4', 2)],
            [(.5, 'C5', .5), (1, 'G5', 1), (2, 'E5', 2)], [(.5, 'D5', .5), (1, 'E5', .5), (1.5, 'D5', .5), (2, 'B4', 2)], [(0, 'C5', 1), (1, 'A4', 1), (2, 'C5', 1), (3, 'D5', 1)], [(0, 'B4', 3)]]
    for bar in range(32):
        c, at, part = chords[bar % 4], bar * 4, bar // 8
        for n in c: s.play('keys', keys, at, n, 2.3, 0.55)
        for n in c[1:]: s.play('keys', keys, at + 2.5, n, 1.2, 0.38)
        r = roots[bar % 4]
        for b, long in ((0, 1.6), (2.5, .5), (3, .9)): s.play('bass', bass, at + b, key(r) + (7 if b == 3 and bar % 2 else 0), long, 0.75)
        if bar >= 2:
            for b in (0, 2.5): s.play('kick', kick, at + b, 36, 1, 0.7)
            for b in (1, 3): s.play('snap', snap, at + b, 60, 1, 0.6)
            for i in range(8): s.play('shaker', shaker, at + i / 2, 60, 1, 0.7 if i % 2 else 0.4)
        if part in (1, 3):
            for b, n, long in tune[bar % 8]: s.play('tune', guitar, at + b, n, long + .5, 0.7)
        if part == 2:
            for i, n in enumerate((1, 2, 3, 4, 3, 2)): s.play('picks', guitar, at + .5 + i / 2, key(c[n]) + 12, 1, 0.45)
        for n in c[1:4]: s.play('pad', pad, at, n, 3.9, 0.4)
    return s.mix({'keys': (.085, -.1, .30), 'bass': (.100, 0, 0), 'kick': (.080, 0, .02), 'snap': (.020, .15, .35), 'shaker': (.010, -.35, .1),
                  'tune': (.066, .22, .45), 'picks': (.045, .35, .45), 'pad': (.030, 0, .5)}, duck=('pad', 'keys', 'bass'))


def island_time():
    """For matches: off-beat guitar, round bass and hand drums."""
    s = Song(96, 32, 17, swing=0.18)
    chords = [chord('G3 B3 D4 G4'), chord('E3 G3 B3 E4'), chord('C3 G3 C4 E4'), chord('D3 A3 D4 Gb4')]
    walk = [[(0, 'G1', 1), (1.5, 'B1', .5), (2, 'D2', 1), (3, 'B1', .8)], [(0, 'E1', 1), (1.5, 'G1', .5), (2, 'B1', 1), (3, 'G1', .8)],
            [(0, 'C2', 1), (1.5, 'E2', .5), (2, 'G1', 1), (3, 'E2', .8)], [(0, 'D2', 1), (1.5, 'Gb1', .5), (2, 'A1', 1), (3, 'D2', .8)]]
    tune = [[(0, 'D5', .5), (.5, 'E5', .5), (1, 'G5', 1.5), (3, 'E5', 1)], [(0, 'D5', 1), (1, 'B4', 1), (2.5, 'D5', 1.5)], [(0, 'E5', .5), (.5, 'G5', .5), (1, 'E5', 1), (2, 'D5', 1), (3, 'C5', 1)], [(0, 'D5', 2.5)],
            [(0, 'B4', .5), (.5, 'D5', .5), (1, 'G5', 1), (2, 'A5', 1), (3, 'G5', 1)], [(0, 'E5', 1), (1, 'D5', .5), (1.5, 'B4', 2)], [(0, 'C5', 1), (1, 'E5', 1), (2, 'D5', .5), (2.5, 'C5', 1)], [(0, 'A4', 1), (1, 'B4', .5), (1.5, 'A4', 2)]]
    for bar in range(32):
        c, at, part = chords[bar % 4], bar * 4, bar // 8
        for b in range(4):
            for n in c[1:]: s.play('skank', guitar, at + b + .5, key(n) + 12, .18, 0.6 if b % 2 else 0.5)
        for n in c[1:]: s.play('organ', pad, at, n, 3.8, 0.4)
        for b, n, long in walk[bar % 4]: s.play('bass', bass, at + b, n, long, 0.8)
        if bar >= 2:
            s.play('kick', kick, at + 0, 36, 1, 0.5)
            s.play('kick', kick, at + 2, 36, 1, 0.8)
            s.play('snap', snap, at + 2, 60, 1, 0.6)
            for i in range(8): s.play('shaker', shaker, at + i / 2, 60, 1, 0.7 if i % 2 else 0.4)
        for b, n in ((0, 57), (.75, 62), (1.5, 62), (2.25, 57), (3, 62), (3.5, 64)): s.play('conga', conga, at + b, n, 1, 0.6)
        if part in (1, 3):
            for b, n, long in tune[bar % 8]: s.play('tune', marimba, at + b, n, long, 0.8)
        if part in (2, 3) and bar % 2:
            for b, n in ((2.5, 2), (3, 3), (3.5, 2)): s.play('answer', keys, at + b, key(c[n]) + 12, .8, 0.5)
    return s.mix({'skank': (.050, -.35, .25), 'organ': (.032, .1, .4), 'bass': (.110, 0, 0), 'kick': (.070, 0, .02), 'snap': (.018, .1, .3), 'shaker': (.011, .4, .1),
                  'conga': (.036, .3, .2), 'tune': (.075, -.1, .4), 'answer': (.045, .4, .4)}, duck=('organ',))


SONGS = {'golden_hour': golden_hour, 'low_tide': low_tide, 'island_time': island_time}


def main(folder, names):
    for name, make in SONGS.items():
        if names and name not in names: continue
        x = make()
        data = (np.clip(x, -1, 1) * 32767).astype('<i2').tobytes()
        subprocess.run(['ffmpeg', '-y', '-v', 'error', '-f', 's16le', '-ar', str(RATE), '-ac', '2', '-i', '-', '-c:a', 'libvorbis', '-q:a', '5', f'{folder}/{name}.ogg'], input=data, check=True)
        print(name, f'{len(x) / RATE:.0f} seconds, loudest {abs(x).max():.2f}')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2:])
