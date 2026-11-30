using System;
using System.Drawing;
using System.Windows.Forms;
using LaudoPC.Coleta;
using LaudoPC.Core;
using LaudoPC.Painel;

namespace LaudoPC.UI;

// "Conectar à loja": o técnico cola a chave de licença, o programa confere no painel e grava no laudopc.ini.
// Aparece sozinha quando falta a chave; depois, pelo link "Loja" no topo da janela.
public sealed class ConfigForm : Form
{
    static readonly Color Brand = Color.FromArgb(0x1c, 0x39, 0x8e);
    static readonly Color Muted = Color.FromArgb(0x62, 0x74, 0x8e);
    static readonly Color Ok = Color.FromArgb(0x00, 0x7a, 0x55);
    static readonly Color Crit = Color.FromArgb(0xc1, 0x00, 0x07);

    readonly TextBox txtKey, txtUrl;
    readonly Label lblResult;
    readonly Button btnConnect;
    readonly Registro log;

    public string Url { get; private set; }
    public string Key { get; private set; }
    public TabelaPainel Tabela { get; private set; }

    public ConfigForm(string currentUrl, string currentKey, Registro log)
    {
        this.log = log;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10F);
        Text = "Conectar à loja";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        BackColor = Color.White;
        ClientSize = new Size(520, 400);

        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(20) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Add(Control c) { t.RowStyles.Add(new RowStyle(SizeType.AutoSize)); t.Controls.Add(c); }

        Add(new Label { Text = "Chave de licença da loja", Font = new Font("Segoe UI Semibold", 13F), AutoSize = true });
        Add(new Label
        {
            Text = "Com a chave, o programa usa o nome e a tabela de preços da sua loja e envia os laudos para o seu painel. " +
                   "A chave fica no painel, em Loja e licença (só o dono vê).",
            AutoSize = true,
            MaximumSize = new Size(470, 0),
            ForeColor = Muted,
            Margin = new Padding(0, 6, 0, 12),
        });

        txtKey = new TextBox
        {
            Dock = DockStyle.Top,
            Font = new Font("Consolas", 13F),
            CharacterCasing = CharacterCasing.Upper,
            MaxLength = 40,
            Text = currentKey ?? "",
        };
        Add(txtKey);
        Add(new Label { Text = "Exemplo: LPC-ABCDE-FGHJK-MNPQR-STUVW", AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 2, 0, 12) });

        Add(new Label { Text = "Endereço do painel (só mude se o suporte pedir)", AutoSize = true, ForeColor = Muted });
        txtUrl = new TextBox { Dock = DockStyle.Top, Text = string.IsNullOrWhiteSpace(currentUrl) ? Loja.DefaultPanelUrl : currentUrl.Trim() };
        Add(txtUrl);

        lblResult = new Label { AutoSize = true, MaximumSize = new Size(470, 0), Margin = new Padding(0, 14, 0, 0) };
        Add(lblResult);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(0, 12, 0, 0) };
        btnConnect = new Button
        {
            Text = "Conferir e salvar",
            AutoSize = true,
            Padding = new Padding(10, 3, 10, 3),
            MinimumSize = new Size(0, 36),
            BackColor = Brand,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI Semibold", 10.5F),
        };
        btnConnect.FlatAppearance.BorderSize = 0;
        btnConnect.Click += async (_, _) => await ConnectAsync();
        var btnSkip = new Button { Text = "Usar sem painel", AutoSize = true, Padding = new Padding(8, 3, 8, 3), MinimumSize = new Size(0, 36), DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(btnConnect);
        buttons.Controls.Add(btnSkip);

        Controls.Add(t);
        Controls.Add(buttons);
        AcceptButton = btnConnect;
        CancelButton = btnSkip;
    }

    async System.Threading.Tasks.Task ConnectAsync()
    {
        var key = Loja.NormalizeKey(txtKey.Text);
        if (key == null)
        {
            Show("A chave não está no formato certo. Ela começa com LPC- e tem 4 grupos de 5 letras ou números.", Crit);
            txtKey.Focus();
            return;
        }
        var url = txtUrl.Text.Trim().TrimEnd('/');
        var client = PainelClient.ForKey(url, key, log);
        if (client == null)
        {
            Show("O endereço do painel não é válido.", Crit);
            return;
        }

        btnConnect.Enabled = false;
        Show("Conferindo a chave no painel...", Muted);
        try
        {
            Tabela = await client.BaixarTabelaAsync();
            Url = url;
            Key = key;
            txtKey.Text = key;
            Show($"Chave confirmada: {Tabela.StoreName ?? "loja encontrada"}.", Ok);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Show("Não foi possível confirmar: " + PainelClient.NetworkMessage(ex), Crit);
        }
        finally
        {
            btnConnect.Enabled = true;
        }
    }

    void Show(string text, Color color)
    {
        lblResult.Text = text;
        lblResult.ForeColor = color;
    }
}
