// Ethereum address from a seed: BIP32 -> m/44'/60'/0'/0/0 -> Keccak-256 -> EIP-55 checksummed address.
using System;
using System.Text;

namespace WalletMakerApp
{
    static class Ethereum
    {
        const uint Hard = 0x80000000u;
        static readonly uint[] FirstPath = { 44 + Hard, 60 + Hard, Hard, 0, 0 }; // first account in MetaMask, Phantom and most others

        // ---------- Keccak-256 (the original padding Ethereum uses, not the later SHA-3 one) ----------

        static readonly int[] Rotate = { 0, 1, 62, 28, 27, 36, 44, 6, 55, 20, 3, 10, 43, 25, 39, 41, 45, 15, 21, 8, 18, 2, 61, 56, 14 };
        static readonly ulong[] Round =
        {
            0x0000000000000001, 0x0000000000008082, 0x800000000000808a, 0x8000000080008000, 0x000000000000808b, 0x0000000080000001,
            0x8000000080008081, 0x8000000000008009, 0x000000000000008a, 0x0000000000000088, 0x0000000080008009, 0x000000008000000a,
            0x000000008000808b, 0x800000000000008b, 0x8000000000008089, 0x8000000000008003, 0x8000000000008002, 0x8000000000000080,
            0x000000000000800a, 0x800000008000000a, 0x8000000080008081, 0x8000000000008080, 0x0000000080000001, 0x8000000080008008,
        };

        static ulong Rotl(ulong n, int by) { return by == 0 ? n : (n << by) | (n >> (64 - by)); }

        static void Permute(ulong[] s)
        {
            ulong[] c = new ulong[5], b = new ulong[25];
            foreach (ulong constant in Round)
            {
                for (int x = 0; x < 5; x++) c[x] = s[x] ^ s[x + 5] ^ s[x + 10] ^ s[x + 15] ^ s[x + 20];
                for (int x = 0; x < 5; x++)
                {
                    ulong d = c[(x + 4) % 5] ^ Rotl(c[(x + 1) % 5], 1);
                    for (int y = 0; y < 25; y += 5) s[x + y] ^= d;
                }
                for (int x = 0; x < 5; x++)
                    for (int y = 0; y < 5; y++)
                        b[y + 5 * ((2 * x + 3 * y) % 5)] = Rotl(s[x + 5 * y], Rotate[x + 5 * y]);
                for (int y = 0; y < 25; y += 5)
                    for (int x = 0; x < 5; x++)
                        s[x + y] = b[x + y] ^ (~b[(x + 1) % 5 + y] & b[(x + 2) % 5 + y]);
                s[0] ^= constant;
            }
        }

        public static byte[] Keccak256(byte[] data)
        {
            const int Rate = 136;
            byte[] padded = new byte[(data.Length / Rate + 1) * Rate];
            Buffer.BlockCopy(data, 0, padded, 0, data.Length);
            padded[data.Length] ^= 0x01;
            padded[padded.Length - 1] ^= 0x80;
            ulong[] state = new ulong[25];
            for (int block = 0; block < padded.Length; block += Rate)
            {
                for (int i = 0; i < Rate; i++) state[i / 8] ^= (ulong)padded[block + i] << (8 * (i % 8));
                Permute(state);
            }
            byte[] result = new byte[32];
            for (int i = 0; i < 32; i++) result[i] = (byte)(state[i / 8] >> (8 * (i % 8)));
            return result;
        }

        // EIP-55: the capital letters are a checksum, so a mistyped address is noticed.
        public static string ChecksumAddress(byte[] address)
        {
            if (address.Length != 20) throw new ArgumentException("Bad address length");
            string lower = Keys.Hex(address), hash = Keys.Hex(Keccak256(Encoding.ASCII.GetBytes(lower)));
            StringBuilder s = new StringBuilder("0x");
            for (int i = 0; i < 40; i++) s.Append(Convert.ToInt32(hash.Substring(i, 1), 16) >= 8 ? char.ToUpperInvariant(lower[i]) : lower[i]);
            return s.ToString();
        }

        public static string Address(byte[] seed) { return Address(seed, FirstPath); }
        public static string Address(byte[] seed, uint[] path)
        {
            byte[] hash = Keccak256(Bitcoin.CurvePoint(Bitcoin.PrivateKey(seed, path))), last = new byte[20];
            Buffer.BlockCopy(hash, 12, last, 0, 20);
            return ChecksumAddress(last);
        }
    }
}
