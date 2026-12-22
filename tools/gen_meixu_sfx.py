#!/usr/bin/env python3
"""Deterministic DSP synthesizer for Meixu (玫叙) select & embark transition SFX.

Produces 44.1 kHz, 16-bit PCM stereo WAV files (RIFF/WAVE, format tag = 1):
  - Meixu/audio/meixu_select.wav     (~0.95s): celesta/harp D-major-9 ascending sparkle chime
  - Meixu/audio/meixu_transition.wav (~1.25s): airy portal whoosh -> arcane chord + harp glissando
"""
from __future__ import annotations

import math
import wave
from pathlib import Path

import numpy as np

SR = 44100
OUT_DIR = Path(__file__).resolve().parent.parent / "Meixu" / "audio"


def _stereo_pan(mono: np.ndarray, pan: float) -> np.ndarray:
    """Equal-power pan in [-1, 1]."""
    angle = (np.clip(pan, -1.0, 1.0) + 1.0) * (math.pi * 0.25)
    left = mono * math.cos(angle)
    right = mono * math.sin(angle)
    return np.stack([left, right], axis=1)


def _celesta_note(t: np.ndarray, start: float, freq: float, decay: float, amp: float) -> np.ndarray:
    """Warm anime-witch celesta/harp tone with bell-like upper partials."""
    dt = t - start
    active = dt >= 0.0
    x = np.where(active, dt, 0.0)
    attack = 1.0 - np.exp(-x * 420.0)
    env = attack * np.exp(-x * decay)
    sig = (
        1.00 * np.sin(2.0 * math.pi * freq * x)
        + 0.34 * np.sin(2.0 * math.pi * freq * 2.0 * x) * np.exp(-x * decay * 1.45)
        + 0.16 * np.sin(2.0 * math.pi * freq * 3.0 * x) * np.exp(-x * decay * 2.15)
        + 0.08 * np.sin(2.0 * math.pi * freq * 4.02 * x) * np.exp(-x * decay * 3.00)
        + 0.05 * np.sin(2.0 * math.pi * freq * 5.42 * x) * np.exp(-x * decay * 4.40)
    )
    return np.where(active, sig * env * amp, 0.0)


def _sparkle_ping(t: np.ndarray, start: float, freq: float, amp: float) -> np.ndarray:
    dt = t - start
    active = dt >= 0.0
    x = np.where(active, dt, 0.0)
    env = (1.0 - np.exp(-x * 750.0)) * np.exp(-x * 13.5)
    sig = (
        np.sin(2.0 * math.pi * freq * x)
        + 0.35 * np.sin(2.0 * math.pi * freq * 2.0 * x) * np.exp(-x * 20.0)
    )
    return np.where(active, sig * env * amp, 0.0)


def _bandpass_sweep_noise(
    t: np.ndarray,
    rng: np.random.Generator,
    start: float,
    dur: float,
    f0: float,
    f1: float,
    env_curve: np.ndarray,
    gain: float,
) -> np.ndarray:
    """Airy swept resonant noise burst using FFT-shaped segments for smooth rose-wind whoosh."""
    n = len(t)
    raw = rng.standard_normal(n)
    # Two-stage simple moving filter blended across time for clean swept brightness
    low_k = 42
    mid_k = 12
    high_k = 4
    low = np.convolve(raw, np.ones(low_k) / low_k, mode="same")
    mid = np.convolve(raw, np.ones(mid_k) / mid_k, mode="same") - low
    high = np.convolve(raw, np.ones(high_k) / high_k, mode="same") - np.convolve(
        raw, np.ones(mid_k) / mid_k, mode="same"
    )

    u = np.clip((t - start) / max(dur, 1e-4), 0.0, 1.0)
    # Sweep weight from soft low -> airy mid -> crystalline high according to f0/f1
    sweep = np.clip((f0 + (f1 - f0) * u - 300.0) / 4200.0, 0.0, 1.0)
    w_low = np.clip(1.0 - sweep * 1.4, 0.0, 1.0)
    w_mid = np.exp(-((sweep - 0.5) / 0.32) ** 2)
    w_high = np.clip((sweep - 0.35) * 1.4, 0.0, 1.0)
    shaped = (w_low * low * 2.2 + w_mid * mid * 1.6 + w_high * high * 1.3) * env_curve * gain
    return shaped


