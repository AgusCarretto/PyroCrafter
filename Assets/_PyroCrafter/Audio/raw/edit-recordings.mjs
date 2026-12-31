// Turns the raw recordings in this folder into the clips of the game, one folder up. Always the same ones.
// Needs node and ffmpeg (which only decodes). Run it from anywhere:  node edit-recordings.mjs
import { spawnSync } from 'node:child_process';
import { writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const Rate = 44100;
const Peak = 10 ** (-1 / 20); // -1 dB
const here = dirname(fileURLToPath(import.meta.url));
const at = seconds => Math.round(seconds * Rate);
const gainOf = db => 10 ** (db / 20);

// ---- Reading and writing

function load(name) {
  const run = spawnSync('ffmpeg', ['-v', 'error', '-i', join(here, `${name}.wav`), '-af', 'aresample=44100:resampler=soxr', '-f', 'f32le', '-'],
    { maxBuffer: 1 << 28 });
  if (run.status !== 0) throw new Error(`${name}: ${run.stderr}`);
  const channels = +spawnSync('ffprobe', ['-v', 'error', '-show_entries', 'stream=channels', '-of', 'csv=p=0', join(here, `${name}.wav`)]).stdout;
  const all = new Float32Array(run.stdout.buffer.slice(run.stdout.byteOffset, run.stdout.byteOffset + run.stdout.length));
  const mono = new Float32Array(all.length / channels);
  for (let i = 0; i < all.length; i++) mono[Math.floor(i / channels)] += all[i] / channels;
  return mono;
}

function save(name, samples) {
  const loudest = samples.reduce((max, s) => Math.max(max, Math.abs(s)), 0);
  const bytes = Buffer.alloc(44 + samples.length * 2);
  bytes.write('RIFF', 0); bytes.writeUInt32LE(36 + samples.length * 2, 4); bytes.write('WAVEfmt ', 8);
  bytes.writeUInt32LE(16, 16); bytes.writeUInt16LE(1, 20); bytes.writeUInt16LE(1, 22);
  bytes.writeUInt32LE(Rate, 24); bytes.writeUInt32LE(Rate * 2, 28); bytes.writeUInt16LE(2, 32); bytes.writeUInt16LE(16, 34);
  bytes.write('data', 36); bytes.writeUInt32LE(samples.length * 2, 40);
  samples.forEach((s, i) => bytes.writeInt16LE(Math.round(s / loudest * Peak * 32767), 44 + i * 2));
  writeFileSync(join(here, '..', `${name}.wav`), bytes);
  console.log(name.padEnd(22), (samples.length / Rate).toFixed(2), 's');
}

// ---- Tools

const cut = (x, from, to) => x.slice(at(from), Math.min(x.length, at(to)));
const map = (x, f) => x.map((s, i) => f(s, i / Rate));

function fade(x, fadeIn, fadeOut) {
  const [a, b] = [at(fadeIn), at(fadeOut)];
  return x.map((s, i) => s * (i < a ? Math.sin(i / a * Math.PI / 2) : 1) * (i >= x.length - b ? Math.cos((i - x.length + b + 1) / b * Math.PI / 2) ** 2 : 1));
}

/** From right before the first sample that reaches this share of the loudest. */
function fromOnset(x, share = 0.08) {
  const loudest = x.reduce((max, s) => Math.max(max, Math.abs(s)), 0);
  return x.slice(Math.max(0, x.findIndex(s => Math.abs(s) > share * loudest) - at(0.001)));
}

function biquad(x, kind, pitch, sharpness = 0.707, db = 0) {
  const w = 2 * Math.PI * pitch / Rate, c = Math.cos(w), alpha = Math.sin(w) / (2 * sharpness), A = 10 ** (db / 40), r = 2 * Math.sqrt(A) * alpha;
  const [b0, b1, b2, a0, a1, a2] = {
    low: () => [(1 - c) / 2, 1 - c, (1 - c) / 2, 1 + alpha, -2 * c, 1 - alpha],
    high: () => [(1 + c) / 2, -1 - c, (1 + c) / 2, 1 + alpha, -2 * c, 1 - alpha],
    peak: () => [1 + alpha * A, -2 * c, 1 - alpha * A, 1 + alpha / A, -2 * c, 1 - alpha / A],
    lowShelf: () => [A * (A + 1 - (A - 1) * c + r), 2 * A * (A - 1 - (A + 1) * c), A * (A + 1 - (A - 1) * c - r),
      A + 1 + (A - 1) * c + r, -2 * (A - 1 + (A + 1) * c), A + 1 + (A - 1) * c - r],
    highShelf: () => [A * (A + 1 + (A - 1) * c + r), -2 * A * (A - 1 + (A + 1) * c), A * (A + 1 + (A - 1) * c - r),
      A + 1 - (A - 1) * c + r, 2 * (A - 1 - (A + 1) * c), A + 1 - (A - 1) * c - r]
  }[kind]();
  let [x1, x2, y1, y2] = [0, 0, 0, 0];
  return x.map(s => {
    const y = (b0 * s + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0;
    [x2, x1, y2, y1] = [x1, s, y1, y];
    return y;
  });
}

/** Reads at another speed: above 1, higher and shorter. The speed may change along the way. */
function repitch(x, speed) {
  const speedAt = typeof speed === 'function' ? speed : () => speed;
  const out = [];
  const reach = 16;
  for (let from = 0; from < x.length - 1; from += speedAt(from / x.length)) {
    const [middle, narrow] = [Math.floor(from), Math.min(1, 1 / speedAt(from / x.length))];
    let sum = 0;
    for (let i = Math.max(0, middle - reach + 1); i <= Math.min(x.length - 1, middle + reach); i++) {
      const d = from - i, p = Math.PI * d * narrow;
      sum += x[i] * narrow * (Math.abs(p) < 1e-9 ? 1 : Math.sin(p) / p) * (0.5 + 0.5 * Math.cos(Math.PI * d / (reach + 1)));
    }
    out.push(sum);
  }
  return Float32Array.from(out);
}

/** Holds the highest peaks this many decibels lower, so that the rest can come up without distorting. */
function tame(x, db) {
  const loudest = x.reduce((max, s) => Math.max(max, Math.abs(s)), 0), ceiling = loudest / gainOf(db), ahead = at(0.002);
  const need = x.map(s => Math.min(1, ceiling / Math.max(Math.abs(s), 1e-9)));
  const held = need.map((_, i) => { let least = 1; for (let j = i; j < Math.min(need.length, i + ahead); j++) least = Math.min(least, need[j]); return least; });
  let gain = 1;
  return x.map((s, i) => {
    gain = held[i] < gain ? gain + (held[i] - gain) * 0.06 : gain + (held[i] - gain) * 0.0004;
    return s * Math.min(gain, need[i]);
  });
}

/** Rounds off the peaks instead of cutting them, as anything too loud does to a microphone. More drive, more body. */
function press(x, drive) {
  const loudest = x.reduce((max, s) => Math.max(max, Math.abs(s)), 0);
  return x.map(s => Math.tanh(drive * s / loudest));
}

/** Everything laid on one strip: [samples, seconds, gain]. */
function mix(seconds, ...parts) {
  const out = new Float32Array(at(seconds));
  for (const [samples, start, gain] of parts)
    for (let i = 0, j = at(start); i < samples.length && j < out.length; i++, j++) out[j] += samples[i] * gain;
  return out;
}

/** Takes a stretch out, melting what is left. */
function without(x, from, to, melt = 0.02) {
  const [a, b, m] = [at(from), at(to), at(melt)], out = new Float32Array(x.length - (b - a));
  for (let i = 0; i < out.length; i++) {
    const share = Math.min(1, Math.max(0, (i - a + m) / m)) * Math.PI / 2;
    out[i] = (i < a ? x[i] * Math.cos(share) : 0) + (i >= a - m ? x[i + b - a] * Math.sin(share) : 0);
  }
  return out;
}

/** The end melted into the beginning, so it goes round without a seam. */
function loop(x, melt) {
  const m = at(melt), length = x.length - m;
  return x.slice(0, length).map((s, i) => i >= m ? s : s * Math.sin(i / m * Math.PI / 2) + x[length + i] * Math.cos(i / m * Math.PI / 2));
}

/** Evens out slow swells, by this share, without touching the sparks. */
function level(x, window, share) {
  const w = at(window), total = Math.sqrt(x.reduce((sum, s) => sum + s * s, 0) / x.length);
  const sums = new Float64Array(x.length + 1);
  x.forEach((s, i) => { sums[i + 1] = sums[i] + s * s; });
  return x.map((s, i) => {
    const [a, b] = [Math.max(0, i - w), Math.min(x.length, i + w)];
    return s * (total / Math.sqrt((sums[b] - sums[a]) / (b - a))) ** share;
  });
}

function diceOf(seed) {
  return () => {
    seed = seed + 0x6D2B79F5 | 0;
    let t = Math.imul(seed ^ seed >>> 15, 1 | seed);
    t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
    return ((t ^ t >>> 14) >>> 0) / 4294967296;
  };
}

// ---- The lighter: ten strikes, of which the first two are not clean

const lighter = biquad(load('encendedor'), 'high', 140);
[4.2, 5.835, 6.655, 7.53, 8.975, 9.485, 10.785, 12.625].forEach((start, i) =>
  save(`lighter_0${i + 1}`, fade(fromOnset(cut(lighter, start, start + 0.24)).slice(0, at(0.2)), 0.0005, 0.09)));

// ---- The small one

const cracker = biquad(fromOnset(load('fosforito').slice(0, at(1))), 'high', 30).slice(0, at(0.85));
const crackerAs = (speed, ...filters) => fade(filters.reduce((x, f) => biquad(x, ...f), repitch(cracker, speed)), 0.0005, 0.25);
save('fosforito_01', crackerAs(1));
save('fosforito_02', crackerAs(0.965, ['peak', 260, 0.8, 2], ['highShelf', 5500, 0.7, -2]));
save('fosforito_03', crackerAs(1.04, ['peak', 1500, 0.9, 1.5], ['lowShelf', 200, 0.7, -1.5]));
// With more in it: deeper, longer and rounder.
save('fosforito_fuerte_01', crackerAs(0.88, ['lowShelf', 170, 0.7, 5], ['highShelf', 6000, 0.7, -1.5]));
save('fosforito_fuerte_02', crackerAs(0.84, ['lowShelf', 150, 0.7, 5.5], ['peak', 420, 0.9, 1.5]));
save('fosforito_fuerte_03', crackerAs(0.92, ['lowShelf', 190, 0.7, 4.5], ['highShelf', 4500, 0.7, -2.5]));
// Overloaded: it tears instead of popping once.
[[0, 0.021, 0.058, 0.097], [0, 0.034, 0.052, 0.121]].forEach((starts, i) => {
  const torn = mix(1, ...starts.map((start, n) => [repitch(cracker, [0.9, 1.35, 1.12, 1.6][n]), start, [1, 0.8, 0.9, 0.5][n]]));
  save(`fosforito_roto_0${i + 1}`, fade(torn.map(s => Math.tanh(0.75 * s)), 0.0005, 0.3));
});

// ---- The bomb. Somebody touched the microphone in the middle of its echo, 2.2 seconds in.

const bomb = biquad(fromOnset(without(load('bomba'), 2.205, 2.3, 0.04), 0.2), 'high', 22).slice(0, at(2.35));
const bombAs = (speed, ...filters) => fade(filters.reduce((x, f) => biquad(x, ...f), repitch(bomb, speed)), 0.0005, 0.7);
// A push in the chest under the crack, and the rest of it brought up against its first peak: it weighs more without being any higher.
const punch = (x, pitch, gain) => {
  const loudest = x.reduce((max, s) => Math.max(max, Math.abs(s)), 0);
  let turn = 0;
  return map(x, (s, t) => {
    turn += 2 * Math.PI * pitch * (1 + 0.9 * Math.exp(-t / 0.03)) / Rate;
    return s + loudest * gain * Math.sin(turn) * Math.min(1, t / 0.004) * Math.exp(-t / 0.13);
  });
};
save('bomba_01', fade(press(tame(punch(bombAs(1), 50, 0.3), 3), 1.25), 0.0005, 0.7));
save('bomba_02', fade(press(tame(punch(bombAs(0.955, ['lowShelf', 110, 0.7, 2], ['highShelf', 5000, 0.7, -1]), 46, 0.3), 3), 1.25), 0.0005, 0.7));
save('bomba_03', fade(press(tame(punch(bombAs(1.04, ['peak', 700, 0.8, 1.5]), 54, 0.3), 3), 1.25), 0.0005, 0.7));

function crackleOf(seed) {
  const dice = diceOf(seed), sharp = biquad(cracker, 'high', 750), snaps = [];
  for (let i = 0; i < 120; i++) {
    // A few, then all at once, and some that arrive late.
    const when = i < 98 ? 0.03 + 0.85 * dice() ** 0.75 : 0.85 + 0.45 * dice();
    const length = 0.006 + 0.012 * dice();
    snaps.push([map(repitch(sharp.slice(0, at(0.11)), 1.25 + 1.5 * dice()), (s, t) => s * Math.exp(-t / length)), when, 0.12 + 0.88 * dice() ** 2]);
  }
  return fade(fromOnset(mix(1.45, ...snaps)), 0.0005, 0.1);
}
[11, 23].forEach((seed, version) => save(`bomba_crackle_0${version + 1}`, crackleOf(seed)));

// ---- What burns

const jet = biquad(biquad(load('volcan'), 'lowShelf', 420, 0.7, 5), 'highShelf', 9000, 0.7, -3);
// A little over the 4.6 s it can be seen, so that it still covers them when it plays faster.
save('volcan_chorro', fade(tame(level(cut(jet, 0.95, 5.8), 0.5, 0.5), 7), 0.06, 0.75));

const burning = level(biquad(biquad(cut(jet, 1.3, 4.6), 'high', 350), 'low', 6200, 0.6), 0.12, 0.7);
save('mecha_loop', loop(tame(burning, 5), 0.4));

// Only its sparks, and brighter: right before the bomb goes off.
const sparkling = level(biquad(repitch(cut(jet, 3.6, 5.75), 1.12), 'high', 2200), 0.12, 0.7);
const loudest = sparkling.reduce((max, s) => Math.max(max, Math.abs(s)), 0);
save('mecha_punta_loop', loop(tame(sparkling.map(s => Math.sign(s) * (Math.abs(s) / loudest) ** 1.35), 4), 0.3));

// Nothing left to burn: a puff and it is gone.
save('mecha_apagada', fade(mix(0.5,
  [map(burning.slice(0, at(0.5)), (s, t) => s * Math.exp(-t / 0.07)), 0, 3],
  [map(biquad(biquad(cracker, 'low', 420), 'high', 90), (s, t) => s * Math.exp(-t / 0.05)), 0.02, 0.5]), 0.002, 0.2));

// ---- The rocket

const rocket = biquad(load('canita'), 'high', 60);
const whistle = cut(rocket, 0.462, 1.07);
save('canita_whistle', fade(whistle, 0.004, 0.22));

// Its push without the note, and the air.
// In the recording it stops dead 0.29 seconds in.
const push = fade(biquad(biquad(whistle, 'low', 950), 'low', 1300).slice(0, at(0.29)), 0, 0.2);
const air = biquad(biquad(cut(jet, 2.6, 3.6), 'low', 5200, 0.6), 'high', 300);
save('canita_launch', fade(mix(0.85, [push, 0, 1], [map(air, (s, t) => s * Math.min(1, t / 0.035) * Math.exp(-t / 0.22)), 0, 2.4]), 0.004, 0.35));

// The great one weighs more: deeper, and it keeps pushing for most of the way up.
const thrust = biquad(biquad(biquad(cut(jet, 1.6, 3.7), 'low', 2600, 0.6), 'high', 70), 'lowShelf', 260, 0.7, 6);
save('canita_launch_grande', fade(tame(mix(1.75,
  [biquad(repitch(push, 0.6), 'lowShelf', 220, 0.7, 4), 0, 1.1],
  [map(thrust, (s, t) => s * Math.min(1, t / 0.05) * Math.exp(-t / 0.75)), 0, 5]), 4), 0.004, 0.7));

const crack = fromOnset(cut(rocket, 1.4, 2.5), 0.2);
save('canita_plac_01', fade(tame(crack, 3).slice(0, at(0.95)), 0.0005, 0.45));
save('canita_plac_02', fade(biquad(repitch(tame(crack, 3), 0.95), 'peak', 500, 0.8, 1.5).slice(0, at(0.98)), 0.0005, 0.45));

// ---- The great burst in the sky: a whole bomb, bigger than the one on the ground, and the crackle right behind it

[[0.88, 0.14, 31], [0.84, 0.18, 47], [0.91, 0.21, 59]].forEach(([speed, late, seed], i) => {
  const body = punch(biquad(repitch(bomb, speed), 'lowShelf', 130, 0.7, 3), 42, 0.45);
  // From the other houses, each time further and duller.
  const answer = biquad(biquad(body, 'low', 900, 0.6), 'high', 60);
  // Twenty-seven metres up: no needle right by the ear.
  const sparkle = biquad(biquad(repitch(crackleOf(seed), 0.86), 'low', 4800, 0.6), 'high', 420);
  const burst = mix(3.6, [body, 0, 1], [body, 0.034 + 0.006 * i, 0.38], [map(sparkle, (s, t) => s * Math.exp(-t / 1.2)), late, 1], [biquad(crack, 'low', 3800, 0.6), 0.004, 0.3],
    [answer, 0.29, 0.3], [answer, 0.58 + 0.05 * i, 0.19], [answer, 0.98, 0.11]);
  save(`canita_estallido_0${i + 1}`, fade(press(tame(burst, 4), 1.6), 0.0005, 1.3));
});
