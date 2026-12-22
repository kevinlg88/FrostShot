using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace FrostShot;

enum Acao { Nenhuma, Desfazer, Refazer, Copiar, Salvar, Fixar, Video, Gravar, Som, Microfone, Fps, Fechar }

record Botao(string Dica, string Icone, Ferramenta? Ferramenta, Acao Acao)
{
    public Rectangle Area { get; set; }
}

class Overlay : Form
{
    static readonly Color Tema = Color.FromArgb(38, 92, 150);
    static readonly Color TemaAtivo = Color.FromArgb(120, 200, 255);
    static readonly Color[] Paleta =
    [
        Color.Red, Color.FromArgb(255, 140, 0), Color.Yellow, Color.Lime, Color.Cyan,
        Color.FromArgb(40, 110, 255), Color.Magenta, Color.FromArgb(140, 60, 200), Color.Black, Color.White
    ];
    const int Lado = 38, Vao = 6, Alca = 9;

    readonly Bitmap _tela, _escura;
    readonly Config _config;
    readonly Rectangle _virtual;
    readonly Rectangle[] _monitores;
    readonly List<Botao> _botoes = [];
    readonly List<Forma[]> _historico = [[]];
    int _passo;
    bool _video;
    Rectangle _sel;
    Ferramenta _ferramenta = Ferramenta.Mover;
    Forma? _nova;
    Forma? _movida;
    int _indiceMovida = -1;
    Point _inicio, _mouse;
    Rectangle _selInicio;
    int _arrasto = -1;
    bool _selecionando, _escrevendo;
    Point? _anel;
    Color _cor;

    const int ArrastoTodo = 8, ArrastoForma = 9;

    public event Action<Rectangle>? PedirGravacao;
    public event Action<Bitmap, Point>? PedirFixar;
    public event Action<string>? Avisar;

    Forma[] Formas => _historico[_passo];

    public Overlay(Bitmap tela, Rectangle areaVirtual, Rectangle[] monitores, Config config, bool video)
    {
        _tela = tela;
        _config = config;
        _virtual = areaVirtual;
        _monitores = monitores.Select(m => new Rectangle(m.X - areaVirtual.X, m.Y - areaVirtual.Y, m.Width, m.Height)).ToArray();
        _video = video;
        _cor = ColorTranslator.FromHtml(config.Cor);
        _escura = new Bitmap(tela.Width, tela.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(_escura))
        using (var sombra = new SolidBrush(Color.FromArgb(Math.Clamp(config.Escurecer, 0, 255), 0, 0, 0)))
        {
            g.DrawImage(tela, new Rectangle(Point.Empty, tela.Size), 0, 0, tela.Width, tela.Height, GraphicsUnit.Pixel);
            g.FillRectangle(sombra, 0, 0, tela.Width, tela.Height);
        }
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        Cursor = Cursors.Cross;
        Text = "FrostShot";
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        Bounds = areaVirtual;
    }

    public static Bitmap CapturarTela(Rectangle r)
    {
        var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(b);
        g.Clear(Color.Black);
        g.CopyFromScreen(r.Location, Point.Empty, r.Size);
        using var preto = new SolidBrush(Color.Black);
        foreach (var vazio in AreasVazias(r))
            g.FillRectangle(preto, vazio);
        return b;
    }

