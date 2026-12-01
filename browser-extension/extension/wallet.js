// Wallet creation: BIP39 phrase -> SLIP-0010 key -> Ed25519 address for Solana, or bitcoin.js or ethereum.js.
// Uses only the browser's built-in cryptography.
import { WORDS } from "./wordlist.js";
import { bitcoinAddress } from "./bitcoin.js";
import { ethereumAddress } from "./ethereum.js";

const subtle = globalThis.crypto.subtle;
const utf8 = new TextEncoder();
const WORD_INDEX = new Map(WORDS.map((w, i) => [w, i]));

// The path Phantom uses for the first account of a recovery phrase.
export const PATH = [44, 501, 0, 0];

async function sha256(bytes) {
  return new Uint8Array(await subtle.digest("SHA-256", bytes));
}

async function hmac512(keyBytes, data) {
  const key = await subtle.importKey("raw", keyBytes, { name: "HMAC", hash: "SHA-512" }, false, ["sign"]);
  return new Uint8Array(await subtle.sign("HMAC", key, data));
}

const toBits = (bytes) => Array.from(bytes, (b) => b.toString(2).padStart(8, "0")).join("");

export async function phraseFromEntropy(entropy) {
  if (![16, 20, 24, 28, 32].includes(entropy.length)) throw new Error("Bad entropy length");
  const checkBits = entropy.length / 4;
  const bits = toBits(entropy) + toBits(await sha256(entropy)).slice(0, checkBits);
  return bits.match(/.{11}/g).map((b) => WORDS[parseInt(b, 2)]).join(" ");
}

export async function isValidPhrase(phrase) {
  if (typeof phrase !== "string") return false;
  const words = phrase.split(" ");
  if (![12, 15, 18, 21, 24].includes(words.length)) return false;
  if (!words.every((w) => WORD_INDEX.has(w))) return false;
  const bits = words.map((w) => WORD_INDEX.get(w).toString(2).padStart(11, "0")).join("");
  const entropyBits = (bits.length * 32) / 33;
  const entropy = Uint8Array.from(bits.slice(0, entropyBits).match(/.{8}/g), (b) => parseInt(b, 2));
  return (await phraseFromEntropy(entropy)) === phrase;
}

export async function seedFromPhrase(phrase, passphrase = "") {
  const key = await subtle.importKey("raw", utf8.encode(phrase.normalize("NFKD")), "PBKDF2", false, ["deriveBits"]);
  const salt = utf8.encode("mnemonic" + passphrase.normalize("NFKD"));
  return new Uint8Array(await subtle.deriveBits({ name: "PBKDF2", hash: "SHA-512", salt, iterations: 2048 }, key, 512));
}

// SLIP-0010 for Ed25519. Every step is hardened, as the standard requires.
export async function deriveKey(seed, path) {
  let node = await hmac512(utf8.encode("ed25519 seed"), seed);
  for (const index of path) {
    const data = new Uint8Array(37);
    data.set(node.slice(0, 32), 1);
    new DataView(data.buffer).setUint32(33, (index | 0x80000000) >>> 0);
    node = await hmac512(node.slice(32), data);
  }
  return node.slice(0, 32);
}

const PKCS8_PREFIX = [0x30, 0x2e, 2, 1, 0, 0x30, 5, 6, 3, 0x2b, 0x65, 0x70, 4, 0x22, 4, 0x20];

// Returns the 32-byte public key, after proving it matches by signing and verifying.
export async function publicKey(secret) {
  const pkcs8 = new Uint8Array([...PKCS8_PREFIX, ...secret]);
  const priv = await subtle.importKey("pkcs8", pkcs8, { name: "Ed25519" }, true, ["sign"]);
  const { x } = await subtle.exportKey("jwk", priv);
  const pub = Uint8Array.from(atob(x.replace(/-/g, "+").replace(/_/g, "/")), (c) => c.charCodeAt(0));
  const pubKey = await subtle.importKey("raw", pub, { name: "Ed25519" }, false, ["verify"]);
  const message = globalThis.crypto.getRandomValues(new Uint8Array(32));
  const signature = await subtle.sign("Ed25519", priv, message);
  if (pub.length !== 32 || !(await subtle.verify("Ed25519", pubKey, signature, message))) {
    throw new Error("Key check failed");
  }
  return pub;
}

const B58 = "123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";

export function base58(bytes) {
  let n = 0n;
  for (const b of bytes) n = n * 256n + BigInt(b);
  let out = "";
  for (; n > 0n; n /= 58n) out = B58[Number(n % 58n)] + out;
  for (const b of bytes) {
    if (b !== 0) break;
    out = "1" + out;
  }
  return out;
}

export async function addressFromPhrase(phrase, path = PATH) {
  return base58(await publicKey(await deriveKey(await seedFromPhrase(phrase), path)));
}

// Before the first Bitcoin address, this computer must get a published answer right (BIP84).
let bitcoinReady = null;
async function bitcoinSelfTest() {
  const seed = await seedFromPhrase("abandon ".repeat(11) + "about");
  if ((await bitcoinAddress(seed)) !== "bc1qcr8te4kr609gcawutmrza0j4xv80jy8z306fyu") {
    throw new Error("The Bitcoin self-test failed on this computer, so it will not make Bitcoin wallets here.");
  }
}

// The same for Ethereum.
let ethereumReady = null;
async function ethereumSelfTest() {
  const seed = await seedFromPhrase("abandon ".repeat(11) + "about");
  if ((await ethereumAddress(seed)) !== "0x9858EfFD232B4033E47d90003D41EC34EcaEda94") {
    throw new Error("The Ethereum self-test failed on this computer, so it will not make Ethereum wallets here.");
  }
}

// A wallet is for one coin only: "btc", "eth", or Solana when there is no coin.
export async function addressFor(phrase, coin) {
  if (coin === undefined) return addressFromPhrase(phrase);
  if (coin === "eth") {
    await (ethereumReady ??= ethereumSelfTest());
    return ethereumAddress(await seedFromPhrase(phrase));
  }
  if (coin !== "btc") throw new Error("Unknown coin");
  await (bitcoinReady ??= bitcoinSelfTest());
  return bitcoinAddress(await seedFromPhrase(phrase));
}

// A new wallet: 12 words from 128 random bits, or 24 words from 256. It is rebuilt from the finished
// phrase and compared before being returned, so a bad one is never handed out.
export async function createWallet(words = 12, coin) {
  if (words !== 12 && words !== 24) throw new Error("Choose 12 or 24 words.");
  const phrase = await phraseFromEntropy(globalThis.crypto.getRandomValues(new Uint8Array(words === 24 ? 32 : 16)));
  if (phrase.split(" ").length !== words || !(await isValidPhrase(phrase))) throw new Error("Phrase check failed");
  const address = await addressFor(phrase, coin);
  if ((await addressFor(phrase, coin)) !== address) throw new Error("Address check failed");
  return coin ? { phrase, address, coin } : { phrase, address };
}
