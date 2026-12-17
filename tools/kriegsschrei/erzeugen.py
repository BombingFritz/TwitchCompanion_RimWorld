#!/usr/bin/env python3
# SPDX-License-Identifier: AGPL-3.0-or-later
"""
Erzeugt die Grundschreie für den Kriegsschrei ($Grrr, Issue #68) per Formant-Synthese,
ohne fremde Tondateien. Im Spiel werden sie je nach Pawn in Tonhöhe und Lautstärke verändert.

Fassung 2 (Nutzer, 17.12.2026: „nachbessern“), gegen den künstlichen Klang:
- Stimmquelle aus Stimmlippen-Pulsen (Rosenberg-Puls, doppelt abgetastet) statt Sinus-Obertönen
- Jitter und Shimmer: kleine zufällige Schwankungen von Tonhöhe und Lautstärke
- Vokale, die sich während des Schreis bewegen (Formanten wandern), gerolltes „r“ am Ende
- Rauheit: Unterstimme (jeder zweite Puls schwächer), Heiserkeit, leichte Sättigung
- etwas Raumhall

    python3 erzeugen.py ZIELORDNER [--hoerprobe ORDNER]

Braucht numpy und scipy. Feste Zufallszahl, damit jeder Lauf dieselben Dateien ergibt.
"""
import argparse
import os
import wave

import numpy as np
from scipy.signal import butter, lfilter, lfilter_zi, resample_poly, sosfilt, fftconvolve

RATE = 44100
OVER = 2  # Quelle doppelt abtasten gegen Spiegelfrequenzen
rng = np.random.default_rng(68)


def glatt(n, grenze_hz, rate=RATE):
    """Langsames Zufallsrauschen (Tiefpass), Mittel 0, Spitze etwa 1."""
    sos = butter(2, grenze_hz, 'lowpass', fs=rate, output='sos')
    x = sosfilt(sos, rng.standard_normal(n + rate // 10))[rate // 10:]
    return x / (np.max(np.abs(x)) + 1e-9)


def kurve(punkte, n):
    """Verlauf aus (Anteil 0..1, Wert)-Punkten."""
    x = np.linspace(0, 1, n)
    return np.interp(x, [p[0] for p in punkte], [p[1] for p in punkte])


def stimmquelle(f0, jitter=0.012, shimmer=0.08, unterstimme=0.0, heiser=0.06, offen=0.45, schliessen=0.14):
    """Stimmlippen-Pulse (Ableitung des Rosenberg-Pulses) mit Jitter, Shimmer und Unterstimme."""
    n = len(f0)
    m = n * OVER
    f = np.interp(np.arange(m) / OVER, np.arange(n), f0)
    f = f * (1 + jitter * glatt(m, 30, RATE * OVER))
    zyklen = np.cumsum(f) / (RATE * OVER)
    ph = zyklen % 1.0
    g = np.where(ph < offen, 0.5 * (1 - np.cos(np.pi * ph / offen)),
                 np.where(ph < offen + schliessen, np.cos(np.pi * (ph - offen) / (2 * schliessen)), 0.0))
    quelle = np.diff(g, prepend=0.0)
    if unterstimme:  # jeder zweite Puls schwächer: Periodenverdopplung, klingt rau und tiefer
        quelle *= 1 - unterstimme * (np.floor(zyklen) % 2)
    quelle *= 1 + shimmer * glatt(m, 40, RATE * OVER)
    quelle = resample_poly(quelle, 1, OVER)[:n]
    quelle /= np.max(np.abs(quelle)) + 1e-9
    # Heiserkeit: Rauschen im Takt der Pulse (Luft, die durchpfeift)
    puls = np.clip(resample_poly(g, 1, OVER)[:n], 0, None)
    return quelle + heiser * rng.standard_normal(n) * (0.3 + puls)


def formanten(signal, verlauf, block=256):
    """Resonanzfilter mit wanderndem Vokal. verlauf: Liste von (f, b, g), je Formant ein Array über die Zeit."""
    n = len(signal)
    aus = np.zeros(n)
    for fa, ba, ga in verlauf:
        zi = None
        for s in range(0, n, block):
            e = min(n, s + block)
            f, b, g = fa[s], ba[s], ga[s]
            r = np.exp(-np.pi * b / RATE)
            a = [1, -2 * r * np.cos(2 * np.pi * f / RATE), r * r]
            bb = [(1 - r) * g]
            if zi is None:
                zi = lfilter_zi(bb, a) * 0
            y, zi = lfilter(bb, a, signal[s:e], zi=zi)
            aus[s:e] += y
    return aus


def vokal(n, punkte):
    """punkte: [(Anteil, [F1, F2, F3])] → Formant-Verläufe mit festen Breiten und Gewichten."""
    breiten = [100, 120, 200]
    gewichte = [1.0, 0.75, 0.3]
    out = []
    for i in range(3):
        f = kurve([(p[0], p[1][i]) for p in punkte], n)
        out.append((f, np.full(n, breiten[i]), np.full(n, gewichte[i])))
    return out


def saettigen(x, staerke):
    return np.tanh(staerke * x) / np.tanh(staerke)


def raum(x, laenge=0.28, abklingen=0.07, anteil=0.14):
    t = np.arange(int(laenge * RATE)) / RATE
    ir = rng.standard_normal(len(t)) * np.exp(-t / abklingen)
    ir = sosfilt(butter(2, 3500, 'lowpass', fs=RATE, output='sos'), ir)
    ir /= np.sqrt(np.sum(ir ** 2))
    nass = fftconvolve(x, ir)[: len(x)]
    return (1 - anteil) * x + anteil * nass


def huelle(n, punkte):
    return kurve(punkte, n) ** 1.3


def fertig(x, spitze=0.89):
    """Brummen weg, Platz für den Nachhall anhängen, Hall dazu, Pegel angleichen."""
    x = sosfilt(butter(2, 75, 'highpass', fs=RATE, output='sos'), x)
    x = np.concatenate([x / (np.max(np.abs(x)) + 1e-9), np.zeros(int(0.25 * RATE))])
    x = raum(x)
    return x / np.max(np.abs(x)) * spitze


def grrr():
    """Tiefes, rollendes Knurren: „Grrrr“, dunkel, mit Unterstimme."""
    n = int(1.0 * RATE)
    f0 = kurve([(0, 85), (0.15, 105), (0.6, 100), (1, 80)], n)
    q = stimmquelle(f0, jitter=0.03, shimmer=0.25, unterstimme=0.55, heiser=0.12, offen=0.5, schliessen=0.2)
    rollen = 1 - 0.55 * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 26 * np.arange(n) / RATE + 0.3 * glatt(n, 8))))
    q *= kurve([(0, 0.3), (0.12, 1), (1, 1)], n) * rollen + kurve([(0, 0.7), (0.12, 0), (1, 0)], n)
    v = formanten(q, vokal(n, [(0, [350, 900, 2300]), (0.15, [420, 850, 2300]), (1, [380, 800, 2200])]))
    v = saettigen(v / np.max(np.abs(v)), 2.5)
    return fertig(v * huelle(n, [(0, 0), (0.08, 1), (0.75, 0.9), (1, 0)]))


