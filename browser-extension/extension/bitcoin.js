// Bitcoin address from a seed: BIP32 -> m/84'/0'/0'/0/0 -> native SegWit (bc1q...), as BIP84 says.
// SHA and HMAC are the browser's. The secp256k1 curve, RIPEMD-160 and Bech32 follow the published standards.
const subtle = globalThis.crypto.subtle;

const P = 2n ** 256n - 2n ** 32n - 977n;
export const N = 0xfffffffffffffffffffffffffffffffebaaedce6af48a03bbfd25e8cd0364141n;
const G = [
  0x79be667ef9dcbbac55a06295ce870b07029bfcdb2dce28d959f2815b16f81798n,
  0x483ada7726a3c4655da4fbfc0e1108a8fd17b448a68554199c47d08ffb10d4b8n,
  1n,
];
const HARD = 0x80000000;
export const BTC_PATH = [84 + HARD, HARD, HARD, 0, 0]; // first address in most Bitcoin wallet apps, Phantom included

const mod = (a) => ((a % P) + P) % P;
const toHex = (bytes) => Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join("");
const toInt = (bytes) => BigInt("0x" + toHex(bytes));
const to32 = (n) => Uint8Array.from(n.toString(16).padStart(64, "0").match(/../g), (h) => parseInt(h, 16));

function inverse(a) {
  let result = 1n, base = mod(a);
  for (let e = P - 2n; e > 0n; e >>= 1n) {
    if (e & 1n) result = mod(result * base);
    base = mod(base * base);
  }
  return result;
}

// Complete addition for y^2 = x^3 + 7 (Renes, Costello, Batina 2016): right for every pair of points.
function add([X1, Y1, Z1], [X2, Y2, Z2]) {
  let t0 = mod(X1 * X2), t1 = mod(Y1 * Y2), t2 = mod(Z1 * Z2);
  const t3 = mod((X1 + Y1) * (X2 + Y2) - t0 - t1);
  const t4 = mod((Y1 + Z1) * (Y2 + Z2) - t1 - t2);
  let Y3 = mod((X1 + Z1) * (X2 + Z2) - t0 - t2);
  t0 = mod(3n * t0);
  t2 = mod(21n * t2);
  const Z = mod(t1 + t2);
  t1 = mod(t1 - t2);
  Y3 = mod(21n * Y3);
  return [mod(t3 * t1 - t4 * Y3), mod(t1 * Z + Y3 * t0), mod(Z * t4 + t0 * t3)];
}

// The public point, as two 32-byte numbers, after proving it lies on the curve.
export function curvePoint(secret) {
  const k = toInt(secret);
  if (secret.length !== 32 || k === 0n || k >= N) throw new Error("Bad key");
  let sum = [0n, 1n, 0n];
  for (let bit = 255n; bit >= 0n; bit--) {
    sum = add(sum, sum);
    const plus = add(sum, G);
    if ((k >> bit) & 1n) sum = plus;
  }
  const z = inverse(sum[2]), x = mod(sum[0] * z), y = mod(sum[1] * z);
  if (mod(y * y) !== mod(x * x * x + 7n)) throw new Error("Key check failed");
  return { x: to32(x), y: to32(y) };
}

// The same point in Bitcoin's 33-byte form.
export function btcPublicKey(secret) {
  const { x, y } = curvePoint(secret);
  return new Uint8Array([y[31] & 1 ? 3 : 2, ...x]);
}

async function hmac512(keyBytes, data) {
  const key = await subtle.importKey("raw", keyBytes, { name: "HMAC", hash: "SHA-512" }, false, ["sign"]);
  return new Uint8Array(await subtle.sign("HMAC", key, data));
}

// BIP32 private key for a path. Ethereum uses it too.
export async function privateKeyFor(seed, path) {
  let node = await hmac512(new TextEncoder().encode("Bitcoin seed"), seed);
  let k = toInt(node.slice(0, 32));
  if (k === 0n || k >= N) throw new Error("This phrase cannot be used. Make another.");
  for (const index of path) {
    const data = new Uint8Array(37);
    data.set(index >= HARD ? [0, ...to32(k)] : btcPublicKey(to32(k)));
    new DataView(data.buffer).setUint32(33, index);
    node = await hmac512(node.slice(32), data);
    const left = toInt(node.slice(0, 32));
    k = (left + k) % N;
    if (left >= N || k === 0n) throw new Error("This phrase cannot be used. Make another.");
  }
  return to32(k);
}

// ---------- RIPEMD-160 ----------

