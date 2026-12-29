// Synthesises every sound of the game from scratch: no samples, no downloads, same output each run.
//   node tools/soundsmith.mjs <output folder>
// Writes 16-bit mono WAV files, then checks level, clipping, silence and loop seams.
import { mkdirSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const RATE = 24000, TAU = Math.PI * 2;
let seed = 1;
const noise = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 2147483648 - 1; };
const hz = midi => 440 * 2 ** ((midi - 69) / 12);
const track = seconds => new Float32Array(Math.round(seconds * RATE));

// Mixes one voice into a buffer. Music wraps its tails round to the start, so loops have no seam.
function voice(out, at, seconds, wrap, sample) {
  const start = Math.round(at * RATE), n = Math.round(seconds * RATE);
  for (let i = 0; i < n; i++) {
    let k = start + i;
    if (k >= out.length) { if (!wrap) break; k %= out.length; }
    out[k] += sample(i / RATE, i, n);
  }
}

const harp = (out, at, midi, gain, wrap = true, ring = 2.4) => {
  const f = hz(midi);
  voice(out, at, ring, wrap, t => {
    const edge = Math.min(1, t / .004) * Math.min(1, (ring - t) / .08);
    return gain * edge * (Math.sin(TAU * f * t) * Math.exp(-2.2 * t) + .42 * Math.sin(TAU * f * 2.001 * t) * Math.exp(-3.8 * t)
      + .16 * Math.sin(TAU * f * 3.003 * t) * Math.exp(-6 * t));
  });
};
const bell = (out, at, midi, gain, wrap = true, ring = 3.5) => {
  const f = hz(midi);
  voice(out, at, ring, wrap, t => gain * Math.min(1, t / .003) * Math.min(1, (ring - t) / .1)
    * (Math.sin(TAU * f * t) * Math.exp(-1.5 * t) + .3 * Math.sin(TAU * f * 2.76 * t) * Math.exp(-3.5 * t) + .12 * Math.sin(TAU * f * 5.4 * t) * Math.exp(-7 * t)));
};
const pad = (out, at, seconds, midi, gain, wrap = true) => {
  const f = hz(midi), rise = Math.min(1.1, seconds * .35);
  voice(out, at, seconds, wrap, t => {
    const env = Math.sin(Math.min(1, t / rise) * Math.PI / 2) * Math.sin(Math.min(1, (seconds - t) / rise) * Math.PI / 2);
    const drift = 1 + .06 * Math.sin(TAU * .31 * t);
    return gain * env * drift * (Math.sin(TAU * f * .9985 * t) + Math.sin(TAU * f * 1.0015 * t) + .3 * Math.sin(TAU * f * 2 * t) + .1 * Math.sin(TAU * f * 3 * t));
  });
};
const horn = (out, at, seconds, midi, gain, wrap = false) => {
  const f = hz(midi);
  voice(out, at, seconds, wrap, t => {
    const env = Math.min(1, t / .09) * Math.min(1, (seconds - t) / .22), bright = .35 + .65 * Math.min(1, t / .25);
    const ph = TAU * f * t + .12 * Math.sin(TAU * 5 * t) * Math.min(1, t);
    let s = 0;
    for (let h = 1; h <= 6; h++) s += Math.sin(ph * h) / h * bright ** (h - 1);
    return gain * env * s;
  });
};
const drum = (out, at, gain, wrap = false, low = 52, seconds = .5) =>
  voice(out, at, seconds, wrap, t => gain * Math.min(1, t / .002) * Math.min(1, (seconds - t) / .05)
    * (Math.sin(TAU * (low * t + 5.5 * (1 - Math.exp(-22 * t)) / 2)) * Math.exp(-8 * t) + .25 * noise() * Math.exp(-60 * t)));
// Noise through a gliding one-pole band: footsteps, blades, wind.
const hiss = (out, at, seconds, gain, from, to, shape, wrap = false) => {
  let a = 0, b = 0;
  voice(out, at, seconds, wrap, t => {
    const p = t / seconds, cut = from * (to / from) ** p, k = 1 - Math.exp(-TAU * cut / RATE);
    a += k * (noise() - a); b += k * .35 * (a - b);
    return gain * (a - b) * shape(p) * Math.min(1, t / .002) * Math.min(1, (seconds - t) / .01);
  });
};
const sine = (out, at, seconds, f0, f1, gain, decay) => {
  let ph = 0;
  voice(out, at, seconds, false, t => {
    ph += TAU * f0 * (f1 / f0) ** (t / seconds) / RATE;
    return gain * Math.sin(ph) * Math.exp(-decay * t) * Math.min(1, t / .002) * Math.min(1, (seconds - t) / .01);
  });
};

