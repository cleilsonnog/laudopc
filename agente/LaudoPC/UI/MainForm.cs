using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using LaudoPC.Coleta;
using LaudoPC.Core;
using LaudoPC.Painel;

namespace LaudoPC.UI;

// Janela principal: dados do atendimento à esquerda; à direita, as etapas da análise e o orçamento (abas).
// A análise começa sozinha ao abrir, enquanto o técnico preenche os dados do cliente.
// Ao gerar, o laudo é salvo no pendrive e, se o painel estiver configurado, enviado e mostrado em QR code.
public sealed class MainForm : Form
{
    static readonly Color Brand = Color.FromArgb(0x1c, 0x39, 0x8e);
    static readonly Color Ok = Color.FromArgb(0x00, 0x7a, 0x55);
    static readonly Color Warn = Color.FromArgb(0xa6, 0x5f, 0x00);
    static readonly Color Crit = Color.FromArgb(0xc1, 0x00, 0x07);
    static readonly Color Muted = Color.FromArgb(0x62, 0x74, 0x8e);

    readonly Loja loja;
    readonly string baseDir;
    readonly string version;
    readonly Registro log = new();
    readonly List<Etapa> etapas = Etapa.All();

    TextBox txtName, txtPhone, txtOs, txtTech, txtComplaint;
    ListView list;
    Button btnSkip, btnGenerate, btnOpen, btnFolder, btnSend, btnQr, btnManual;
    readonly ContextMenuStrip manualMenu = new();
    readonly List<Check> externoChecks = new(); // discos externos testados (pode ser mais de um)
    Check tecladoCheck;          // teste manual do teclado (opcional)
    ListViewItem tecladoRow;
    Check video3DCheck;          // teste 3D manual da placa de vídeo (opcional)
    ListViewItem video3DRow;
    Label lblStatus, lblTitle;
    TabControl tabs;
    TabPage tabBudget;
    OrcamentoPanel orcamento;
    PainelClient painel;
    LinkLabel lnkConfig;

    TaskCompletionSource<bool> skip;
    bool analysisDone;
    ComputerInfo computer;
    readonly List<Check> checks = new();
    string lastHtml, lastFolder;
    Laudo lastLaudo;
    bool resending;
    string resentNote; // "2 laudos pendentes enviados", mostrado no rodapé
    bool osAuto, settingOs; // nº da OS preenchido pelo programa (o técnico pode trocar)

    // Teste sem cliques (LaudoPC.exe --auto "Nome"): analisa, gera o laudo e fecha.
    public string AutoCustomer;

