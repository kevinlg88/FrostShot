using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace FrostShot;

enum Ferramenta { Mover, Lapis, Linha, Seta, Retangulo, Circulo, Marcador, Texto, Contador, Pixelar }

record Forma(Ferramenta Tipo, Point[] Pontos, Color Cor, int Espessura, string Texto = "")
{
    Point A => Pontos[0];
    Point B => Pontos[^1];
    public float TamanhoFonte => 12 + Espessura * 2;
    int Raio => 12 + Espessura;

    public static Rectangle Entre(Point a, Point b) =>
        Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    public Forma Deslocar(int dx, int dy) =>
        this with { Pontos = Pontos.Select(p => new Point(p.X + dx, p.Y + dy)).ToArray() };

    public Rectangle Limites()
    {
        if (Tipo == Ferramenta.Contador) return new Rectangle(A.X - Raio, A.Y - Raio, Raio * 2, Raio * 2);
        if (Tipo == Ferramenta.Texto)
        {
            using var fonte = Fonte();
            var t = TextRenderer.MeasureText(Texto + " ", fonte);
            return new Rectangle(A, new Size(t.Width + 8, t.Height + 8));
        }
        var r = Rectangle.FromLTRB(Pontos.Min(p => p.X), Pontos.Min(p => p.Y), Pontos.Max(p => p.X), Pontos.Max(p => p.Y));
        if (Tipo == Ferramenta.Pixelar) return r;
        int folga = Tipo == Ferramenta.Marcador ? Espessura * 2 + 8 : Espessura * 4 + 14;
        r.Inflate(folga, folga);
        return r;
    }

    Font Fonte() => new("Segoe UI", TamanhoFonte, FontStyle.Bold, GraphicsUnit.Pixel);

    public void Desenhar(Graphics g, Bitmap tela)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var caneta = new Pen(Cor, Espessura) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var pincel = new SolidBrush(Cor);
        switch (Tipo)
        {
            case Ferramenta.Lapis:
                if (Pontos.Length > 1) g.DrawLines(caneta, Pontos);
                else g.FillEllipse(pincel, A.X - Espessura / 2f, A.Y - Espessura / 2f, Espessura, Espessura);
                break;
            case Ferramenta.Linha:
                g.DrawLine(caneta, A, B);
                break;
            case Ferramenta.Seta:
                DesenharSeta(g, caneta, pincel);
                break;
            case Ferramenta.Retangulo:
                caneta.LineJoin = LineJoin.Miter;
                g.DrawRectangle(caneta, Entre(A, B));
                break;
            case Ferramenta.Circulo:
                g.DrawEllipse(caneta, Entre(A, B));
                break;
            case Ferramenta.Marcador:
                using (var marca = new Pen(Color.FromArgb(95, Cor), Espessura * 3 + 8))
                    g.DrawLine(marca, A, B);
                break;
            case Ferramenta.Texto:
                using (var fonte = Fonte())
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.DrawString(Texto, fonte, pincel, A);
                }
                break;
            case Ferramenta.Contador:
                DesenharContador(g, pincel);
                break;
            case Ferramenta.Pixelar:
                Pixelar(g, tela);
                break;
        }
    }

    void DesenharSeta(Graphics g, Pen caneta, Brush pincel)
    {
        double dx = B.X - A.X, dy = B.Y - A.Y, tam = Math.Sqrt(dx * dx + dy * dy);
        if (tam < 1) return;
        double ux = dx / tam, uy = dy / tam, ponta = Math.Min(tam, Espessura * 3 + 10), meia = ponta * 0.5;
        var pe = new PointF((float)(B.X - ux * ponta), (float)(B.Y - uy * ponta));
        caneta.EndCap = LineCap.Flat;
        if (tam > ponta) g.DrawLine(caneta, A, pe);
        g.FillPolygon(pincel,
        [
            B,
            new PointF((float)(pe.X - uy * meia), (float)(pe.Y + ux * meia)),
            new PointF((float)(pe.X + uy * meia), (float)(pe.Y - ux * meia))
        ]);
    }

    void DesenharContador(Graphics g, Brush pincel)
    {
        var r = Limites();
        g.FillEllipse(pincel, r);
        using var fonte = new Font("Segoe UI", Raio * 1.1f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var centro = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var letra = new SolidBrush(Cor.GetBrightness() > 0.65f ? Color.Black : Color.White);
        g.DrawString(Texto, fonte, letra, r, centro);
    }

    void Pixelar(Graphics g, Bitmap tela)
    {
        var r = Rectangle.Intersect(Entre(A, B), new Rectangle(Point.Empty, tela.Size));
        if (r.Width < 1 || r.Height < 1) return;
        int bloco = 10 + Espessura;
        int w = (r.Width + bloco - 1) / bloco, h = (r.Height + bloco - 1) / bloco;
        using var mini = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (var gm = Graphics.FromImage(mini))
        {
            gm.InterpolationMode = InterpolationMode.HighQualityBilinear;
            gm.PixelOffsetMode = PixelOffsetMode.Half;
            using var bordas = new ImageAttributes();
            bordas.SetWrapMode(WrapMode.TileFlipXY);
            gm.DrawImage(tela, new Rectangle(0, 0, w, h), r.X, r.Y, r.Width, r.Height, GraphicsUnit.Pixel, bordas);
        }
        var estado = g.Save();
        g.SetClip(r, CombineMode.Intersect);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(mini, new Rectangle(r.X, r.Y, w * bloco, h * bloco), 0, 0, w, h, GraphicsUnit.Pixel);
        g.Restore(estado);
    }
}