const sounds = {
  ui_click: [.09, o => { sine(o, 0, .08, 1050, 760, .6, 55); hiss(o, 0, .03, .5, 5000, 2500, p => (1 - p) ** 2); }],
  build_start: [.42, o => { for (const t of [0, .16]) { sine(o, t, .16, 310, 180, .7, 28); hiss(o, t, .07, .9, 3000, 900, p => (1 - p) ** 3); } }],
  build_done: [1.7, o => { drum(o, 0, .5, false, 90, .3); [62, 66, 69, 74].forEach((m, i) => harp(o, .05 + i * .085, m, .42, false, 1.3)); }],
  hit: [.2, o => { hiss(o, 0, .13, 1.5, 4200, 700, p => (1 - p) ** 3); sine(o, 0, .15, 210, 85, .7, 24); }],
  hit_heavy: [.5, o => { hiss(o, 0, .22, 1.5, 3000, 300, p => (1 - p) ** 3); drum(o, 0, 1, false, 46, .48); }],
  heal: [1.1, o => [76, 81, 85].forEach((m, i) => bell(o, i * .07, m, .3, false, .9))],
  spell: [1.4, o => { hiss(o, 0, .8, .7, 500, 6000, p => Math.sin(Math.PI * p) ** 2); [69, 76, 81, 88].forEach((m, i) => bell(o, .12 + i * .06, m, .28, false, 1)); }],
  raid_horn: [2.9, o => { horn(o, 0, 1.05, 45, .34); horn(o, 0, 1.05, 52, .18); horn(o, 1.1, 1.75, 50, .36); horn(o, 1.1, 1.75, 57, .2); drum(o, 0, .8); drum(o, 1.1, .9); }],
  raid_won: [2.9, o => { [62, 66, 69].forEach((m, i) => horn(o, i * .17, .22, m, .24)); [62, 69, 74].forEach(m => horn(o, .55, 1.6, m, .17)); drum(o, .55, .8); [86, 90, 93].forEach((m, i) => bell(o, .65 + i * .12, m, .12, false, 1.8)); }],
  reward: [1.9, o => [74, 78, 81, 86].forEach((m, i) => bell(o, i * .1, m, .32, false, 1.5))],
  summon: [2.6, o => { hiss(o, 0, 1.1, .6, 300, 7000, p => p * p * (1 - p) * 5); [50, 57, 62].forEach(m => pad(o, .2, 2.2, m, .12, false)); [74, 81, 86, 90].forEach((m, i) => bell(o, .9 + i * .08, m, .26, false, 1.4)); }],
  alert: [.75, o => { bell(o, 0, 72, .5, false, .5); bell(o, .17, 68, .5, false, .55); }],
  envoy: [1.3, o => { harp(o, 0, 69, .5, false, 1); harp(o, .14, 74, .5, false, 1.1); }],
  fallen: [4.2, o => { [50, 53, 57].forEach(m => pad(o, 0, 2.1, m, .15, false)); [45, 48, 52].forEach(m => pad(o, 1.8, 2.4, m, .15, false)); drum(o, 0, 1, false, 40, .9); drum(o, 1.8, .9, false, 36, 1); }],
};