const R1 = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 7, 4, 13, 1, 10, 6, 15, 3, 12, 0, 9, 5, 2, 14, 11, 8, 3, 10, 14, 4, 9, 15, 8, 1, 2, 7, 0, 6, 13, 11, 5, 12, 1, 9, 11, 10, 0, 8, 12, 4, 13, 3, 7, 15, 14, 5, 6, 2, 4, 0, 5, 9, 7, 12, 2, 10, 14, 1, 3, 8, 11, 6, 15, 13];
const R2 = [5, 14, 7, 0, 9, 2, 11, 4, 13, 6, 15, 8, 1, 10, 3, 12, 6, 11, 3, 7, 0, 13, 5, 10, 14, 15, 8, 12, 4, 9, 1, 2, 15, 5, 1, 3, 7, 14, 6, 9, 11, 8, 12, 2, 10, 0, 4, 13, 8, 6, 4, 1, 3, 11, 15, 0, 5, 12, 2, 13, 9, 7, 10, 14, 12, 15, 10, 4, 1, 5, 8, 7, 6, 2, 13, 14, 0, 3, 9, 11];
const S1 = [11, 14, 15, 12, 5, 8, 7, 9, 11, 13, 14, 15, 6, 7, 9, 8, 7, 6, 8, 13, 11, 9, 7, 15, 7, 12, 15, 9, 11, 7, 13, 12, 11, 13, 6, 7, 14, 9, 13, 15, 14, 8, 13, 6, 5, 12, 7, 5, 11, 12, 14, 15, 14, 15, 9, 8, 9, 14, 5, 6, 8, 6, 5, 12, 9, 15, 5, 11, 6, 8, 13, 12, 5, 12, 13, 14, 11, 8, 5, 6];
const S2 = [8, 9, 9, 11, 13, 15, 15, 5, 7, 7, 8, 11, 14, 14, 12, 6, 9, 13, 15, 7, 12, 8, 9, 11, 7, 7, 12, 7, 6, 15, 13, 11, 9, 7, 15, 11, 8, 6, 6, 14, 12, 13, 5, 14, 13, 13, 7, 5, 15, 5, 8, 11, 14, 14, 6, 14, 6, 9, 12, 9, 12, 5, 15, 8, 8, 5, 12, 9, 12, 5, 14, 6, 8, 13, 6, 5, 15, 13, 11, 11];
const K1 = [0, 0x5a827999, 0x6ed9eba1, 0x8f1bbcdc, 0xa953fd4e];
const K2 = [0x50a28be6, 0x5c4dd124, 0x6d703ef3, 0x7a6d76e9, 0];
const rotl = (n, s) => (n << s) | (n >>> (32 - s));
const mix = (round, x, y, z) =>
  round === 0 ? x ^ y ^ z : round === 1 ? (x & y) | (~x & z) : round === 2 ? (x | ~y) ^ z : round === 3 ? (x & z) | (y & ~z) : x ^ (y | ~z);

export function ripemd160(bytes) {
  const padded = new Uint8Array((((bytes.length + 8) >> 6) + 1) * 64);
  padded.set(bytes);
  padded[bytes.length] = 0x80;
  const view = new DataView(padded.buffer);
  view.setUint32(padded.length - 8, bytes.length * 8, true);
  const h = [0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476, 0xc3d2e1f0];
  for (let block = 0; block < padded.length; block += 64) {
    const word = (i) => view.getUint32(block + i * 4, true);
    let [a, b, c, d, e] = h, [A, B, C, D, E] = h;
    for (let i = 0; i < 80; i++) {
      const round = Math.floor(i / 16);
      let t = (rotl((a + mix(round, b, c, d) + word(R1[i]) + K1[round]) | 0, S1[i]) + e) | 0;
      [a, e, d, c, b] = [e, d, rotl(c, 10), b, t];
      t = (rotl((A + mix(4 - round, B, C, D) + word(R2[i]) + K2[round]) | 0, S2[i]) + E) | 0;
      [A, E, D, C, B] = [E, D, rotl(C, 10), B, t];
    }
    const t = (h[1] + c + D) | 0;
    h[1] = (h[2] + d + E) | 0;
    h[2] = (h[3] + e + A) | 0;
    h[3] = (h[4] + a + B) | 0;
    h[4] = (h[0] + b + C) | 0;
    h[0] = t;
  }
  const out = new Uint8Array(20);
  h.forEach((n, i) => new DataView(out.buffer).setUint32(i * 4, n, true));
  return out;
}

// ---------- Bech32 (BIP173) ----------

const CHARSET = "qpzry9x8gf2tvdw0s3jn54khce6mua7l";

function polymod(values) {
  let c = 1;
  for (const v of values) {
    const top = c >>> 25;
    c = ((c & 0x1ffffff) << 5) ^ v;
    [0x3b6a57b2, 0x26508e6d, 0x1ea119fa, 0x3d4233dd, 0x2a1462b3].forEach((g, i) => {
      if ((top >>> i) & 1) c ^= g;
    });
  }
  return c >>> 0;
}

// A version 0 native SegWit address for a 20-byte public key hash.
export function segwitAddress(hash) {
  if (hash.length !== 20) throw new Error("Bad hash length");
  const bits = Array.from(hash, (b) => b.toString(2).padStart(8, "0")).join("");
  const data = [0, ...bits.match(/.{5}/g).map((b) => parseInt(b, 2))];
  const prefix = [3, 3, 0, 2, 3]; // "bc", spread out as the standard says
  const check = polymod([...prefix, ...data, 0, 0, 0, 0, 0, 0]) ^ 1;
  for (let i = 0; i < 6; i++) data.push((check >>> (5 * (5 - i))) & 31);
  if (polymod([...prefix, ...data]) !== 1) throw new Error("Bitcoin address check failed");
  return "bc1" + data.map((d) => CHARSET[d]).join("");
}

export async function bitcoinAddress(seed, path = BTC_PATH) {
  const pub = btcPublicKey(await privateKeyFor(seed, path));
  return segwitAddress(ripemd160(new Uint8Array(await subtle.digest("SHA-256", pub))));
}
