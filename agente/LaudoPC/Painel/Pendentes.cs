using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using LaudoPC.Coleta;

namespace LaudoPC.Painel;

// Laudos que não subiram para o painel (sem internet, painel fora do ar).
// A pasta do laudo ganha "envio-pendente.txt" com o final da chave da loja; na próxima vez que o programa
// conseguir falar com o painel, reenvia os pendentes da mesma loja.
public static class Pendentes
{
    const string Marker = "envio-pendente.txt";
    const string Refused = "envio-recusado.txt";
    const int MaxPerRun = 20;
    const int MaxAgeDays = 60;

    static string Hint(string key) => key == null || key.Length < 5 ? "" : key.Substring(key.Length - 5);

    public static void Mark(string folder, string key)
    {
        try { File.WriteAllText(Path.Combine(folder, Marker), Hint(key), new UTF8Encoding(false)); }
        catch { }
    }

    public static void Clear(string folder)
    {
        try { File.Delete(Path.Combine(folder, Marker)); }
        catch { }
    }

    public static void WriteSent(string folder, string url)
    {
        File.WriteAllText(Path.Combine(folder, "enviado.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm}\r\n{url}\r\n", new UTF8Encoding(false));
        Clear(folder);
    }

    // Devolve quantos foram enviados. Para no primeiro erro de conexão ou de chave.
    public static async Task<int> ReenviarAsync(string root, PainelClient painel, string key, string skipFolder, Registro log)
    {
        if (painel == null || !Directory.Exists(root)) return 0;
        var hint = Hint(key);
        string[] folders;
        try
        {
            folders = Directory.GetDirectories(root)
                .Where(d => !string.Equals(d, skipFolder, StringComparison.OrdinalIgnoreCase))
                .Where(d => File.Exists(Path.Combine(d, Marker)) && File.Exists(Path.Combine(d, "laudo.json")))
                .Where(d => Directory.GetCreationTime(d) > DateTime.Now.AddDays(-MaxAgeDays))
                .OrderBy(Directory.GetCreationTime)
                .Take(MaxPerRun)
                .ToArray();
        }
        catch (Exception ex)
        {
            log.Error("procurar laudos pendentes", ex);
            return 0;
        }

        int sent = 0;
        foreach (var folder in folders)
        {
            try
            {
                if (File.ReadAllText(Path.Combine(folder, Marker)).Trim() != hint) continue; // laudo de outra loja
                var r = await painel.EnviarAsync(File.ReadAllText(Path.Combine(folder, "laudo.json"), Encoding.UTF8));
                if (r.Ok)
                {
                    WriteSent(folder, r.Url);
                    log.Log($"Pendente enviado: {Path.GetFileName(folder)} → {r.Url}");
                    sent++;
                }
                else if (r.Rejected)
                {
                    // O painel não aceita este laudo: não adianta tentar de novo.
                    File.WriteAllText(Path.Combine(folder, Refused), r.Error ?? "", new UTF8Encoding(false));
                    Clear(folder);
                    log.Log($"Pendente recusado: {Path.GetFileName(folder)}: {r.Error}");
                }
                else
                {
                    log.Log($"Reenvio interrompido: {r.Error}");
                    break;
                }
            }
            catch (Exception ex) { log.Error("reenviar " + Path.GetFileName(folder), ex); }
        }
        return sent;
    }
}