    public MainForm(Loja loja, string baseDir, string version)
    {
        this.loja = loja;
        this.baseDir = baseDir;
        this.version = version;
        painel = PainelClient.For(loja, log);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.75F);
        Text = "LaudoPC · " + loja.Name;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1000, 620);
        MinimumSize = new Size(860, 560);
        BackColor = Color.FromArgb(0xf1, 0xf5, 0xf9);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        BuildLayout();
        ResumeLayout(false);
        PerformLayout();

        Shown += async (_, _) =>
        {
            SuggestOs(null);
            var tabela = LoadTabelaAsync();
            var analysis = RunAnalysisAsync();
            // Sem chave: pede logo (a análise continua rodando por trás).
            if (painel == null && AutoCustomer == null) ShowConfig();
            await analysis;
            if (AutoCustomer != null)
            {
                await tabela; // no teste automático, espera a tabela para o orçamento sair com os preços
                await ResendPendingAsync();
                txtName.Text = AutoCustomer;
                await GenerateReportAsync(open: false);
                Close();
            }
        };
    }

    void BuildLayout()
    {
        // Cabeçalho
        var header = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Brand, Padding = new Padding(16, 0, 16, 0) };
        var title = lblTitle = new Label
        {
            Text = "LaudoPC  ·  " + loja.Name,
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 14F),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
        header.Controls.Add(title);
        lnkConfig = new LinkLabel
        {
            Text = painel == null ? "Conectar à loja (chave de licença)" : "Trocar chave da loja",
            LinkColor = Color.FromArgb(0xfe, 0xf3, 0xc6),
            ActiveLinkColor = Color.White,
            VisitedLinkColor = Color.FromArgb(0xfe, 0xf3, 0xc6),
            Dock = DockStyle.Right,
            AutoSize = false,
            Width = 300,
            TextAlign = ContentAlignment.MiddleRight,
        };
        lnkConfig.LinkClicked += (_, _) => ShowConfig();
        header.Controls.Add(lnkConfig);

        // Rodapé com as ações
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = Color.White, Padding = new Padding(16, 12, 16, 12) };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false };
        btnGenerate = MakeButton("Aguarde a análise...", primary: true);
        btnGenerate.Enabled = false;
        btnGenerate.Click += async (_, _) => await GenerateReportAsync();
        btnOpen = MakeButton("Abrir laudo");
        btnOpen.Visible = false;
        btnOpen.Click += (_, _) => OpenFile(lastHtml);
        btnFolder = MakeButton("Pasta dos laudos");
        btnFolder.Click += (_, _) => OpenFile(ReportsRoot(create: true));
        btnSend = MakeButton("Tentar enviar de novo");
        btnSend.Visible = false;
        btnSend.Click += async (_, _) => await SendAsync(showQr: true);
        btnQr = MakeButton("QR code do laudo");
        btnQr.Visible = false;
        btnQr.Click += (_, _) => ShowQr();
        buttons.Controls.AddRange(new Control[] { btnGenerate, btnQr, btnSend, btnOpen, btnFolder });
        lblStatus = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Muted, AutoEllipsis = true };
        footer.Controls.Add(lblStatus);
        footer.Controls.Add(buttons);

        // Centro: duas colunas
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(10) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.Controls.Add(BuildServiceBox(), 0, 0);
        tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 5) };
        var tabAnalysis = new TabPage("Análise do computador") { BackColor = Color.White, Padding = new Padding(6) };
        tabAnalysis.Controls.Add(BuildAnalysisBox());
        orcamento = new OrcamentoPanel();
        orcamento.Changed += UpdateBudgetTab;
        tabBudget = new TabPage("Orçamento") { BackColor = Color.White };
        tabBudget.Controls.Add(orcamento);
        tabs.TabPages.Add(tabAnalysis);
        tabs.TabPages.Add(tabBudget);
        grid.Controls.Add(tabs, 1, 0);

        Controls.Add(grid);
        Controls.Add(footer);
        Controls.Add(header);
    }

    Control BuildServiceBox()
    {
        var box = new GroupBox { Text = "Atendimento", Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = Color.White };
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void Field(string label, Control input)
        {
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 6, 0, 2) });
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            input.Dock = DockStyle.Top;
            input.Margin = new Padding(0, 0, 0, 4);
            t.Controls.Add(input);
        }

        txtName = new TextBox { MaxLength = 120 };
        txtPhone = new TextBox { MaxLength = 30 };
        txtOs = new TextBox { MaxLength = 40 };
        txtOs.TextChanged += (_, _) => { if (!settingOs) osAuto = false; };
        txtTech = new TextBox { MaxLength = 80, Text = LoadLastTechnician() };
        txtComplaint = new TextBox { MaxLength = 600, Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 120, AcceptsReturn = true };

        Field("Nome do cliente *", txtName);
        Field("Telefone / WhatsApp", txtPhone);
        var row = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, AutoSize = true, Margin = Padding.Empty };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        row.Controls.Add(new Label { Text = "Nº da OS", AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 6, 0, 2) }, 0, 0);
        row.Controls.Add(new Label { Text = "Técnico", AutoSize = true, ForeColor = Muted, Margin = new Padding(6, 6, 0, 2) }, 1, 0);
        txtOs.Dock = DockStyle.Fill;
        txtTech.Dock = DockStyle.Fill;
        txtOs.Margin = new Padding(0, 0, 6, 4);
        txtTech.Margin = new Padding(6, 0, 0, 4);
        row.Controls.Add(txtOs, 0, 1);
        row.Controls.Add(txtTech, 1, 1);
        row.Dock = DockStyle.Top;
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.Controls.Add(row);
        Field("Relato do cliente (o que ele disse que acontece)", txtComplaint);

        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.Controls.Add(new Label
        {
            Text = "O LaudoPC só lê informações do computador. Nada é alterado, apagado ou instalado.",
            AutoSize = true,
            MaximumSize = new Size(360, 0),
            ForeColor = Muted,
            Margin = new Padding(0, 12, 0, 0),
        });

        txtName.TextChanged += (_, _) => UpdateGenerateButton();
        box.Controls.Add(t);
        return box;
    }

    Control BuildAnalysisBox()
    {
        var box = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            MultiSelect = false,
            BorderStyle = BorderStyle.FixedSingle,
            ShowItemToolTips = true,
        };
        list.Columns.Add("Etapa", 190);
        list.Columns.Add("Situação", 110);
        list.Columns.Add("Resultado", 300);
        foreach (var e in etapas)
        {
            var item = new ListViewItem(new[] { e.Title, "Aguardando", "" }) { UseItemStyleForSubItems = false, Tag = e };
            item.SubItems[1].ForeColor = Muted;
            list.Items.Add(item);
        }
        list.Resize += (_, _) => list.Columns[2].Width = Math.Max(120, list.ClientSize.Width - list.Columns[0].Width - list.Columns[1].Width - 4);

        var bar = new Panel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(0, 8, 0, 0) };
        btnSkip = MakeButton("Pular etapa");
        btnSkip.Dock = DockStyle.Left;
        btnSkip.Enabled = false;
        btnSkip.Click += (_, _) => skip?.TrySetResult(true);
        bar.Controls.Add(new Label
        {
            Text = "Cada etapa tem tempo limite. Se uma demorar, ela é pulada e o laudo sai mesmo assim.",
            Dock = DockStyle.Fill,
            ForeColor = Muted,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 0, 0),
        });
        bar.Controls.Add(btnSkip);
        // Testes que precisam do técnico: num botão só, para a barra não lotar.
        btnManual = MakeButton("Testes manuais ▾");
        btnManual.Dock = DockStyle.Right;
        manualMenu.Items.Add("Teclado (tecla por tecla)", null, (_, _) => TestKeyboard());
        manualMenu.Items.Add("Teste 3D da placa de vídeo", null, (_, _) => TestVideo3D());
        manualMenu.Items.Add("Disco externo (USB)...", null, (_, _) => TestExternalDisk());
        btnManual.Click += (_, _) => manualMenu.Show(btnManual, new Point(0, btnManual.Height));
        bar.Controls.Add(btnManual);

        box.Controls.Add(list);
        box.Controls.Add(bar);
        return box;
    }

    static Button MakeButton(string text, bool primary = false)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10, 3, 10, 3),
            Margin = new Padding(8, 0, 0, 0),
            UseVisualStyleBackColor = !primary,
            MinimumSize = new Size(0, 34),
        };
        if (primary)
        {
            b.BackColor = Brand;
            b.ForeColor = Color.White;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Font = new Font("Segoe UI Semibold", 10.5F);
        }
        return b;
    }

    // ---------- Análise ----------

    async Task RunAnalysisAsync()
    {
        log.Log($"LaudoPC {version} · Windows {Environment.OSVersion.Version} · {(Environment.Is64BitOperatingSystem ? "64" : "32")} bits · admin={Program.IsAdmin()}");
        var ctx = new Contexto { Log = log };
        btnSkip.Enabled = true;
        lblStatus.Text = "Analisando o computador... preencha os dados do atendimento enquanto isso.";

        foreach (ListViewItem item in list.Items)
        {
            var etapa = (Etapa)item.Tag;
            SetRow(item, "Executando...", Brand, "");
            item.EnsureVisible();
            skip = new TaskCompletionSource<bool>();
            log.Log($"--- {etapa.Title}");
            var started = DateTime.Now;

            // Cancelamento: a etapa que ocupa o processador (teste de carga) precisa parar de verdade ao ser pulada.
            var cts = new System.Threading.CancellationTokenSource();
            bool finished = false;
            var row = item;
            ctx.Cancel = cts.Token;
            ctx.Progress = text => BeginInvoke(new Action(() => { if (!finished) SetRow(row, "Executando...", Brand, text); }));

            var work = Task.Run(() => etapa.Run(ctx));
            var timeout = Task.Delay(TimeSpan.FromSeconds(etapa.TimeoutSec));
            var done = await Task.WhenAny(work, timeout, skip.Task);
            finished = true;
            if (done != work) cts.Cancel();
            var secs = (DateTime.Now - started).TotalSeconds;

            string why = null;
            if (done == work && work.Status == TaskStatus.RanToCompletion)
            {
                var r = work.Result;
                if (r.Computer != null) ctx.Computer = computer = r.Computer;
                if (r.Disks != null && r.Disks.Count > 0 && computer != null) computer.Disks = r.Disks;
                checks.AddRange(r.Checks);
                ShowResult(item, r);
                log.Log($"Concluída em {secs:0.0}s");
            }
            else if (done == work)
            {
                var ex = work.Exception?.GetBaseException();
                log.Error(etapa.Title, ex ?? new Exception("falha desconhecida"));
                why = "Não foi possível concluir esta verificação neste computador.";
                SetRow(item, "Erro", Crit, ex?.Message ?? "");
            }
            else if (done == timeout)
            {
                // A tarefa continua em segundo plano, mas o resultado é descartado.
                log.Log($"Tempo limite ({etapa.TimeoutSec}s) esgotado");
                why = "A verificação demorou demais e foi interrompida.";
                SetRow(item, "Tempo esgotado", Warn, "Pulada automaticamente");
            }
            else
            {
                log.Log($"Pulada pelo técnico após {secs:0.0}s");
                why = "Etapa pulada pelo técnico.";
                SetRow(item, "Pulada", Muted, "");
            }
            if (why != null)
            {
                var fallback = etapa.Fallback?.Invoke(ctx, why);
                if (fallback != null) checks.Add(fallback);
            }
        }

        computer ??= Etapa.MinimalComputer();
        btnSkip.Enabled = false;
        analysisDone = true;
        int crit = checks.Count(c => c.Status == CheckStatus.CRITICO), att = checks.Count(c => c.Status == CheckStatus.ATENCAO);
        orcamento.Sugerir(AllChecks());
        lblStatus.Text = "Análise concluída: " + Regras.Resumo(checks) +
                         (orcamento.Count > 0 ? " Confira o orçamento antes de gerar o laudo." : "") +
                         (resentNote != null ? " " + resentNote : "");
        lblStatus.ForeColor = crit > 0 ? Crit : att > 0 ? Warn : Ok;
        UpdateGenerateButton();
        if (string.IsNullOrWhiteSpace(txtName.Text)) txtName.Focus();
    }

    void ShowResult(ListViewItem item, Resultado r)
    {
        if (r.Checks.Count == 0)
        {
            SetRow(item, "Concluída", Ok, r.Note ?? "");
            return;
        }
        var worst = r.Checks.OrderBy(c => Check.Severity(c.Status)).First();
        var color = worst.Status switch
        {
            CheckStatus.OK => Ok,
            CheckStatus.ATENCAO => Warn,
            CheckStatus.CRITICO => Crit,
            _ => Muted,
        };
        var text = r.Checks.Count == 1 ? worst.Summary : string.Join("  |  ", r.Checks.Select(c => $"{c.Title}: {Check.StatusLabel(c.Status)}"));
        SetRow(item, Check.StatusLabel(worst.Status), color, text);
        item.ToolTipText = string.Join("\n", r.Checks.Select(c => $"{c.Title}: {c.Summary}"));
    }

    static void SetRow(ListViewItem item, string status, Color color, string result)
    {
        item.SubItems[1].Text = status;
        item.SubItems[1].ForeColor = color;
        item.SubItems[2].Text = result;
    }

    // Depois da análise o botão fica sempre ativo: sem o nome do cliente, o clique explica o que falta
    // (botão cinza sem explicação parecia travado).
    void UpdateGenerateButton()
    {
        btnGenerate.Enabled = analysisDone;
        btnGenerate.Text = analysisDone ? "Gerar laudo" : "Aguarde a análise...";
    }

    // ---------- Laudo ----------

    async Task GenerateReportAsync(bool open = true)
    {
        bool auto = AutoCustomer != null;
        if (string.IsNullOrWhiteSpace(txtName.Text))
        {
            MessageBox.Show(this, "Informe o nome do cliente.", "LaudoPC", MessageBoxButtons.OK, MessageBoxIcon.Information);
            txtName.Focus();
            return;
        }

        var items = orcamento.Items(out var problem, out var noPrice);
        if (items == null)
        {
            tabs.SelectedTab = tabBudget;
            MessageBox.Show(this, problem, "LaudoPC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (noPrice > 0 && !auto)
        {
            var msg = noPrice == 1 ? "1 item do orçamento está sem preço (R$ 0,00)." : $"{noPrice} itens do orçamento estão sem preço (R$ 0,00).";
            if (MessageBox.Show(this, msg + "\n\nGerar o laudo assim mesmo?", "LaudoPC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                tabs.SelectedTab = tabBudget;
                return;
            }
        }

        static string N(TextBox t) => string.IsNullOrWhiteSpace(t.Text) ? null : t.Text.Trim();
        var laudo = new Laudo
        {
            AgentVersion = version,
            GeneratedAt = DateTimeOffset.Now,
            Service = new ServiceInfo
            {
                CustomerName = N(txtName),
                CustomerPhone = N(txtPhone),
                OsNumber = N(txtOs),
                Technician = N(txtTech),
                Complaint = N(txtComplaint),
            },
            Computer = computer,
            Checks = AllChecks(),
            BudgetItems = items,
            BudgetNote = orcamento.Note,
        };

        try
        {
            var root = ReportsRoot(create: true);
            var name = $"{laudo.GeneratedAt:yyyy-MM-dd HHmm} {Fmt.SafeFileName(laudo.Service.CustomerName)}";
            if (laudo.Service.OsNumber != null) name += " OS " + Fmt.SafeFileName(laudo.Service.OsNumber, 20);
            var folder = Path.Combine(root, name);
            for (int n = 2; Directory.Exists(folder); n++) folder = Path.Combine(root, $"{name} ({n})");
            Directory.CreateDirectory(folder);

            lastLaudo = laudo;
            lastFolder = folder;
            lastHtml = Path.Combine(folder, "laudo.html");
            SaveFiles();
            SaveLastTechnician(laudo.Service.Technician);
            SaveLastOs(laudo.Service.OsNumber);

            lblStatus.Text = "Laudo salvo em " + folder;
            lblStatus.ForeColor = Ok;
            btnOpen.Visible = true;
            btnSend.Visible = false;
            btnQr.Visible = false;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível salvar o laudo:\n" + ex.Message, "LaudoPC", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (painel != null) await SendAsync(showQr: !auto);
        if (open) OpenFile(lastHtml);
    }

    void SaveFiles()
    {
        var utf8 = new UTF8Encoding(false);
        File.WriteAllText(lastHtml, Html.Render(lastLaudo, loja), utf8);
        File.WriteAllText(Path.Combine(lastFolder, "laudo.json"), lastLaudo.ToJson(), utf8);
        File.WriteAllText(Path.Combine(lastFolder, "registro.txt"), log.ToString(), utf8);
    }

    // Envia o último laudo ao painel. Se der certo, o HTML ganha o link e o QR code; se falhar, o laudo
    // continua salvo no pendrive e o técnico pode tentar de novo.
    async Task SendAsync(bool showQr)
    {
        if (painel == null || lastLaudo == null) return;
        btnGenerate.Enabled = btnSend.Enabled = false;
        lblStatus.Text = "Enviando o laudo ao painel...";
        lblStatus.ForeColor = Muted;
        try
        {
            var r = await painel.EnviarAsync(lastLaudo.ToJson());
            if (r.Ok)
            {
                lastLaudo.PublicUrl = r.Url;
                lastLaudo.PublicUrlExpires = r.ExpiresAt;
                if (lastLaudo.Service.OsNumber == null && r.OsNumber != null)
                {
                    lastLaudo.Service.OsNumber = r.OsNumber; // numerado pelo painel
                    SaveLastOs(r.OsNumber);
                }
                log.Log("Laudo enviado: " + r.Url);
                try
                {
                    SaveFiles();
                    Pendentes.WriteSent(lastFolder, r.Url);
                }
                catch (Exception ex) { log.Error("salvar laudo com link", ex); }
                lblStatus.Text = "Laudo salvo e enviado ao painel. Link: " + r.Url;
                lblStatus.ForeColor = Ok;
                btnSend.Visible = false;
                btnQr.Visible = true;
                if (showQr) ShowQr();
            }
            else
            {
                try { File.WriteAllText(Path.Combine(lastFolder, "registro.txt"), log.ToString(), new UTF8Encoding(false)); } catch { }
                if (!r.Rejected) Pendentes.Mark(lastFolder, loja.LicenseKey);
                lblStatus.Text = "Laudo salvo no pendrive, mas não foi enviado: " + r.Error +
                                 (r.Rejected ? "" : " Ele será enviado sozinho na próxima vez que o programa abrir com internet.");
                lblStatus.ForeColor = Warn;
                btnSend.Visible = true;
            }
        }
        finally
        {
            btnSend.Enabled = true;
            UpdateGenerateButton();
        }
    }

    void ShowQr()
    {
        if (lastLaudo?.PublicUrl == null) return;
        using var form = new QrForm(lastLaudo.PublicUrl, lastLaudo.Service.CustomerName, lastLaudo.Service.CustomerPhone, loja.Name);
        form.ShowDialog(this);
    }

    // ---------- Tabela de preços ----------

    // Usa a cópia local na hora e atualiza pelo painel em segundo plano.
    async Task LoadTabelaAsync()
    {
        var cached = PainelClient.LoadCache(baseDir);
        if (painel == null)
        {
            if (cached != null) ApplyTabela(cached, $"Tabela de preços: cópia de {cached.UpdatedAt:dd/MM/yyyy} (painel não configurado no laudopc.ini).", false);
            else orcamento.SetTabela(null, "Sem tabela de preços: os itens vêm sem valor. Configure o painel no laudopc.ini para usar a tabela da loja.", true);
            return;
        }
        if (cached != null) ApplyTabela(cached, $"Tabela de preços: cópia de {cached.UpdatedAt:dd/MM/yyyy HH:mm} (atualizando...)", false);
        try
        {
            var fresh = await painel.BaixarTabelaAsync();
            PainelClient.SaveCache(baseDir, fresh);
            ApplyTabela(fresh, null, false);
            SuggestOs(fresh.NextOs);
            if (AutoCustomer == null) _ = ResendPendingAsync();
        }
        catch (Exception ex)
        {
            log.Log("Tabela de preços não atualizada: " + ex.Message);
            var why = PainelClient.NetworkMessage(ex);
            if (cached != null) orcamento.SetTabela(cached.Servicos, $"Tabela de preços: cópia de {cached.UpdatedAt:dd/MM/yyyy HH:mm} (não atualizou: {why})", true);
            else orcamento.SetTabela(null, "Sem tabela de preços: " + why, true);
        }
    }

    void ApplyTabela(TabelaPainel t, string info, bool warning)
    {
        PainelClient.Apply(loja, t);
        Text = "LaudoPC · " + loja.Name;
        lblTitle.Text = "LaudoPC  ·  " + loja.Name;
        int priced = t.Servicos.Count(s => s.PriceCents > 0);
        info ??= t.Servicos.Count == 0
            ? "A tabela de preços do painel está vazia: cadastre os serviços em \"Serviços e preços\"."
            : $"Tabela de preços da loja: {Fmt.Plural(t.Servicos.Count, "serviço", "serviços")}" + (priced < t.Servicos.Count ? $" ({t.Servicos.Count - priced} sem preço)" : "") + ", atualizada agora.";
        orcamento.SetTabela(t.Servicos, info, warning || t.Servicos.Count == 0);
        log.Log($"Tabela de preços: {t.Servicos.Count} serviços");
    }

    // Tela "Conectar à loja": confere a chave no painel e grava no laudopc.ini.
    void ShowConfig()
    {
        using var form = new ConfigForm(loja.PanelUrl, loja.LicenseKey, log);
        if (form.ShowDialog(this) != DialogResult.OK) return;

        bool otherStore = !string.Equals(form.Key, loja.LicenseKey, StringComparison.OrdinalIgnoreCase);
        try { Loja.SavePanel(baseDir, form.Url, form.Key); }
        catch (Exception ex)
        {
            log.Error("gravar laudopc.ini", ex);
            MessageBox.Show(this, "A chave foi confirmada, mas não deu para gravar o laudopc.ini nesta pasta:\n" + ex.Message +
                "\n\nEla vale até fechar o programa.", "LaudoPC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        loja.PanelUrl = form.Url;
        loja.LicenseKey = form.Key;
        painel = PainelClient.For(loja, log);
        if (otherStore)
        {
            // Tabela e número de OS guardados eram da outra loja.
            foreach (var file in new[] { PainelClient.CacheFile, "ultima-os.txt" })
                try { File.Delete(Path.Combine(baseDir, file)); } catch { }
        }
        PainelClient.SaveCache(baseDir, form.Tabela);
        ApplyTabela(form.Tabela, null, false);
        SuggestOs(form.Tabela.NextOs);
        lnkConfig.Text = "Trocar chave da loja";
        _ = ResendPendingAsync();
        log.Log("Chave da loja configurada: " + loja.Name);
        lblStatus.Text = $"Conectado à loja {loja.Name}.";
        lblStatus.ForeColor = Ok;
    }

    // Laudos que ficaram sem enviar (sem internet): sobem sozinhos quando o painel responde.
    async Task ResendPendingAsync()
    {
        if (resending || painel == null) return;
        resending = true;
        try
        {
            int n = await Pendentes.ReenviarAsync(ReportsRoot(create: false), painel, loja.LicenseKey, lastFolder, log);
            if (n == 0) return;
            resentNote = n == 1 ? "1 laudo que tinha ficado sem enviar foi enviado ao painel." : $"{n} laudos que tinham ficado sem enviar foram enviados ao painel.";
            if (analysisDone && lastLaudo == null) lblStatus.Text += " " + resentNote;
        }
        finally { resending = false; }
    }

    List<Check> AllChecks()
    {
        var all = checks.ToList();
        if (tecladoCheck != null) all.Add(tecladoCheck);
        if (video3DCheck != null) all.Add(video3DCheck);
        all.AddRange(externoChecks);
        return all;
    }

    // HD externo ou HD de outro computador num case/adaptador USB. O pendrive do LaudoPC não aparece.
    void TestExternalDisk()
    {
        List<DiscoBruto> disks;
        Cursor = Cursors.WaitCursor;
        try { disks = DiscoExterno.List(log, baseDir); }
        finally { Cursor = Cursors.Default; }
        if (disks.Count == 0)
        {
            MessageBox.Show(this, "Nenhum disco USB encontrado.\n\nConecte o HD externo (ou o HD no case/adaptador USB), espere o Windows reconhecer e tente de novo. O pendrive do LaudoPC não entra na lista.",
                "LaudoPC", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var pick = new ContextMenuStrip();
        foreach (var d in disks)
        {
            var disk = d;
            var letters = d.Letters.Count > 0 ? "  (" + string.Join(", ", d.Letters) + ")" : "";
            pick.Items.Add(d.Describe() + letters, null, (_, _) => RunExternalDisk(disk));
        }
        pick.Show(btnManual, new Point(0, btnManual.Height));
    }

    void RunExternalDisk(DiscoBruto disk)
    {
        using var form = new DiscoExternoForm(disk, externoChecks.Count + 1, log);
        if (form.ShowDialog(this) != DialogResult.OK || form.Result == null) return;
        var check = form.Result;
        externoChecks.Add(check);
        log.Log($"Disco externo: {check.Status} · {check.Summary}");
        var row = new ListViewItem(new[] { "Disco externo (USB)", "", "" }) { UseItemStyleForSubItems = false };
        list.Items.Add(row);
        ShowResult(row, new Resultado { Checks = { check } });
        if (analysisDone) orcamento.Sugerir(AllChecks());
    }

    void TestKeyboard()
    {
        using var form = new TecladoForm();
        if (form.ShowDialog(this) != DialogResult.OK || form.Result == null) return;
        tecladoCheck = form.Result;
        log.Log($"Teclado: {tecladoCheck.Status} · {tecladoCheck.Summary}");
        if (tecladoRow == null)
        {
            tecladoRow = new ListViewItem(new[] { "Teclado (teste manual)", "", "" }) { UseItemStyleForSubItems = false };
            list.Items.Add(tecladoRow);
        }
        ShowResult(tecladoRow, new Resultado { Checks = { tecladoCheck } });
        if (analysisDone) orcamento.Sugerir(AllChecks()); // não apaga o que o técnico já mexeu
    }

    void TestVideo3D()
    {
        if (!analysisDone &&
            MessageBox.Show(this, "A análise ainda está rodando. O teste 3D ao mesmo tempo deixa os dois mais lentos e pode atrapalhar o teste de carga.\n\nFazer o teste 3D agora mesmo assim?",
                "LaudoPC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        using var form = new Video3DForm(log);
        form.ShowDialog(this);
        if (form.Result == null) return; // fechou no meio sem resultado
        video3DCheck = form.Result;
        log.Log($"Teste 3D: {video3DCheck.Status} · {video3DCheck.Summary}");
        if (video3DRow == null)
        {
            video3DRow = new ListViewItem(new[] { "Teste 3D da placa de vídeo", "", "" }) { UseItemStyleForSubItems = false };
            list.Items.Add(video3DRow);
        }
        ShowResult(video3DRow, new Resultado { Checks = { video3DCheck } });
        if (analysisDone) orcamento.Sugerir(AllChecks());
    }

    void UpdateBudgetTab()
    {
        if (tabBudget != null) tabBudget.Text = orcamento.Count > 0 ? $"Orçamento ({orcamento.Count})" : "Orçamento";
    }

    // Laudos ficam no pendrive, ao lado do programa. Se não der para gravar lá, vão para Documentos.
    string ReportsRoot(bool create)
    {
        var onDrive = Path.Combine(baseDir, "Laudos");
        try
        {
            Directory.CreateDirectory(onDrive);
            var probe = Path.Combine(onDrive, ".teste-gravacao");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return onDrive;
        }
        catch (Exception)
        {
            var docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LaudoPC", "Laudos");
            if (create) Directory.CreateDirectory(docs);
            return docs;
        }
    }

    // ---------- Número da OS ----------

    string OsFile => Path.Combine(baseDir, "ultima-os.txt");

    // Preenche o próximo número: o maior entre o do painel e o último usado neste pendrive.
    // Não mexe se o técnico já digitou outro.
    void SuggestOs(string fromPanel)
    {
        if (!osAuto && txtOs.Text.Trim().Length > 0) return;
        string local = null;
        try { if (File.Exists(OsFile)) local = Fmt.NextOs(File.ReadAllText(OsFile, Encoding.UTF8)); } catch { }
        var next = Fmt.MaxOs(fromPanel, local);
        if (next == null) return;
        settingOs = true;
        txtOs.Text = next;
        settingOs = false;
        osAuto = true;
    }

    void SaveLastOs(string os)
    {
        if (Fmt.NextOs(os) == null) return; // só número
        try { File.WriteAllText(OsFile, os.Trim(), new UTF8Encoding(false)); } catch { }
    }

    string TechFile => Path.Combine(baseDir, "tecnico.txt");

    string LoadLastTechnician()
    {
        try { return File.Exists(TechFile) ? File.ReadAllText(TechFile, Encoding.UTF8).Trim() : ""; }
        catch { return ""; }
    }

    void SaveLastTechnician(string name)
    {
        try { if (!string.IsNullOrEmpty(name)) File.WriteAllText(TechFile, name, new UTF8Encoding(false)); }
        catch { }
    }

    void OpenFile(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível abrir:\n{path}\n\n{ex.Message}", "LaudoPC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
