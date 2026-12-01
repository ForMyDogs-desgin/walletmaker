// Independent Bitcoin libraries, used only for comparison in tests.
const crypto = require("crypto"), r = require;
const bip39 = r("bip39"), { BIP32Factory } = r("bip32"), ecc = r("tiny-secp256k1"), bitcoin = r("bitcoinjs-lib");
const { HDKey } = r("@scure/bip32"), scure = r("@scure/btc-signer");
const bip32 = BIP32Factory(ecc), P = "m/84'/0'/0'/0/0";
const a = (phrase, p = P) => bitcoin.payments.p2wpkh({ pubkey: bip32.fromSeed(bip39.mnemonicToSeedSync(phrase)).derivePath(p).publicKey }).address;
const b = (phrase, p = P) => scure.p2wpkh(HDKey.fromMasterSeed(bip39.mnemonicToSeedSync(phrase)).derive(p).publicKey).address;
const opensslPub = (hex) => { const e = crypto.createECDH("secp256k1"); e.setPrivateKey(Buffer.from(hex, "hex")); return e.getPublicKey("hex", "compressed"); };
module.exports = { bip39, a, b, opensslPub, ecc, bitcoin, ripemd: (buf) => crypto.createHash("ripemd160").update(buf).digest("hex") };
if (require.main === module) {
  const p = "abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about";
  console.log("bitcoinjs:", a(p)); console.log("scure    :", b(p)); console.log("BIP84    : bc1qcr8te4kr609gcawutmrza0j4xv80jy8z306fyu");
  console.log("openssl  :", opensslPub("1".padStart(64, "0"))); console.log("ripemd   :", module.exports.ripemd(Buffer.alloc(0)));
}
