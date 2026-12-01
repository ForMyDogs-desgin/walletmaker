// Wallet creation: BIP39 phrase -> SLIP-0010 key -> Ed25519 address for Solana, or Bitcoin.cs or Ethereum.cs.
// Randomness, SHA, HMAC and PBKDF2 come from Windows and .NET. Ed25519 follows RFC 8032.
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace WalletMakerApp
{
    enum CoinKind { Solana, Bitcoin, Ethereum }

    sealed class Wallet
    {
        public string Name;
        public string Phrase;
        public string Address;
        public CoinKind Kind; // each wallet is for one coin only, with a phrase of its own
        public string Coin { get { return Kind.ToString(); } }
        public bool Safe; // saved to a file or written down
    }

    static class Keys
    {
        const string WordsHash = "2f5eed53a4727b4bf8880d8f3f199efc90e58503646d9ff8eff3a2ed3b24dbda";
        static readonly uint[] PhantomPath = { 44, 501, 0, 0 }; // first account in most Solana wallet apps
        static string[] words;
        static Dictionary<string, int> index;

        public static string[] Words
        {
            get
            {
                if (words != null) return words;
                byte[] raw;
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("words.txt"))
                using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); raw = m.ToArray(); }
                if (Hex(Sha256(raw)) != WordsHash) throw new CryptographicException("The word list is damaged.");
                string[] list = Encoding.ASCII.GetString(raw).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (list.Length != 2048) throw new CryptographicException("The word list is damaged.");
                Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.Ordinal);
                for (int i = 0; i < list.Length; i++) map.Add(list[i], i);
                index = map;
                words = list;
                return words;
            }
        }

        static byte[] Sha256(byte[] data) { using (SHA256 h = SHA256.Create()) return h.ComputeHash(data); }
        static byte[] Sha512(byte[] data) { using (SHA512 h = SHA512.Create()) return h.ComputeHash(data); }
        static byte[] Hmac512(byte[] key, byte[] data) { using (HMACSHA512 h = new HMACSHA512(key)) return h.ComputeHash(data); }

        public static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
        static byte[] Part(byte[] b, int from, int count) { byte[] r = new byte[count]; Buffer.BlockCopy(b, from, r, 0, count); return r; }

        public static string PhraseFromEntropy(byte[] entropy)
        {
            if (entropy.Length < 16 || entropy.Length > 32 || entropy.Length % 4 != 0) throw new ArgumentException("Bad entropy length");
            byte[] check = Sha256(entropy);
            int checkBits = entropy.Length / 4;
            int count = (entropy.Length * 8 + checkBits) / 11;
            string[] chosen = new string[count];
            for (int w = 0; w < count; w++)
            {
                int n = 0;
                for (int bit = w * 11; bit < w * 11 + 11; bit++)
                {
                    int total = entropy.Length * 8;
                    byte from = bit < total ? entropy[bit / 8] : check[(bit - total) / 8];
                    n = (n << 1) | ((from >> (7 - (bit < total ? bit : bit - total) % 8)) & 1);
                }
                chosen[w] = Words[n];
            }
            return string.Join(" ", chosen);
        }

        public static bool IsValidPhrase(string phrase)
        {
            if (phrase == null) return false;
            int size = Words.Length; // makes sure the list is loaded
            string[] parts = phrase.Split(' ');
            if (parts.Length < 12 || parts.Length > 24 || parts.Length % 3 != 0) return false;
            byte[] entropy = new byte[parts.Length / 3 * 4];
            for (int w = 0; w < parts.Length; w++)
            {
                int n;
                if (!index.TryGetValue(parts[w], out n) || n >= size) return false;
                for (int b = 0; b < 11; b++)
                {
                    int bit = w * 11 + b;
                    if (bit < entropy.Length * 8 && ((n >> (10 - b)) & 1) == 1) entropy[bit / 8] |= (byte)(1 << (7 - bit % 8));
                }
            }
            return PhraseFromEntropy(entropy) == phrase;
        }

        public static byte[] SeedFromPhrase(string phrase, string passphrase)
        {
            byte[] password = Encoding.UTF8.GetBytes(phrase.Normalize(NormalizationForm.FormKD));
            byte[] salt = Encoding.UTF8.GetBytes("mnemonic" + passphrase.Normalize(NormalizationForm.FormKD));
            using (Rfc2898DeriveBytes k = new Rfc2898DeriveBytes(password, salt, 2048, HashAlgorithmName.SHA512)) return k.GetBytes(64);
        }

        // SLIP-0010 for Ed25519. Every step is hardened, as the standard requires.
        public static byte[] DeriveKey(byte[] seed, uint[] path)
        {
            byte[] node = Hmac512(Encoding.ASCII.GetBytes("ed25519 seed"), seed);
            foreach (uint step in path)
            {
                uint n = step | 0x80000000u;
                byte[] data = new byte[37];
                Buffer.BlockCopy(node, 0, data, 1, 32);
                data[33] = (byte)(n >> 24); data[34] = (byte)(n >> 16); data[35] = (byte)(n >> 8); data[36] = (byte)n;
                node = Hmac512(Part(node, 32, 32), data);
            }
            return Part(node, 0, 32);
        }

        // ---------- Ed25519 ----------

        static readonly BigInteger P = BigInteger.Pow(2, 255) - 19;
        static readonly BigInteger D = Mod(-121665 * Inverse(121666));
        static readonly Point Base = MakeBase();

        struct Point { public BigInteger X, Y, Z, T; }

        static BigInteger Mod(BigInteger n) { BigInteger r = BigInteger.Remainder(n, P); return r.Sign < 0 ? r + P : r; }
        static BigInteger Inverse(BigInteger n) { return BigInteger.ModPow(Mod(n), P - 2, P); }

        static Point MakeBase()
        {
            Point b = new Point();
            b.X = BigInteger.Parse("15112221349535400772501151409588531511454012693041857206046113283949847762202");
            b.Y = Mod(4 * Inverse(5));
            b.Z = BigInteger.One;
            b.T = Mod(b.X * b.Y);
            return b;
        }

        static Point Add(Point a, Point b)
        {
            BigInteger A = Mod((a.Y - a.X) * (b.Y - b.X)), B = Mod((a.Y + a.X) * (b.Y + b.X));
            BigInteger C = Mod(2 * a.T * b.T * D), Z = Mod(2 * a.Z * b.Z);
            BigInteger E = B - A, F = Z - C, G = Z + C, H = B + A;
            Point r = new Point();
            r.X = Mod(E * F); r.Y = Mod(G * H); r.T = Mod(E * H); r.Z = Mod(F * G);
            return r;
        }

        public static byte[] PublicKey(byte[] secret)
        {
            if (secret.Length != 32) throw new ArgumentException("Bad key length");
            byte[] scalar = Part(Sha512(secret), 0, 32);
            scalar[0] &= 248;
            scalar[31] &= 127;
            scalar[31] |= 64;

            Point sum = new Point(); // the neutral point (0, 1)
            sum.X = BigInteger.Zero; sum.Y = BigInteger.One; sum.Z = BigInteger.One; sum.T = BigInteger.Zero;
            for (int bit = 255; bit >= 0; bit--)
            {
                sum = Add(sum, sum);
                Point with = Add(sum, Base);
                if (((scalar[bit / 8] >> (bit % 8)) & 1) == 1) sum = with;
            }
            BigInteger inverse = Inverse(sum.Z), x = Mod(sum.X * inverse), y = Mod(sum.Y * inverse);

            // The result must lie on the curve: -x^2 + y^2 = 1 + d x^2 y^2
            BigInteger xx = Mod(x * x), yy = Mod(y * y);
            if (Mod(yy - xx) != Mod(1 + D * Mod(xx * yy))) throw new CryptographicException("Key check failed.");

            byte[] little = y.ToByteArray(), result = new byte[32];
            Buffer.BlockCopy(little, 0, result, 0, Math.Min(32, little.Length));
            if (!x.IsEven) result[31] |= 128;
            return result;
        }

        const string Alphabet = "123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";

        public static string Base58(byte[] bytes)
        {
            byte[] little = new byte[bytes.Length + 1]; // the extra zero keeps it positive
            for (int i = 0; i < bytes.Length; i++) little[i] = bytes[bytes.Length - 1 - i];
            BigInteger n = new BigInteger(little);
            StringBuilder s = new StringBuilder();
            while (!n.IsZero)
            {
                BigInteger digit;
                n = BigInteger.DivRem(n, 58, out digit);
                s.Insert(0, Alphabet[(int)digit]);
            }
            for (int i = 0; i < bytes.Length && bytes[i] == 0; i++) s.Insert(0, '1');
            return s.ToString();
        }

        public static string Address(string phrase) { return Address(phrase, PhantomPath); }
        public static string Address(string phrase, uint[] path) { return Base58(PublicKey(DeriveKey(SeedFromPhrase(phrase, ""), path))); }

        // A new wallet: 12 words from 128 random bits, or 24 words from 256. The address is worked out twice from the
        // finished phrase and compared, so a bad one is never handed out.
        public static string AddressFor(string phrase, CoinKind kind)
        {
            switch (kind)
            {
                case CoinKind.Solana: return Address(phrase);
                case CoinKind.Bitcoin: return Bitcoin.Address(SeedFromPhrase(phrase, ""));
                case CoinKind.Ethereum: return Ethereum.Address(SeedFromPhrase(phrase, ""));
                default: throw new ArgumentException("Unknown coin");
            }
        }

        public static Wallet Create(int wordCount, CoinKind kind)
        {
            if (wordCount != 12 && wordCount != 24) throw new ArgumentException("Choose 12 or 24 words.");
            byte[] random = new byte[wordCount == 24 ? 32 : 16];
            using (RandomNumberGenerator g = RandomNumberGenerator.Create()) g.GetBytes(random);
            Wallet w = new Wallet();
            w.Phrase = PhraseFromEntropy(random);
            Array.Clear(random, 0, random.Length);
            w.Kind = kind;
            w.Address = AddressFor(w.Phrase, kind);
            Check(w);
            if (w.Phrase.Split(' ').Length != wordCount) throw new CryptographicException("Phrase check failed.");
            return w;
        }

        public static void Check(Wallet w)
        {
            if (!IsValidPhrase(w.Phrase) || AddressFor(w.Phrase, w.Kind) != w.Address)
                throw new CryptographicException("The seed phrase for " + w.Name + " does not match its address. Do not use this wallet.");
        }

        // Runs when the app opens. If this computer gets any published answer wrong, it refuses to make wallets.
        public static void SelfTest()
        {
            string zeros = "abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about";
            byte[] rfc = new byte[32];
            string secret = "9d61b19deffd5a60ba844af492ec2cc44449c5697b326919703bac031cae7f60";
            for (int i = 0; i < 32; i++) rfc[i] = Convert.ToByte(secret.Substring(i * 2, 2), 16);
            bool good =
                PhraseFromEntropy(new byte[16]) == zeros && IsValidPhrase(zeros) && !IsValidPhrase(zeros.Replace("about", "abandon")) &&
                AddressFor(zeros, CoinKind.Bitcoin) == "bc1qcr8te4kr609gcawutmrza0j4xv80jy8z306fyu" &&
                AddressFor(zeros, CoinKind.Ethereum) == "0x9858EfFD232B4033E47d90003D41EC34EcaEda94" &&
                Hex(PublicKey(rfc)) == "d75a980182b10ab7d54bfed3c964073a0ee172f3daa62325af021a68f707511a" &&
                Address("neither lonely flavor argue grass remind eye tag avocado spot unusual intact") == "5vftMkHL72JaJG6ExQfGAsT2uGVHpRR7oTNUPMs68Y2N";
            if (!good) throw new CryptographicException("The self-test failed on this computer.");
        }
    }
}
