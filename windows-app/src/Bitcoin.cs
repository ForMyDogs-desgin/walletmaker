// Bitcoin address from a seed: BIP32 -> m/84'/0'/0'/0/0 -> native SegWit (bc1q...), as BIP84 says.
// SHA, HMAC and RIPEMD-160 come from .NET. The secp256k1 curve and Bech32 follow the published standards.
using System;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace WalletMakerApp
{
    static class Bitcoin
    {
        const uint Hard = 0x80000000u;
        static readonly uint[] FirstPath = { 84 + Hard, Hard, Hard, 0, 0 }; // first address in most Bitcoin wallet apps, Phantom included
        static readonly BigInteger P = BigInteger.Pow(2, 256) - BigInteger.Pow(2, 32) - 977;
        static readonly BigInteger N = FromHex("fffffffffffffffffffffffffffffffebaaedce6af48a03bbfd25e8cd0364141");
        static readonly Point G = new Point(
            FromHex("79be667ef9dcbbac55a06295ce870b07029bfcdb2dce28d959f2815b16f81798"),
            FromHex("483ada7726a3c4655da4fbfc0e1108a8fd17b448a68554199c47d08ffb10d4b8"), BigInteger.One);

        struct Point
        {
            public BigInteger X, Y, Z;
            public Point(BigInteger x, BigInteger y, BigInteger z) { X = x; Y = y; Z = z; }
        }

        static BigInteger FromHex(string hex) { return BigInteger.Parse("0" + hex, System.Globalization.NumberStyles.HexNumber); }
        static BigInteger Mod(BigInteger n) { BigInteger r = BigInteger.Remainder(n, P); return r.Sign < 0 ? r + P : r; }

        static BigInteger ToInt(byte[] b, int from, int count)
        {
            byte[] little = new byte[count + 1]; // the extra zero keeps it positive
            for (int i = 0; i < count; i++) little[i] = b[from + count - 1 - i];
            return new BigInteger(little);
        }

        static byte[] To32(BigInteger n)
        {
            byte[] little = n.ToByteArray(), big = new byte[32];
            for (int i = 0; i < little.Length && i < 32; i++) big[31 - i] = little[i];
            return big;
        }

        static byte[] Hmac512(byte[] key, byte[] data) { using (HMACSHA512 h = new HMACSHA512(key)) return h.ComputeHash(data); }

        // Complete addition for y^2 = x^3 + 7 (Renes, Costello, Batina 2016): right for every pair of points.
        static Point Add(Point a, Point b)
        {
            BigInteger t0 = Mod(a.X * b.X), t1 = Mod(a.Y * b.Y), t2 = Mod(a.Z * b.Z);
            BigInteger t3 = Mod((a.X + a.Y) * (b.X + b.Y) - t0 - t1);
            BigInteger t4 = Mod((a.Y + a.Z) * (b.Y + b.Z) - t1 - t2);
            BigInteger y = Mod((a.X + a.Z) * (b.X + b.Z) - t0 - t2);
            t0 = Mod(3 * t0);
            t2 = Mod(21 * t2);
            BigInteger z = Mod(t1 + t2);
            t1 = Mod(t1 - t2);
            y = Mod(21 * y);
            return new Point(Mod(t3 * t1 - t4 * y), Mod(t1 * z + y * t0), Mod(z * t4 + t0 * t3));
        }

        // The public point as 64 bytes, after proving it lies on the curve.
        public static byte[] CurvePoint(byte[] secret)
        {
            if (secret.Length != 32) throw new ArgumentException("Bad key");
            BigInteger k = ToInt(secret, 0, 32);
            if (k.IsZero || k >= N) throw new ArgumentException("Bad key");
            Point sum = new Point(BigInteger.Zero, BigInteger.One, BigInteger.Zero);
            for (int bit = 255; bit >= 0; bit--)
            {
                sum = Add(sum, sum);
                Point plus = Add(sum, G);
                if (((secret[31 - bit / 8] >> (bit % 8)) & 1) == 1) sum = plus;
            }
            BigInteger inverse = BigInteger.ModPow(sum.Z, P - 2, P), x = Mod(sum.X * inverse), y = Mod(sum.Y * inverse);
            if (Mod(y * y) != Mod(x * x * x + 7)) throw new CryptographicException("Key check failed.");
            byte[] result = new byte[64];
            Buffer.BlockCopy(To32(x), 0, result, 0, 32);
            Buffer.BlockCopy(To32(y), 0, result, 32, 32);
            return result;
        }

        // The same point in Bitcoin's 33-byte form.
        public static byte[] PublicKey(byte[] secret)
        {
            byte[] point = CurvePoint(secret), result = new byte[33];
            result[0] = (byte)((point[63] & 1) == 0 ? 2 : 3);
            Buffer.BlockCopy(point, 0, result, 1, 32);
            return result;
        }

        // BIP32 private key for a path. Ethereum uses it too.
        public static byte[] PrivateKey(byte[] seed, uint[] path)
        {
            byte[] node = Hmac512(Encoding.ASCII.GetBytes("Bitcoin seed"), seed);
            BigInteger k = ToInt(node, 0, 32);
            if (k.IsZero || k >= N) throw new CryptographicException("This phrase cannot be used. Make another.");
            foreach (uint index in path)
            {
                byte[] data = new byte[37], chain = new byte[32];
                if (index >= Hard) Buffer.BlockCopy(To32(k), 0, data, 1, 32);
                else Buffer.BlockCopy(PublicKey(To32(k)), 0, data, 0, 33);
                data[33] = (byte)(index >> 24); data[34] = (byte)(index >> 16); data[35] = (byte)(index >> 8); data[36] = (byte)index;
                Buffer.BlockCopy(node, 32, chain, 0, 32);
                node = Hmac512(chain, data);
                BigInteger left = ToInt(node, 0, 32);
                k = (left + k) % N;
                if (left >= N || k.IsZero) throw new CryptographicException("This phrase cannot be used. Make another.");
            }
            return To32(k);
        }

        // ---------- Bech32 (BIP173) ----------

        const string Charset = "qpzry9x8gf2tvdw0s3jn54khce6mua7l";
        static readonly uint[] Generator = { 0x3b6a57b2, 0x26508e6d, 0x1ea119fa, 0x3d4233dd, 0x2a1462b3 };
        static readonly int[] Prefix = { 3, 3, 0, 2, 3 }; // "bc", spread out as the standard says

        static uint Polymod(int[] data)
        {
            uint c = 1;
            for (int n = 0; n < Prefix.Length + data.Length; n++)
            {
                uint top = c >> 25;
                c = ((c & 0x1ffffff) << 5) ^ (uint)(n < Prefix.Length ? Prefix[n] : data[n - Prefix.Length]);
                for (int i = 0; i < 5; i++) if (((top >> i) & 1) == 1) c ^= Generator[i];
            }
            return c;
        }

        // A version 0 native SegWit address for a 20-byte public key hash.
        public static string SegwitAddress(byte[] hash)
        {
            if (hash.Length != 20) throw new ArgumentException("Bad hash length");
            int[] data = new int[1 + 32 + 6]; // version, hash, checksum
            for (int bit = 0; bit < 160; bit++)
                data[1 + bit / 5] = (data[1 + bit / 5] << 1) | ((hash[bit / 8] >> (7 - bit % 8)) & 1);
            uint check = Polymod(data) ^ 1;
            for (int i = 0; i < 6; i++) data[33 + i] = (int)((check >> (5 * (5 - i))) & 31);
            if (Polymod(data) != 1) throw new CryptographicException("Bitcoin address check failed.");
            StringBuilder s = new StringBuilder("bc1");
            foreach (int d in data) s.Append(Charset[d]);
            return s.ToString();
        }

        public static byte[] Hash160(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            using (RIPEMD160 ripe = RIPEMD160.Create())
                return ripe.ComputeHash(sha.ComputeHash(data));
        }

        public static string Address(byte[] seed) { return Address(seed, FirstPath); }
        public static string Address(byte[] seed, uint[] path) { return SegwitAddress(Hash160(PublicKey(PrivateKey(seed, path)))); }
    }
}
