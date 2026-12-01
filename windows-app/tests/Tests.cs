// Tests for WalletMaker. Compiled into its own program, never into the app.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WalletMakerApp
{
    sealed class FakePrompts : IPrompts
    {
        public Queue<string> Where = new Queue<string>();
        public List<string> Told = new List<string>(), Asked = new List<string>();
        public bool Answer;
        public string Copied, Folder;
        public Action<Wallet> OnPhrase = delegate { };
        public Action OnAskWhere = delegate { };
        public string AskWhere(IWin32Window o, string name)
        {
            OnAskWhere();
            string a = Where.Count > 0 ? Where.Dequeue() : "default";
            return a == "cancel" ? null : a == "default" ? Path.Combine(Folder, name) : a;
        }
        public void Tell(IWin32Window o, string t) { Told.Add(t); }
        public bool Confirm(IWin32Window o, string t) { Asked.Add(t); return Answer; }
        public void ShowPhrase(IWin32Window o, Wallet w) { OnPhrase(w); }
        public void Copy(string t) { Copied = t; }
    }

    static class Tests
    {
        static int pass, fail;
        static void Ok(bool good, string name) { if (good) pass++; else { fail++; Console.WriteLine("FAIL: " + name); } }
        static void Throws(Action a, string name) { try { a(); } catch (Exception) { Ok(true, name); return; } Ok(false, name); }
        static byte[] Bytes(string hex) { return Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray(); }

        [STAThread]
        static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            if (args[0] == "gen")
            {
                for (int i = 0; i < int.Parse(args[1]); i++) { Wallet w = Keys.Create(args.Length > 2 ? int.Parse(args[2]) : 12, args.Length > 3 ? (args[3] == "btc" ? CoinKind.Bitcoin : CoinKind.Ethereum) : CoinKind.Solana); Console.WriteLine(w.Phrase + "\t" + w.Address); }
                return 0;
            }
            if (args[0] == "check") // reads phrases, prints validity and address
            {
                string line;
                while ((line = Console.ReadLine()) != null) Console.WriteLine(Keys.IsValidPhrase(line) ? Keys.Address(line) : "invalid");
                return 0;
            }
            if (args[0] == "btc") // reads phrases, prints Bitcoin addresses
            {
                string line;
                while ((line = Console.ReadLine()) != null) Console.WriteLine(Keys.IsValidPhrase(line) ? Keys.AddressFor(line, CoinKind.Bitcoin) : "invalid");
                return 0;
            }
            if (args[0] == "eth") // reads phrases, prints Ethereum addresses
            {
                string line;
                while ((line = Console.ReadLine()) != null) Console.WriteLine(Keys.IsValidPhrase(line) ? Keys.AddressFor(line, CoinKind.Ethereum) : "invalid");
                return 0;
            }
            if (args[0] == "keccak") // reads data in hex ("-" for none), prints the hash
            {
                string line;
                while ((line = Console.ReadLine()) != null) Console.WriteLine(Keys.Hex(Ethereum.Keccak256(line == "-" ? new byte[0] : Bytes(line))));
                return 0;
            }
            if (args[0] == "ethsum") // reads 20-byte addresses in hex, prints them with their checksum
            {
                string line;
                while ((line = Console.ReadLine()) != null) Console.WriteLine(Ethereum.ChecksumAddress(Bytes(line)));
                return 0;
            }
            if (args[0] == "ethpath") // reads "seed path path...", prints the 64-byte point and the address
            {
                string line;
                while ((line = Console.ReadLine()) != null) { string[] f = line.Split(' '); uint[] path = f.Skip(1).Select(x => uint.Parse(x)).ToArray(); Console.WriteLine(Keys.Hex(Bitcoin.CurvePoint(Bitcoin.PrivateKey(Bytes(f[0]), path))) + " " + Ethereum.Address(Bytes(f[0]), path)); }
                return 0;
            }
            if (args[0] == "btcpath") // reads "seed path path...", prints private key, public key, address
            {
                string line;
                while ((line = Console.ReadLine()) != null) { string[] f = line.Split(' '); uint[] path = f.Skip(1).Select(x => uint.Parse(x)).ToArray(); byte[] k = Bitcoin.PrivateKey(Bytes(f[0]), path); Console.WriteLine(Keys.Hex(k) + " " + Keys.Hex(Bitcoin.PublicKey(k)) + " " + Bitcoin.Address(Bytes(f[0]), path)); }
                return 0;
            }
            if (args[0] == "btcpub") // reads secret keys in hex, prints public keys
            {
                string line;
                while ((line = Console.ReadLine()) != null) { try { Console.WriteLine(Keys.Hex(Bitcoin.PublicKey(Bytes(line)))); } catch (ArgumentException) { Console.WriteLine("refused"); } }
                return 0;
            }
            if (args[0] == "pub") // reads secret keys in hex, prints public keys
            {
                string line;
                while ((line = Console.ReadLine()) != null) Console.WriteLine(Keys.Hex(Keys.PublicKey(Bytes(line))));
                return 0;
            }
            if (args[0] == "vectors") // entropy, phrase, seed per line
            {
                foreach (string line in File.ReadAllLines(args[1]))
                {
                    string[] f = line.Split('\t');
                    Ok(Keys.PhraseFromEntropy(Bytes(f[0])) == f[1], "phrase " + f[0]);
                    Ok(Keys.IsValidPhrase(f[1]), "valid " + f[0]);
                    Ok(Keys.Hex(Keys.SeedFromPhrase(f[1], "TREZOR")) == f[2], "seed " + f[0]);
                }
                byte[] s = Bytes("000102030405060708090a0b0c0d0e0f");
                Ok(Keys.Hex(Keys.DeriveKey(s, new uint[0])) == "2b4be7f19ee27bbf30c667b642d5f4aa69fd169872f8fc3059c08ebae2eb19e7", "slip10 m");
                Ok(Keys.Hex(Keys.DeriveKey(s, new uint[] { 0 })) == "68e0fe46dfb67e368c75379acec591dad19df3cde26e63b93a8e704f1dade7a3", "slip10 0");
                Ok(Keys.Hex(Keys.DeriveKey(s, new uint[] { 0, 1, 2, 2, 1000000000 })) == "8f94d394a8e8fd6b1bc2f3f49f5c47e385281d5c17e65324b0f62483e37e8793", "slip10 long");
                string sol = "neither lonely flavor argue grass remind eye tag avocado spot unusual intact";
                Ok(Keys.Address(sol) == "5vftMkHL72JaJG6ExQfGAsT2uGVHpRR7oTNUPMs68Y2N", "solana 0");
                Ok(Keys.Address(sol, new uint[] { 44, 501, 1, 0 }) == "GcXbfQ5yY3uxCyBNDPBbR5FjumHf89E7YHXuULfGDBBv", "solana 1");
                foreach (string bad in new[] { null, "", "abandon", sol + " intact", sol.ToUpperInvariant(), sol.Replace("intact", "zoo"), sol.Replace("intact", "nope"), " " + sol, sol + " ", sol.Replace(" ", "  ") }) Ok(!Keys.IsValidPhrase(bad), "rejects " + bad);
                foreach (int n in new[] { 0, -1, 1, 11, 13, 15, 18, 21, 23, 25, 48 }) Throws(() => Keys.Create(n, CoinKind.Solana), "refuses " + n + " words");
                foreach (int n in new[] { 12, 24 }) { Wallet x = Keys.Create(n, CoinKind.Solana); Ok(x.Phrase.Split(' ').Length == n && Keys.IsValidPhrase(x.Phrase), n + " words"); string[] q = x.Phrase.Split(' '); Ok(!Keys.IsValidPhrase(string.Join(" ", q.Take(n - 1))), "a missing word is caught"); }
                Wallet w = Keys.Create(12, CoinKind.Solana); Keys.Check(w); w.Address = Keys.Create(24, CoinKind.Solana).Address; Throws(() => Keys.Check(w), "wrong address is caught");
                w = Keys.Create(24, CoinKind.Solana); w.Phrase = sol; Throws(() => Keys.Check(w), "wrong phrase is caught");
                Throws(() => Keys.PublicKey(new byte[31]), "short key refused");
                Wallet bt = Keys.Create(12, CoinKind.Bitcoin); Keys.Check(bt); Ok(bt.Kind == CoinKind.Bitcoin && bt.Coin == "Bitcoin" && bt.Address.StartsWith("bc1q") && bt.Address.Length == 42, "a Bitcoin wallet");
                bt.Kind = CoinKind.Solana; Throws(() => Keys.Check(bt), "a Bitcoin address is never taken for Solana"); Wallet so = Keys.Create(12, CoinKind.Solana); Ok(so.Kind != CoinKind.Bitcoin && so.Coin == "Solana", "a Solana wallet"); so.Kind = CoinKind.Bitcoin; Throws(() => Keys.Check(so), "a Solana address is never taken for Bitcoin");
                Wallet et = Keys.Create(24, CoinKind.Ethereum); Keys.Check(et); Ok(et.Coin == "Ethereum" && et.Address.StartsWith("0x") && et.Address.Length == 42, "an Ethereum wallet"); foreach (CoinKind other in new[] { CoinKind.Solana, CoinKind.Bitcoin }) { et.Kind = other; Throws(() => Keys.Check(et), "an Ethereum address is never taken for " + other); } Throws(() => Keys.Create(12, (CoinKind)7), "unknown coin refused"); foreach (int len in new[] { 0, 19, 21 }) Throws(() => Ethereum.ChecksumAddress(new byte[len]), "bad address length refused");
                Throws(() => Bitcoin.SegwitAddress(new byte[19]), "short hash refused"); Throws(() => Bitcoin.PublicKey(new byte[31]), "short Bitcoin key refused");
                Keys.SelfTest(); Ok(true, "self test");
                return Done();
            }
            if (args[0] == "picture") // saves a picture of the window, before saving, so no address is shown
            {
                Application.EnableVisualStyles();
                MainForm f = Open(new FakePrompts { Folder = Path.GetTempPath(), Answer = true });
                Click(f, "startBtn"); f.ClientSize = new Size(800, 820); Pump(150);
                Get<TextBox>(f, "nameBox").Text = "Games"; Click(f, "newEthBtn"); Get<TextBox>(f, "nameBox").Text = "Savings"; Click(f, "newBtcBtn"); Get<TextBox>(f, "nameBox").Text = "Trading"; Click(f, "newBtn"); Pump(250);
                using (Bitmap b = new Bitmap(f.Controls[0].Width, f.Controls[0].Height)) { f.Controls[0].DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save(args[1]); }
                f.Close();
                return 0;
            }
            if (args[0] == "ui") { Directory.CreateDirectory(args[1]); Ui(args[1]); return Done(); }
            return 2;
        }

        static int Done() { Console.WriteLine(pass + " passed, " + fail + " failed"); return fail == 0 ? 0 : 1; }

        static IEnumerable<Control> All(Control c) { foreach (Control k in c.Controls) { yield return k; foreach (Control x in All(k)) yield return x; } }
        static void Pump(int ms) { DateTime end = DateTime.UtcNow.AddMilliseconds(ms); do { Application.DoEvents(); Thread.Sleep(5); } while (DateTime.UtcNow < end); }
        static T Get<T>(Control c, string name) where T : Control { return (T)All(c).First(x => x.Name == name); }
        static void Click(Control c, string name) { Get<Button>(c, name).PerformClick(); Pump(60); }
        static string Seen(Control c) { return string.Join("\n", All(c).Where(x => x.Visible).Select(x => x.Text + "\n" + x.AccessibleName)); }
        static string Everything(Control c) { return string.Join("\n", All(c).Select(x => x.Text + "\n" + x.AccessibleName + "\n" + x.AccessibleDescription)); }
        static List<Control> Rows(Control c) { return All(c).Where(x => x.Tag is Wallet).OrderBy(x => x.Top).ToList(); }
        static string[] Saved(string dir) { return Directory.GetFiles(dir, "wallets-PRIVATE-*.txt").OrderBy(x => x).ToArray(); }
        static void Picture(Form f, string file) { using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(file); } }
        static MainForm Open(FakePrompts p) { MainForm f = new MainForm(p); f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-6000, -6000); f.Show(); Pump(200); return f; }
        static void Make(MainForm f, string name) { Get<TextBox>(f, "nameBox").Text = name; Click(f, "newBtn"); }

        static void Ui(string dir)
        {
            Application.EnableVisualStyles();
            FakePrompts p = new FakePrompts { Folder = dir };
            MainForm f = Open(p);

            // Notice first
            Ok(Get<Button>(f, "startBtn").Visible && !Get<Button>(f, "newBtn").Visible, "notice first, nothing usable before agreeing");
            Ok(Seen(f).Contains("The saved file is not encrypted") && Seen(f).Contains("Not affiliated"), "notice wording");
            Func<int> room = () => Get<Panel>(f, "list").Height;
            Picture(f, Path.Combine(dir, "pic-1-notice.png"));
            Click(f, "startBtn");
            Ok(!Get<Button>(f, "startBtn").Visible && Get<Button>(f, "newBtn").Visible, "starts");
            Click(f, "saveBtn"); Ok(f.StatusText.Contains("no wallets") && Saved(dir).Length == 0, "nothing to save yet");

            // Making wallets
            Make(f, "Trading"); Make(f, "  Game \t tokens\u0007​  "); Make(f, "");
            Ok(string.Join(",", f.Wallets.Select(w => w.Name)) == "Solana Wallet 1,Game tokens,Trading", "names: " + string.Join(",", f.Wallets.Select(w => w.Name)));
            Ok(Rows(f).Count == 3 && string.Join(",", Rows(f).Select(r => ((Wallet)r.Tag).Name)) == "Solana Wallet 1,Game tokens,Trading", "newest on top on screen");
            Ok(f.Wallets.All(w => !Everything(f).Contains(w.Address) && !Everything(f).Contains(w.Phrase)), "no address or phrase in the window before saving");
            Ok(!All(f).Any(c => c.Name == "copyBtn" && c.Visible), "cannot copy an unsaved address");
            Ok(Seen(f).Contains("3 wallets not saved yet"), "unsaved warning");
            Ok(room() > 280, "list has room with the warning showing: " + room());
            Picture(f, Path.Combine(dir, "pic-2-new.png"));
            Make(f, "A & B <b>"); Ok(Seen(f).Contains("A & B <b>"), "symbols in a name are shown as typed");
            Make(f, new string('W', 60)); Ok(f.Wallets[0].Name.Length == 40, "long name is cut to 40"); Pump(50);
            Ok(Rows(f).All(r => r.Right <= r.Parent.ClientSize.Width + 1), "long name does not push the list sideways");

            // Saves that must not count
            Action<string> none = n => Ok(f.Wallets.All(w => !w.Safe && !Everything(f).Contains(w.Address)) && Saved(dir).Length == 0, n);
            p.Where.Enqueue("cancel"); Click(f, "saveBtn"); Ok(f.StatusText.Contains("Not saved"), "cancel reported"); none("cancel reveals nothing");
            p.Where.Enqueue(Path.Combine(dir, "missing", "x.txt")); Click(f, "saveBtn"); Ok(f.StatusText.Contains("was not saved"), "missing folder reported"); none("missing folder reveals nothing");
            p.Where.Enqueue(dir); Click(f, "saveBtn"); Ok(f.StatusText.Contains("was not saved"), "folder as file reported"); none("folder as file reveals nothing");
            p.Where.Enqueue(Path.Combine(dir, "bad?name.txt")); Click(f, "saveBtn"); Ok(f.StatusText.Contains("was not saved"), "bad name reported"); none("bad name reveals nothing");
            string old = Path.Combine(dir, "old.txt"); File.WriteAllText(old, "OLD WALLETS");
            p.Where.Enqueue(old); p.Where.Enqueue("cancel"); Click(f, "saveBtn");
            Ok(File.ReadAllText(old) == "OLD WALLETS" && p.Told.Any(t => t.Contains("already exists")), "an existing file is never replaced"); none("existing file reveals nothing");
            Throws(() => SafeFile.Verify(old, Encoding.ASCII.GetBytes("OLD WALLETs")), "a changed file is caught");
            Throws(() => SafeFile.Verify(old, Encoding.ASCII.GetBytes("OLD WALLETS and more")), "a short file is caught");
            // A file that appears between the check and the write must still not be replaced
            string race = Path.Combine(dir, "race.txt"); FileStream held = null;
            p.OnAskWhere = delegate { if (held == null) held = new FileStream(race + ".lock", FileMode.Create); }; p.Where.Enqueue(race + ".lock"); p.Where.Enqueue("cancel"); Click(f, "saveBtn"); p.OnAskWhere = delegate { }; if (held != null) held.Dispose();
            none("file created while choosing is not touched");
            // A wallet whose phrase no longer matches must block the save
            string real = f.Wallets[0].Address; f.Wallets[0].Address = f.Wallets[1].Address; Click(f, "saveBtn"); Ok(f.StatusText.Contains("does not match"), "mismatch blocks saving"); f.Wallets[0].Address = real; none("mismatch saves nothing");

            // A click that arrives while the save window is open does nothing
            p.OnAskWhere = delegate { Get<Button>(f, "newBtn").PerformClick(); Get<Button>(f, "saveBtn").PerformClick(); Get<Button>(f, "clearBtn").PerformClick(); };
            int before = f.Wallets.Count; Click(f, "saveBtn"); p.OnAskWhere = delegate { };
            Ok(f.Wallets.Count == before && Saved(dir).Length == 1 && p.Asked.Count == 0, "clicks during a save do nothing");

            // The real save
            string[] files = Saved(dir); byte[] raw = File.ReadAllBytes(files[0]); string text = File.ReadAllText(files[0]);
            Ok(raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF && raw[3] != 0xEF && text.StartsWith("PRIVATE"), "opens cleanly in Notepad, labelled private");
            Ok(f.Wallets.All(w => w.Safe && Seen(f).Contains(w.Address) && text.Contains(w.Name + "\r\nSolana address: " + w.Address + "\r\nSeed phrase: " + w.Phrase + "\r\n")), "every wallet is in the file and shown");
            Ok(text.Split('\n').Count(l => l.StartsWith("Seed phrase: ")) == f.Wallets.Count && f.StatusText.Contains(files[0]), "nothing extra, and it says where");
            Ok(!Get<Label>(f, "unsaved").Visible && f.Wallets.All(w => !Everything(f).Contains(w.Phrase)), "warning gone, phrases not in the window");
            Click(f, "saveBtn"); Ok(Saved(dir).Length == 2 && File.ReadAllBytes(files[0]).SequenceEqual(raw), "each save is its own file");
            Get<Button>(Rows(f)[0], "copyBtn").PerformClick(); Pump(50); Ok(p.Copied == f.Wallets[0].Address, "copy address");
            Ok(room() > 330, "list has room once saved: " + room()); Ok(Get<Button>(f, "clearBtn").Top >= 0 && Get<Panel>(f, "list").Bottom <= Get<Button>(f, "clearBtn").Parent.Top, "list does not cover the button below"); Picture(f, Path.Combine(dir, "pic-3-saved.png"));
            f.Size = f.MinimumSize; Pump(120); Ok(room() >= 60, "list has room at the smallest size: " + room()); Ok(Rows(f).All(r => r.Right <= r.Parent.ClientSize.Width + 1), "fits at the smallest size"); Picture(f, Path.Combine(dir, "pic-4-small.png"));

            // Writing words down
            Make(f, "Paper"); Wallet paper = f.Wallets[0]; PhraseForm open = null;
            Func<int, PhraseForm> phrase = ms => { PhraseForm x = new PhraseForm(paper, ms); x.StartPosition = FormStartPosition.Manual; x.Location = new Point(-6000, -6000); x.Show(); x.Location = new Point(-6000, -6000); Pump(150); return x; };
            p.OnPhrase = w => { Ok(w == paper, "right wallet"); open = phrase(120000); };
            Get<Button>(Rows(f)[0], "showBtn").PerformClick(); Pump(250);
            string shown = string.Join(" ", All(open).Where(c => c.Name == "word").Select(c => c.Text.Split(' ')[1]));
            Ok(shown == paper.Phrase, "12 words in order"); Ok(!Everything(open).Contains(paper.Address) && Get<Button>(open, "wroteBtn").Visible && !Get<Button>(open, "doneBtn").Visible, "address hidden until written down");
            Picture(open, Path.Combine(dir, "pic-5-words.png"));
            Click(open, "notYetBtn"); Ok(open.IsDisposed && !paper.Safe, "Not yet changes nothing");
            open = phrase(120000); Click(open, "wroteBtn"); Ok(paper.Safe && Seen(open).Contains(paper.Address) && Get<Button>(open, "doneBtn").Visible && !Get<Button>(open, "wroteBtn").Visible, "address after writing down");
            Picture(open, Path.Combine(dir, "pic-6-written.png")); Click(open, "doneBtn"); Ok(open.IsDisposed, "Done closes");
            open = phrase(400); Pump(900); Ok(open.IsDisposed, "hides by itself"); Ok(PhraseForm.MinutesFor(paper) == 2, "after two minutes");
            p.OnPhrase = delegate { }; Get<Button>(Rows(f)[0], "showBtn").PerformClick(); Pump(150); Ok(Seen(f).Contains(paper.Address), "list shows it afterwards");

            // Clearing
            Make(f, "Later"); p.Asked.Clear(); p.Answer = false; Click(f, "clearBtn"); Ok(p.Asked.Single().StartsWith("1 wallet not saved") && f.Wallets.Count == before + 2, "clear warns, and No keeps the list");
            // Closing
            p.Asked.Clear(); f.Close(); Pump(100); Ok(!f.IsDisposed && p.Asked.Single().StartsWith("1 wallet is not saved"), "closing warns, and No keeps it open");
            p.Answer = true; Click(f, "clearBtn"); Ok(f.Wallets.Count == 0 && Rows(f).Count == 0 && !Get<Button>(f, "clearBtn").Visible, "clear empties it");
            Make(f, "After"); Ok(f.Wallets.Count == 1, "works after clearing"); Click(f, "saveBtn"); Ok(File.ReadAllText(Saved(dir).Last()).Split('\n').Count(l => l.StartsWith("Seed phrase: ")) == 1, "file after clearing has only the new one");
            p.Asked.Clear(); f.Close(); Pump(100); Ok(f.IsDisposed && p.Asked.Count == 0, "closes without asking when all is saved");

            // Closing when confirmed, and many wallets
            MainForm g = Open(p); Click(g, "startBtn"); DateTime began = DateTime.UtcNow; for (int i = 0; i < 30; i++) Make(g, ""); double secs = (DateTime.UtcNow - began).TotalSeconds - 30 * 0.06;
            Ok(g.Wallets.Count == 30 && Rows(g).Count == 30 && g.Wallets.Select(w => w.Phrase).Distinct().Count() == 30, "30 wallets, all different"); Console.WriteLine("30 wallets took " + secs.ToString("0.0") + "s");
            p.Answer = true; p.Asked.Clear(); g.Close(); Pump(100); Ok(g.IsDisposed && p.Asked.Single().StartsWith("30 wallets are not saved"), "closes when confirmed");

            // Names never repeat within a session
            MainForm h = Open(p); Click(h, "startBtn");
            Func<string, string> named = n => { Make(h, n); return h.Wallets[0].Name; };
            Action<string, string> name = (typed, want) => { string got = named(typed); Ok(got == want, "name '" + typed + "' became '" + got + "', expected '" + want + "'"); };
            name("Trading", "Trading"); Ok(h.StatusText == "Made Trading.", "plain message for a free name");
            name("Trading", "Trading (2)"); Ok(h.StatusText.Contains("already used"), "explains the number");
            name("Trading", "Trading (3)"); name("TRADING", "TRADING (4)"); name("  trading ", "trading (5)"); name("Tra\u200bding", "Tra ding");
            name("\uFF34rading", "\uFF34rading (6)"); name("Trading (2)", "Trading (2) (2)");
            name("", "Solana Wallet 1"); name("Solana Wallet 2", "Solana Wallet 2"); name("", "Solana Wallet 3"); name("solana wallet 4", "solana wallet 4"); name("", "Solana Wallet 5"); name("Solana Wallet 5", "Solana Wallet 5 (2)");
            string longName = new string('x', 40); name(longName, longName); name(longName, new string('x', 36) + " (2)"); name(longName + "yyy", new string('x', 36) + " (3)");
            string rocket = "\uD83D\uDE80"; name(rocket, rocket); name(rocket, rocket + " (2)");
            name(new string('a', 39) + rocket, new string('a', 39)); name("a\uD83Db", "a b"); name("\uD83D", "Solana Wallet 6");
            Ok(h.Wallets.All(w => w.Name.Length <= 40 && w.Name == w.Name.Trim()), "names stay within 40");
            p.Answer = true; Click(h, "clearBtn"); Ok(h.Wallets.Count == 0, "cleared"); name("Trading", "Trading (7)"); Ok(!Enumerable.Range(0, 30).Select(i => named("")).Any(n => n == "Solana Wallet 1" || n == "Solana Wallet 5"), "cleared names are not used again");
            Ok(h.Wallets.Select(w => w.Name.Normalize(NormalizationForm.FormKC).ToLowerInvariant()).Distinct().Count() == h.Wallets.Count, "all different");
            for (int i = 0; i < 12; i++) named("Same"); Ok(h.Wallets.Count(w => w.Name.StartsWith("Same")) == 12 && h.Wallets[0].Name == "Same (12)", "goes past 10: " + h.Wallets[0].Name);
            Click(h, "saveBtn"); string[] last = File.ReadAllLines(Saved(dir).Last()); string[] inFile = last.Select((l, i) => new { l, i }).Where(x => x.l.StartsWith("Solana address: ")).Select(x => last[x.i - 1]).ToArray();
            Ok(inFile.Length == h.Wallets.Count && inFile.Distinct(StringComparer.OrdinalIgnoreCase).Count() == inFile.Length, "no repeats in the saved file");
            h.Close(); Pump(100);
            MainForm j = Open(p); Click(j, "startBtn"); Make(j, "Trading"); Ok(j.Wallets[0].Name == "Trading", "a new session starts fresh"); p.Answer = true; j.Close(); Pump(100);

            // Many at once
            MainForm k = Open(p); Click(k, "startBtn"); NumericUpDown box = Get<NumericUpDown>(k, "manyBox");
            Func<int, bool> many = n => { int want = k.Wallets.Count + n; box.Value = n; Get<Button>(k, "manyBtn").PerformClick(); DateTime stop = DateTime.UtcNow.AddSeconds(60); while (!k.StatusText.StartsWith("Made") && DateTime.UtcNow < stop) Pump(20); Pump(40); return k.Wallets.Count == want; };
            Func<string> inOrder = () => string.Join(",", k.Wallets.Reverse().Select(w => w.Name));
            Ok(box.Value == 10 && box.Minimum == 1 && box.Maximum == 100, "starts at 10, from 1 to 100");
            Ok(many(5) && inOrder() == "Solana Wallet 1,Solana Wallet 2,Solana Wallet 3,Solana Wallet 4,Solana Wallet 5", "five: " + inOrder()); Ok(k.StatusText == "Made 5 Solana wallets: Solana Wallet 1 to Solana Wallet 5.", "says which: " + k.StatusText);
            Ok(string.Join(",", Rows(k).Select(r => ((Wallet)r.Tag).Name)) == "Solana Wallet 5,Solana Wallet 4,Solana Wallet 3,Solana Wallet 2,Solana Wallet 1", "on screen newest first");
            Ok(k.Wallets.All(w => !w.Safe && !Everything(k).Contains(w.Address) && !Everything(k).Contains(w.Phrase)), "no address or phrase before saving"); Ok(Seen(k).Contains("5 wallets not saved yet"), "counted as unsaved");
            Make(k, "Solana Wallet 7"); Make(k, ""); Ok(k.Wallets[0].Name == "Solana Wallet 6", "one at a time carries on");
            Ok(many(3) && string.Join(",", k.Wallets.Take(3).Reverse().Select(w => w.Name)) == "Solana Wallet 8,Solana Wallet 9,Solana Wallet 10", "skips a typed number"); Make(k, "Trading"); Ok(many(1) && k.Wallets[0].Name == "Solana Wallet 11" && k.StatusText == "Made Solana Wallet 11.", "just one");
            Ok(k.Wallets.Select(w => w.Phrase).Distinct().Count() == k.Wallets.Count && k.Wallets.Select(w => w.Address).Distinct().Count() == k.Wallets.Count, "all different wallets");
            foreach (Wallet w in k.Wallets) Keys.Check(w);
            // Clicks while it works do nothing, and the window stays alive
            int had = k.Wallets.Count; p.Asked.Clear(); int filesBefore = Saved(dir).Length; box.Value = 100; Get<Button>(k, "manyBtn").PerformClick();
            Ok(k.StatusText == "Making 100 wallets...", "shows that it is working"); foreach (string b in new[] { "manyBtn", "newBtn", "saveBtn", "clearBtn" }) Get<Button>(k, b).PerformClick();
            DateTime began2 = DateTime.UtcNow; while (!k.StatusText.StartsWith("Made") && (DateTime.UtcNow - began2).TotalSeconds < 60) Pump(20);
            Console.WriteLine("100 at once took " + (DateTime.UtcNow - began2).TotalSeconds.ToString("0.0") + "s"); Pump(100);
            Ok(k.Wallets.Count == had + 100 && p.Asked.Count == 0 && Saved(dir).Length == filesBefore, "clicks while working do nothing"); Ok(Rows(k).Count == had + 100, "every one is on screen");
            Picture(k, Path.Combine(dir, "pic-7-many.png"));
            // Saving many: in the order they were made, every phrase right
            began2 = DateTime.UtcNow; Click(k, "saveBtn"); Console.WriteLine("saving " + k.Wallets.Count + " took " + (DateTime.UtcNow - began2).TotalSeconds.ToString("0.0") + "s");
            string manyText = File.ReadAllText(Saved(dir).Last()); string[] ml = manyText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            List<string> fileNames = new List<string>(); bool right = true; for (int i = 0; i + 1 < ml.Length; i++) if (ml[i].StartsWith("Solana address: ")) { fileNames.Add(ml[i - 1]); right &= ml[i + 1].StartsWith("Seed phrase: ") && Keys.Address(ml[i + 1].Substring(13)) == ml[i].Substring(16); }
            Ok(string.Join(",", fileNames) == inOrder(), "file is in the order they were made"); Ok(right && fileNames.Count == k.Wallets.Count, "every phrase in the file makes its address"); Ok(k.Wallets.All(w => w.Safe), "all marked saved");
            Ok(Rows(k).All(r => Seen(r).Contains(((Wallet)r.Tag).Address) && Get<Button>(r, "copyBtn").Visible), "all addresses appear, each beside its own name"); Get<Button>(Rows(k)[50], "copyBtn").PerformClick(); Pump(30); Ok(p.Copied == ((Wallet)Rows(k)[50].Tag).Address, "copy gives the right one");
            // The limit
            while (k.Wallets.Count < 400) many(100 < 500 - k.Wallets.Count ? 100 : 500 - k.Wallets.Count); int left = 500 - k.Wallets.Count; if (left > 0) many(Math.Min(100, left)); left = 500 - k.Wallets.Count; if (left > 0) many(left);
            Ok(k.Wallets.Count == 500 && Rows(k).Count == 500, "holds 500: " + k.Wallets.Count); box.Value = 1; Click(k, "manyBtn"); Pump(300); Ok(k.Wallets.Count == 500 && k.StatusText.Contains("up to 500"), "refuses more than 500, and says why"); Make(k, "One more"); Ok(k.Wallets.Count == 500, "one at a time is refused too");
            Ok(k.Wallets.Select(w => w.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 500, "500 different names"); Click(k, "saveBtn"); Ok(k.Wallets.All(w => w.Safe), "500 saved");
            p.Answer = true; Click(k, "clearBtn"); Ok(k.Wallets.Count == 0 && Rows(k).Count == 0 && Get<Panel>(k, "list").Controls.Count == 0, "clears 500"); Ok(many(2) && k.Wallets[0].Name != "Solana Wallet 2" && Rows(k).Count == 2, "works after clearing, without old names: " + k.Wallets[0].Name);
            // 12 or 24 words
            MainForm v = Open(p); Click(v, "startBtn"); RadioButton r12 = Get<RadioButton>(v, "words12"), r24 = Get<RadioButton>(v, "words24");
            Func<Wallet, int> words = w => w.Phrase.Split(' ').Length; Func<int> room2 = () => Get<Panel>(v, "list").Height;
            Func<int, bool> batch = n => { int want = v.Wallets.Count + n; Get<NumericUpDown>(v, "manyBox").Value = n; Get<Button>(v, "manyBtn").PerformClick(); DateTime stop = DateTime.UtcNow.AddSeconds(60); while (!v.StatusText.StartsWith("Made") && DateTime.UtcNow < stop) Pump(20); Pump(40); return v.Wallets.Count == want; };
            Ok(r12.Checked && !r24.Checked && r12.Visible && r24.Visible, "12 to start with"); Make(v, "Short"); Ok(words(v.Wallets[0]) == 12 && v.StatusText == "Made Short.", "12 words"); Pump(50);
            r24.PerformClick(); Pump(30); Ok(r24.Checked && !r12.Checked, "one or the other"); Make(v, "Long"); Ok(words(v.Wallets[0]) == 24 && v.StatusText == "Made Long (24 words).", "24 words: " + v.StatusText); Keys.Check(v.Wallets[0]);
            Make(v, "Long"); Ok(v.StatusText == "Made Long (2) (24 words), because that name was already used.", "both notes: " + v.StatusText);
            Ok(batch(7) && v.Wallets.Take(7).All(w => words(w) == 24) && v.StatusText == "Made 7 Solana wallets (24 words each): Solana Wallet 1 to Solana Wallet 7.", "many at 24: " + v.StatusText); Ok(batch(1) && words(v.Wallets[0]) == 24 && v.StatusText == "Made Solana Wallet 8 (24 words).", "one by the many button");
            r12.PerformClick(); Pump(30); Ok(batch(4) && v.Wallets.Take(4).All(w => words(w) == 12) && v.StatusText == "Made 4 Solana wallets: Solana Wallet 9 to Solana Wallet 12.", "back to 12: " + v.StatusText);
            // Changing the choice while it works does not mix lengths
            r24.PerformClick(); Get<NumericUpDown>(v, "manyBox").Value = 60; Get<Button>(v, "manyBtn").PerformClick(); r12.PerformClick(); DateTime until = DateTime.UtcNow.AddSeconds(60); while (!v.StatusText.StartsWith("Made") && DateTime.UtcNow < until) Pump(20); Pump(60);
            Ok(v.Wallets.Take(60).All(w => words(w) == 24) && r12.Checked, "a batch is all one length even if the choice changes meanwhile"); foreach (Wallet w in v.Wallets) Keys.Check(w);
            Ok(v.Wallets.Select(w => w.Phrase).Distinct().Count() == v.Wallets.Count, "all different"); Ok(v.Wallets.All(w => !Everything(v).Contains(w.Address) && !Everything(v).Contains(w.Phrase)), "nothing shown before saving");
            Ok(room2() > 280, "list has room: " + room2()); Picture(v, Path.Combine(dir, "pic-8-length.png"));
            // File
            Click(v, "saveBtn"); string[] vl = File.ReadAllText(Saved(dir).Last()).Split(new[] { "\r\n" }, StringSplitOptions.None); int c12 = 0, c24 = 0; bool fine = true;
            for (int i = 0; i + 1 < vl.Length; i++) if (vl[i].StartsWith("Solana address: ")) { string ph = vl[i + 1].Substring(13); int n = ph.Split(' ').Length; if (n == 12) c12++; if (n == 24) c24++; fine &= Keys.IsValidPhrase(ph) && Keys.Address(ph) == vl[i].Substring(16); }
            Ok(fine && c12 == 5 && c24 == 70, "file holds both lengths, every phrase right: " + c12 + " and " + c24);
            // The words on screen
            Wallet lw = v.Wallets.First(w => words(w) == 24); lw.Safe = false; PhraseForm pf = new PhraseForm(lw, 240000); pf.StartPosition = FormStartPosition.Manual; pf.Show(); pf.Location = new Point(-6000, -6000); Pump(200);
            List<Control> wl = All(pf).Where(x => x.Name == "word").ToList(); Ok(string.Join(" ", wl.OrderBy(x => int.Parse(x.Text.Split('.')[0])).Select(x => x.Text.Split(' ')[1])) == lw.Phrase && wl.Select((x, i) => x.Text.StartsWith((i + 1) + ". ")).All(x => x), "24 words, numbered and in order");
            Ok(wl.All(x => x.Right <= x.Parent.ClientSize.Width + 8 && x.PreferredSize.Width <= x.Width + 1 && x.Height <= wl.Min(y => y.Height)), "no word is cut off or wrapped"); Ok(pf.Height <= 700 * pf.DeviceDpi / 96, "fits a small screen: " + pf.Height);
            List<string> longest = Keys.Words.Where(x => x.Length == 8).ToList(); Wallet wide = new Wallet { Name = "Wide", Address = "x", Phrase = string.Join(" ", Enumerable.Range(0, 24).Select(i => longest[i * 7 % longest.Count])) }; PhraseForm wf = new PhraseForm(wide, 240000); wf.StartPosition = FormStartPosition.Manual; wf.Show(); wf.Location = new Point(-6000, -6000); Pump(150); List<Control> ww = All(wf).Where(x => x.Name == "word").ToList(); Ok(ww.All(x => x.Height == ww[0].Height && x.PreferredSize.Width <= x.Width + 1), "even the longest words fit"); Picture(wf, Path.Combine(dir, "pic-9-words24.png")); wf.Close();
            Ok(Seen(pf).Contains("hide again in 4 minutes") && PhraseForm.MinutesFor(lw) == 4, "4 minutes for 24 words"); Ok(!Everything(pf).Contains(lw.Address), "address hidden until written down"); Click(pf, "wroteBtn"); Ok(Seen(pf).Contains(lw.Address) && lw.Safe, "then shown"); Click(pf, "doneBtn"); Ok(pf.IsDisposed, "closes");
            p.Answer = true; r24.PerformClick(); Click(v, "clearBtn"); Ok(r24.Checked, "the choice stays after clearing"); v.Size = v.MinimumSize; Pump(120); Make(v, "Tiny"); Ok(room2() >= 60, "list has room at the smallest size: " + room2()); v.Close(); Pump(100); Ok(v.IsDisposed, "closes when confirmed");
            MainForm x2 = Open(p); Click(x2, "startBtn"); Ok(Get<RadioButton>(x2, "words12").Checked, "a new session starts at 12"); x2.Close(); Pump(60);

            BitcoinUi(p, dir);
            EthereumUi(p, dir);

            // Closing while it works: no error, nothing half made
            box.Value = 100; Get<Button>(k, "manyBtn").PerformClick(); p.Answer = true; k.Close(); Pump(3000); Ok(k.IsDisposed, "can be closed while it works");
        }

        static void BitcoinUi(FakePrompts p, string dir)
        {
            DateTime began2;
            // Separate Bitcoin buttons, separate phrases
            MainForm y = Open(p); Click(y, "startBtn"); Func<int, string, bool> many3 = (n, button) => { int want = y.Wallets.Count + n; Get<NumericUpDown>(y, "manyBox").Value = n; Get<Button>(y, button).PerformClick(); DateTime stop = DateTime.UtcNow.AddSeconds(60); while (!y.StatusText.StartsWith("Made") && DateTime.UtcNow < stop) Pump(20); Pump(40); return y.Wallets.Count == want; };
            foreach (string b in new[] { "newBtn", "newBtcBtn", "manyBtn", "manyBtcBtn", "saveBtn" }) { Button x = Get<Button>(y, b); Ok(x.Visible && x.Enabled && x.Right <= x.Parent.ClientSize.Width && x.Bottom <= x.Parent.ClientSize.Height, b + " is on screen"); }
            Click(y, "newBtcBtn"); Ok(y.Wallets[0].Kind == CoinKind.Bitcoin && y.Wallets[0].Name == "Bitcoin Wallet 1" && y.StatusText == "Made Bitcoin Wallet 1.", "one Bitcoin wallet: " + y.StatusText); Ok(Seen(y).Contains("Bitcoin. Save it or write it down") && !Everything(y).Contains("bc1q"), "says Bitcoin, address hidden until saved");
            Click(y, "newBtn"); Ok(y.Wallets[0].Kind != CoinKind.Bitcoin && y.Wallets[0].Name == "Solana Wallet 1" && Seen(y).Contains("Solana. Save it or write it down"), "one Solana wallet, its own numbering");
            Get<TextBox>(y, "nameBox").Text = "Savings"; Click(y, "newBtcBtn"); Ok(y.Wallets[0].Name == "Savings" && y.Wallets[0].Kind == CoinKind.Bitcoin && Get<TextBox>(y, "nameBox").Text == "", "typed name"); Get<TextBox>(y, "nameBox").Text = "savings"; Click(y, "newBtn"); Ok(y.Wallets[0].Name == "savings (2)" && y.Wallets[0].Kind != CoinKind.Bitcoin, "names never repeat, even across coins");
            Ok(many3(5, "manyBtcBtn") && y.StatusText == "Made 5 Bitcoin wallets: Bitcoin Wallet 2 to Bitcoin Wallet 6." && y.Wallets.Take(5).All(w => w.Kind == CoinKind.Bitcoin), "many Bitcoin: " + y.StatusText); Ok(many3(3, "manyBtn") && y.StatusText == "Made 3 Solana wallets: Solana Wallet 2 to Solana Wallet 4." && y.Wallets.Take(3).All(w => w.Kind != CoinKind.Bitcoin), "many Solana: " + y.StatusText);
            Get<RadioButton>(y, "words24").PerformClick(); Click(y, "newBtcBtn"); Ok(y.Wallets[0].Kind == CoinKind.Bitcoin && y.Wallets[0].Phrase.Split(' ').Length == 24 && y.StatusText == "Made Bitcoin Wallet 7 (24 words).", "24 words: " + y.StatusText); Ok(many3(2, "manyBtcBtn") && y.StatusText == "Made 2 Bitcoin wallets (24 words each): Bitcoin Wallet 8 to Bitcoin Wallet 9.", "many at 24: " + y.StatusText); Ok(many3(1, "manyBtcBtn") && y.StatusText == "Made Bitcoin Wallet 10 (24 words).", "just one");
            Ok(y.Wallets.Select(w => w.Phrase).Distinct().Count() == y.Wallets.Count && y.Wallets.Select(w => w.Address).Distinct().Count() == y.Wallets.Count, "every wallet has a phrase of its own"); foreach (Wallet w in y.Wallets) Keys.Check(w);
            Ok(y.Wallets.All(w => w.Kind == CoinKind.Bitcoin == w.Address.StartsWith("bc1q")), "right kind of address for each");
            // Clicks while it works do nothing, on any of the buttons
            int had3 = y.Wallets.Count; Get<NumericUpDown>(y, "manyBox").Value = 100; Get<Button>(y, "manyBtcBtn").PerformClick(); foreach (string b in new[] { "manyBtn", "manyBtcBtn", "newBtn", "newBtcBtn", "saveBtn", "clearBtn" }) Get<Button>(y, b).PerformClick(); began2 = DateTime.UtcNow; while (!y.StatusText.StartsWith("Made") && (DateTime.UtcNow - began2).TotalSeconds < 60) Pump(20);
            Console.WriteLine("100 Bitcoin at once took " + (DateTime.UtcNow - began2).TotalSeconds.ToString("0.0") + "s"); Pump(60); Ok(y.Wallets.Count == had3 + 100 && y.Wallets.Take(100).All(w => w.Kind == CoinKind.Bitcoin), "clicks while working do nothing");
            Picture(y, Path.Combine(dir, "pic-a-bitcoin.png"));
            // File: every entry says its coin, in the order made, every phrase right
            began2 = DateTime.UtcNow; Click(y, "saveBtn"); Console.WriteLine("saving " + y.Wallets.Count + " took " + (DateTime.UtcNow - began2).TotalSeconds.ToString("0.0") + "s"); string[] yl = File.ReadAllText(Saved(dir).Last()).Split(new[] { "\r\n" }, StringSplitOptions.None); List<string> yn = new List<string>(); bool good = true; int btcs = 0, sols = 0;
            for (int i = 1; i + 1 < yl.Length; i++) if (yl[i].Contains(" address: ")) { bool isB = yl[i].StartsWith("Bitcoin address: "); Ok(isB || yl[i].StartsWith("Solana address: "), "names its coin"); if (isB) btcs++; else sols++; yn.Add(yl[i - 1]); good &= yl[i + 1].StartsWith("Seed phrase: ") && Keys.AddressFor(yl[i + 1].Substring(13), isB ? CoinKind.Bitcoin : CoinKind.Solana) == yl[i].Substring(isB ? 17 : 16); }
            Ok(good && btcs == 111 && sols == 5, "every phrase in the file makes its address: " + btcs + " and " + sols); Ok(string.Join(",", yn) == string.Join(",", y.Wallets.Reverse().Select(w => w.Name)), "in the order made");
            Ok(Rows(y).All(r => Seen(r).Contains(((Wallet)r.Tag).Coin + ": " + ((Wallet)r.Tag).Address)), "each address is shown with its coin"); Control br = Rows(y).First(r => ((Wallet)r.Tag).Kind == CoinKind.Bitcoin); Get<Button>(br, "copyBtn").PerformClick(); Pump(40); Ok(p.Copied == ((Wallet)br.Tag).Address && y.StatusText.StartsWith("Copied the Bitcoin address of"), "copy the Bitcoin address"); Picture(y, Path.Combine(dir, "pic-b-bitcoin-saved.png"));
            // The words window
            foreach (bool isB in new[] { true, false }) { Wallet w = y.Wallets.First(q => q.Kind == CoinKind.Bitcoin == isB); w.Safe = false; PhraseForm wf2 = new PhraseForm(w, 240000); wf2.StartPosition = FormStartPosition.Manual; wf2.Show(); wf2.Location = new Point(-6000, -6000); Pump(120); Ok(!Everything(wf2).Contains(w.Address), "address hidden: " + w.Coin); Click(wf2, "wroteBtn"); string all2 = Seen(wf2); Ok(all2.Contains(w.Coin + ": " + w.Address) && all2.Contains("into a " + w.Coin + " wallet app") && all2.Contains("Native SegWit (BIP84)") == isB, "right help for " + w.Coin); if (isB) Picture(wf2, Path.Combine(dir, "pic-c-bitcoin-words.png")); wf2.Close(); }
            // A mismatch blocks saving
            Wallet bad = y.Wallets.First(w => w.Kind == CoinKind.Bitcoin); string was = bad.Address; bad.Address = y.Wallets.First(w => w.Kind == CoinKind.Bitcoin && w != bad).Address; Click(y, "saveBtn"); Ok(y.StatusText.Contains("does not match"), "a wrong Bitcoin address blocks saving"); bad.Address = was;
            p.Answer = true; Click(y, "clearBtn"); Click(y, "newBtcBtn"); Ok(y.Wallets[0].Name == "Bitcoin Wallet 111", "carries on after clearing: " + y.Wallets[0].Name); y.Size = y.MinimumSize; Pump(150); Ok(Get<Panel>(y, "list").Height >= 60, "list has room at the smallest size: " + Get<Panel>(y, "list").Height); foreach (string b in new[] { "newBtn", "newBtcBtn", "manyBtn", "manyBtcBtn", "saveBtn", "clearBtn" }) { Button x = Get<Button>(y, b); Ok(x.Visible && x.Right <= x.Parent.ClientSize.Width && x.Bottom <= x.Parent.ClientSize.Height, b + " fits at the smallest size"); } Picture(y, Path.Combine(dir, "pic-d-small.png"));
            y.Close(); Pump(80); Ok(y.IsDisposed, "closes when confirmed");
        }

        static void EthereumUi(FakePrompts p, string dir)
        {
            DateTime began2;
            // Separate Ethereum buttons, separate phrases
            MainForm y = Open(p); Click(y, "startBtn"); Func<int, string, bool> many3 = (n, button) => { int want = y.Wallets.Count + n; Get<NumericUpDown>(y, "manyBox").Value = n; Get<Button>(y, button).PerformClick(); DateTime stop = DateTime.UtcNow.AddSeconds(60); while (!y.StatusText.StartsWith("Made") && DateTime.UtcNow < stop) Pump(20); Pump(40); return y.Wallets.Count == want; };
            foreach (string b in new[] { "newBtn", "newEthBtn", "manyBtn", "manyEthBtn", "saveBtn" }) { Button x = Get<Button>(y, b); Ok(x.Visible && x.Enabled && x.Right <= x.Parent.ClientSize.Width && x.Bottom <= x.Parent.ClientSize.Height, b + " is on screen"); }
            Click(y, "newEthBtn"); Ok(y.Wallets[0].Kind == CoinKind.Ethereum && y.Wallets[0].Name == "Ethereum Wallet 1" && y.StatusText == "Made Ethereum Wallet 1.", "one Ethereum wallet: " + y.StatusText); Ok(Seen(y).Contains("Ethereum. Save it or write it down") && !Everything(y).Contains("0x"), "says Ethereum, address hidden until saved");
            Click(y, "newBtn"); Ok(y.Wallets[0].Kind != CoinKind.Ethereum && y.Wallets[0].Name == "Solana Wallet 1" && Seen(y).Contains("Solana. Save it or write it down"), "one Solana wallet, its own numbering");
            Get<TextBox>(y, "nameBox").Text = "Savings"; Click(y, "newEthBtn"); Ok(y.Wallets[0].Name == "Savings" && y.Wallets[0].Kind == CoinKind.Ethereum && Get<TextBox>(y, "nameBox").Text == "", "typed name"); Get<TextBox>(y, "nameBox").Text = "savings"; Click(y, "newBtn"); Ok(y.Wallets[0].Name == "savings (2)" && y.Wallets[0].Kind != CoinKind.Ethereum, "names never repeat, even across coins");
            Ok(many3(5, "manyEthBtn") && y.StatusText == "Made 5 Ethereum wallets: Ethereum Wallet 2 to Ethereum Wallet 6." && y.Wallets.Take(5).All(w => w.Kind == CoinKind.Ethereum), "many Ethereum: " + y.StatusText); Ok(many3(3, "manyBtn") && y.StatusText == "Made 3 Solana wallets: Solana Wallet 2 to Solana Wallet 4." && y.Wallets.Take(3).All(w => w.Kind != CoinKind.Ethereum), "many Solana: " + y.StatusText);
            Get<RadioButton>(y, "words24").PerformClick(); Click(y, "newEthBtn"); Ok(y.Wallets[0].Kind == CoinKind.Ethereum && y.Wallets[0].Phrase.Split(' ').Length == 24 && y.StatusText == "Made Ethereum Wallet 7 (24 words).", "24 words: " + y.StatusText); Ok(many3(2, "manyEthBtn") && y.StatusText == "Made 2 Ethereum wallets (24 words each): Ethereum Wallet 8 to Ethereum Wallet 9.", "many at 24: " + y.StatusText); Ok(many3(1, "manyEthBtn") && y.StatusText == "Made Ethereum Wallet 10 (24 words).", "just one");
            Ok(y.Wallets.Select(w => w.Phrase).Distinct().Count() == y.Wallets.Count && y.Wallets.Select(w => w.Address).Distinct().Count() == y.Wallets.Count, "every wallet has a phrase of its own"); foreach (Wallet w in y.Wallets) Keys.Check(w);
            Ok(y.Wallets.All(w => w.Kind == CoinKind.Ethereum == w.Address.StartsWith("0x")), "right kind of address for each");
            // Clicks while it works do nothing, on any of the buttons
            int had3 = y.Wallets.Count; Get<NumericUpDown>(y, "manyBox").Value = 100; Get<Button>(y, "manyEthBtn").PerformClick(); foreach (string b in new[] { "manyBtn", "manyEthBtn", "newBtn", "newEthBtn", "saveBtn", "clearBtn" }) Get<Button>(y, b).PerformClick(); began2 = DateTime.UtcNow; while (!y.StatusText.StartsWith("Made") && (DateTime.UtcNow - began2).TotalSeconds < 60) Pump(20);
            Console.WriteLine("100 Ethereum at once took " + (DateTime.UtcNow - began2).TotalSeconds.ToString("0.0") + "s"); Pump(60); Ok(y.Wallets.Count == had3 + 100 && y.Wallets.Take(100).All(w => w.Kind == CoinKind.Ethereum), "clicks while working do nothing");
            Picture(y, Path.Combine(dir, "pic-e-ethereum.png"));
            // File: every entry says its coin, in the order made, every phrase right
            began2 = DateTime.UtcNow; Click(y, "saveBtn"); Console.WriteLine("saving " + y.Wallets.Count + " took " + (DateTime.UtcNow - began2).TotalSeconds.ToString("0.0") + "s"); string[] yl = File.ReadAllText(Saved(dir).Last()).Split(new[] { "\r\n" }, StringSplitOptions.None); List<string> yn = new List<string>(); bool good = true; int btcs = 0, sols = 0;
            for (int i = 1; i + 1 < yl.Length; i++) if (yl[i].Contains(" address: ")) { bool isB = yl[i].StartsWith("Ethereum address: "); Ok(isB || yl[i].StartsWith("Solana address: "), "names its coin"); if (isB) btcs++; else sols++; yn.Add(yl[i - 1]); good &= yl[i + 1].StartsWith("Seed phrase: ") && Keys.AddressFor(yl[i + 1].Substring(13), isB ? CoinKind.Ethereum : CoinKind.Solana) == yl[i].Substring(isB ? 18 : 16); }
            Ok(good && btcs == 111 && sols == 5, "every phrase in the file makes its address: " + btcs + " and " + sols); Ok(string.Join(",", yn) == string.Join(",", y.Wallets.Reverse().Select(w => w.Name)), "in the order made");
            Ok(Rows(y).All(r => Seen(r).Contains(((Wallet)r.Tag).Coin + ": " + ((Wallet)r.Tag).Address)), "each address is shown with its coin"); Control br = Rows(y).First(r => ((Wallet)r.Tag).Kind == CoinKind.Ethereum); Get<Button>(br, "copyBtn").PerformClick(); Pump(40); Ok(p.Copied == ((Wallet)br.Tag).Address && y.StatusText.StartsWith("Copied the Ethereum address of"), "copy the Ethereum address"); Picture(y, Path.Combine(dir, "pic-f-ethereum-saved.png"));
            // The words window
            foreach (bool isB in new[] { true, false }) { Wallet w = y.Wallets.First(q => q.Kind == CoinKind.Ethereum == isB); w.Safe = false; PhraseForm wf2 = new PhraseForm(w, 240000); wf2.StartPosition = FormStartPosition.Manual; wf2.Show(); wf2.Location = new Point(-6000, -6000); Pump(120); Ok(!Everything(wf2).Contains(w.Address), "address hidden: " + w.Coin); Click(wf2, "wroteBtn"); string all2 = Seen(wf2); Ok(all2.Contains(w.Coin + ": " + w.Address) && all2.Contains((isB ? "into an " : "into a ") + w.Coin + " wallet app") && !all2.Contains("Native SegWit"), "right help for " + w.Coin); if (isB) Picture(wf2, Path.Combine(dir, "pic-g-ethereum-words.png")); wf2.Close(); }
            // A mismatch blocks saving
            Wallet bad = y.Wallets.First(w => w.Kind == CoinKind.Ethereum); string was = bad.Address; bad.Address = y.Wallets.First(w => w.Kind == CoinKind.Ethereum && w != bad).Address; Click(y, "saveBtn"); Ok(y.StatusText.Contains("does not match"), "a wrong Ethereum address blocks saving"); bad.Address = was;
            Click(y, "newBtcBtn"); Click(y, "newBtn"); Ok(y.Wallets[0].Kind == CoinKind.Solana && y.Wallets[1].Kind == CoinKind.Bitcoin && y.Wallets[1].Name == "Bitcoin Wallet 1" && y.Wallets.Any(w => w.Kind == CoinKind.Ethereum) && y.Wallets.Select(w => w.Phrase).Distinct().Count() == y.Wallets.Count, "all three coins in one list, no phrase shared"); foreach (string b in new[] { "newBtn", "newBtcBtn", "newEthBtn", "saveBtn" }) Ok(Get<Button>(y, b).Top == Get<Button>(y, "newBtn").Top, b + " is on one line at the normal size"); foreach (string b in new[] { "manyBtn", "manyBtcBtn", "manyEthBtn" }) Ok(Get<Button>(y, b).Top == Get<Button>(y, "manyBtn").Top, b + " is on one line at the normal size");
            p.Answer = true; Click(y, "clearBtn"); Click(y, "newEthBtn"); Ok(y.Wallets[0].Name == "Ethereum Wallet 111", "carries on after clearing: " + y.Wallets[0].Name); y.Size = y.MinimumSize; Pump(150); Ok(Get<Panel>(y, "list").Height >= 60, "list has room at the smallest size: " + Get<Panel>(y, "list").Height); foreach (string b in new[] { "newBtn", "newEthBtn", "manyBtn", "manyEthBtn", "saveBtn", "clearBtn" }) { Button x = Get<Button>(y, b); Ok(x.Visible && x.Right <= x.Parent.ClientSize.Width && x.Bottom <= x.Parent.ClientSize.Height, b + " fits at the smallest size"); } Picture(y, Path.Combine(dir, "pic-h-small.png"));
            y.Close(); Pump(80); Ok(y.IsDisposed, "closes when confirmed");
        }
    }
}
