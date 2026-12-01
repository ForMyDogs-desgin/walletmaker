# WalletMaker

Makes new Solana, Bitcoin and Ethereum wallets on your own computer. Each wallet gets its own 12 or 24 word seed phrase that you save and keep.

**[Website and download](https://formydogs-desgin.github.io/walletmaker)** · [Releases](https://github.com/ForMyDogs-desgin/walletmaker/releases) · [Privacy policy](https://formydogs-desgin.github.io/walletmaker/privacy.html)

![The WalletMaker window](docs/images/app.png)

> **No outside security expert has reviewed this code yet.** Start with test amounts. For savings, use a hardware wallet that makes its own seed phrase.

## What's here

| Folder | What it is |
|---|---|
| [`windows-app`](windows-app) | The Windows app. C#, no outside libraries, no networking code |
| [`browser-extension`](browser-extension) | The extension for Chrome and Edge. Plain JavaScript, no outside libraries |
| [`docs`](docs) | The website |

## How it works

- **Randomness** comes from the operating system or the browser (`RandomNumberGenerator`, `crypto.getRandomValues`): 128 bits for 12 words, 256 for 24.
- **Seed phrases** follow BIP39, with the official English word list, checked against its published hash.
- **Nothing is kept.** Wallets stay in memory until you save a file or close it.
- **Addresses stay hidden** until the phrase is saved or written down, so nobody can fund a wallet they are about to lose.
- **Saving never replaces a file.** The app reads the file back, and the extension checks its size, before calling it saved.
- **Self-tests** against published answers run before any wallet is made (for Bitcoin and Ethereum in the extension, for everything in the app).

| Coin | Path | Standards |
|---|---|---|
| Solana | `m/44'/501'/0'/0'` | SLIP-0010, Ed25519 |
| Bitcoin | `m/84'/0'/0'/0/0` | BIP32, BIP84, Bech32 (native SegWit) |
| Ethereum | `m/44'/60'/0'/0/0` | BIP32, Keccak-256, EIP-55 |

Each wallet is meant for one coin, with a phrase of its own.

## What could go wrong

- The saved file is **not encrypted**. Anyone or any program that reads it can take everything in those wallets.
- Malware on your computer can see phrases as you make them.
- The curve arithmetic (Ed25519 in the app, secp256k1 in both), Keccak-256 and, in the extension, RIPEMD-160 are written here from the published standards. They are tested against independent libraries but not audited, and are not constant-time, so don't use this code to sign transactions on a server.
- The Windows app is not code-signed yet.

## Check a download

```
Get-FileHash walletmaker-windows-1.6.0.zip
```

must print

```
1B9CB7F3E67DDB1CA7DB677FE5A12760AC8597B62A4E08EB0DF8B4F07010A646
```

## Build it yourself

You need Windows and Python 3. The Windows app uses the C# compiler that comes with Windows.

```
cd windows-app
python build.py
```

```
cd browser-extension
python build.py
```

The build stops if it finds networking code. A build you make won't match the published SHA-256 byte for byte, because the compiler stamps each one differently.

## Test it

```
cd windows-app
python build.py --tests out
out\Tests.exe ui out\ui
```

To compare with independent libraries (needs Node.js):

```
cd tests\compare
npm ci --ignore-scripts
node solana.mjs ..\..\out\Tests.exe
node bitcoin.mjs ..\..\out\Tests.exe
node ethereum.mjs ..\..\out\Tests.exe
node extension.mjs ..\..\..\browser-extension\extension
```

## Reporting a problem

See [SECURITY.md](SECURITY.md). **Never post a seed phrase.**

## License

[MIT](LICENSE). No warranty. Not affiliated with or endorsed by any blockchain, foundation or wallet company.
