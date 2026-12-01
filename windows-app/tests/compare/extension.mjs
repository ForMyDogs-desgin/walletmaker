// Compares the browser extension's key code with independent libraries. Usage: node extension.mjs <extension folder>
import { createRequire } from "node:module";
import path from "node:path";
import { pathToFileURL } from "node:url";
const require = createRequire(import.meta.url), btc = require("./btcref.cjs"), eth = require("./ethref.cjs");
const bip39 = require("bip39"), hd = require("ed25519-hd-key"), nacl = require("tweetnacl"), bs58 = require("bs58").default ?? require("bs58");
const sol = (p) => bs58.encode(nacl.sign.keyPair.fromSeed(hd.derivePath("m/44'/501'/0'/0'", bip39.mnemonicToSeedSync(p).toString("hex")).key).publicKey);
const W = await import(pathToFileURL(path.resolve(process.argv[2], "wallet.js")));
let n = 0, bad = 0; const seen = new Set(); const check = (c, m) => { n++; if (!c && ++bad < 10) console.log("FAIL:", m); };
for (const [coin, refs] of [[undefined, [sol]], ["btc", [btc.a, btc.b]], ["eth", [eth.a, eth.b]]]) for (const words of [12, 24]) for (let i = 0; i < 250; i++) {
  const w = await W.createWallet(words, coin); seen.add(w.phrase);
  check(w.phrase.split(" ").length === words && bip39.validateMnemonic(w.phrase), "phrase"); for (const ref of refs) check(ref(w.phrase) === w.address, (coin ?? "sol") + " " + w.phrase);
}
check(seen.size === 1500, "every phrase different");
console.log(`${n} comparisons on 1500 wallets, ${bad ? bad + " PROBLEMS" : "ALL MATCH"}`); process.exit(bad ? 1 : 0);