    static IEnumerable<Rectangle> AreasVazias(Rectangle r)
    {
        using var regiao = new Region(new Rectangle(Point.Empty, r.Size));
        foreach (var s in Screen.AllScreens)
            regiao.Exclude(new Rectangle(s.Bounds.X - r.X, s.Bounds.Y - r.Y, s.Bounds.Width, s.Bounds.Height));
        return regiao.GetRegionScans(new Matrix()).Select(Rectangle.Round).ToArray();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= Nativo.EstiloFerramenta;
            return p;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Nativo.WM_DPICHANGED) return;
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds = _virtual;
        Nativo.SetForegroundWindow(Handle);
        Activate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tela.Dispose();
            _escura.Dispose();
        }
        base.Dispose(disposing);
    }

    bool TemSelecao => _sel.Width > 0 && _sel.Height > 0;

    void MontarBotoes()
    {
        _botoes.Clear();
        if (!TemSelecao || _selecionando) return;
        void F(string dica, string icone, Ferramenta f) => _botoes.Add(new(dica, icone, f, Acao.Nenhuma));
        void A(string dica, string icone, Acao a) => _botoes.Add(new(dica, icone, null, a));
        if (_video)
        {
            A("Gravar (Enter)", "", Acao.Gravar);
            A(_config.SomDoPc ? "Som do PC: ligado" : "Som do PC: desligado", _config.SomDoPc ? "\uE767" : "\uE74F", Acao.Som);
            A(_config.Microfone ? "Microfone: ligado" : "Microfone: desligado", "\uE720", Acao.Microfone);
            A("Quadros por segundo", _config.Fps.ToString(), Acao.Fps);
            A("Fechar (Esc)", "\uE711", Acao.Fechar);
        }
        else
        {
            F("Mover (V)", "\uE7C2", Ferramenta.Mover);
            F("Lápis (P)", "\uE70F", Ferramenta.Lapis);
            F("Linha (D)", "", Ferramenta.Linha);
            F("Seta (A)", "", Ferramenta.Seta);
            F("Retângulo (R)", "", Ferramenta.Retangulo);
            F("Círculo (C)", "", Ferramenta.Circulo);
            F("Marcador (M)", "\uE7E6", Ferramenta.Marcador);
            F("Texto (T)", "\uE8D2", Ferramenta.Texto);
            F("Contador (N)", "", Ferramenta.Contador);
            F("Pixelar (B)", "", Ferramenta.Pixelar);
            A("Desfazer (Ctrl+Z)", "\uE7A7", Acao.Desfazer);
            A("Refazer (Ctrl+Shift+Z)", "\uE7A6", Acao.Refazer);
            A("Copiar (Ctrl+C ou Enter)", "\uE8C8", Acao.Copiar);
            A("Salvar (Ctrl+S)", "\uE74E", Acao.Salvar);
            A("Fixar na tela (F)", "\uE718", Acao.Fixar);
            A("Gravar vídeo desta área (G)", "\uE714", Acao.Video);
            A("Fechar (Esc)", "\uE711", Acao.Fechar);
        }
        Posicionar();
    }

    void Posicionar()
    {
        var m = MonitorDaSelecao();
        int porLinha = Math.Max(1, Math.Min(_botoes.Count, (m.Width - 2 * Vao) / (Lado + Vao)));
        int linhas = (_botoes.Count + porLinha - 1) / porLinha;
        int largura = porLinha * (Lado + Vao) - Vao, altura = linhas * (Lado + Vao) - Vao;
        int x = Math.Clamp(_sel.X + (_sel.Width - largura) / 2, m.X + Vao, Math.Max(m.X + Vao, m.Right - largura - Vao));
        int y = _sel.Bottom + 12;
        if (y + altura + 30 > m.Bottom) y = _sel.Y - altura - 12;
        if (y < m.Y + Vao) y = Math.Min(_sel.Bottom, m.Bottom) - altura - 40;
        for (int i = 0; i < _botoes.Count; i++)
            _botoes[i].Area = new Rectangle(x + i % porLinha * (Lado + Vao), y + i / porLinha * (Lado + Vao), Lado, Lado);
    }

    Rectangle MonitorDaSelecao() => _monitores.MaxBy(m =>
    {
        var i = Rectangle.Intersect(m, _sel);
        return (long)i.Width * i.Height;
    });

    Rectangle[] Alcas()
    {
        int x0 = _sel.X, x1 = _sel.X + _sel.Width / 2, x2 = _sel.Right, y0 = _sel.Y, y1 = _sel.Y + _sel.Height / 2, y2 = _sel.Bottom;
        Point[] p = [new(x0, y0), new(x1, y0), new(x2, y0), new(x2, y1), new(x2, y2), new(x1, y2), new(x0, y2), new(x0, y1)];
        return p.Select(q => new Rectangle(q.X - Alca / 2, q.Y - Alca / 2, Alca, Alca)).ToArray();
    }

    int AlcaEm(Point p)
    {
        if (!TemSelecao) return -1;
        var a = Alcas();
        for (int i = 0; i < 8; i++)
            if (Rectangle.Inflate(a[i], 5, 5).Contains(p)) return i;
        return -1;
    }

    void Mudou()
    {
        MontarBotoes();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e) => Desenhar(e.Graphics, e.ClipRectangle);

    public void Desenhar(Graphics g, Rectangle corte)
    {
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(_escura, corte, corte.X, corte.Y, corte.Width, corte.Height, GraphicsUnit.Pixel);
        if (TemSelecao)
        {
            var visivel = Rectangle.Intersect(corte, _sel);
            if (!visivel.IsEmpty) g.DrawImage(_tela, visivel, visivel.X, visivel.Y, visivel.Width, visivel.Height, GraphicsUnit.Pixel);
        }
        g.CompositingMode = CompositingMode.SourceOver;
        if (!TemSelecao)
        {
            DesenharAjuda(g);
            return;
        }
        DesenharFormas(g, _sel);
        g.SmoothingMode = SmoothingMode.None;
        using (var borda = new Pen(_video ? Color.FromArgb(255, 70, 70) : TemaAtivo, 1))
            g.DrawRectangle(borda, _sel.X - 1, _sel.Y - 1, _sel.Width + 1, _sel.Height + 1);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var cheio = new SolidBrush(TemaAtivo))
            if (!_selecionando)
                foreach (var a in Alcas()) g.FillEllipse(cheio, a);
        if (_video || _selecionando) Etiqueta(g, $"{_sel.Width} x {_sel.Height}", new Point(_sel.X, _sel.Y - 28));
        foreach (var b in _botoes) DesenharBotao(g, b);
        if (_anel is { } c) DesenharAnel(g, c);
        else if (_botoes.FirstOrDefault(b => b.Area.Contains(_mouse)) is { } sobre)
            Etiqueta(g, sobre.Dica, new Point(sobre.Area.X, _botoes[^1].Area.Bottom + 6));
    }

    void DesenharFormas(Graphics g, Rectangle corte)
    {
        var estado = g.Save();
        g.SetClip(corte, CombineMode.Intersect);
        for (int i = 0; i < Formas.Length; i++)
            (i == _indiceMovida && _movida != null ? _movida : Formas[i]).Desenhar(g, _tela);
        if (_nova != null)
        {
            _nova.Desenhar(g, _tela);
            if (_escrevendo)
            {
                using var guia = new Pen(_cor) { DashStyle = DashStyle.Dot };
                g.DrawRectangle(guia, _nova.Limites());
            }
        }
        g.Restore(estado);
    }

    void DesenharAjuda(Graphics g)
    {
        string t = _video
            ? "Arraste para escolher a área do vídeo\nCtrl+A: monitor inteiro\nEsc: sair"
            : "Arraste para escolher a área\nCtrl+A: monitor inteiro\nBotão direito: cor    Roda do mouse: espessura\nEsc: sair";
        using var fonte = new Font("Segoe UI", 18, GraphicsUnit.Pixel);
        using var centro = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var fundo = new SolidBrush(Color.FromArgb(200, 20, 32, 48));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (var m in _monitores)
        {
            var r = new Rectangle(m.X + m.Width / 2 - 230, m.Y + m.Height / 2 - 65, 460, 130);
            using var forma = Arredondado(r, 12);
            g.FillPath(fundo, forma);
            g.DrawString(t, fonte, Brushes.White, r, centro);
        }
    }

    void Etiqueta(Graphics g, string texto, Point p)
    {
        using var fonte = new Font("Segoe UI", 13, GraphicsUnit.Pixel);
        var t = g.MeasureString(texto, fonte).ToSize();
        var m = _monitores.FirstOrDefault(x => x.Contains(p), MonitorDaSelecao());
        var r = new Rectangle(Math.Clamp(p.X, m.X + 2, m.Right - t.Width - 14), Math.Clamp(p.Y, m.Y + 2, m.Bottom - t.Height - 8), t.Width + 12, t.Height + 6);
        using var forma = Arredondado(r, 5);
        using var fundo = new SolidBrush(Color.FromArgb(225, 20, 32, 48));
        g.FillPath(fundo, forma);
        g.DrawString(texto, fonte, Brushes.White, r.X + 6, r.Y + 3);
    }

    static GraphicsPath Arredondado(Rectangle r, int raio)
    {
        var p = new GraphicsPath();
        int d = raio * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    void DesenharBotao(Graphics g, Botao b)
    {
        bool ativo = b.Ferramenta == _ferramenta && b.Ferramenta != null
            || b.Acao == Acao.Som && _config.SomDoPc
            || b.Acao == Acao.Microfone && _config.Microfone;
        bool sobre = b.Area.Contains(_mouse);
        var tinta = ativo ? Color.FromArgb(12, 30, 50) : Color.White;
        using var fundo = new SolidBrush(ativo ? TemaAtivo : sobre ? ControlPaint.Light(Tema, 0.4f) : Tema);
        using var pincel = new SolidBrush(tinta);
        using var pen = new Pen(tinta, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var centro = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.FillEllipse(fundo, b.Area);
        var r = Rectangle.Inflate(b.Area, -11, -11);
        if (b.Icone != "")
        {
            bool numero = b.Acao == Acao.Fps;
            using var fonte = new Font(numero ? "Segoe UI" : "Segoe MDL2 Assets", numero ? 14 : 16, numero ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            g.DrawString(b.Icone, fonte, pincel, new RectangleF(b.Area.X, b.Area.Y + 1, Lado, Lado), centro);
            if (b.Acao == Acao.Microfone && !_config.Microfone) g.DrawLine(pen, r.X, r.Bottom, r.Right, r.Y);
            return;
        }
        if (b.Acao == Acao.Gravar)
        {
            using var vermelho = new SolidBrush(Color.FromArgb(255, 70, 70));
            g.FillEllipse(vermelho, r);
            return;
        }
        switch (b.Ferramenta)
        {
            case Ferramenta.Linha:
                g.DrawLine(pen, r.X, r.Bottom, r.Right, r.Y);
                break;
            case Ferramenta.Seta:
                g.DrawLine(pen, r.X, r.Bottom, r.Right, r.Y);
                g.DrawLines(pen, [new Point(r.Right - 9, r.Y), new Point(r.Right, r.Y), new Point(r.Right, r.Y + 9)]);
                break;
            case Ferramenta.Retangulo:
                g.DrawRectangle(pen, r.X, r.Y + 2, r.Width, r.Height - 4);
                break;
            case Ferramenta.Circulo:
                g.DrawEllipse(pen, r);
                break;
            case Ferramenta.Contador:
                g.DrawEllipse(pen, Rectangle.Inflate(r, 2, 2));
                using (var fonte = new Font("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel))
                    g.DrawString("1", fonte, pincel, new RectangleF(b.Area.X, b.Area.Y, Lado, Lado), centro);
                break;
            case Ferramenta.Pixelar:
                g.SmoothingMode = SmoothingMode.None;
                for (int i = 0; i < 9; i += 2) g.FillRectangle(pincel, r.X + i % 3 * 6, r.Y + i / 3 * 6, 6, 6);
                break;
        }
    }

    static IEnumerable<(Rectangle Area, Color Cor)> CoresDoAnel(Point c)
    {
        for (int i = 0; i < Paleta.Length; i++)
        {
            double a = -Math.PI / 2 + i * 2 * Math.PI / Paleta.Length;
            yield return (new Rectangle(c.X + (int)(Math.Cos(a) * 66) - 15, c.Y + (int)(Math.Sin(a) * 66) - 15, 30, 30), Paleta[i]);
        }
    }

    void DesenharAnel(Graphics g, Point c)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (var (area, cor) in CoresDoAnel(c))
        {
            using var pincel = new SolidBrush(cor);
            using var pen = new Pen(cor.ToArgb() == _cor.ToArgb() ? TemaAtivo : Color.White, area.Contains(_mouse) ? 4 : 2);
            g.FillEllipse(pincel, area);
            g.DrawEllipse(pen, area);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e) => Apertar(e.Location, e.Button);
    protected override void OnMouseMove(MouseEventArgs e) => Mover(e.Location, (ModifierKeys & Keys.Shift) != 0);
    protected override void OnMouseUp(MouseEventArgs e) => Soltar(e.Location, e.Button);

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !_sel.Contains(e.Location) || _botoes.Any(b => b.Area.Contains(e.Location))) return;
        if (_video) Executar(Acao.Gravar);
        else if (_ferramenta == Ferramenta.Mover) Executar(Acao.Copiar);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (_video) return;
        _config.Espessura = Math.Clamp(_config.Espessura + Math.Sign(e.Delta), 1, 60);
        if (_nova != null) _nova = _nova with { Espessura = _config.Espessura };
        Invalidate();
    }

    public void Apertar(Point p, MouseButtons botao)
    {
        _mouse = p;
        if (botao == MouseButtons.Right)
        {
            if (TemSelecao && !_video) _anel = _anel == null ? p : null;
            Invalidate();
            return;
        }
        if (botao != MouseButtons.Left) return;
        if (_anel is { } centro)
        {
            foreach (var (area, cor) in CoresDoAnel(centro))
                if (area.Contains(p)) MudarCor(cor);
            _anel = null;
            Invalidate();
            return;
        }
        if (_botoes.FirstOrDefault(b => b.Area.Contains(p)) is { } b)
        {
            ConfirmarTexto();
            if (b.Ferramenta is { } f) Escolher(f);
            else Executar(b.Acao);
            return;
        }
        ConfirmarTexto();
        _inicio = p;
        _selInicio = _sel;
        _arrasto = AlcaEm(p);
        if (_arrasto >= 0) return;
        if (TemSelecao && _sel.Contains(p) && (_ferramenta != Ferramenta.Mover || _video))
        {
            if (_video) _arrasto = ArrastoTodo;
            else Comecar(p);
            return;
        }
        if (TemSelecao && _sel.Contains(p))
        {
            _indiceMovida = Array.FindLastIndex(Formas, f => f.Limites().Contains(p));
            _arrasto = _indiceMovida >= 0 ? ArrastoForma : ArrastoTodo;
            return;
        }
        if (TemSelecao && _ferramenta != Ferramenta.Mover && !_video) return;
        _selecionando = true;
        _sel = Rectangle.Empty;
        Mudou();
    }

    void Comecar(Point p)
    {
        string texto = _ferramenta == Ferramenta.Contador ? (Formas.Count(f => f.Tipo == Ferramenta.Contador) + 1).ToString() : "";
        _nova = new Forma(_ferramenta, [p], _cor, _config.Espessura, texto);
        _escrevendo = _ferramenta == Ferramenta.Texto;
        Invalidate(_sel);
    }

    public void Mover(Point p, bool reto)
    {
        var antes = _mouse;
        _mouse = p;
        if (_selecionando)
        {
            _sel = Rectangle.Intersect(Forma.Entre(_inicio, p), new Rectangle(Point.Empty, _tela.Size));
            Invalidate();
        }
        else if (_nova != null && !_escrevendo && MouseSegurando)
        {
            var velha = _nova.Limites();
            _nova = _nova with { Pontos = _nova.Tipo switch
            {
                Ferramenta.Lapis => [.. _nova.Pontos, p],
                Ferramenta.Contador => [p],
                _ => [_nova.Pontos[0], reto ? Alinhar(_nova.Pontos[0], p, _nova.Tipo) : p]
            } };
            Invalidate(Rectangle.Inflate(Rectangle.Union(velha, _nova.Limites()), 4, 4));
        }
        else if (_arrasto == ArrastoForma)
        {
            _movida = Formas[_indiceMovida].Deslocar(p.X - _inicio.X, p.Y - _inicio.Y);
            Invalidate(_sel);
        }
        else if (_arrasto >= 0)
        {
            Redimensionar(p.X - _inicio.X, p.Y - _inicio.Y);
            Mudou();
        }
        else
        {
            AtualizarCursor(p);
            if (_anel != null) Invalidate();
            else if (_botoes.Count > 0)
            {
                var area = Rectangle.Inflate(_botoes.Select(b => b.Area).Aggregate(Rectangle.Union), 240, 40);
                if (area.Contains(p) || area.Contains(antes)) Invalidate(area);
            }
        }
    }

    bool MouseSegurando => _segurandoTeste || (MouseButtons & MouseButtons.Left) != 0;
    public bool _segurandoTeste;

    static Point Alinhar(Point a, Point b, Ferramenta f)
    {
        int dx = b.X - a.X, dy = b.Y - a.Y;
        if (f is Ferramenta.Retangulo or Ferramenta.Circulo or Ferramenta.Pixelar)
        {
            int lado = Math.Max(Math.Abs(dx), Math.Abs(dy));
            return new Point(a.X + (dx < 0 ? -lado : lado), a.Y + (dy < 0 ? -lado : lado));
        }
        double ang = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4), tam = Math.Sqrt((double)dx * dx + (double)dy * dy);
        return new Point(a.X + (int)Math.Round(Math.Cos(ang) * tam), a.Y + (int)Math.Round(Math.Sin(ang) * tam));
    }

    void Redimensionar(int dx, int dy)
    {
        var s = _selInicio;
        if (_arrasto == ArrastoTodo)
        {
            _sel = new Rectangle(Math.Clamp(s.X + dx, 0, _tela.Width - s.Width), Math.Clamp(s.Y + dy, 0, _tela.Height - s.Height), s.Width, s.Height);
            return;
        }
        int l = s.X, t = s.Y, r = s.Right, b = s.Bottom;
        if (_arrasto is 0 or 6 or 7) l += dx;
        if (_arrasto is 2 or 3 or 4) r += dx;
        if (_arrasto is 0 or 1 or 2) t += dy;
        if (_arrasto is 4 or 5 or 6) b += dy;
        _sel = Rectangle.Intersect(Forma.Entre(new Point(l, t), new Point(r, b)), new Rectangle(Point.Empty, _tela.Size));
    }

    void AtualizarCursor(Point p)
    {
        int a = AlcaEm(p);
        Cursor = _botoes.Any(b => b.Area.Contains(p)) ? Cursors.Hand
            : a is 0 or 4 ? Cursors.SizeNWSE
            : a is 2 or 6 ? Cursors.SizeNESW
            : a is 1 or 5 ? Cursors.SizeNS
            : a is 3 or 7 ? Cursors.SizeWE
            : _sel.Contains(p) && (_ferramenta == Ferramenta.Mover || _video) ? Cursors.SizeAll
            : _ferramenta == Ferramenta.Texto && _sel.Contains(p) ? Cursors.IBeam
            : Cursors.Cross;
    }

    public void Soltar(Point p, MouseButtons botao)
    {
        if (botao != MouseButtons.Left) return;
        if (_selecionando)
        {
            _selecionando = false;
            if (_sel.Width < 4 || _sel.Height < 4) _sel = Rectangle.Empty;
        }
        else if (_nova != null && !_escrevendo)
        {
            if (_nova.Pontos.Length > 1 || _nova.Tipo is Ferramenta.Contador or Ferramenta.Lapis) Guardar([.. Formas, _nova]);
            _nova = null;
        }
        else if (_arrasto == ArrastoForma && _movida != null)
        {
            var lista = Formas.ToArray();
            lista[_indiceMovida] = _movida;
            Guardar(lista);
        }
        _arrasto = -1;
        _movida = null;
        _indiceMovida = -1;
        Mudou();
    }

    void Guardar(Forma[] lista)
    {
        _historico.RemoveRange(_passo + 1, _historico.Count - _passo - 1);
        _historico.Add(lista);
        _passo++;
    }

    void ConfirmarTexto()
    {
        if (!_escrevendo) return;
        _escrevendo = false;
        if (_nova is { } n && n.Texto.Trim() != "") Guardar([.. Formas, n]);
        _nova = null;
        Invalidate();
    }

    void MudarCor(Color cor)
    {
        _cor = cor;
        _config.Cor = $"#{cor.R:x2}{cor.G:x2}{cor.B:x2}";
        if (_nova != null) _nova = _nova with { Cor = cor };
    }

    public void Escolher(Ferramenta f)
    {
        _ferramenta = _ferramenta == f ? Ferramenta.Mover : f;
        Invalidate();
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        if (!_escrevendo || _nova == null) return;
        if (e.KeyChar == '\b') _nova = _nova with { Texto = _nova.Texto.Length > 0 ? _nova.Texto[..^1] : "" };
        else if (e.KeyChar == '\r') _nova = _nova with { Texto = _nova.Texto + "\n" };
        else if (!char.IsControl(e.KeyChar)) _nova = _nova with { Texto = _nova.Texto + e.KeyChar };
        e.Handled = true;
        Invalidate(_sel);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys k)
    {
        if (_escrevendo)
        {
            if (k == Keys.Escape) { _nova = null; _escrevendo = false; Invalidate(); return true; }
            if ((k & Keys.Control) == 0 || (k & Keys.Alt) != 0) return false;
            ConfirmarTexto();
        }
        return Tecla(k) || base.ProcessCmdKey(ref msg, k);
    }

    public bool Tecla(Keys k)
    {
        switch (k)
        {
            case Keys.Escape:
                if (_anel != null) { _anel = null; Invalidate(); }
                else Close();
                return true;
            case Keys.Control | Keys.A:
                _sel = _monitores.FirstOrDefault(m => m.Contains(_mouse), _monitores[0]);
                Mudou();
                return true;
            case Keys.Enter: Executar(_video ? Acao.Gravar : Acao.Copiar); return true;
            case Keys.Control | Keys.C: if (!_video) Executar(Acao.Copiar); return true;
            case Keys.Control | Keys.S: if (!_video) Executar(Acao.Salvar); return true;
            case Keys.Control | Keys.Z: Executar(Acao.Desfazer); return true;
            case Keys.Control | Keys.Y:
            case Keys.Control | Keys.Shift | Keys.Z: Executar(Acao.Refazer); return true;
        }
        if (k is Keys.Left or Keys.Right or Keys.Up or Keys.Down or (Keys.Shift | Keys.Left) or (Keys.Shift | Keys.Right) or (Keys.Shift | Keys.Up) or (Keys.Shift | Keys.Down))
        {
            if (!TemSelecao) return true;
            var tecla = k & Keys.KeyCode;
            int dx = tecla == Keys.Left ? -1 : tecla == Keys.Right ? 1 : 0, dy = tecla == Keys.Up ? -1 : tecla == Keys.Down ? 1 : 0;
            var novo = (k & Keys.Shift) != 0
                ? new Rectangle(_sel.X, _sel.Y, Math.Max(4, _sel.Width + dx), Math.Max(4, _sel.Height + dy))
                : new Rectangle(_sel.X + dx, _sel.Y + dy, _sel.Width, _sel.Height);
            if (new Rectangle(Point.Empty, _tela.Size).Contains(novo)) _sel = novo;
            Mudou();
            return true;
        }
        if (_video || !TemSelecao) return false;
        Ferramenta? f = k switch
        {
            Keys.V => Ferramenta.Mover, Keys.P => Ferramenta.Lapis, Keys.D => Ferramenta.Linha, Keys.A => Ferramenta.Seta,
            Keys.R => Ferramenta.Retangulo, Keys.C => Ferramenta.Circulo, Keys.M => Ferramenta.Marcador, Keys.T => Ferramenta.Texto,
            Keys.N => Ferramenta.Contador, Keys.B => Ferramenta.Pixelar, _ => null
        };
        if (f is { } escolhida) { Escolher(escolhida); return true; }
        if (k == Keys.F) { Executar(Acao.Fixar); return true; }
        if (k == Keys.G) { Executar(Acao.Video); return true; }
        return false;
    }

    public Bitmap Resultado()
    {
        var b = new Bitmap(_sel.Width, _sel.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(b);
        g.DrawImage(_tela, new Rectangle(Point.Empty, _sel.Size), _sel.X, _sel.Y, _sel.Width, _sel.Height, GraphicsUnit.Pixel);
        g.TranslateTransform(-_sel.X, -_sel.Y);
        foreach (var f in Formas) f.Desenhar(g, _tela);
        return b;
    }

    void Executar(Acao a)
    {
        if (a == Acao.Fechar) { Close(); return; }
        if (!TemSelecao) return;
        switch (a)
        {
            case Acao.Desfazer: if (_passo > 0) _passo--; Invalidate(); break;
            case Acao.Refazer: if (_passo < _historico.Count - 1) _passo++; Invalidate(); break;
            case Acao.Copiar: Copiar(); break;
            case Acao.Salvar: Salvar(); break;
            case Acao.Fixar:
                PedirFixar?.Invoke(Resultado(), new Point(_sel.X + _virtual.X, _sel.Y + _virtual.Y));
                Close();
                break;
            case Acao.Video: _video = true; Mudou(); break;
            case Acao.Som: _config.SomDoPc = !_config.SomDoPc; Mudou(); break;
            case Acao.Microfone: _config.Microfone = !_config.Microfone; Mudou(); break;
            case Acao.Fps: _config.Fps = _config.Fps == 60 ? 30 : 60; Mudou(); break;
            case Acao.Gravar:
                var area = new Rectangle(_sel.X + _virtual.X, _sel.Y + _virtual.Y, _sel.Width, _sel.Height);
                Close();
                PedirGravacao?.Invoke(area);
                break;
        }
    }

    void Copiar()
    {
        using var b = Resultado();
        try
        {
            AreaDeTransferencia.Imagem(b);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Avisar?.Invoke("Outro programa está usando a área de transferência. Tente copiar de novo.");
            return;
        }
        Close();
    }

    void Salvar()
    {
        using var b = Resultado();
        TopMost = false;
        using var d = new SaveFileDialog
        {
            Filter = "PNG|*.png|JPEG|*.jpg",
            InitialDirectory = _config.PastaPrints,
            FileName = $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png"
        };
        if (d.ShowDialog(this) != DialogResult.OK)
        {
            TopMost = true;
            return;
        }
        try
        {
            b.Save(d.FileName, Path.GetExtension(d.FileName).ToLowerInvariant() is ".jpg" or ".jpeg" ? ImageFormat.Jpeg : ImageFormat.Png);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException)
        {
            Avisar?.Invoke("Não consegui salvar nessa pasta.");
            TopMost = true;
            return;
        }
        _config.PastaPrints = Path.GetDirectoryName(d.FileName)!;
        Close();
    }
}

static class AreaDeTransferencia
{
    public static void Imagem(Bitmap b)
    {
        var png = new MemoryStream();
        b.Save(png, ImageFormat.Png);
        var dados = new DataObject();
        dados.SetData("PNG", false, png);
        dados.SetData(DataFormats.Bitmap, true, b);
        Clipboard.SetDataObject(dados, true, 8, 60);
    }

    public static void Arquivo(string caminho)
    {
        var dados = new DataObject();
        dados.SetFileDropList([caminho]);
        Clipboard.SetDataObject(dados, true, 8, 60);
    }
}
