// Independent Ethereum libraries, used only for comparison in tests.
const r = require;
const bip39 = r("bip39"), { ethers } = r("ethers"), util = r("ethereumjs-util"), { HDKey } = r("@scure/bip32"), { keccak_256 } = r("@noble/hashes/sha3"), { secp256k1 } = r("@noble/curves/secp256k1");
const P = "m/44'/60'/0'/0/0";
const a = (phrase, p = P) => ethers.utils.HDNode.fromSeed(bip39.mnemonicToSeedSync(phrase)).derivePath(p).address;
const b = (phrase, p = P) => util.toChecksumAddress("0x" + util.pubToAddress(Buffer.from(secp256k1.ProjectivePoint.fromHex(HDKey.fromMasterSeed(bip39.mnemonicToSeedSync(phrase)).derive(p).publicKey).toRawBytes(false).slice(1))).toString("hex"));
module.exports = { bip39, a, b, ethers, util, HDKey, keccak: (x) => Buffer.from(keccak_256(x)).toString("hex"), keccak2: (x) => ethers.utils.keccak256(x).slice(2) };
if (require.main === module) { const p = "abandon ".repeat(11) + "about"; console.log("ethers        :", a(p)); console.log("ethereumjs    :", b(p)); console.log("keccak('')    :", module.exports.keccak(Buffer.alloc(0)), module.exports.keccak2(Buffer.alloc(0))); }
