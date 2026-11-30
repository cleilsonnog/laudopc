using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using LaudoPC.Core;

namespace LaudoPC.UI;

// Teste do teclado: desenho ABNT2; cada tecla apertada fica verde. As teclas são identificadas pela posição
// física (scan code), não pela letra: distingue Shift esquerdo e direito e não depende do idioma do Windows.
// As mensagens de teclado são capturadas antes de chegar a qualquer controle (Alt e F10 não abrem menu).
public sealed class TecladoForm : Form, IMessageFilter
{
    static readonly Color Ok = Color.FromArgb(0x00, 0x7a, 0x55);
    static readonly Color Muted = Color.FromArgb(0x62, 0x74, 0x8e);
    static readonly Color KeyBack = Color.FromArgb(0xf1, 0xf5, 0xf9);

    // (rótulo, scan code — 0xE0xx para as estendidas, largura em unidades). Rótulo vazio = espaço.
    static readonly K[][] Rows =
    {
        new K[] { new K("Esc", 0x01, 1f), new K("", 0, 0.5f), new K("F1", 0x3B, 1f), new K("F2", 0x3C, 1f), new K("F3", 0x3D, 1f), new K("F4", 0x3E, 1f), new K("", 0, 0.5f),
                new K("F5", 0x3F, 1f), new K("F6", 0x40, 1f), new K("F7", 0x41, 1f), new K("F8", 0x42, 1f), new K("", 0, 0.5f),
                new K("F9", 0x43, 1f), new K("F10", 0x44, 1f), new K("F11", 0x57, 1f), new K("F12", 0x58, 1f), new K("", 0, 0.5f),
                new K("PrtSc", 0xE037, 1f), new K("Ins", 0xE052, 1f), new K("Del", 0xE053, 1f) },
        new K[] { new K("'", 0x29, 1f), new K("1", 0x02, 1f), new K("2", 0x03, 1f), new K("3", 0x04, 1f), new K("4", 0x05, 1f), new K("5", 0x06, 1f), new K("6", 0x07, 1f),
                new K("7", 0x08, 1f), new K("8", 0x09, 1f), new K("9", 0x0A, 1f), new K("0", 0x0B, 1f), new K("-", 0x0C, 1f), new K("=", 0x0D, 1f), new K("Backspace", 0x0E, 2f),
                new K("", 0, 0.5f), new K("Home", 0xE047, 1f), new K("PgUp", 0xE049, 1f) },
        new K[] { new K("Tab", 0x0F, 1.5f), new K("Q", 0x10, 1f), new K("W", 0x11, 1f), new K("E", 0x12, 1f), new K("R", 0x13, 1f), new K("T", 0x14, 1f), new K("Y", 0x15, 1f),
                new K("U", 0x16, 1f), new K("I", 0x17, 1f), new K("O", 0x18, 1f), new K("P", 0x19, 1f), new K("´", 0x1A, 1f), new K("[", 0x1B, 1f), new K("Enter", 0x1C, 1.5f),
                new K("", 0, 0.5f), new K("End", 0xE04F, 1f), new K("PgDn", 0xE051, 1f) },
        new K[] { new K("Caps", 0x3A, 1.75f), new K("A", 0x1E, 1f), new K("S", 0x1F, 1f), new K("D", 0x20, 1f), new K("F", 0x21, 1f), new K("G", 0x22, 1f), new K("H", 0x23, 1f),
                new K("J", 0x24, 1f), new K("K", 0x25, 1f), new K("L", 0x26, 1f), new K("Ç", 0x27, 1f), new K("~", 0x28, 1f), new K("]", 0x2B, 1f) },
        new K[] { new K("Shift", 0x2A, 1.25f), new K("\\", 0x56, 1f), new K("Z", 0x2C, 1f), new K("X", 0x2D, 1f), new K("C", 0x2E, 1f), new K("V", 0x2F, 1f), new K("B", 0x30, 1f),
                new K("N", 0x31, 1f), new K("M", 0x32, 1f), new K(",", 0x33, 1f), new K(".", 0x34, 1f), new K(";", 0x35, 1f), new K("/", 0x73, 1f), new K("Shift dir.", 0x36, 1.75f),
                new K("", 0, 1.5f), new K("↑", 0xE048, 1f) },
        new K[] { new K("Ctrl", 0x1D, 1.5f), new K("Win", 0xE05B, 1f), new K("Alt", 0x38, 1.25f), new K("Espaço", 0x39, 5.25f), new K("AltGr", 0xE038, 1.25f),
                new K("Menu", 0xE05D, 1f), new K("Ctrl dir.", 0xE01D, 1.5f), new K("", 0, 0.5f), new K("←", 0xE04B, 1f), new K("↓", 0xE050, 1f), new K("→", 0xE04D, 1f) },
    };

    sealed class K
    {
        public readonly string Label;
        public readonly int Code;
        public readonly float Width;
        public K(string label, int code, float width) { Label = label; Code = code; Width = width; }
    }