def _add_shimmer_reverb(stereo: np.ndarray, taps_ms: list[tuple[float, float, bool]]) -> np.ndarray:
    """Simple stereo feedback-free velvet delay network for lush tail."""
    out = stereo.copy()
    n = len(stereo)
    for delay_ms, gain, swap in taps_ms:
        d = int(delay_ms * SR / 1000.0)
        if d <= 0 or d >= n:
            continue
        src = stereo[:-d, ::-1] if swap else stereo[:-d]
        out[d:] += src * gain
    return out


def _finalize_wav(stereo: np.ndarray, path: Path, target_peak: float = 0.84) -> None:
    fade_out_n = int(0.06 * SR)
    fade = np.linspace(1.0, 0.0, fade_out_n)
    stereo[-fade_out_n:, 0] *= fade
    stereo[-fade_out_n:, 1] *= fade

    peak = float(np.max(np.abs(stereo)))
    if peak < 1e-6:
        raise RuntimeError(f"Generated silent audio for {path}")
    stereo = stereo * (target_peak / peak)

    # Soft safety clip below full scale
    stereo = np.clip(stereo, -0.92, 0.92)
    pcm = np.round(stereo * 32767.0).astype("<i2")

    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())

    rms = float(np.sqrt(np.mean(stereo * stereo)))
    final_peak = float(np.max(np.abs(stereo)))
    dur = len(stereo) / SR
    print(f"{path.name}: dur={dur:.3f}s peak={final_peak:.3f} rms={rms:.4f} bytes={path.stat().st_size}")


def build_select_sfx() -> None:
    dur = 0.95
    t = np.arange(int(dur * SR), dtype=np.float64) / SR
    stereo = np.zeros((len(t), 2), dtype=np.float64)
    rng = np.random.default_rng(202612201)

    # Ascending D-major-9 celesta/harp arpeggio: D5, F#5, A5, D6, E6
    notes = [
        (0.015, 587.33, 5.2, 0.34, -0.35),
        (0.075, 739.99, 5.0, 0.36, -0.15),
        (0.135, 880.00, 4.8, 0.38, 0.08),
        (0.195, 1174.66, 4.4, 0.42, 0.25),
        (0.255, 1318.51, 4.0, 0.36, 0.42),
    ]
    for start, freq, decay, amp, pan in notes:
        stereo += _stereo_pan(_celesta_note(t, start, freq, decay, amp), pan)

    # Crisp crystalline upper shimmer pings
    sparkles = [
        (0.295, 2349.32, 0.14, -0.45),
        (0.355, 2637.02, 0.12, 0.48),
        (0.420, 2959.96, 0.10, 0.10),
    ]
    for start, freq, amp, pan in sparkles:
        stereo += _stereo_pan(_sparkle_ping(t, start, freq, amp), pan)

    # Soft airy rose-wind brush on attack
    env_w = np.exp(-((t - 0.14) / 0.11) ** 2) * (t < 0.48)
    wind_l = _bandpass_sweep_noise(t, rng, 0.0, 0.38, 900.0, 4200.0, env_w, 0.14)
    wind_r = _bandpass_sweep_noise(t, rng, 0.0, 0.38, 1100.0, 4600.0, env_w, 0.14)
    stereo[:, 0] += wind_l
    stereo[:, 1] += wind_r

    stereo = _add_shimmer_reverb(
        stereo,
        [(48, 0.22, True), (96, 0.16, False), (168, 0.11, True), (255, 0.07, False)],
    )
    _finalize_wav(stereo, OUT_DIR / "meixu_select.wav", target_peak=0.84)


