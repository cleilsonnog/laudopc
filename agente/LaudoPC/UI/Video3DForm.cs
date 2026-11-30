using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using LaudoPC.Coleta;
using LaudoPC.Core;

namespace LaudoPC.UI;

// Teste 3D da placa de vídeo: a cena roda 60 s numa área da janela; no fim o técnico diz se viu falhas
// na imagem (riscos, quadrados coloridos, piscadas), que é o sintoma de memória de vídeo com defeito.
public sealed class Video3DForm : Form
{
    public const int Seconds = 60;
    static readonly Color Muted = Color.FromArgb(0x62, 0x74, 0x8e);
    static readonly Color Crit = Color.FromArgb(0xc1, 0x00, 0x07);

    readonly Registro log;
    readonly Panel surface;
    readonly Label lblStatus, lblQuestion;
    readonly Button btnStop, btnNoArtifacts, btnArtifacts, btnClose;
    readonly CancellationTokenSource cts = new();
    Thread worker;
    volatile bool running;
    Video3DBruto raw;
    bool closeWhenDone;

    public Check Result { get; private set; }

    // Teste sem cliques (LaudoPC.exe --teste3d N): roda N segundos, responde "sem falhas" e fecha.
    public int TestSeconds = Seconds;
    public bool Auto;
    public Video3DBruto Raw => raw;

    public Video3DForm(Registro log)
    {
        this.log = log;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10F);
        Text = "Teste 3D da placa de vídeo";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        BackColor = Color.White;
        ClientSize = new Size(800, 590); // cabe em tela de notebook 1366x768 e em Windows a 125%

        surface = new Panel { Location = new Point(0, 0), Size = new Size(800, 450), BackColor = Color.Black };
        lblStatus = new Label { Location = new Point(16, 460), Size = new Size(768, 26), Font = new Font("Segoe UI Semibold", 11F), Text = "Preparando a placa de vídeo..." };
        lblQuestion = new Label
        {
            Location = new Point(16, 488), Size = new Size(768, 44), ForeColor = Muted,
            Text = "Observe a imagem: riscos, quadrados coloridos, piscadas ou tela preta indicam defeito na placa.",
        };
        btnStop = Button("Parar o teste", 16);
        btnStop.Click += (_, _) => cts.Cancel();
        btnNoArtifacts = Button("Não, imagem perfeita", 16);
        btnNoArtifacts.Click += (_, _) => Finish(false);
        btnArtifacts = Button("Sim, apareceram falhas", 220);
        btnArtifacts.Click += (_, _) => Finish(true);
        btnClose = Button("Fechar", 16);
        btnClose.Click += (_, _) => Close();
        btnNoArtifacts.Visible = btnArtifacts.Visible = btnClose.Visible = false;
        Controls.AddRange(new Control[] { surface, lblStatus, lblQuestion, btnStop, btnNoArtifacts, btnArtifacts, btnClose });

        Shown += (_, _) => Start();
        FormClosing += (_, e) =>
        {
            // A placa precisa largar a janela antes de ela fechar: cancela e fecha quando o teste terminar.
            if (running) { e.Cancel = true; closeWhenDone = true; cts.Cancel(); }
        };
    }

    Button Button(string text, int x) => new()
    {
        Text = text, AutoSize = true, Location = new Point(x, 540), Padding = new Padding(8, 3, 8, 3), MinimumSize = new Size(0, 34),
    };

    void Start()
    {
        var handle = surface.Handle;
        int w = surface.ClientSize.Width, h = surface.ClientSize.Height;
        running = true;
        worker = new Thread(() =>
        {
            raw = Video3D.Run(handle, w, h, TestSeconds, cts.Token, (s, fps, temp) => BeginInvoke(new Action(() =>
                lblStatus.Text = $"Desenhando em 3D: {TestSeconds - s} s restantes · {fps} quadros por segundo" + (temp.HasValue ? $" · {temp} °C" : ""))), log);
            running = false;
            BeginInvoke(new Action(Done));
        }) { IsBackground = true, Name = "Teste 3D" };
        worker.Start();
    }

    void Done()
    {
        btnStop.Visible = false;
        if (closeWhenDone) { Result = null; Close(); return; }
        if (Auto) { Result = Regras.Video3D(raw); Close(); return; }
        surface.BackColor = Color.Black;
        if (raw.Seconds >= 10 && !raw.DeviceLost)
        {
            lblStatus.Text = $"Teste concluído: {raw.Seconds} s em {raw.Adapter}.";
            lblQuestion.Text = "Apareceram falhas na imagem (riscos, quadrados coloridos, piscadas, tela preta)?";
            lblQuestion.ForeColor = SystemColors.ControlText;
            btnNoArtifacts.Visible = btnArtifacts.Visible = true;
            return;
        }
        Result = Regras.Video3D(raw);
        lblStatus.Text = Result.Summary;
        lblStatus.ForeColor = Result.Status == CheckStatus.CRITICO ? Crit : SystemColors.ControlText;
        lblStatus.Height = 60;
        lblQuestion.Visible = false;
        btnClose.Visible = true;
        // Travou ou não iniciou: o resultado fica registrado mesmo assim.
        DialogResult = DialogResult.None;
    }

    void Finish(bool artifacts)
    {
        raw.Artifacts = artifacts;
        Result = Regras.Video3D(raw);
        DialogResult = DialogResult.OK;
    }
}
