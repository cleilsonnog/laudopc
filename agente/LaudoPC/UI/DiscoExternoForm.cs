using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using LaudoPC.Coleta;
using LaudoPC.Core;

namespace LaudoPC.UI;

// Lê o disco externo (mapa do disco) com barra de progresso. Só leitura: nada é gravado no disco do cliente.
public sealed class DiscoExternoForm : Form
{
    readonly DiscoBruto disk;
    readonly Registro log;
    readonly int number;
    readonly ProgressBar bar;
    readonly Label lblStatus;
    readonly CancellationTokenSource cts = new();
    Thread worker;
    volatile bool running;
    bool cancelled;

    public Check Result { get; private set; }

    public DiscoExternoForm(DiscoBruto disk, int number, Registro log)
    {
        this.disk = disk;
        this.number = number;
        this.log = log;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10F);
        Text = "Teste do disco externo";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        BackColor = Color.White;
        ClientSize = new Size(520, 190);

        Controls.Add(new Label
        {
            Text = disk.Describe() + (disk.Letters.Count > 0 ? "  (" + string.Join(", ", disk.Letters) + ")" : ""),
            Location = new Point(20, 18), Size = new Size(480, 24), Font = new Font("Segoe UI Semibold", 11F), AutoEllipsis = true,
        });
        Controls.Add(new Label
        {
            Text = "Lendo trechos do começo ao fim do disco. Só leitura: nada é apagado ou gravado.",
            Location = new Point(20, 46), Size = new Size(480, 24), ForeColor = Color.FromArgb(0x62, 0x74, 0x8e),
        });
        bar = new ProgressBar { Location = new Point(20, 80), Size = new Size(480, 22), Maximum = MapaBruto.Regions };
        lblStatus = new Label { Location = new Point(20, 108), Size = new Size(480, 24), Text = "Começando..." };
        var cancel = new Button { Text = "Cancelar", AutoSize = true, Location = new Point(20, 140), MinimumSize = new Size(0, 32) };
        cancel.Click += (_, _) => { cancelled = true; cts.Cancel(); };
        Controls.AddRange(new Control[] { bar, lblStatus, cancel });

        Shown += (_, _) => Start();
        FormClosing += (_, e) =>
        {
            if (running) { e.Cancel = true; cancelled = true; cts.Cancel(); }
        };
    }

    void Start()
    {
        running = true;
        worker = new Thread(() =>
        {
            var m = MapaDisco.Read(disk, cts.Token, done => BeginInvoke(new Action(() =>
            {
                bar.Value = Math.Min(bar.Maximum, done);
                lblStatus.Text = $"{done * 100 / MapaBruto.Regions}% lido";
            })), log);
            running = false;
            BeginInvoke(new Action(() =>
            {
                if (!cancelled) Result = Regras.DiscoExterno(m, number);
                DialogResult = cancelled ? DialogResult.Cancel : DialogResult.OK;
            }));
        }) { IsBackground = true, Name = "Disco externo" };
        worker.Start();
    }
}
