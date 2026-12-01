// Compares the Windows app's key code with independent libraries. Usage: node solana.mjs <Tests.exe>
import { spawnSync } from "node:child_process";
import crypto from "node:crypto";
import { createRequire } from "node:module";
const exe = process.argv[2];
const require = createRequire(import.meta.url);
const bip39 = require("bip39"), hd = require("ed25519-hd-key"), nacl = require("tweetnacl"), bs58 = require("bs58").default ?? require("bs58");
const address = (ph) => bs58.encode(nacl.sign.keyPair.fromSeed(hd.derivePath("m/44'/501'/0'/0'", bip39.mnemonicToSeedSync(ph).toString("hex")).key).publicKey);
const run = (args, input) => { const r = spawnSync(exe, args, { input, encoding: "utf8", maxBuffer: 1e8 }); if (r.status !== 0) console.log(r.stdout.slice(-2000), r.stderr); return r; };
let bad = 0; const check = (c, n) => { if (!c) { bad++; if (bad < 10) console.log("FAIL:", n); } };
const N = 2000, t = Date.now(), made = run(["gen", String(N)]).stdout.trim().split(/\r?\n/).map((l) => l.split("\t"));
console.log(`made ${made.length} wallets in ${((Date.now() - t) / 1000).toFixed(1)}s`);
check(made.length === N && new Set(made.map((m) => m[0])).size === N, "all different");
for (const [ph, ad] of made) { check(ph.split(" ").length === 12 && bip39.validateMnemonic(ph), "valid " + ph); check(address(ph) === ad, "address " + ph); }
const t24 = Date.now(), long = run(["gen", "1500", "24"]).stdout.trim().split(/\r?\n/).map((l) => l.split("\t"));
console.log(`made ${long.length} wallets with 24 words in ${((Date.now() - t24) / 1000).toFixed(1)}s`);
check(long.length === 1500 && new Set(long.map((m) => m[0])).size === 1500, "24: all different");
for (const [ph, ad] of long) { check(ph.split(" ").length === 24 && bip39.validateMnemonic(ph), "24: valid " + ph); check(address(ph) === ad, "24: address " + ph); }
{ const u = {}; for (const [ph] of long) for (const w of ph.split(" ").slice(0, 23)) u[w] = (u[w] ?? 0) + 1; const per = (1500 * 23) / 2048, chi = bip39.wordlists.english.reduce((s, w) => s + ((u[w] ?? 0) - per) ** 2 / per, 0); console.log(`24-word spread: chi-square ${chi.toFixed(0)} for 2047`); check(chi > 1800 && chi < 2300, "24: word spread");
  const bits = Array(256).fill(0); for (const [ph] of long) { const e = Buffer.from(bip39.mnemonicToEntropy(ph), "hex"); for (let i = 0; i < 256; i++) bits[i] += (e[i >> 3] >> (7 - (i & 7))) & 1; } const off = Math.max(...bits.map((b) => Math.abs(b - 750))); console.log(`every one of the 256 random bits varies: furthest from even is ${off} of 1500 (under 100 expected)`); check(off < 100, "24: bits"); }
const used = {}; for (const [ph] of made) for (const w of ph.split(" ").slice(0, 11)) used[w] = (used[w] ?? 0) + 1;
const per = (N * 11) / 2048, chi = bip39.wordlists.english.reduce((s, w) => s + ((used[w] ?? 0) - per) ** 2 / per, 0);
console.log(`word spread: chi-square ${chi.toFixed(0)} for 2047 (expected about 1860 to 2240)`); check(chi > 1800 && chi < 2300, "word spread");
const phrases = []; for (let i = 0; i < 1000; i++) phrases.push(bip39.generateMnemonic([128, 160, 192, 224, 256][i % 5]));
const broken = phrases.slice(0, 300).map((p, i) => { const w = p.split(" "); const a = i % w.length, b = (a + 1) % w.length; [w[a], w[b]] = [w[b], w[a]]; return w.join(" "); });
const all = [...phrases, ...broken], got = run(["check"], all.join("\n") + "\n").stdout.trim().split(/\r?\n/);
all.forEach((p, i) => check(got[i] === (bip39.validateMnemonic(p) ? address(p) : "invalid"), "check " + p));
console.log("compared phrases:", all.length, "of which invalid:", got.filter((g) => g === "invalid").length);
const keys = [...Array(2000)].map(() => crypto.randomBytes(32)); keys.push(Buffer.alloc(32), Buffer.alloc(32, 255), Buffer.from([...Array(31).fill(0), 1]));
const pubs = run(["pub"], keys.map((k) => k.toString("hex")).join("\n") + "\n").stdout.trim().split(/\r?\n/);
const viaOpenssl = (k) => crypto.createPublicKey(crypto.createPrivateKey({ key: Buffer.concat([Buffer.from("302e020100300506032b657004220420", "hex"), k]), format: "der", type: "pkcs8" })).export({ type: "spki", format: "der" }).subarray(-32).toString("hex");
keys.forEach((k, i) => { check(pubs[i] === Buffer.from(nacl.sign.keyPair.fromSeed(k).publicKey).toString("hex"), "nacl key " + i); check(pubs[i] === viaOpenssl(k), "openssl key " + i); });
console.log("compared keys:", keys.length, "(two independent libraries)");
console.log(bad ? `${bad} PROBLEMS` : "ALL MATCH"); process.exit(bad ? 1 : 0);
