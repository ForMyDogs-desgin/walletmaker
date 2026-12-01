// The WalletMaker window. Wallets live only in memory. An address is shown only once its
// seed phrase is saved or written down, so nobody can fund a wallet they are about to lose.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WalletMakerApp
{
    // Everything that stops to ask the user something.
    interface IPrompts
    {
        string AskWhere(IWin32Window owner, string name);
        void Tell(IWin32Window owner, string text);
        bool Confirm(IWin32Window owner, string text);
        void ShowPhrase(IWin32Window owner, Wallet wallet);
        void Copy(string text);
    }

    static class Look
    {
        public static readonly Color Back = Color.FromArgb(20, 22, 27), Card = Color.FromArgb(29, 32, 39), Line = Color.FromArgb(52, 57, 68);
        public static readonly Color Text = Color.FromArgb(232, 234, 239), Dim = Color.FromArgb(155, 163, 178), Accent = Color.FromArgb(127, 168, 255);
        public static readonly Color OnAccent = Color.FromArgb(12, 21, 48), WarnBack = Color.FromArgb(58, 46, 16), Warn = Color.FromArgb(255, 207, 112), Bad = Color.FromArgb(255, 143, 134);
        public static readonly Font Normal = new Font("Segoe UI", 11F), Small = new Font("Segoe UI", 10F), Bold = new Font("Segoe UI Semibold", 11F);
        public static readonly Font Title = new Font("Segoe UI Semibold", 18F), Heading = new Font("Segoe UI Semibold", 14F), Mono = new Font("Consolas", 10.5F);

        [DllImport("user32.dll")]
        static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr window, string app, string ids);

        public static void DarkScroll(Control c) { c.HandleCreated += delegate { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); }; }

        // Keeps a window out of screenshots and screen sharing (Windows 10 2004 and later).
        public static void Protect(Form f)
        {
            SetWindowDisplayAffinity(f.Handle, 0x11);
            int on = 1;
            DwmSetWindowAttribute(f.Handle, 20, ref on, 4); // dark title bar, where supported
        }

        public static Label Label(string text, Font font, Color color)
        {
            Label l = new Label();
            l.Text = text; l.Font = font; l.ForeColor = color; l.AutoSize = true; l.Dock = DockStyle.Fill;
            l.UseMnemonic = false; l.Margin = new Padding(0, 0, 0, 8);
            return l;
        }

        public static Button Button(string name, string text, bool main)
        {
            Button b = new Button();
            b.Name = name; b.Text = text; b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Font = main ? Bold : Small; b.FlatStyle = FlatStyle.Flat; b.Cursor = Cursors.Hand; b.UseMnemonic = false;
            b.Padding = main ? new Padding(10, 4, 10, 4) : new Padding(6, 2, 6, 2);
            b.Margin = new Padding(0, 0, 8, 0);
            b.BackColor = main ? Accent : Card; b.ForeColor = main ? OnAccent : Text;
            b.FlatAppearance.BorderColor = main ? Accent : Line;
            return b;
        }

        public static TableLayoutPanel Stack(params Control[] items)
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 1; t.Dock = DockStyle.Fill; t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink; t.Margin = new Padding(0);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            t.RowCount = items.Length;
            // Each item gets a fixed row: without one, items slide up when those above are hidden.
            for (int i = 0; i < items.Length; i++) { t.RowStyles.Add(new RowStyle(SizeType.AutoSize)); t.Controls.Add(items[i], 0, i); }
            return t;
        }

        public static FlowLayoutPanel Row(params Control[] items)
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.AutoSize = true; f.AutoSizeMode = AutoSizeMode.GrowAndShrink; f.Dock = DockStyle.Fill; f.Margin = new Padding(0, 4, 0, 0);
            f.Controls.AddRange(items);
            return f;
        }
    }

    sealed class MainForm : Form
    {
        const string Footer = "Free and unofficial. Not affiliated with or endorsed by any blockchain, foundation or wallet company. Use at your own risk, and test with a small amount first.";
        readonly IPrompts prompts;
        readonly List<Wallet> wallets = new List<Wallet>(); // newest first
        readonly Panel intro = new Panel(), home = new Panel(), list = new Panel();
        readonly Label status = Look.Label(" ", Look.Small, Look.Dim), unsaved = Look.Label("", Look.Small, Look.Warn), empty = Look.Label("No wallets yet. Use the buttons above to make one or many.", Look.Small, Look.Dim);
        readonly TextBox nameBox = new TextBox();
        readonly RadioButton words12 = LengthButton("words12", "12 words"), words24 = LengthButton("words24", "24 words");
        const int MaxList = 500; // Windows allows a limited number of buttons and labels per app
        readonly NumericUpDown manyBox = new NumericUpDown();
        readonly Button manyBtn = Look.Button("manyBtn", "Make Solana wallets", false), manyBtcBtn = Look.Button("manyBtcBtn", "Make Bitcoin wallets", false), manyEthBtn = Look.Button("manyEthBtn", "Make Ethereum wallets", false);
        readonly Dictionary<Wallet, Row> rows = new Dictionary<Wallet, Row>();
        readonly Button startBtn = Look.Button("startBtn", "I understand, start", true), newBtn = Look.Button("newBtn", "New Solana wallet", true), newBtcBtn = Look.Button("newBtcBtn", "New Bitcoin wallet", true), newEthBtn = Look.Button("newEthBtn", "New Ethereum wallet", true);
        readonly Button saveBtn = Look.Button("saveBtn", "Save to text file", true), clearBtn = Look.Button("clearBtn", "Clear this list", false);
        readonly HashSet<string> usedNames = new HashSet<string>(StringComparer.Ordinal); // every name this session, kept even after the list is cleared
        readonly Dictionary<CoinKind, int> autoNumbers = new Dictionary<CoinKind, int> { { CoinKind.Solana, 0 }, { CoinKind.Bitcoin, 0 }, { CoinKind.Ethereum, 0 } };
        bool busy;

        public IList<Wallet> Wallets { get { return wallets.AsReadOnly(); } }
        public string StatusText { get { return status.Text; } }

        public MainForm(IPrompts prompts)
        {
            this.prompts = prompts;
            Text = "WalletMaker"; BackColor = Look.Back; ForeColor = Look.Text; Font = Look.Normal;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (ArgumentException) { }
            ClientSize = new Size(Px(800), Px(760)); MinimumSize = new Size(Px(620), Px(680)); StartPosition = FormStartPosition.CenterScreen;
            Height = Math.Max(MinimumSize.Height, Math.Min(Height, Screen.FromPoint(Cursor.Position).WorkingArea.Height)); // fit small screens
            BuildIntro();
            BuildHome();

            TableLayoutPanel root = Look.Stack(Look.Label("WalletMaker", Look.Title, Look.Text), new Panel(), Look.Label(Footer, Look.Small, Look.Dim));
            root.AutoSize = false;
            root.Padding = new Padding(Px(24), Px(16), Px(24), Px(12));
            root.RowStyles[1] = new RowStyle(SizeType.Percent, 100F);
            Control body = root.Controls[1];
            body.Dock = DockStyle.Fill; body.Margin = new Padding(0, 0, 0, Px(10));
            body.Controls.Add(intro);
            body.Controls.Add(home);
            Controls.Add(root);
            home.Visible = false;
            AcceptButton = startBtn;
        }

        int Px(int n) { return n * DeviceDpi / 96; }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Look.Protect(this);
        }

        void BuildIntro()
        {
            string[] points =
            {
                "Wallets are made on this computer. Your seed phrases and addresses are never sent anywhere. This app contains no networking code.",
                "Nothing is kept. Closing this window erases the wallets in it. The only copy is the file you save or the words you write down.",
                "The saved file is not encrypted. Anyone or any program that reads it can take everything in those wallets. Keep it offline, such as on a USB drive.",
                "Nobody can recover a lost phrase. There is no account, password or reset.",
            };
            List<Control> rows = new List<Control>();
            rows.Add(Look.Label("Before you start", Look.Heading, Look.Text));
            foreach (string p in points) rows.Add(Look.Label("•  " + p, Look.Normal, Look.Text));
            rows.Add(Look.Row(startBtn));
            TableLayoutPanel t = Look.Stack(rows.ToArray());
            t.Dock = DockStyle.Top;
            intro.Dock = DockStyle.Fill; intro.AutoScroll = true;
            intro.Controls.Add(t);
            startBtn.Click += delegate
            {
                intro.Visible = false;
                home.Visible = true;
                AcceptButton = newBtn;
                Render();
                nameBox.Focus();
            };
        }

        void BuildHome()
        {
            status.Name = "status"; unsaved.Name = "unsaved";
            nameBox.Name = "nameBox"; nameBox.MaxLength = 40; nameBox.BackColor = Look.Card; nameBox.ForeColor = Look.Text; nameBox.BorderStyle = BorderStyle.FixedSingle;
            nameBox.AccessibleName = "Name (optional)"; nameBox.Dock = DockStyle.Fill; nameBox.Margin = new Padding(0, 0, 0, Px(8));
            FlowLayoutPanel inputs = Look.Row(newBtn, newBtcBtn, newEthBtn, saveBtn);
            inputs.Margin = new Padding(0, 0, 0, Px(8));
            manyBox.Name = "manyBox"; manyBox.Minimum = 1; manyBox.Maximum = 100; manyBox.Value = 10; manyBox.Width = Px(70); manyBox.AccessibleName = "How many wallets to make, 1 to 100";
            manyBox.BackColor = Look.Card; manyBox.ForeColor = Look.Text; manyBox.BorderStyle = BorderStyle.FixedSingle; manyBox.Margin = new Padding(0, 0, Px(8), 0); manyBox.Anchor = AnchorStyles.Left;
            Label manyLabel = Look.Label("Make many (1 to 100):", Look.Small, Look.Dim);
            manyLabel.Dock = DockStyle.None; manyLabel.Anchor = AnchorStyles.Left; manyLabel.Margin = new Padding(0, 0, Px(8), 0);
            manyBtn.Anchor = AnchorStyles.Left; manyBtcBtn.Anchor = AnchorStyles.Left; manyEthBtn.Anchor = AnchorStyles.Left;
            Label lengthLabel = Look.Label("Seed phrase:", Look.Small, Look.Dim);
            lengthLabel.Dock = DockStyle.None; lengthLabel.Anchor = AnchorStyles.Left; lengthLabel.Margin = new Padding(0, 0, Px(10), 0);
            words12.Checked = true;
            FlowLayoutPanel length = Look.Row(lengthLabel, words12, words24);
            length.Margin = new Padding(0, 0, 0, Px(6));
            FlowLayoutPanel many = Look.Row(manyLabel, manyBox, manyBtn, manyBtcBtn, manyEthBtn);
            many.Margin = new Padding(0, 0, 0, Px(8));
            unsaved.BackColor = Look.WarnBack; unsaved.Padding = new Padding(Px(10), Px(6), Px(10), Px(6));
            list.Name = "list"; Look.DarkScroll(list); list.Dock = DockStyle.Fill; list.AutoScroll = true; list.Margin = new Padding(0, 0, 0, Px(8));
            TableLayoutPanel t = Look.Stack(status, length, Look.Label("Name (optional)", Look.Small, Look.Dim), nameBox, inputs, many, unsaved, empty, list, Look.Row(clearBtn));
            t.AutoSize = false;
            t.Controls[2].Margin = new Padding(0, 0, 0, 2);
            t.RowStyles[8] = new RowStyle(SizeType.Percent, 100F);
            home.Dock = DockStyle.Fill;
            home.Controls.Add(t);

            newBtcBtn.BackColor = newBtcBtn.FlatAppearance.BorderColor = Color.FromArgb(247, 160, 60); newBtcBtn.ForeColor = Color.FromArgb(43, 23, 0);
            newEthBtn.BackColor = newEthBtn.FlatAppearance.BorderColor = Color.FromArgb(183, 156, 255); newEthBtn.ForeColor = Color.FromArgb(29, 15, 61);
            newBtn.Click += delegate { Run(delegate { MakeWallet(CoinKind.Solana); }); };
            newBtcBtn.Click += delegate { Run(delegate { MakeWallet(CoinKind.Bitcoin); }); };
            newEthBtn.Click += delegate { Run(delegate { MakeWallet(CoinKind.Ethereum); }); };
            manyBtn.Click += delegate { MakeMany(CoinKind.Solana); };
            manyBtcBtn.Click += delegate { MakeMany(CoinKind.Bitcoin); };
            manyEthBtn.Click += delegate { MakeMany(CoinKind.Ethereum); };
            manyBox.Enter += delegate { AcceptButton = manyBtn; };
            manyBox.Leave += delegate { AcceptButton = newBtn; };
            saveBtn.Click += delegate { Run(SaveWallets); };
            clearBtn.Click += delegate { Run(ClearWallets); };
        }

        static RadioButton LengthButton(string name, string text)
        {
            RadioButton r = new RadioButton();
            r.Name = name; r.Text = text; r.AutoSize = true; r.Anchor = AnchorStyles.Left; r.Margin = new Padding(0, 0, 14, 0); r.UseMnemonic = false; r.Cursor = Cursors.Hand;
            r.ForeColor = Look.Text; r.Font = Look.Small;
            return r;
        }

        int WordCount { get { return words24.Checked ? 24 : 12; } }

        static string Plural(int n) { return n + (n == 1 ? " wallet" : " wallets"); }
        int UnsafeCount() { int n = 0; foreach (Wallet w in wallets) if (!w.Safe) n++; return n; }

        void Say(string text, bool bad)
        {
            status.ForeColor = bad ? Look.Bad : Look.Dim;
            status.Text = text.Length == 0 ? " " : text;
        }

        // One action at a time, so a double click or key repeat cannot do something twice.
        void Run(Action action)
        {
            if (busy) return;
            busy = true;
            try { action(); }
            catch (Exception e) { Say(e.Message, true); }
            finally { busy = false; }
        }

        static string CleanName(string s)
        {
            StringBuilder r = new StringBuilder();
            bool gap = false;
            for (int i = 0; i < s.Length; i++)
            {
                bool pair = char.IsSurrogatePair(s, i);
                UnicodeCategory k = CharUnicodeInfo.GetUnicodeCategory(s, i);
                if (char.IsWhiteSpace(s[i]) || k == UnicodeCategory.Control || k == UnicodeCategory.Format || k == UnicodeCategory.PrivateUse || (!pair && char.IsSurrogate(s[i]))) gap = r.Length > 0;
                else
                {
                    if (gap) r.Append(' ');
                    gap = false;
                    r.Append(s[i]);
                    if (pair) r.Append(s[i + 1]);
                }
                if (pair) i++;
            }
            return Cut(r.ToString(), 40);
        }

        // Cuts without leaving half of an emoji behind.
        static string Cut(string s, int max)
        {
            if (s.Length <= max) return s;
            return s.Substring(0, char.IsHighSurrogate(s[max - 1]) ? max - 1 : max).Trim();
        }

        // Two names are the same if they differ only in capitals or in look-alike forms of a character.
        static string NameKey(string s)
        {
            try { s = s.Normalize(NormalizationForm.FormKC); }
            catch (ArgumentException) { } // a character this Windows does not know
            return s.ToLowerInvariant();
        }

        // The name itself if it is free, or else the first free "Name (2)", "Name (3)"...
        string FreeName(string name)
        {
            for (int n = 1; ; n++)
            {
                string end = n == 1 ? "" : " (" + n + ")";
                string attempt = Cut(name, 40 - end.Length) + end;
                if (!usedNames.Contains(NameKey(attempt))) return attempt;
            }
        }

        // Solana Wallet 1, Solana Wallet 2... and the same for Bitcoin and Ethereum, skipping any that were typed already.
        string AutoName(CoinKind kind)
        {
            while (true)
            {
                string name = kind + " Wallet " + ++autoNumbers[kind];
                if (usedNames.Add(NameKey(name))) return name;
            }
        }

        void RoomFor(int count)
        {
            if (wallets.Count + count > MaxList)
                throw new InvalidOperationException("The list holds up to " + MaxList + " wallets, and has " + wallets.Count + ". Save it, then clear it to make more.");
        }

        // Every wallet, for any coin, gets a new seed phrase of its own.
        // Makes them in the background so the window stays alive, then adds all of them or none.
        void MakeMany(CoinKind kind)
        {
            if (busy) return;
            int count = (int)manyBox.Value, words = WordCount; // read once, so the whole batch is the same length
            try { RoomFor(count); }
            catch (InvalidOperationException e) { Say(e.Message, true); return; }
            busy = true;
            Say("Making " + Plural(count) + "...", false);
            Task.Run(() =>
            {
                Wallet[] batch = new Wallet[count];
                Exception problem = null;
                try { Parallel.For(0, count, i => { batch[i] = Keys.Create(words, kind); }); }
                catch (Exception e) { problem = e.GetBaseException(); }
                // Always finish on the window's own thread.
                try { BeginInvoke((Action)(() => AddMany(batch, problem))); }
                catch (InvalidOperationException) { } // the window was closed meanwhile
            });
        }

        void AddMany(Wallet[] batch, Exception problem)
        {
            try
            {
                if (problem != null) throw problem;
                foreach (Wallet w in batch) { w.Name = AutoName(w.Kind); wallets.Insert(0, w); }
                Render();
                bool longer = batch[0].Phrase.Split(' ').Length == 24;
                Say(batch.Length == 1 ? "Made " + batch[0].Name + (longer ? " (24 words)" : "") + "." : "Made " + Plural(batch.Length).Replace(" ", " " + batch[0].Coin + " ") + (longer ? " (24 words each)" : "") + ": " + batch[0].Name + " to " + batch[batch.Length - 1].Name + ".", false);
            }
            catch (Exception e) { Say(e.Message, true); }
            finally { busy = false; }
        }

        void MakeWallet(CoinKind kind)
        {
            RoomFor(1);
            int words = WordCount;
            Wallet w = Keys.Create(words, kind);
            string typed = CleanName(nameBox.Text);
            w.Name = typed.Length > 0 ? FreeName(typed) : AutoName(kind);
            usedNames.Add(NameKey(w.Name));
            wallets.Insert(0, w);
            nameBox.Clear();
            Render();
            Say("Made " + w.Name + (words == 24 ? " (24 words)" : "") + (typed.Length > 0 && w.Name != typed ? ", because that name was already used." : "."), false);
        }

        void SaveWallets()
        {
            if (wallets.Count == 0) throw new InvalidOperationException("There are no wallets to save yet.");
            List<Wallet> saving = new List<Wallet>(wallets);
            saving.Reverse(); // in the order they were made
            try { Parallel.ForEach(saving, Keys.Check); }
            catch (AggregateException e) { throw e.GetBaseException(); }
            string path;
            try
            {
                path = SafeFile.Save(SafeFile.Text(saving), n => prompts.AskWhere(this, n), t => prompts.Tell(this, t));
            }
            catch (Exception e)
            {
                throw new InvalidOperationException("The file was not saved, so nothing changed. " + e.Message);
            }
            if (path == null) { Say("Not saved, so nothing changed.", true); return; }
            foreach (Wallet w in saving) w.Safe = true;
            Render();
            Say("Saved " + Plural(saving.Count) + " to " + path + ". Open it and check, then keep it somewhere offline.", false);
        }

        void ClearWallets()
        {
            int n = UnsafeCount();
            string text = n > 0 ? Plural(n) + " not saved or written down will be lost for good. Clear the list?" : "Make sure you can open your saved file or read your written words. The list cannot be brought back. Clear it?";
            if (!prompts.Confirm(this, text)) return;
            wallets.Clear();
            Render();
            Say("List cleared.", false);
        }

        void Reveal(Wallet w)
        {
            Keys.Check(w);
            prompts.ShowPhrase(this, w);
            Render();
        }

        void Render()
        {
            list.SuspendLayout();
            if (wallets.Count == 0 && rows.Count > 0)
            {
                foreach (Row r in rows.Values) r.Panel.Dispose(); // also takes it off the list
                rows.Clear();
            }
            // Docked rows stack in reverse, so the newest is added last to end up on top.
            List<Control> added = new List<Control>();
            for (int i = wallets.Count - 1; i >= 0; i--)
            {
                Row r;
                if (!rows.TryGetValue(wallets[i], out r)) { r = MakeRow(wallets[i]); rows.Add(wallets[i], r); added.Add(r.Panel); }
                r.Update();
            }
            list.Controls.AddRange(added.ToArray());
            list.ResumeLayout();
            if (added.Count > 0) list.AutoScrollPosition = Point.Empty; // show the newest
            int n = UnsafeCount();
            unsaved.Visible = n > 0;
            unsaved.Text = Plural(n) + " not saved yet. Closing this window erases " + (n == 1 ? "it." : "them.");
            empty.Visible = wallets.Count == 0;
            clearBtn.Visible = wallets.Count > 0;
        }

        sealed class Row { public Panel Panel; public Action Update; }

        Row MakeRow(Wallet w)
        {
            Label name = Look.Label(w.Name, Look.Bold, Look.Text);
            name.Margin = new Padding(0, 0, 0, 2);
            Label address = Look.Label("", Look.Small, Look.Dim);
            address.Margin = new Padding(0, 0, 0, 4);
            Button copy = Look.Button("copyBtn", "Copy address", false), show = Look.Button("showBtn", "Show seed phrase", false);
            copy.Click += delegate { Run(delegate { prompts.Copy(w.Address); Say("Copied the " + w.Coin + " address of " + w.Name + ".", false); }); };
            show.Click += delegate { BeginInvoke((Action)(() => Run(delegate { Reveal(w); }))); };
            TableLayoutPanel card = Look.Stack(name, address, Look.Row(copy, show));
            card.BackColor = Look.Card; card.Padding = new Padding(Px(14), Px(10), Px(14), Px(10)); card.Dock = DockStyle.Top;
            Panel row = new Panel();
            row.Dock = DockStyle.Top; row.AutoSize = true; row.AutoSizeMode = AutoSizeMode.GrowAndShrink; row.Padding = new Padding(0, 0, Px(4), Px(8)); row.Tag = w;
            row.Controls.Add(card);
            bool? shown = null;
            return new Row
            {
                Panel = row,
                Update = delegate
                {
                    if (shown == w.Safe) return;
                    shown = w.Safe;
                    address.Text = w.Safe ? w.Coin + ": " + w.Address : w.Coin + ". Save it or write it down to see its address.";
                    address.Font = w.Safe ? Look.Mono : Look.Small;
                    copy.Visible = w.Safe;
                },
            };
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            int n = UnsafeCount();
            if (e.CloseReason != CloseReason.WindowsShutDown && n > 0 &&
                !prompts.Confirm(this, (n == 1 ? "1 wallet is" : n + " wallets are") + " not saved and will be lost for good. Close anyway?")) e.Cancel = true;
            base.OnFormClosing(e);
        }
    }

    // Shows the words, and hides them again after a while. 24 words take longer to write down.
    sealed class PhraseForm : Form
    {
        public static int MinutesFor(Wallet w) { return w.Phrase.Split(' ').Length > 12 ? 4 : 2; }
        readonly Wallet wallet;
        readonly Timer timer = new Timer();
        readonly TableLayoutPanel after;
        readonly TableLayoutPanel before;
        readonly Label address = Look.Label("", Look.Mono, Look.Dim);
        readonly Button notYet = Look.Button("notYetBtn", "Not yet", false), done = Look.Button("doneBtn", "Done", true);

        public PhraseForm(Wallet w, int hideAfterMs)
        {
            wallet = w;
            Text = "WalletMaker"; BackColor = Look.Back; ForeColor = Look.Text; Font = Look.Normal;
            FormBorderStyle = FormBorderStyle.FixedDialog; MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false; ShowIcon = false;
            StartPosition = FormStartPosition.CenterParent;
            int unit = DeviceDpi;
            TableLayoutPanel grid = new TableLayoutPanel();
            string[] words = w.Phrase.Split(' ');
            int columns = words.Length > 12 ? 4 : 3;
            grid.ColumnCount = columns; grid.AutoSize = true; grid.Dock = DockStyle.Fill; grid.Margin = new Padding(0, 0, 0, 12);
            for (int i = 0; i < columns; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / columns));
            for (int i = 0; i < words.Length; i++)
            {
                Label l = Look.Label((i + 1) + ". " + words[i], Look.Mono, Look.Text);
                l.Name = "word"; l.BackColor = Look.Card; l.Padding = new Padding(8); l.Margin = new Padding(0, 0, 8, 8);
                grid.Controls.Add(l, i % columns, i / columns);
            }
            Button wrote = Look.Button("wroteBtn", "I wrote them all down", true);
            before = Look.Stack(Look.Label("Write these words down in this order. Make sure nobody can see your screen and nothing is recording it.", Look.Small, Look.Text), Look.Row(wrote, notYet));
            after = Look.Stack(Look.Label("To use it, import this seed phrase into " + (w.Kind == CoinKind.Ethereum ? "an " : "a ") + w.Coin + " wallet app. " + (w.Kind == CoinKind.Bitcoin ? "If it asks for a type, choose Native SegWit (BIP84). " : "") + "Before sending money, check that the app shows this address:", Look.Small, Look.Text), address, Look.Row(done));
            address.Name = "address";
            TableLayoutPanel all = Look.Stack(Look.Label(w.Name, Look.Heading, Look.Text), grid, before, after, Look.Label("Never enter these words on a website or send them to anyone. They hide again in " + MinutesFor(w) + " minutes.", Look.Small, Look.Dim));
            all.Controls[4].Margin = new Padding(0, 14, 0, 0);
            all.Dock = DockStyle.Top; all.Padding = new Padding(unit / 4);
            Controls.Add(all);
            ClientSize = new Size(columns == 4 ? unit * 7 : unit * 11 / 2, unit * 4);
            Load += delegate { ClientSize = new Size(ClientSize.Width, all.Height); CenterToParent(); };
            all.SizeChanged += delegate { ClientSize = new Size(ClientSize.Width, all.Height); };
            wrote.Click += delegate { wallet.Safe = true; SetSafe(true); };
            notYet.Click += delegate { Close(); };
            done.Click += delegate { Close(); };
            timer.Interval = hideAfterMs;
            timer.Tick += delegate { Close(); };
            timer.Start();
            SetSafe(wallet.Safe);
        }

        void SetSafe(bool safe)
        {
            address.Text = safe ? wallet.Coin + ": " + wallet.Address : "";
            before.Visible = !safe;
            after.Visible = safe;
            CancelButton = safe ? done : notYet; // Escape
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Look.Protect(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