// Quiet, dreamy and bright by day; sparser at night; the same home key turned minor in battle.
const beat = 60 / 72, chordsDay = [[50, 57, 62, 66], [47, 54, 62, 66], [43, 55, 59, 62], [45, 57, 61, 64], [50, 57, 62, 66], [54, 57, 61, 66], [43, 55, 59, 66], [45, 57, 62, 64], [47, 54, 59, 62], [43, 55, 59, 62], [40, 55, 59, 64], [45, 57, 61, 64]];
const music = {
  music_day: [48 * beat, o => {
    const melody = [[0, 78], [2, 76], [3, 74], [5, 73], [6, 74], [8, 71], [10, 74], [12, 76], [16, 78], [18, 81], [20, 78], [21, 76], [24, 74], [26, 73], [28, 76], [32, 74], [34, 78], [36, 79], [38, 78], [40, 76], [42, 71], [44, 73], [46, 76]];
    chordsDay.forEach((c, bar) => {
      const t = bar * 4 * beat;
      c.forEach((m, i) => pad(o, t, 4.6 * beat, m, i ? .035 : .06));
      [0, 1, 2, 3, 2, 1, 3, 2].forEach((n, i) => harp(o, t + i * beat / 2, c[n] + 12, i % 2 ? .07 : .1));
    });
    melody.forEach(([b, m]) => harp(o, b * beat, m, .16, true, 2.8));
  }],
  music_night: [48 * beat, o => {
    chordsDay.forEach((c, bar) => {
      const t = bar * 4 * beat;
      c.forEach((m, i) => pad(o, t, 4.8 * beat, m, i ? .04 : .07));
      harp(o, t, c[1] + 12, .07); harp(o, t + 2 * beat, c[3] + 12, .06);
      if (bar % 2 === 0) { bell(o, t + beat, c[2] + 24, .07); bell(o, t + 2.5 * beat, c[3] + 24, .05); }
    });
  }],
  music_battle: [32, o => {
    const q = .5, chords = [[38, 50, 57, 62, 65], [34, 46, 58, 62, 65], [36, 48, 55, 64, 67], [33, 45, 57, 61, 64]];
    const lead = [[0, 74], [3, 77], [4, 76], [6, 74], [8, 70], [11, 74], [12, 77], [16, 79], [19, 76], [20, 72], [22, 76], [24, 73], [28, 76], [30, 81]];
    for (let bar = 0; bar < 16; bar++) {
      const c = chords[bar % 4], t = bar * 4 * q;
      c.slice(1, 4).forEach(m => pad(o, t, 4.5 * q, m, .05));
      for (let i = 0; i < 8; i++) harp(o, t + i * q / 2, c[0] + (i % 4 === 3 ? 19 : i % 2 ? 12 : 0) + 12, .15, true, .9);
      [0, 1.5, 2, 3.5].forEach((b, i) => drum(o, t + b * q, i % 2 ? .22 : .4, true));
      [1, 3].forEach(b => hiss(o, t + b * q, .09, .28, 5000, 2000, p => (1 - p) ** 2, true));
    }
    for (const pass of [0, 32]) lead.forEach(([b, m]) => horn(o, (b + pass) * q, .85, m - 12, pass ? .07 : .045, true));
  }],
};

const target = resolve(process.argv[2] ?? 'artifacts/audio-preview');
mkdirSync(target, { recursive: true });
let bad = 0;
for (const [name, [seconds, make]] of Object.entries({ ...sounds, ...music })) {
  seed = 1;
  const loop = name.startsWith('music_'), out = track(seconds);
  make(out);
  let peak = 0, sum = 0, mean = 0;
  for (const s of out) { peak = Math.max(peak, Math.abs(s)); mean += s / out.length; }
  const gain = (loop ? .7 : .8) / peak, pcm = Buffer.alloc(44 + out.length * 2);
  pcm.write('RIFF', 0); pcm.writeUInt32LE(36 + out.length * 2, 4); pcm.write('WAVEfmt ', 8); pcm.writeUInt32LE(16, 16);
  pcm.writeUInt16LE(1, 20); pcm.writeUInt16LE(1, 22); pcm.writeUInt32LE(RATE, 24); pcm.writeUInt32LE(RATE * 2, 28);
  pcm.writeUInt16LE(2, 32); pcm.writeUInt16LE(16, 34); pcm.write('data', 36); pcm.writeUInt32LE(out.length * 2, 40);
  let widest = 0;
  for (let i = 0; i < out.length; i++) {
    out[i] *= gain; sum += out[i] ** 2;
    if (i) widest = Math.max(widest, Math.abs(out[i] - out[i - 1]));
    pcm.writeInt16LE(Math.round(out[i] * 32767), 44 + i * 2);
  }
  writeFileSync(join(target, name + '.wav'), pcm);
  const rms = Math.sqrt(sum / out.length), seam = Math.abs(out[0] - out[out.length - 1]);
  const problems = [];
  if (!Number.isFinite(rms) || rms < .02) problems.push('nearly silent');
  if (Math.abs(mean * gain) > .01) problems.push('DC offset');
  // A loop may not jump more at its seam than it does anywhere inside; one-shots must end at rest.
  if (loop ? seam > widest : Math.abs(out[out.length - 1]) > .02) problems.push('click at the end');
  if (problems.length) bad++;
  console.log(`${problems.length ? 'FAIL' : 'ok  '} ${name.padEnd(13)} ${seconds.toFixed(2).padStart(6)}s  rms ${(20 * Math.log10(rms)).toFixed(1)} dB  ${problems.join(', ')}`);
}
if (bad) { console.error(`${bad} sound(s) failed`); process.exit(1); }