def build_transition_sfx() -> None:
    dur = 1.25
    t = np.arange(int(dur * SR), dtype=np.float64) / SR
    stereo = np.zeros((len(t), 2), dtype=np.float64)
    rng = np.random.default_rng(202612202)

    # 1. Rising filtered airy portal whoosh (0.00 -> 0.50s, peaking at 0.42s)
    whoosh_env = np.where(
        t < 0.44,
        np.clip(t / 0.44, 0.0, 1.0) ** 1.9,
        np.exp(-((t - 0.44) / 0.22) ** 2),
    )
    whoosh_l = _bandpass_sweep_noise(t, rng, 0.0, 0.56, 350.0, 5200.0, whoosh_env, 0.42)
    whoosh_r = _bandpass_sweep_noise(t, rng, 0.0, 0.56, 420.0, 5500.0, whoosh_env, 0.42)
    stereo[:, 0] += whoosh_l
    stereo[:, 1] += whoosh_r

    # 2. Lush warm low magical sub-bloom anchoring the peak at t=0.40s
    sub_dt = np.maximum(0.0, t - 0.34)
    sub_env = (1.0 - np.exp(-sub_dt * 18.0)) * np.exp(-sub_dt * 3.8) * (t >= 0.34)
    sub_freq = 146.83 * (1.0 + 0.08 * np.exp(-sub_dt * 9.0))  # D3
    sub_sig = (np.sin(2.0 * math.pi * sub_freq * sub_dt) + 0.35 * np.sin(2.0 * math.pi * sub_freq * 2.0 * sub_dt)) * sub_env * 0.34
    stereo += _stereo_pan(sub_sig, 0.0)

    # 3. Arcane pentagram chord blooming at 0.38..0.46s: D4, A4, D5, F#5, A5, D6, E6
    chord = [
        (0.37, 293.66, 2.7, 0.28, -0.25),  # D4
        (0.38, 440.00, 2.8, 0.26, 0.22),   # A4
        (0.39, 587.33, 3.0, 0.28, -0.10),  # D5
        (0.40, 739.99, 3.1, 0.26, 0.32),   # F#5
        (0.41, 880.00, 3.2, 0.25, -0.36),  # A5
        (0.42, 1174.66, 3.4, 0.24, 0.14),  # D6
        (0.44, 1318.51, 3.3, 0.22, -0.05), # E6
    ]
    for start, freq, decay, amp, pan in chord:
        stereo += _stereo_pan(_celesta_note(t, start, freq, decay, amp), pan)

    # 4. Rapid cascading harp/celesta sparkle glissando leading into & out of peak
    gliss_freqs = [587.33, 739.99, 880.00, 1174.66, 1318.51, 1479.98, 1760.00, 2349.32, 2637.02]
    for idx, freq in enumerate(gliss_freqs):
        start = 0.08 + idx * 0.048
        pan = -0.65 + (idx / (len(gliss_freqs) - 1)) * 1.30
        stereo += _stereo_pan(_celesta_note(t, start, freq, 6.2 - idx * 0.18, 0.20), pan)

    # 5. Trailing starry shimmer pings
    tail_pings = [
        (0.56, 2349.32, 0.13, -0.50),
        (0.64, 2959.96, 0.11, 0.45),
        (0.73, 2637.02, 0.09, -0.22),
        (0.84, 3520.00, 0.07, 0.30),
    ]
    for start, freq, amp, pan in tail_pings:
        stereo += _stereo_pan(_sparkle_ping(t, start, freq, amp), pan)

    stereo = _add_shimmer_reverb(
        stereo,
        [(52, 0.26, True), (105, 0.20, False), (182, 0.14, True), (274, 0.09, False), (380, 0.05, True)],
    )
    _finalize_wav(stereo, OUT_DIR / "meixu_transition.wav", target_peak=0.86)


def _bandpass_noise(raw: np.ndarray, low_k: int, high_k: int) -> np.ndarray:
    """Simple zero-phase bandpass using moving-average subtraction."""
    low = np.convolve(raw, np.ones(low_k) / low_k, mode="same")
    high = np.convolve(raw, np.ones(high_k) / high_k, mode="same")
    return high - low


def build_lightning_arc_sfx() -> None:
    """Crisp ~0.36s high-voltage cyan lightning snap + crackling arc tail (comfortable for rapid hops)."""
    dur = 0.36
    t = np.arange(int(dur * SR), dtype=np.float64) / SR
    stereo = np.zeros((len(t), 2), dtype=np.float64)
    rng = np.random.default_rng(202612203)

    # 1. Initial sharp dielectric breakdown snap (0.00 -> 0.03s)
    snap_env = np.exp(-t * 95.0) * (1.0 - np.exp(-t * 2400.0))
    snap_l = _bandpass_noise(rng.standard_normal(len(t)), 24, 2) * snap_env * 0.95
    snap_r = _bandpass_noise(rng.standard_normal(len(t)), 22, 2) * snap_env * 0.95
    stereo[:, 0] += snap_l
    stereo[:, 1] += snap_r

    # 2. Short buzzing/crackling plasma arc pulses along 0.02..0.28s
    crackle_centers = [0.012, 0.046, 0.088, 0.135, 0.190, 0.248]
    for idx, c in enumerate(crackle_centers):
        dt = t - c
        width = 0.009 + 0.004 * (idx % 2)
        env = np.exp(-((dt / width) ** 2)) * (0.85 - idx * 0.10)
        raw_l = _bandpass_noise(rng.standard_normal(len(t)), 18, 2)
        raw_r = _bandpass_noise(rng.standard_normal(len(t)), 18, 2)
        stereo[:, 0] += raw_l * env * 0.55
        stereo[:, 1] += raw_r * env * 0.55
        # Subtle high-voltage electric chirp inside each pulse
        pan = -0.45 + (idx / (len(crackle_centers) - 1)) * 0.90
        f_chirp = 2400.0 + (idx % 3) * 520.0
        x = np.maximum(0.0, dt)
        chirp = np.sin(2.0 * math.pi * (f_chirp - 900.0 * x) * x) * env * 0.12
        stereo += _stereo_pan(chirp, pan)

    # 3. Delicate crystalline aether chime overtone so it fits Meixu's magical tone
    stereo += _stereo_pan(_sparkle_ping(t, 0.008, 1760.0, 0.20), -0.18)
    stereo += _stereo_pan(_sparkle_ping(t, 0.024, 2637.02, 0.13), 0.24)

    stereo = _add_shimmer_reverb(
        stereo,
        [(24, 0.18, True), (52, 0.12, False), (94, 0.07, True)],
    )
    _finalize_wav(stereo, OUT_DIR / "meixu_lightning_arc.wav", target_peak=0.80)


