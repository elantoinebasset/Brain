"""
Génère les sons du Cerveau VR (synthèse procédurale, uniquement la bibliothèque standard Python).
Usage :  python Tools/generate_sounds.py
Sortie : Assets/Brain/Resources/Sons/<Nom>.wav  (mono, 16 bits, 44,1 kHz)
Le nom de chaque fichier correspond à une valeur de l'enum BrainSfx (variantes : Nom_1, Nom_2...).
"""
import math
import os
import random
import struct
import wave

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Brain", "Resources", "Sons")
TAU = 2 * math.pi


def n(d):
    return int(SR * d)


def const(v):
    return v if callable(v) else (lambda u, V=v: V)


def osc(freq, d, shape="sine", phase=0.0):
    """freq : Hz ou fonction u (0..1) -> Hz."""
    N = n(d)
    f = const(freq)
    out = [0.0] * N
    ph = phase
    for i in range(N):
        ph += TAU * f(i / N) / SR
        if shape == "sine":
            v = math.sin(ph)
        elif shape == "tri":
            v = 2 / math.pi * math.asin(math.sin(ph))
        elif shape == "square":
            v = math.tanh(3 * math.sin(ph))
        else:  # saw
            x = (ph / TAU) % 1.0
            v = 2 * x - 1
        out[i] = v
    return out


def noise(d, seed=0):
    rng = random.Random(seed)
    return [rng.uniform(-1, 1) for _ in range(n(d))]


def shape(sig, fn):
    """Multiplie par fn(t en secondes)."""
    return [s * fn(i / SR) for i, s in enumerate(sig)]


def perc(a, tau):
    """Attaque linéaire a (s) puis décroissance exponentielle (constante tau)."""
    return lambda t: (t / a if t < a else math.exp(-(t - a) / tau))


def swell(d, a_frac=0.5, power=1.5):
    """Monte puis redescend sur la durée d."""
    def f(t):
        u = min(1.0, t / d)
        if u < a_frac:
            return (u / a_frac) ** power
        return ((1 - u) / (1 - a_frac)) ** power
    return f


def lowpass(sig, fc, passes=1):
    f = const(fc)
    N = len(sig)
    for _ in range(passes):
        y = 0.0
        out = [0.0] * N
        for i, s in enumerate(sig):
            alpha = 1 - math.exp(-TAU * f(i / N) / SR)
            y += alpha * (s - y)
            out[i] = y
        sig = out
    return sig


def highpass(sig, fc):
    lp = lowpass(sig, fc)
    return [a - b for a, b in zip(sig, lp)]


def bandpass(sig, lo, hi, passes=2):
    return highpass(lowpass(sig, hi, passes), lo)


def gain(sig, g):
    return [s * g for s in sig]


def mix(*parts):
    """parts : (signal, gain, délai_s)."""
    N = max(len(s) + n(dl) for s, _, dl in parts)
    out = [0.0] * N
    for s, g, dl in parts:
        o = n(dl)
        for i, v in enumerate(s):
            out[o + i] += v * g
    return out


def pad(sig, d):
    return sig + [0.0] * n(d)


def reverb(sig, wet=0.3, size=1.0, tail=1.0):
    """Petite réverbération de Schroeder (4 combs + 2 allpass)."""
    sig = pad(sig, tail)
    combs = [int(x * size) for x in (1557, 1617, 1491, 1422)]
    fb = 0.78
    N = len(sig)
    acc = [0.0] * N
    for dl in combs:
        buf = [0.0] * dl
        idx = 0
        lp = 0.0
        for i in range(N):
            y = buf[idx]
            lp = y * 0.6 + lp * 0.4
            buf[idx] = sig[i] + lp * fb
            idx = (idx + 1) % dl
            acc[i] += y
    for dl in (225, 556):
        buf = [0.0] * dl
        idx = 0
        g = 0.5
        out = [0.0] * N
        for i in range(N):
            b = buf[idx]
            y = -acc[i] * g + b
            buf[idx] = acc[i] + b * g
            idx = (idx + 1) % dl
            out[i] = y
        acc = out
    return [d + w * wet * 0.25 for d, w in zip(sig, acc)]


def bell(freq, d, tau=0.4):
    """Cloche douce : fondamentale + partiels inharmoniques."""
    parts = [(1.0, 1.0, tau), (2.76, 0.35, tau * 0.45), (5.4, 0.15, tau * 0.25), (2.0, 0.25, tau * 0.7)]
    out = [0.0] * n(d)
    for ratio, amp, tt in parts:
        s = shape(osc(freq * ratio, d), perc(0.002, tt))
        for i, v in enumerate(s):
            out[i] += v * amp
    return out


def trim_tail(sig, thresh=0.0005):
    end = len(sig)
    while end > 1 and abs(sig[end - 1]) < thresh:
        end -= 1
    return sig[: min(len(sig), end + n(0.01))]


