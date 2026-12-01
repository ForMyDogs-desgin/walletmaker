using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

[assembly: AssemblyTitle("WalletMaker")]
[assembly: AssemblyProduct("WalletMaker")]
[assembly: AssemblyDescription("Makes Solana, Bitcoin and Ethereum wallets on this computer")]
[assembly: AssemblyVersion("1.6.0.0")]
[assembly: AssemblyFileVersion("1.6.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace WalletMakerApp
{
    static class Program
    {
        [DllImport("kernel32.dll")]
        static extern bool SetDefaultDllDirectories(uint flags);
        [DllImport("kernel32.dll")]
        static extern int WerSetFlags(uint flags);

        [STAThread]
        static void Main()
        {
            SetDefaultDllDirectories(0x800);  // load Windows libraries only from System32
            WerSetFlags(1);                   // leave memory, and so seed phrases, out of any crash report
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate { MessageBox.Show("Something went wrong. Your list is still open.", "WalletMaker", MessageBoxButtons.OK, MessageBoxIcon.Warning); };
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Keys.SelfTest();
            }
            catch (Exception)
            {
                MessageBox.Show("WalletMaker's self-test failed on this computer, so it will not make wallets here.", "WalletMaker", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Application.Run(new MainForm(new Prompts()));
        }
    }

    sealed class Prompts : IPrompts
    {
        public string AskWhere(IWin32Window owner, string name)
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = "Save your wallets (a USB drive is safest)";
                d.Filter = "Text file (*.txt)|*.txt";
                d.DefaultExt = "txt";
                d.AddExtension = true;
                d.FileName = name;
                d.OverwritePrompt = false; // SafeFile refuses to replace files
                d.RestoreDirectory = true;
                return d.ShowDialog(owner) == DialogResult.OK ? d.FileName : null;
            }
        }

        public void Tell(IWin32Window owner, string text) { MessageBox.Show(owner, text, "WalletMaker", MessageBoxButtons.OK, MessageBoxIcon.Information); }

        public bool Confirm(IWin32Window owner, string text)
        {
            return MessageBox.Show(owner, text, "WalletMaker", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        public void ShowPhrase(IWin32Window owner, Wallet wallet)
        {
            using (PhraseForm f = new PhraseForm(wallet, PhraseForm.MinutesFor(wallet) * 60000)) f.ShowDialog(owner);
        }

        public void Copy(string text) { Clipboard.SetText(text); }
    }
}