def build_thunder_clap_sfx() -> None:
    """Impactful ~0.85s sky-strike thunderbolt: 0.06s arc charge -> booming clap -> electric crackle tail."""
    dur = 0.85
    t = np.arange(int(dur * SR), dtype=np.float64) / SR
    stereo = np.zeros((len(t), 2), dtype=np.float64)
    rng = np.random.default_rng(202612204)

    # 1. Brief pre-strike rising electric charge (0.00 -> 0.075s)
    charge_env = np.where(t < 0.075, (t / 0.075) ** 2.2, np.exp(-((t - 0.075) / 0.025) ** 2))
    charge_l = _bandpass_noise(rng.standard_normal(len(t)), 28, 3) * charge_env * 0.38
    charge_r = _bandpass_noise(rng.standard_normal(len(t)), 26, 3) * charge_env * 0.38
    stereo[:, 0] += charge_l
    stereo[:, 1] += charge_r

    # 2. Main thunderbolt impact at t=0.072s: deep sub drop + mid-low punch
    dt_hit = np.maximum(0.0, t - 0.072)
    hit_active = t >= 0.072
    sub_env = (1.0 - np.exp(-dt_hit * 140.0)) * np.exp(-dt_hit * 4.2) * hit_active
    sub_freq = 48.0 + 135.0 * np.exp(-dt_hit * 14.0)
    sub_phase = 2.0 * math.pi * np.cumsum(sub_freq) / SR
    sub_sig = (np.sin(sub_phase) + 0.35 * np.sin(2.0 * sub_phase)) * sub_env * 0.72
    stereo += _stereo_pan(sub_sig, 0.0)

    # 3. Sharp tearing crack + rolling mid thunder body
    crack_env = (1.0 - np.exp(-dt_hit * 900.0)) * np.exp(-dt_hit * 14.0) * hit_active
    rumble_env = (1.0 - np.exp(-dt_hit * 42.0)) * np.exp(-dt_hit * 3.1) * hit_active
    raw_l = rng.standard_normal(len(t))
    raw_r = rng.standard_normal(len(t))
    crack_l = _bandpass_noise(raw_l, 22, 2) * crack_env * 0.90
    crack_r = _bandpass_noise(raw_r, 22, 2) * crack_env * 0.90
    rumble_l = _bandpass_noise(raw_l, 180, 14) * rumble_env * 0.78
    rumble_r = _bandpass_noise(raw_r, 180, 14) * rumble_env * 0.78
    stereo[:, 0] += crack_l + rumble_l
    stereo[:, 1] += crack_r + rumble_r

    # 4. Trailing chain-arc crackles across stereo field (0.14 -> 0.68s)
    tail_centers = [0.14, 0.21, 0.29, 0.38, 0.48, 0.60]
    for idx, c in enumerate(tail_centers):
        dt = t - c
        env = np.exp(-((dt / (0.012 + 0.005 * (idx % 2))) ** 2)) * (0.48 - idx * 0.06)
        pan = (-1.0 if idx % 2 == 0 else 1.0) * (0.35 + idx * 0.08)
        sp_sig = _bandpass_noise(rng.standard_normal(len(t)), 20, 2) * env
        stereo += _stereo_pan(sp_sig, pan)

    # 5. Brief resonant arcane ring on strike peak
    stereo += _stereo_pan(_celesta_note(t, 0.072, 1174.66, 4.8, 0.20), -0.15)
    stereo += _stereo_pan(_celesta_note(t, 0.084, 1760.00, 5.4, 0.16), 0.18)

    stereo = _add_shimmer_reverb(
        stereo,
        [(44, 0.24, True), (96, 0.18, False), (174, 0.12, True), (270, 0.07, False)],
    )
    _finalize_wav(stereo, OUT_DIR / "meixu_thunder_clap.wav", target_peak=0.88)


