// Compares the Windows app's Bitcoin code with independent libraries. Usage: node bitcoin.mjs <Tests.exe>
import { spawnSync } from "node:child_process";
import crypto from "node:crypto";
import { createRequire } from "node:module";
const ref = createRequire(import.meta.url)("./btcref.cjs"), exe = process.argv[2];
let bad = 0, n = 0; const check = (c, m) => { n++; if (!c && ++bad < 10) console.log("FAIL:", m); };
const run = (args, input) => { const r = spawnSync(exe, args, { input, encoding: "utf8", maxBuffer: 1e8 }); if (r.status !== 0) console.log(r.stdout.slice(-800), r.stderr); return r.stdout.trim().split(/\r?\n/); };
const { BIP32Factory } = createRequire(import.meta.url)("bip32"), bip32 = BIP32Factory(ref.ecc), H = 0x80000000;
for (const [words, count] of [[12, 600], [24, 400]]) {
  const t = Date.now(), made = run(["gen", String(count), String(words), "btc"]).map((l) => l.split("\t"));
  check(made.length === count && new Set(made.map((m) => m[0])).size === count, "all different");
  for (const [p, a] of made) { check(p.split(" ").length === words && ref.bip39.validateMnemonic(p), "valid " + p); check(a === ref.a(p), "bitcoinjs " + p); check(a === ref.b(p), "scure " + p); check(a.length === 42 && a.startsWith("bc1q"), "shape"); }
  console.log(`${count} Bitcoin wallets with ${words} words, made in ${((Date.now() - t) / 1000).toFixed(1)}s`);
}
const phrases = [...Array(600)].map((_, i) => ref.bip39.generateMnemonic([128, 256, 160, 192, 224][i % 5])), got = run(["btc"], phrases.join("\n") + "\n");
phrases.forEach((p, i) => check(got[i] === ref.a(p), "phrase " + p));
const N = BigInt("0xfffffffffffffffffffffffffffffffebaaedce6af48a03bbfd25e8cd0364141");
const keys = ["1", "2", "3", (N - 1n).toString(16), (N - 2n).toString(16), (N / 2n).toString(16), (N / 2n + 1n).toString(16), "8".padEnd(64, "0"), "f".repeat(60)].map((k) => k.padStart(64, "0"));
while (keys.length < 1500) { const k = crypto.randomBytes(32).toString("hex"); if (BigInt("0x" + k) < N) keys.push(k); }
const pubs = run(["btcpub"], keys.join("\n") + "\n"); keys.forEach((k, i) => check(pubs[i] === ref.opensslPub(k), "key " + k));
const refused = ["0".repeat(64), N.toString(16), (N + 1n).toString(16), "f".repeat(64)]; run(["btcpub"], refused.join("\n") + "\n").forEach((r, i) => check(r === "refused", "refuses " + refused[i]));
const paths = [...Array(500)].map(() => { const seed = crypto.randomBytes(64), path = [...Array(crypto.randomInt(0, 6))].map(() => crypto.randomInt(0, 2 ** 32)); return { seed, path }; });
run(["btcpath"], paths.map((p) => [p.seed.toString("hex"), ...p.path].join(" ")).join("\n") + "\n").forEach((line, i) => { const [k, pub, ad] = line.split(" "); let node = bip32.fromSeed(paths[i].seed); for (const x of paths[i].path) node = x >= H ? node.deriveHardened(x - H) : node.derive(x); check(k === node.privateKey.toString("hex"), "path key"); check(pub === node.publicKey.toString("hex"), "path pub"); check(ad === ref.bitcoin.payments.p2wpkh({ pubkey: node.publicKey }).address, "path address"); });
const v = run(["btcpath"], ["000102030405060708090a0b0c0d0e0f", "000102030405060708090a0b0c0d0e0f " + H, `000102030405060708090a0b0c0d0e0f ${H} 1 ${H + 2} 2 1000000000`].join("\n") + "\n").map((l) => l.split(" ")[0]);
check(v[0] === "e8f32e723decf4051aefac8e2c93c9c5b214313817cdb01a1494b917c8436b35" && v[1] === "edb2e14f9ee77d26dd93b4ecede8d16ed408ce149b6cd80b0715a2d911a0afea" && v[2] === "471b76e389e528d6de6d816857e012c5455051cad6660850e58372a6c3e6e7c8", "BIP32 published examples");
console.log(`${n} comparisons, ${bad ? bad + " PROBLEMS" : "ALL MATCH"}`); process.exit(bad ? 1 : 0);
