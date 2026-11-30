using System;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using LaudoPC.Core;
using LaudoPC.UI;

namespace LaudoPC;

static class Program
{
    static string baseDir;

    [STAThread]
    static void Main(string[] args)
    {
        baseDir = AppDomain.CurrentDomain.BaseDirectory;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Crash(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash(e.ExceptionObject as Exception);

        var v = typeof(Program).Assembly.GetName().Version;
        var version = $"{v.Major}.{v.Minor}.{v.Build}";
        int t3d = Array.IndexOf(args, "--teste3d");
        if (t3d >= 0)
        {
            // Teste do teste 3D: grava teste3d.txt ao lado do programa.
            var log = new Coleta.Registro();
            var f = new Video3DForm(log) { Auto = true };
            if (t3d + 1 < args.Length && int.TryParse(args[t3d + 1], out var secs)) f.TestSeconds = secs;
            Application.Run(f);
            var c = f.Result;
            File.WriteAllText(Path.Combine(baseDir, "teste3d.txt"),
                (c == null ? "sem resultado" : $"{c.Status}: {c.Summary}\r\n" + string.Join("\r\n", c.Details.ConvertAll(d => d.Label + ": " + d.Value))) +
                "\r\n\r\n" + log, new UTF8Encoding(false));
            return;
        }
        if (Array.IndexOf(args, "--teste-externo") >= 0)
        {
            // Teste do disco externo: lê o primeiro disco USB (fora o do programa) e grava externo.txt.
            var log = new Coleta.Registro();
            var disks = Coleta.DiscoExterno.List(log, baseDir);
            string text = "nenhum disco USB";
            if (disks.Count > 0)
            {
                var f = new DiscoExternoForm(disks[0], 1, log);
                Application.Run(f);
                var c = f.Result;
                text = c == null ? "sem resultado" : $"{c.Id} {c.Title}\r\n{c.Status}: {c.Summary}\r\n" +
                       string.Join("\r\n", c.Details.ConvertAll(d => d.Label + ": " + d.Value)) + "\r\nRecomendação: " + c.Recommendation;
            }
            File.WriteAllText(Path.Combine(baseDir, "externo.txt"), text + "\r\n\r\n" + log, new UTF8Encoding(false));
            return;
        }
        var form = new MainForm(Loja.Load(baseDir), baseDir, version);
        int auto = Array.IndexOf(args, "--auto");
        if (auto >= 0) form.AutoCustomer = auto + 1 < args.Length ? args[auto + 1] : "Teste automático";
        Application.Run(form);
    }

    public static bool IsAdmin()
    {
        try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
        catch { return false; }
    }

    static int crashing;

    static void Crash(Exception ex)
    {
        if (Interlocked.Exchange(ref crashing, 1) == 1) return;
        var text = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\r\n{ex}\r\n";
        string path = null;
        foreach (var dir in new[] { baseDir, Path.GetTempPath() })
        {
            try
            {
                path = Path.Combine(dir, "LaudoPC-erro.txt");
                File.AppendAllText(path, text, Encoding.UTF8);
                break;
            }
            catch { path = null; }
        }
        MessageBox.Show("O LaudoPC encontrou um erro inesperado." + (path != null ? $"\n\nDetalhes em:\n{path}" : "") + $"\n\n{ex?.Message}",
            "LaudoPC", MessageBoxButtons.OK, MessageBoxIcon.Error);
        Interlocked.Exchange(ref crashing, 0);
    }
}