def build_ultimate_bloom_sfx() -> None:
    """Grand ~0.95s anime ultimate bloom: crystalline inhale charge -> bass impact -> majestic chord & sparkles."""
    dur = 0.95
    t = np.arange(int(dur * SR), dtype=np.float64) / SR
    stereo = np.zeros((len(t), 2), dtype=np.float64)
    rng = np.random.default_rng(202612205)

    # 1. Crystalline reversed-like inhale sweep (0.00 -> 0.105s)
    charge_env = np.where(t < 0.105, (t / 0.105) ** 2.4, np.exp(-((t - 0.105) / 0.04) ** 2))
    charge_l = _bandpass_sweep_noise(t, rng, 0.0, 0.14, 700.0, 5600.0, charge_env, 0.44)
    charge_r = _bandpass_sweep_noise(t, rng, 0.0, 0.14, 850.0, 5800.0, charge_env, 0.44)
    stereo[:, 0] += charge_l
    stereo[:, 1] += charge_r

    # 2. Deep magical bass bloom impact at t=0.102s
    dt_hit = np.maximum(0.0, t - 0.102)
    hit_active = t >= 0.102
    sub_env = (1.0 - np.exp(-dt_hit * 120.0)) * np.exp(-dt_hit * 3.8) * hit_active
    sub_freq = 55.0 + 160.0 * np.exp(-dt_hit * 12.0)
    sub_phase = 2.0 * math.pi * np.cumsum(sub_freq) / SR
    sub_sig = (np.sin(sub_phase) + 0.40 * np.sin(2.0 * sub_phase)) * sub_env * 0.62
    stereo += _stereo_pan(sub_sig, 0.0)

    # 3. Shimmering grand major-9 chord burst (A3/E4/A4/C#5/E5/B5/E6)
    chord = [
        (0.100, 220.00, 2.8, 0.24, -0.20),
        (0.104, 329.63, 2.9, 0.24, 0.22),
        (0.108, 440.00, 3.0, 0.28, -0.10),
        (0.112, 554.37, 3.2, 0.26, 0.30),
        (0.116, 659.25, 3.4, 0.26, -0.34),
        (0.124, 987.77, 3.6, 0.24, 0.16),
        (0.132, 1318.51, 3.8, 0.22, -0.05),
    ]
    for start, freq, decay, amp, pan in chord:
        stereo += _stereo_pan(_celesta_note(t, start, freq, decay, amp), pan)

    # 4. Crisp airy burst on peak
    burst_env = (1.0 - np.exp(-dt_hit * 480.0)) * np.exp(-dt_hit * 12.0) * hit_active
    stereo[:, 0] += _bandpass_noise(rng.standard_normal(len(t)), 24, 2) * burst_env * 0.48
    stereo[:, 1] += _bandpass_noise(rng.standard_normal(len(t)), 24, 2) * burst_env * 0.48

    # 5. Trailing cascading starlight sparkles
    sparkles = [
        (0.18, 1760.00, 0.15, -0.52),
        (0.24, 2217.46, 0.14, 0.48),
        (0.31, 2637.02, 0.13, -0.28),
        (0.39, 3135.96, 0.11, 0.36),
        (0.49, 3520.00, 0.09, -0.12),
    ]
    for start, freq, amp, pan in sparkles:
        stereo += _stereo_pan(_sparkle_ping(t, start, freq, amp), pan)

    stereo = _add_shimmer_reverb(
        stereo,
        [(48, 0.24, True), (104, 0.18, False), (186, 0.13, True), (288, 0.08, False)],
    )
    _finalize_wav(stereo, OUT_DIR / "meixu_ultimate_bloom.wav", target_peak=0.88)


if __name__ == "__main__":
    build_select_sfx()
    build_transition_sfx()
    build_lightning_arc_sfx()
    build_thunder_clap_sfx()
    build_ultimate_bloom_sfx()
