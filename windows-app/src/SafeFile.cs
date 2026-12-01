// Saves the text file. Never replaces a file, and reads the result back, so "saved" is
// only ever said when every byte is really there.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace WalletMakerApp
{
    static class SafeFile
    {
        public static string NewName() { return "wallets-PRIVATE-" + DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss-fff") + ".txt"; }

        public static string Text(IList<Wallet> wallets)
        {
            StringBuilder s = new StringBuilder();
            s.Append("PRIVATE: anyone who reads the seed phrases below can take everything in these wallets.\r\n");
            foreach (Wallet w in wallets)
                s.Append("\r\n").Append(w.Name).Append("\r\n").Append(w.Coin).Append(" address: ").Append(w.Address).Append("\r\nSeed phrase: ").Append(w.Phrase).Append("\r\n");
            return s.ToString();
        }

        // Returns the path, or null if the user cancelled.
        public static string Save(string text, Func<string, string> askWhere, Action<string> tell)
        {
            byte[] mark = new UTF8Encoding(true).GetPreamble(), body = new UTF8Encoding(false).GetBytes(text);
            byte[] bytes = new byte[mark.Length + body.Length];
            Buffer.BlockCopy(mark, 0, bytes, 0, mark.Length);
            Buffer.BlockCopy(body, 0, bytes, mark.Length, body.Length);

            while (true)
            {
                string path = askWhere(NewName());
                if (path == null) return null;
                if (File.Exists(path))
                {
                    tell("That file already exists, and it may hold other wallets. Choose a different name.");
                    continue;
                }
                bool created = false;
                try
                {
                    using (FileStream f = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                    {
                        created = true;
                        f.Write(bytes, 0, bytes.Length);
                        f.Flush(true);
                    }
                    Verify(path, bytes);
                    return path;
                }
                catch
                {
                    if (created) try { File.Delete(path); } catch (Exception) { }
                    throw;
                }
            }
        }

        public static void Verify(string path, byte[] want)
        {
            byte[] back = File.ReadAllBytes(path);
            bool same = back.Length == want.Length;
            for (int i = 0; same && i < want.Length; i++) same = back[i] == want[i];
            if (!same) throw new IOException("The saved file is not complete.");
        }
    }
}