def finish(sig, peak=0.85, fade=0.004):
    sig = trim_tail(sig)
    m = max(1e-9, max(abs(s) for s in sig))
    sig = [s / m * peak for s in sig]
    k = n(fade)
    for i in range(min(k, len(sig))):
        sig[i] *= i / k
        sig[-1 - i] *= i / k
    return sig


def write(name, sig, peak=0.85, raw=False):
    if not raw:
        sig = finish(sig, peak)
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, s)) * 32767)) for s in sig))
    print("  " + name + ".wav  (%.2f s)" % (len(sig) / SR))


def glide(a, b, curve=1.0):
    return lambda u: a + (b - a) * (u ** curve)


def expglide(a, b):
    return lambda u: a * (b / a) ** u


# =============================================================================
def make_all():
    os.makedirs(OUT, exist_ok=True)

    # --- Interface ---------------------------------------------------------
    click = mix((shape(osc(expglide(1900, 1100), 0.06), perc(0.001, 0.012)), 1.0, 0),
                (shape(highpass(noise(0.06, 1), 3000), perc(0.0005, 0.003)), 0.35, 0))
    write("UiClick", click, 0.6)

    write("PanelGrab", shape(osc(expglide(620, 480), 0.09), perc(0.001, 0.018)), 0.5)
    write("PanelRelease", mix((shape(osc(expglide(420, 300), 0.12), perc(0.001, 0.025)), 1.0, 0),
                              (shape(lowpass(noise(0.1, 2), 400), perc(0.001, 0.02)), 0.5, 0)), 0.5)

    for name, f0, f1, seed in (("WristOpen", 500, 2600, 3), ("WristClose", 2600, 500, 4)):
        sweep = shape(bandpass(noise(0.32, seed), 300, expglide(f0, f1), 2), swell(0.32, 0.5, 1.2))
        blip = shape(osc(880 if name == "WristOpen" else 620, 0.2), perc(0.002, 0.05))
        write(name, mix((sweep, 1.0, 0), (blip, 0.25, 0.12 if name == "WristOpen" else 0.0)), 0.45)

    chime = mix((bell(784, 1.0, 0.35), 0.6, 0), (bell(1046.5, 1.2, 0.45), 0.5, 0.11))
    write("TextPanel", reverb(chime, 0.35, 1.0, 0.8), 0.35)

    # --- Consommation ------------------------------------------------------
    inhale = shape(bandpass(noise(0.9, 5), 250, expglide(500, 2600), 2), swell(0.9, 0.8, 1.6))
    bloop = shape(osc(expglide(220, 90), 0.35), perc(0.004, 0.09))
    sparkle = mix(*[(shape(osc(f, 0.4), perc(0.002, 0.08)), 0.12, 0.75 + k * 0.05)
                    for k, f in enumerate((1568, 2093, 2637))])
    write("Consume", reverb(mix((inhale, 1.0, 0), (bloop, 0.9, 0.78), (sparkle, 1.0, 0)), 0.25, 1.0, 0.6), 0.8)

    # --- Molécules de THC --------------------------------------------------
    for k in range(2):
        whoosh = shape(bandpass(noise(0.5, 10 + k), 800, expglide(1500, 4500), 2), swell(0.5, 0.3, 1.3))
        rise = shape(osc(expglide(450 + 60 * k, 1150 + 80 * k), 0.5, "tri"), swell(0.5, 0.4, 1.5))
        write("MoleculeLaunch_%d" % (k + 1), reverb(mix((whoosh, 1.0, 0), (rise, 0.18, 0)), 0.3, 0.8, 0.4), 0.55)

    for k in range(2):
        f0 = 760 + 90 * k
        body = shape(osc(expglide(f0, f0 * 0.3), 0.35), perc(0.002, 0.08))
        harm = shape(osc(expglide(f0 * 2, f0 * 0.6), 0.25), perc(0.001, 0.04))
        tick = shape(highpass(noise(0.03, 20 + k), 2000), perc(0.0005, 0.004))
        write("MoleculeBind_%d" % (k + 1), reverb(mix((body, 1.0, 0), (harm, 0.3, 0), (tick, 0.4, 0)), 0.3, 0.9, 0.5), 0.7)

    flood_rush = shape(lowpass(noise(3.5, 30), expglide(300, 5000), 2), swell(3.5, 0.55, 1.4))
    rumble = shape(osc(expglide(55, 38), 3.5), swell(3.5, 0.4, 1.0))
    rng = random.Random(31)
    blips = [(shape(osc(rng.uniform(900, 2600), 0.15), perc(0.001, 0.03)), 0.08, rng.uniform(0.3, 3.0))
             for _ in range(40)]
    write("Flood", reverb(mix((flood_rush, 1.0, 0), (rumble, 0.6, 0), *blips), 0.35, 1.2, 1.0), 0.85)

    # --- Alertes -----------------------------------------------------------
    beeps = []
    for k, f in enumerate((1046.5, 784, 1046.5)):
        tone = shape(osc(f, 0.15, "square"), lambda t: min(1, t / 0.005) * (1 if t < 0.12 else max(0, 1 - (t - 0.12) / 0.03)))
        beeps.append((lowpass(tone, 4000), 1.0, k * 0.2))
    write("Alert", reverb(mix(*beeps), 0.3, 1.0, 0.6), 0.6)

    d = 1.8
    siren_f = lambda u: 520 + 260 * (0.5 - 0.5 * math.cos(u * TAU * 2)) + 6 * math.sin(u * d * TAU * 7)
    siren = shape(lowpass(osc(siren_f, d, "saw"), 2200, 2), lambda t: min(1, t / 0.03) * (1 if t < d - 0.25 else max(0, (d - t) / 0.25)))
    siren = [math.tanh(2.2 * s) for s in siren]
    boom = shape(osc(expglide(90, 35), 1.0), perc(0.003, 0.25))
    write("AlertStrong", reverb(mix((siren, 0.8, 0), (boom, 1.0, 0)), 0.3, 1.1, 0.8), 0.75)

    # --- Activité neuronale ------------------------------------------------
    for k, f in enumerate((1400, 1760, 2240)):
        tone = mix((shape(osc(f, 0.3), perc(0.001, 0.04)), 1.0, 0),
                   (shape(osc(f * 1.5, 0.3), perc(0.001, 0.025)), 0.3, 0))
        write("NeuronFire_%d" % (k + 1), reverb(tone, 0.4, 0.7, 0.4), 0.4)

    for k in range(2):
        rng = random.Random(40 + k)
        cr = [(rng.uniform(-1, 1) if rng.random() < 0.06 else 0.0) for _ in range(n(0.16))]
        cr = shape(bandpass(cr, 1200, 6000, 1), perc(0.001, 0.05))
        write("SignalCut_%d" % (k + 1), cr, 0.35)

    wave_sig = shape(bandpass(noise(2.8, 50), 300, lambda u: 400 + 2800 * math.sin(u * math.pi), 2), swell(2.8, 0.45, 1.3))
    shimmer = shape(mix(*[(osc(f, 2.8), 0.2, 0) for f in (880, 1108.7, 1318.5)]),
                    lambda t: (math.sin(min(1, t / 2.8) * math.pi) ** 2) * (0.6 + 0.4 * math.sin(t * TAU * 9)))
    write("Wave", reverb(mix((wave_sig, 1.0, 0), (shimmer, 0.35, 0)), 0.4, 1.2, 1.0), 0.6)

    lub = shape(osc(expglide(62, 38), 0.3), perc(0.004, 0.07))
    dub = shape(osc(expglide(72, 44), 0.3), perc(0.004, 0.06))
    thud = shape(lowpass(noise(0.08, 60), 180), perc(0.002, 0.02))
    write("Heartbeat", mix((lub, 1.0, 0), (thud, 0.5, 0), (dub, 0.7, 0.24), (thud, 0.35, 0.24)), 0.9)

    # --- Neurones créés / attrapés ----------------------------------------
    arp = mix(*[(bell(f, 0.9, 0.3), 0.5, k * 0.06) for k, f in enumerate((1046.5, 1318.5, 1568, 2093))])
    write("OrbSpawn", reverb(arp, 0.4, 1.0, 0.8), 0.55)

    write("OrbGrab", mix((shape(osc(expglide(620, 700), 0.25), perc(0.002, 0.05)), 1.0, 0),
                         (shape(osc(expglide(930, 1050), 0.25), perc(0.002, 0.04)), 0.4, 0)), 0.5)

    rise = shape(osc(expglide(180, 820), 1.3, "tri"), lambda t: (min(1, t / 1.3) ** 1.6))
    rise = lowpass(rise, expglide(600, 4000))
    chord = mix((bell(523.25, 1.6, 0.6), 0.6, 0), (bell(784, 1.6, 0.5), 0.45, 0.02), (bell(1318.5, 1.6, 0.4), 0.35, 0.04))
    write("OrbToNeuron", reverb(mix((rise, 0.45, 0), (chord, 1.0, 1.25)), 0.4, 1.1, 1.0), 0.65)

    bwoop = shape(osc(expglide(900, 260), 0.45), perc(0.003, 0.1))
    bub = shape(osc(lambda u: 500 + 200 * math.sin(u * TAU * 6), 0.45, "tri"), perc(0.002, 0.08))
    write("NeuronToOrb", reverb(mix((bwoop, 1.0, 0), (bub, 0.25, 0)), 0.3, 0.9, 0.5), 0.6)

    grow = osc(expglide(260, 620), 2.6, "tri")
    grow = shape(lowpass(grow, 1400), lambda t: (math.sin(min(1, t / 2.6) * math.pi) ** 1.5) * (0.75 + 0.25 * math.sin(t * TAU * 13)))
    write("ConnectionGrow", reverb(grow, 0.3, 1.0, 0.6), 0.3)

    write("ConnectionDone", reverb(mix((bell(1318.5, 1.2, 0.35), 1.0, 0), (bell(1975.5, 1.0, 0.25), 0.4, 0.05)), 0.45, 1.0, 0.8), 0.45)

    # --- Hallucinations ----------------------------------------------------
    cluster = (440, 622.3, 880, 1244.5)
    app = mix(*[(osc(f + (k - 1.5) * 2.5, 1.8), 0.25, 0) for k, f in enumerate(cluster)])
    app = lowpass(app, expglide(300, 5000))
    app = shape(app, lambda t: (min(1, t / 1.6) ** 2.2) * (0.7 + 0.3 * math.sin(t * TAU * 6)) * (1 if t < 1.6 else max(0, (1.8 - t) / 0.2)))
    write("HallucinationAppear", reverb(app, 0.6, 1.3, 1.5), 0.45)

    van = mix(*[(osc(expglide(f, f * 0.55), 1.3), 0.25, 0) for f in cluster])
    van = shape(lowpass(van, expglide(4000, 300)), lambda t: math.exp(-t / 0.45) * (0.7 + 0.3 * math.sin(t * TAU * 8)))
    write("HallucinationVanish", reverb(van, 0.6, 1.3, 1.5), 0.4)

    # --- Transitions -------------------------------------------------------
    dip = mix((shape(lowpass(noise(2.0, 70), lambda u: 250 + 700 * math.sin(u * math.pi), 2), swell(2.0, 0.4, 1.4)), 1.0, 0),
              (shape(osc(48, 2.0), swell(2.0, 0.4, 1.2)), 0.5, 0))
    write("FadeDip", dip, 0.6)

    d = 9.0
    pd = lambda u: 1.0 - 0.6 * (u ** 0.8)
    drone = mix(*[(osc(lambda u, F=F: F * pd(u), d, "saw"), 0.3, 0) for F in (110, 164.8, 220.5)])
    drone = lowpass(drone, expglide(2200, 90), 2)
    drone = shape(drone, lambda t: min(1, t / 0.3) * (1 - min(1, t / d)) ** 1.3)
    boom = shape(osc(expglide(70, 28), 2.5), perc(0.005, 0.6))
    write("Darkness", reverb(mix((drone, 1.0, 0), (boom, 0.9, 0)), 0.45, 1.3, 2.0), 0.8)

    up = shape(bandpass(noise(1.2, 80), 300, expglide(400, 5000), 2), swell(1.2, 0.7, 1.4))
    ch = mix((bell(523.25, 1.4, 0.5), 0.5, 0.75), (bell(659.25, 1.4, 0.5), 0.4, 0.8), (bell(784, 1.4, 0.5), 0.4, 0.85))
    write("Reset", reverb(mix((up, 1.0, 0), (ch, 1.0, 0)), 0.4, 1.1, 1.0), 0.7)

    # --- Ambiance (boucle parfaite de 12 s) ---------------------------------
    L = 12.0
    N = n(L)
    rng = random.Random(90)
    layers = [(660 / L, 0.5), (990 / L, 0.3), (1321 / L, 0.22), (1979 / L, 0.1)]  # fréquences entières sur la boucle
    amb = [0.0] * N
    for f, a in layers:
        ph0 = rng.uniform(0, TAU)
        lfo = rng.randint(1, 3)
        for i in range(N):
            t = i / SR
            amb[i] += a * math.sin(TAU * f * t + ph0) * (0.75 + 0.25 * math.sin(TAU * lfo / L * t + ph0))
    # Souffle filtré, rendu bouclable par fondu enchaîné
    xf = n(1.5)
    nz = lowpass(noise(L + 1.5, 91), 260, 2)
    for i in range(xf):
        k = i / xf
        nz[i] = nz[i] * k + nz[N + i] * (1 - k)
    nz = nz[:N]
    m = max(abs(s) for s in nz)
    breath = [s / m * 0.35 * (0.7 + 0.3 * math.sin(TAU * 2 / L * i / SR)) for i, s in enumerate(nz)]
    amb = [a + b for a, b in zip(amb, breath)]
    m = max(abs(s) for s in amb)
    write("AmbientDrone", [s / m * 0.8 for s in amb], raw=True)


if __name__ == "__main__":
    print("Génération dans " + os.path.normpath(OUT))
    make_all()
    print("Terminé.")