def aaargh():
    """Schlachtruf „Aaaarrgh!“: setzt hart ein, steigt, kippt, endet gerollt und heiser."""
    n = int(1.3 * RATE)
    f0 = kurve([(0, 170), (0.12, 235), (0.5, 255), (0.72, 230), (0.85, 175), (1, 140)], n)
    q = stimmquelle(f0, jitter=0.015, shimmer=0.12, unterstimme=0.0, heiser=0.1, offen=0.38, schliessen=0.1)
    # Unterstimme und Rollen erst am Ende („rrgh“)
    ende = kurve([(0, 0), (0.7, 0), (0.8, 1), (1, 1)], n)
    rollen = 1 - 0.5 * ende * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 30 * np.arange(n) / RATE)))
    q *= rollen
    v = formanten(q, vokal(n, [(0, [700, 1150, 2500]), (0.2, [850, 1300, 2600]), (0.7, [820, 1250, 2550]),
                               (0.85, [600, 1150, 2400]), (1, [500, 1100, 2300])]))
    v = saettigen(v / np.max(np.abs(v)), 2.0)
    return fertig(v * huelle(n, [(0, 0), (0.03, 1), (0.6, 1), (0.85, 0.75), (1, 0)]))


def hah():
    """Kurzer, harter Ausruf „Hah!“ mit gehauchtem Anlaut."""
    n = int(0.42 * RATE)
    f0 = kurve([(0, 210), (0.15, 255), (1, 165)], n)
    q = stimmquelle(f0, jitter=0.012, shimmer=0.1, heiser=0.08, offen=0.4, schliessen=0.1)
    h_laut = kurve([(0, 1), (0.12, 1), (0.2, 0), (1, 0)], n)  # „H“: Hauch vor dem Vokal
    q = q * (1 - h_laut) + 0.6 * h_laut * rng.standard_normal(n)
    v = formanten(q, vokal(n, [(0, [750, 1250, 2600]), (0.3, [850, 1300, 2650]), (1, [700, 1200, 2500])]))
    v = saettigen(v / np.max(np.abs(v)), 1.8)
    return fertig(v * huelle(n, [(0, 0), (0.02, 0.6), (0.18, 1), (0.45, 0.85), (1, 0)]))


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
    stille = np.zeros(int(0.35 * RATE))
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
