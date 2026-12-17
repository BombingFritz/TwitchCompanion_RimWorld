#!/usr/bin/env python3
# SPDX-License-Identifier: AGPL-3.0-or-later
"""
Erzeugt die Grundschreie für den Kriegsschrei ($Grrr, Issue #68) per Formant-Synthese,
ohne fremde Tondateien: Stimmquelle (Obertöne eines Grundtons, etwas Rauschen und
Rauheit) durch Resonanzfilter für einen Vokal. Im Spiel werden sie je nach Pawn in
Tonhöhe und Lautstärke verändert.

    python3 erzeugen.py ZIELORDNER [--hoerprobe ORDNER]

Braucht numpy und scipy. Feste Zufallszahl, damit jeder Lauf dieselben Dateien ergibt.
"""
import argparse
import os
import wave

import numpy as np
from scipy.signal import butter, lfilter, sosfilt

RATE = 44100
rng = np.random.default_rng(68)


def stimmquelle(f0, rauheit=0.0, hauch=0.05):
    """Glottis-artige Quelle mit zeitlich veränderlichem Grundton f0 (Array in Hz)."""
    phase = 2 * np.pi * np.cumsum(f0) / RATE
    quelle = np.zeros_like(f0)
    for k in range(1, 40):  # Obertöne bis etwa 8 kHz, fallend wie eine Stimme
        maske = (k * f0) < 8000
        quelle += maske * np.sin(k * phase) / k ** 1.1
    if rauheit:  # Knurren: schnelle Lautstärkeschwankung (Stimmlippen flattern)
        flattern = 1 + rauheit * np.sin(2 * np.pi * 28 * np.arange(len(f0)) / RATE + rng.uniform(0, 6))
        quelle *= flattern + rauheit * 0.5 * rng.standard_normal(len(f0)).cumsum() * 0.002
    rauschen = rng.standard_normal(len(f0))
    return quelle / np.max(np.abs(quelle)) + hauch * rauschen


def formanten(signal, formanten_hz, breiten_hz, gewichte):
    """Parallele Resonanzfilter: der Vokal."""
    aus = np.zeros_like(signal)
    for f, b, g in zip(formanten_hz, breiten_hz, gewichte):
        r = np.exp(-np.pi * b / RATE)
        theta = 2 * np.pi * f / RATE
        a = [1, -2 * r * np.cos(theta), r * r]
        aus += g * lfilter([1 - r], a, signal)
    return aus


def huelle(n, anstieg, abfall):
    t = np.arange(n) / RATE
    dauer = n / RATE
    h = np.minimum(1, t / anstieg) * np.minimum(1, (dauer - t) / abfall)
    return np.clip(h, 0, 1) ** 1.5


def verlauf(punkte, n):
    """Grundton-Verlauf aus (Anteil, Hz)-Punkten, mit leichtem Vibrato."""
    x = np.linspace(0, 1, n)
    f0 = np.interp(x, [p[0] for p in punkte], [p[1] for p in punkte])
    vibrato = 1 + 0.015 * np.sin(2 * np.pi * 5.5 * np.arange(n) / RATE)
    return f0 * vibrato


def normieren(x, spitze=0.89):
    sos = butter(2, 70, 'highpass', fs=RATE, output='sos')  # kein Brummen
    x = sosfilt(sos, x)
    return x / np.max(np.abs(x)) * spitze


def grrr():
    """Tiefes, rollendes Knurren mit dunklem „o“."""
    n = int(0.95 * RATE)
    f0 = verlauf([(0, 95), (0.3, 110), (1, 88)], n)
    q = stimmquelle(f0, rauheit=0.8, hauch=0.12)
    v = formanten(q, [450, 800, 2400], [90, 110, 200], [1.0, 0.6, 0.15])
    return normieren(v * huelle(n, 0.06, 0.25))


def aaargh():
    """Langer Schlachtruf „Aaargh!“: steigt an, kippt, fällt ab."""
    n = int(1.25 * RATE)
    f0 = verlauf([(0, 160), (0.25, 230), (0.6, 245), (0.8, 210), (1, 150)], n)
    q = stimmquelle(f0, rauheit=0.35, hauch=0.08)
    v = formanten(q, [780, 1250, 2600], [110, 130, 220], [1.0, 0.8, 0.3])
    return normieren(v * huelle(n, 0.04, 0.35))


def hah():
    """Kurzer, harter Ausruf „Hah!“."""
    n = int(0.38 * RATE)
    f0 = verlauf([(0, 230), (0.2, 250), (1, 170)], n)
    q = stimmquelle(f0, rauheit=0.15, hauch=0.25)
    v = formanten(q, [820, 1300, 2700], [120, 140, 240], [1.0, 0.75, 0.3])
    h = huelle(n, 0.008, 0.18)
    h[: int(0.03 * RATE)] *= np.linspace(2.5, 1, int(0.03 * RATE))  # harter Einsatz („H“)
    return normieren(v * h)


GRUNDSCHREIE = {"Grrr": grrr, "Aaargh": aaargh, "Hah": hah}

# Hörprobe: so könnte die Mod im Spiel verändern (Tonhöhe ändert das Tempo mit, wie in Unity).
VARIANTEN = [
    ("Mann", 0.92, 1.0), ("Frau", 1.28, 1.0), ("Kind", 1.65, 0.9), ("Alt", 0.85, 0.75),
    ("Dick", 0.78, 1.0), ("Duenn", 1.12, 0.95), ("Weichei", 1.05, 0.45),
]


def tonhoehe(x, faktor):
    """Schneller/höher abspielen wie AudioSource.pitch: einfach neu abtasten."""
    pos = np.arange(0, len(x) - 1, faktor)
    return np.interp(pos, np.arange(len(x)), x)


def schreiben(pfad, x):
    daten = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(pfad, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(daten.tobytes())


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("ziel")
    ap.add_argument("--hoerprobe")
    a = ap.parse_args()
    os.makedirs(a.ziel, exist_ok=True)
    stille = np.zeros(int(0.45 * RATE))
    for name, fn in GRUNDSCHREIE.items():
        x = fn()
        schreiben(os.path.join(a.ziel, name + ".wav"), x)
        if a.hoerprobe:
            os.makedirs(a.hoerprobe, exist_ok=True)
            folge = []
            for _, faktor, laut in VARIANTEN:
                folge += [tonhoehe(x, faktor) * laut, stille]
            schreiben(os.path.join(a.hoerprobe, "Hoerprobe-" + name + ".wav"), np.concatenate(folge))
    print("geschrieben:", ", ".join(GRUNDSCHREIE), "->", a.ziel)


if __name__ == "__main__":
    main()