    readonly Dictionary<int, Label> keys = new();
    readonly HashSet<int> pressed = new();
    readonly Label lblCount;
    readonly Button btnDefect;

    public Check Result { get; private set; }

    public TecladoForm()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.75F);
        Text = "Teste do teclado";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        BackColor = Color.White;
        KeyPreview = true;

        const int unit = 44, gap = 4, left = 16;
        int top = 64;
        Controls.Add(new Label
        {
            Text = "Aperte cada tecla do computador. As que funcionarem ficam verdes. A tecla Fn e o teclado numérico não entram no teste.",
            Location = new Point(left, 14),
            Size = new Size(860, 40),
            ForeColor = Muted,
        });

        int maxRight = 0;
        foreach (var row in Rows)
        {
            float x = left;
            foreach (var k in row)
            {
                string label = k.Label; int code = k.Code; float width = k.Width;
                int w = (int)(width * unit) - gap;
                if (label.Length > 0)
                {
                    var key = new Label
                    {
                        Text = label,
                        Location = new Point((int)x, top),
                        Size = new Size(w, unit - gap),
                        TextAlign = ContentAlignment.MiddleCenter,
                        BorderStyle = BorderStyle.FixedSingle,
                        BackColor = KeyBack,
                        Font = label.Length > 3 ? new Font("Segoe UI", 8F) : Font,
                    };
                    keys[code] = key;
                    Controls.Add(key);
                }
                x += width * unit;
            }
            maxRight = Math.Max(maxRight, (int)x);
            top += unit;
        }

        lblCount = new Label { Location = new Point(left, top + 10), AutoSize = true, Font = new Font("Segoe UI Semibold", 11F) };
        Controls.Add(lblCount);

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            Location = new Point(left, top + 44),
            Size = new Size(maxRight - left, 44),
            WrapContents = false,
        };
        var btnOk = Button("Tudo funcionando");
        btnOk.Click += (_, _) => Finish(defect: false);
        btnDefect = Button("Registrar teclas com defeito");
        btnDefect.Click += (_, _) => Finish(defect: true);
        var btnCancel = Button("Cancelar");
        btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; };
        buttons.Controls.AddRange(new Control[] { btnOk, btnDefect, btnCancel });
        Controls.Add(buttons);

        ClientSize = new Size(maxRight + left, top + 100);
        UpdateCount();
        Application.AddMessageFilter(this);
        FormClosed += (_, _) => Application.RemoveMessageFilter(this);
    }

    static Button Button(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Padding = new Padding(8, 3, 8, 3),
        MinimumSize = new Size(0, 34),
        Margin = new Padding(8, 0, 0, 0),
        TabStop = false, // Espaço e Enter são teclas do teste, não podem apertar botão
    };

    const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;

    public bool PreFilterMessage(ref Message m)
    {
        if (!ContainsFocus || m.Msg is not (WM_KEYDOWN or WM_KEYUP or WM_SYSKEYDOWN or WM_SYSKEYUP)) return false;
        long lp = m.LParam.ToInt64();
        int scan = (int)((lp >> 16) & 0xFF);
        bool extended = ((lp >> 24) & 1) != 0;
        int code = extended ? 0xE000 | scan : scan;

        bool down = m.Msg is WM_KEYDOWN or WM_SYSKEYDOWN;

        // AltGr manda junto um Ctrl esquerdo "fantasma", no mesmo instante. Por isso o Ctrl esquerdo só conta
        // ao ser solto, e não conta se veio colado num AltGr.
        if (code == 0x1D)
        {
            if (down) { ctrlDownTime = GetMessageTime(); ctrlFake = false; }
            else if (!ctrlFake) Mark(code);
            else ctrlFake = false;
            return true;
        }
        if (code == 0xE038 && down && GetMessageTime() == ctrlDownTime) ctrlFake = true;

        // PrintScreen só gera a mensagem de soltar; as demais contam ao apertar.
        if (down || code == 0xE037) Mark(code);
        return true; // a tecla não chega aos controles (Alt não abre menu, Enter não aperta botão)
    }

    int ctrlDownTime;
    bool ctrlFake;

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetMessageTime();

    void Mark(int code)
    {
        if (!keys.TryGetValue(code, out var key) || !pressed.Add(code)) return;
        key.BackColor = Ok;
        key.ForeColor = Color.White;
        UpdateCount();
    }

    void UpdateCount()
    {
        lblCount.Text = $"{pressed.Count} de {keys.Count} teclas funcionaram";
        lblCount.ForeColor = pressed.Count == keys.Count ? Ok : SystemColors.ControlText;
        btnDefect.Enabled = pressed.Count < keys.Count;
    }

    void Finish(bool defect)
    {
        var missing = keys.Where(k => !pressed.Contains(k.Key)).Select(k => k.Value.Text).ToList();
        Result = Regras.Teclado(pressed.Count, missing, defect);
        DialogResult = DialogResult.OK;
    }
}
