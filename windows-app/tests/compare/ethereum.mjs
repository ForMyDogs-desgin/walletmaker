// Compares the Windows app's Ethereum code with independent libraries. Usage: node ethereum.mjs <Tests.exe>
import { spawnSync } from "node:child_process";
import crypto from "node:crypto";
import { createRequire } from "node:module";
const ref = createRequire(import.meta.url)("./ethref.cjs"), exe = process.argv[2], H = 0x80000000;
let bad = 0, n = 0; const check = (c, m) => { n++; if (!c && ++bad < 10) console.log("FAIL:", m); };
const run = (args, input) => { const r = spawnSync(exe, args, { input, encoding: "utf8", maxBuffer: 1e8 }); if (r.status !== 0) console.log(r.stdout.slice(-800), r.stderr); return r.stdout.trim().split(/\r?\n/); };
for (const [words, count] of [[12, 600], [24, 400]]) {
  const t = Date.now(), made = run(["gen", String(count), String(words), "eth"]).map((l) => l.split("\t"));
  check(made.length === count && new Set(made.map((m) => m[0])).size === count, "all different");
  for (const [p, a] of made) { check(p.split(" ").length === words && ref.bip39.validateMnemonic(p), "valid " + p); check(a === ref.a(p), "ethers " + p); check(a === ref.b(p), "ethereumjs " + p); check(a.length === 42 && ref.ethers.utils.getAddress(a) === a, "checksum"); }
  console.log(`${count} Ethereum wallets with ${words} words, made in ${((Date.now() - t) / 1000).toFixed(1)}s`);
}
const phrases = [...Array(600)].map((_, i) => ref.bip39.generateMnemonic([128, 256, 160, 192, 224][i % 5])), got = run(["eth"], phrases.join("\n") + "\n"); phrases.forEach((p, i) => check(got[i] === ref.a(p), "phrase " + p));
const data = [...Array(421).keys()].map((k) => crypto.randomBytes(k)); data.push(Buffer.alloc(136), Buffer.alloc(136, 255), Buffer.alloc(135, 255), Buffer.alloc(137, 255), Buffer.alloc(272, 1));
run(["keccak"], data.map((d) => d.toString("hex") || "-").join("\n") + "\n").forEach((h, i) => check(h === ref.keccak(data[i]) && h === ref.keccak2(data[i]), "keccak length " + data[i].length));
const ad = [Buffer.alloc(20), Buffer.alloc(20, 255), ...[...Array(1000)].map(() => crypto.randomBytes(20))]; run(["ethsum"], ad.map((a) => a.toString("hex")).join("\n") + "\n").forEach((s, i) => check(s === ref.ethers.utils.getAddress("0x" + ad[i].toString("hex")), "checksum " + i));
const eips = ["0x5aAeb6053F3E94C9b9A09f33669435E7Ef1BeAed", "0xfB6916095ca1df60bB79Ce92cE3Ea74c37c5d359", "0xdbF03B407c01E7cD3CBea99509d93f8DDDC8C6FB", "0xD1220A0cf47c7B9Be7A2E6BA89F429762e7b9aDb", "0x52908400098527886E0F7030069857D2E4169EE7", "0xde709f2102306220921060314715629080e2fb77"]; run(["ethsum"], eips.map((e) => e.slice(2).toLowerCase()).join("\n") + "\n").forEach((s, i) => check(s === eips[i], "EIP-55 " + eips[i]));
const paths = [...Array(500)].map(() => ({ seed: crypto.randomBytes(64), path: [...Array(crypto.randomInt(0, 6))].map(() => crypto.randomInt(0, 2 ** 32)) }));
run(["ethpath"], paths.map((p) => [p.seed.toString("hex"), ...p.path].join(" ")).join("\n") + "\n").forEach((line, i) => { const [point, a] = line.split(" "); let node = ref.ethers.utils.HDNode.fromSeed(paths[i].seed); for (const x of paths[i].path) node = node.derivePath(x >= H ? `${x - H}'` : `${x}`); const e = crypto.createECDH("secp256k1"); e.setPrivateKey(Buffer.from(node.privateKey.slice(2), "hex")); check(point === e.getPublicKey("hex", "uncompressed").slice(2), "path point"); check(a === node.address, "path address"); });
console.log(`${n} comparisons, ${bad ? bad + " PROBLEMS" : "ALL MATCH"}`); process.exit(bad ? 1 : 0);
