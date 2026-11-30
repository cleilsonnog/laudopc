using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using LaudoPC.Core;

namespace LaudoPC.UI;

// Orçamento: o programa sugere os serviços a partir do diagnóstico e o técnico confere.
// "Cliente recusou" é a lixeira: o item sai do total, mas fica registrado no laudo
// (se for urgente, o laudo mostra "não realizado a pedido do cliente").
public sealed class OrcamentoPanel : UserControl
{
    static readonly Color Muted = Color.FromArgb(0x62, 0x74, 0x8e);
    static readonly Color Warn = Color.FromArgb(0xa6, 0x5f, 0x00);
    static readonly Color Crit = Color.FromArgb(0xc1, 0x00, 0x07);

    static readonly BudgetPriority[] Priorities = { BudgetPriority.URGENTE, BudgetPriority.RECOMENDADO, BudgetPriority.PLANO, BudgetPriority.OPCIONAL };

    readonly DataGridView grid;
    readonly DataGridViewComboBoxColumn colPriority;
    readonly DataGridViewTextBoxColumn colTitle, colPrice;
    readonly DataGridViewCheckBoxColumn colRefused;
    readonly Label lblTotal, lblTabela;
    readonly TextBox txtNote;
    readonly Button btnAdd;
    readonly ContextMenuStrip addMenu = new();

    List<Servico> tabela = new();
    List<Check> lastChecks;
    bool filling;
    Font strikeFont;

    // O técnico mexeu no orçamento: novas sugestões não apagam o que ele fez.
    public bool Touched { get; private set; }
    public event Action Changed;

    public OrcamentoPanel()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Padding = new Padding(8);

        var intro = new Label
        {
            Text = "Sugerido a partir do diagnóstico. Confira serviços e preços; marque \"Cliente recusou\" no que ele não quiser (fica registrado no laudo).",
            Dock = DockStyle.Top,
            Height = 40,
            ForeColor = Muted,
        };
        lblTabela = new Label { Dock = DockStyle.Top, Height = 22, ForeColor = Muted, AutoEllipsis = true };

        grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
            ShowCellToolTips = true,
        };
        // Alturas pela fonte, não em pixels fixos: com o Windows em 125% ou 150% o cabeçalho ficava cortado.
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(0, 4, 0, 4);
        grid.RowTemplate.Height = (int)(grid.Font.Height * 1.8);
        colPriority = new DataGridViewComboBoxColumn { HeaderText = "Prioridade", FillWeight = 27, FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton };
        colPriority.Items.AddRange(Priorities.Select(p => (object)BudgetItem.PriorityLabel(p)).ToArray());
        colTitle = new DataGridViewTextBoxColumn { HeaderText = "Serviço", FillWeight = 47, MaxInputLength = 120 };
        colPrice = new DataGridViewTextBoxColumn { HeaderText = "Preço (R$)", FillWeight = 17, MaxInputLength = 14 };
        colPrice.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        colRefused = new DataGridViewCheckBoxColumn { HeaderText = "Cliente recusou", FillWeight = 17 };
        grid.Columns.AddRange(colPriority, colTitle, colPrice, colRefused);

        grid.CellClick += (_, e) =>
        {
            // Um clique já abre a lista de prioridade ou o campo de texto.
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && e.ColumnIndex != colRefused.Index) grid.BeginEdit(true);
        };
        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell or DataGridViewComboBoxCell)
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CellEndEdit += (_, e) => { if (e.ColumnIndex == colPrice.Index) NormalizePrice(grid.Rows[e.RowIndex]); };
        grid.CellValueChanged += (_, e) =>
        {
            if (filling || e.RowIndex < 0) return;
            Touched = true;
            StyleRow(grid.Rows[e.RowIndex]);
            UpdateTotal();
        };
        grid.DataError += (_, e) => e.ThrowException = false;

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 132, Padding = new Padding(0, 8, 0, 0) };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, WrapContents = false };
        btnAdd = MakeButton("Adicionar serviço ▾");
        btnAdd.Click += (_, _) => addMenu.Show(btnAdd, new Point(0, btnAdd.Height));
        var btnRemove = MakeButton("Remover item");
        btnRemove.Click += (_, _) => RemoveSelected();
        var btnRedo = MakeButton("Refazer sugestões");
        btnRedo.Click += (_, _) =>
        {
            if (lastChecks == null) return;
            if (Touched && MessageBox.Show(FindForm(), "Refazer o orçamento a partir do diagnóstico? As mudanças feitas na lista serão perdidas.",
                    "LaudoPC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Sugerir(lastChecks, force: true);
        };
        lblTotal = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 11F), Margin = new Padding(16, 8, 0, 0) };
        actions.Controls.AddRange(new Control[] { btnAdd, btnRemove, btnRedo, lblTotal });

        var noteLabel = new Label { Text = "Observação do orçamento (forma de pagamento, validade...)", Dock = DockStyle.Top, Height = 22, ForeColor = Muted, Padding = new Padding(0, 4, 0, 0) };
        txtNote = new TextBox { Dock = DockStyle.Top, Multiline = true, Height = 52, MaxLength = 600, ScrollBars = ScrollBars.Vertical };
        bottom.Controls.Add(txtNote);
        bottom.Controls.Add(noteLabel);
        bottom.Controls.Add(actions);

        Controls.Add(grid);
        Controls.Add(bottom);
        Controls.Add(lblTabela);
        Controls.Add(intro);

        BuildAddMenu();
        UpdateTotal();
    }

    static Button MakeButton(string text) => new()
    {
        Text = text,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Padding = new Padding(6, 2, 6, 2),
        Margin = new Padding(0, 0, 8, 0),
        MinimumSize = new Size(0, 32),
    };

    // ---------- Tabela de preços ----------

    public void SetTabela(List<Servico> servicos, string info, bool warning)
    {
        tabela = servicos ?? new List<Servico>();
        lblTabela.Text = info;
        lblTabela.ForeColor = warning ? Warn : Muted;
        BuildAddMenu();
        if (lastChecks != null && !Touched) Sugerir(lastChecks, force: true);
    }

    void BuildAddMenu()
    {
        addMenu.Items.Clear();
        foreach (var s in tabela.OrderBy(s => s.Title, StringComparer.CurrentCultureIgnoreCase))
        {
            var servico = s;
            var price = s.PriceCents > 0 ? Fmt.Money(s.PriceCents) : "sem preço";
            addMenu.Items.Add($"{s.Title}  ·  {price}", null, (_, _) => AddItem(new BudgetItem
            {
                Priority = BudgetPriority.RECOMENDADO,
                Title = servico.Title,
                Benefit = servico.Benefit,
                PriceCents = servico.PriceCents,
            }, editTitle: false));
        }
        if (addMenu.Items.Count > 0) addMenu.Items.Add(new ToolStripSeparator());
        addMenu.Items.Add("Item avulso (digitar serviço e preço)", null, (_, _) =>
            AddItem(new BudgetItem { Priority = BudgetPriority.RECOMENDADO, Title = "" }, editTitle: true));
    }

    // ---------- Sugestões ----------

    public void Sugerir(List<Check> checks, bool force = false)
    {
        lastChecks = checks;
        if (Touched && !force) return;
        filling = true;
        grid.Rows.Clear();
        foreach (var item in Orcamento.Sugerir(checks, tabela)) AddRow(item);
        filling = false;
        Touched = false;
        UpdateTotal();
    }

    void AddItem(BudgetItem item, bool editTitle)
    {
        filling = true;
        var row = AddRow(item);
        filling = false;
        Touched = true;
        UpdateTotal();
        grid.ClearSelection();
        row.Selected = true;
        grid.CurrentCell = row.Cells[editTitle ? colTitle.Index : colPrice.Index];
        if (editTitle || item.PriceCents == 0) grid.BeginEdit(true);
    }

    DataGridViewRow AddRow(BudgetItem item)
    {
        int i = grid.Rows.Add(BudgetItem.PriorityLabel(item.Priority), item.Title, item.PriceCents > 0 ? Orcamento.PriceText(item.PriceCents) : "",
            item.RemovedAtStore);
        var row = grid.Rows[i];
        row.Tag = item; // motivo e benefício vão junto
        var tip = string.Join("\n", new[] { item.Reason != null ? "Motivo: " + item.Reason : null, item.Benefit != null ? "Benefício: " + item.Benefit : null }
            .Where(x => x != null));
        foreach (DataGridViewCell c in row.Cells) c.ToolTipText = tip;
        StyleRow(row);
        return row;
    }

    void RemoveSelected()
    {
        var row = grid.CurrentRow;
        if (row == null) return;
        grid.Rows.Remove(row);
        Touched = true;
        UpdateTotal();
    }

    // ---------- Valores ----------

    void NormalizePrice(DataGridViewRow row)
    {
        var cell = row.Cells[colPrice.Index];
        var cents = Orcamento.ParsePrice(cell.Value as string);
        if (cents == null)
        {
            cell.ErrorText = "Valor inválido. Use, por exemplo, 150 ou 1.250,00";
        }
        else
        {
            cell.ErrorText = "";
            filling = true;
            cell.Value = cents > 0 ? Orcamento.PriceText(cents.Value) : "";
            filling = false;
        }
        UpdateTotal();
    }

    void StyleRow(DataGridViewRow row)
    {
        bool refused = row.Cells[colRefused.Index].Value is true;
        row.DefaultCellStyle.ForeColor = refused ? Muted : SystemColors.ControlText;
        row.DefaultCellStyle.Font = refused ? strikeFont ??= new Font(grid.Font, FontStyle.Strikeout) : null;
    }

    void UpdateTotal()
    {
        long total = 0;
        int noPrice = 0, invalid = 0;
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.Cells[colRefused.Index].Value is true) continue;
            var cents = Orcamento.ParsePrice(row.Cells[colPrice.Index].Value as string);
            if (cents == null) invalid++;
            else if (cents == 0) noPrice++;
            else total += cents.Value;
        }
        if (grid.Rows.Count == 0)
        {
            lblTotal.Text = "Nenhum item no orçamento";
            lblTotal.ForeColor = Muted;
        }
        else
        {
            lblTotal.Text = "Total: " + Fmt.Money(total) + (invalid > 0 ? $"  ·  {invalid} valor(es) inválido(s)" : noPrice > 0 ? $"  ·  {noPrice} sem preço" : "");
            lblTotal.ForeColor = invalid > 0 ? Crit : noPrice > 0 ? Warn : SystemColors.ControlText;
        }
        Changed?.Invoke();
    }

    public int Count => grid.Rows.Count;

    public string Note => string.IsNullOrWhiteSpace(txtNote.Text) ? null : txtNote.Text.Trim();

    // Itens para o laudo. `problem` explica o que impede gerar (valor inválido); `noPrice` conta itens a R$ 0,00.
    public List<BudgetItem> Items(out string problem, out int noPrice)
    {
        if (grid.IsCurrentCellInEditMode) grid.EndEdit();
        problem = null;
        noPrice = 0;
        var items = new List<BudgetItem>();
        foreach (DataGridViewRow row in grid.Rows)
        {
            var title = (row.Cells[colTitle.Index].Value as string)?.Trim();
            if (string.IsNullOrEmpty(title)) continue;
            var cents = Orcamento.ParsePrice(row.Cells[colPrice.Index].Value as string);
            if (cents == null)
            {
                problem = $"O preço de \"{title}\" não é um valor válido.";
                grid.CurrentCell = row.Cells[colPrice.Index];
                return null;
            }
            var label = row.Cells[colPriority.Index].Value as string;
            var priority = Priorities.FirstOrDefault(p => BudgetItem.PriorityLabel(p) == label);
            bool refused = row.Cells[colRefused.Index].Value is true;
            if (cents == 0 && !refused) noPrice++;
            var source = row.Tag as BudgetItem;
            items.Add(new BudgetItem
            {
                Priority = priority,
                Title = title,
                Reason = source?.Reason,
                Benefit = source?.Benefit,
                PriceCents = cents.Value,
                RemovedAtStore = refused,
            });
        }
        return items;
    }
}
