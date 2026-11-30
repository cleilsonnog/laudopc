using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using LaudoPC.Core;

namespace LaudoPC.UI;

// QR code grande no balcão: o cliente aponta a câmera do celular e já abre o laudo.
public sealed class QrForm : Form
{
    public QrForm(string url, string customerName, string customerPhone, string storeName)
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10F);
        Text = "Laudo no celular";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        BackColor = Color.White;
        ClientSize = new Size(440, 600);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(20) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label
        {
            Text = "Peça para o cliente apontar a câmera do celular",
            Font = new Font("Segoe UI Semibold", 13F),
            AutoSize = true,
            MaximumSize = new Size(400, 0),
            Anchor = AnchorStyles.Top,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0, 0, 0, 10),
        });

        var qr = QrCode.Encode(url);
        var picture = new PictureBox
        {
            Image = Render(qr, 300),
            SizeMode = PictureBoxSizeMode.CenterImage,
            Size = new Size(310, 310),
            Anchor = AnchorStyles.Top,
        };
        layout.Controls.Add(picture);

        var link = new TextBox
        {
            Text = url,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            TextAlign = HorizontalAlignment.Center,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 12, 0, 12),
        };
        layout.Controls.Add(link);

        var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Top, WrapContents = false };
        var copy = Button("Copiar link");
        copy.Click += (_, _) =>
        {
            try { Clipboard.SetText(url); copy.Text = "Link copiado"; }
            catch { copy.Text = "Não foi possível copiar"; }
        };
        buttons.Controls.Add(copy);

        var first = (customerName ?? "").Trim().Split(' ')[0];
        var wa = Loja.WhatsappLink(customerPhone, $"Olá, {first}! Segue o laudo do seu computador feito pela {storeName}: {url}");
        if (wa != null)
        {
            var send = Button("Enviar no WhatsApp");
            send.Click += (_, _) =>
            {
                try { Process.Start(new ProcessStartInfo(wa) { UseShellExecute = true }); }
                catch (Exception ex) { MessageBox.Show(this, "Não foi possível abrir o WhatsApp:\n" + ex.Message, "LaudoPC"); }
            };
            buttons.Controls.Add(send);
        }
        var close = Button("Fechar");
        close.Click += (_, _) => Close();
        buttons.Controls.Add(close);
        layout.Controls.Add(buttons);

        Controls.Add(layout);
        AcceptButton = close;
        CancelButton = close;
    }

    static Button Button(string text) => new()
    {
        Text = text,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Padding = new Padding(8, 3, 8, 3),
        Margin = new Padding(4),
        MinimumSize = new Size(0, 34),
    };

    // Módulos inteiros (sem borrar), com a borda clara que os leitores precisam.
    public static Bitmap Render(QrCode qr, int maxPixels)
    {
        const int border = 4;
        int scale = Math.Max(2, maxPixels / (qr.Size + border * 2));
        int dim = (qr.Size + border * 2) * scale;
        var bmp = new Bitmap(dim, dim);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        for (int y = 0; y < qr.Size; y++)
            for (int x = 0; x < qr.Size; x++)
                if (qr[x, y]) g.FillRectangle(Brushes.Black, (x + border) * scale, (y + border) * scale, scale, scale);
        return bmp;
    }
}
