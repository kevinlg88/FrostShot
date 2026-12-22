using System.Diagnostics;

namespace FrostShot;

class JanelaSemFoco : Form
{
    readonly bool _atravessa;

    public JanelaSemFoco(Rectangle area, bool atravessa)
    {
        _atravessa = atravessa;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Bounds = area;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= Nativo.EstiloFerramenta | Nativo.EstiloSemFoco | (_atravessa ? Nativo.EstiloTransparente : 0);
            return p;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Nativo.EsconderDaCaptura(Handle);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Nativo.WM_DPICHANGED) return;
        base.WndProc(ref m);
    }
}

class BarraGravacao : JanelaSemFoco
{
    readonly Stopwatch _relogio = new();
    readonly System.Windows.Forms.Timer _tique = new() { Interval = 250 };
    readonly Label _tempo;
    readonly Button _pausa, _parar, _descartar;
    readonly List<JanelaSemFoco> _bordas = [];
    readonly ToolTip _dicas = new();

    public event Action? Parar, Pausar, Descartar;

    public BarraGravacao(Rectangle area) : base(Lugar(area), false)
    {
        BackColor = Color.FromArgb(20, 32, 48);
        _tempo = new Label { Text = "preparando", ForeColor = Color.White, TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(4, 0, 98, 40), Font = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel) };
        _pausa = Novo("\uE769", 104, Color.White, "Pausar", () => Pausar?.Invoke());
        _parar = Novo("\uE71A", 146, Color.FromArgb(255, 80, 80), "Parar e salvar (Shift+PrintScreen)", () => Parar?.Invoke());
        _descartar = Novo("\uE74D", 188, Color.Silver, "Jogar fora", () => Descartar?.Invoke());
        Controls.AddRange([_tempo, _pausa, _parar, _descartar]);
        _pausa.Enabled = false;
        _tique.Tick += (_, _) => { if (_relogio.IsRunning) _tempo.Text = $@"● {_relogio.Elapsed:hh\:mm\:ss}"; };
        _tique.Start();
        const int e = 3;
        Rectangle[] lados =
        [
            new(area.X - e, area.Y - e, area.Width + 2 * e, e), new(area.X - e, area.Bottom, area.Width + 2 * e, e),
            new(area.X - e, area.Y, e, area.Height), new(area.Right, area.Y, e, area.Height)
        ];
        foreach (var l in lados) _bordas.Add(new JanelaSemFoco(l, true) { BackColor = Color.FromArgb(255, 70, 70) });
    }

    Button Novo(string icone, int x, Color cor, string dica, Action acao)
    {
        var b = new Button { Text = icone, ForeColor = cor, FlatStyle = FlatStyle.Flat, Bounds = new Rectangle(x, 1, 40, 38), Font = new Font("Segoe MDL2 Assets", 16, GraphicsUnit.Pixel), TabStop = false };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (_, _) => acao();
        _dicas.SetToolTip(b, dica);
        return b;
    }

    static Rectangle Lugar(Rectangle a)
    {
        const int w = 232, h = 40;
        var m = Screen.FromRectangle(a).WorkingArea;
        int x = Math.Clamp(a.X + (a.Width - w) / 2, m.X, m.Right - w);
        int y = a.Bottom + 10 + h <= m.Bottom ? a.Bottom + 10 : a.Y - 10 - h >= m.Y ? a.Y - 10 - h : m.Bottom - h - 10;
        return new Rectangle(x, y, w, h);
    }

    public void Mostrar()
    {
        foreach (var b in _bordas) b.Show();
        Show();
    }

    public void Rodando()
    {
        _relogio.Start();
        _pausa.Text = "\uE769";
        _dicas.SetToolTip(_pausa, "Pausar");
        _pausa.Enabled = _parar.Enabled = _descartar.Enabled = true;
    }

    public void Pausada()
    {
        _relogio.Stop();
        _tempo.Text = "pausado";
        _pausa.Text = "\uE768";
        _dicas.SetToolTip(_pausa, "Continuar");
        _pausa.Enabled = _parar.Enabled = _descartar.Enabled = true;
    }

    public void Ocupada(string texto)
    {
        _relogio.Stop();
        _tempo.Text = texto;
        _pausa.Enabled = _parar.Enabled = _descartar.Enabled = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tique.Dispose();
            _dicas.Dispose();
            foreach (var b in _bordas) b.Dispose();
        }
        base.Dispose(disposing);
    }
}

class Fixado : Form
{
    readonly Bitmap _imagem;
    Point _pega;

    public Fixado(Bitmap imagem, Point lugar)
    {
        _imagem = imagem;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        Bounds = new Rectangle(lugar, imagem.Size);
        var menu = new ContextMenuStrip();
        menu.Items.Add("Copiar", null, (_, _) => AreaDeTransferencia.Imagem(_imagem));
        menu.Items.Add("Fechar", null, (_, _) => Close());
        ContextMenuStrip = menu;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        e.Graphics.DrawImage(_imagem, ClientRectangle);
        using var borda = new Pen(Color.FromArgb(120, 200, 255));
        e.Graphics.DrawRectangle(borda, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnMouseDown(MouseEventArgs e) => _pega = e.Location;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) Location = new Point(Left + e.X - _pega.X, Top + e.Y - _pega.Y);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        double f = e.Delta > 0 ? 1.1 : 1 / 1.1;
        int w = (int)Math.Clamp(Width * f, 40, _imagem.Width * 4.0);
        Size = new Size(w, Math.Max(10, (int)((double)w * _imagem.Height / _imagem.Width)));
        Invalidate();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e) => Close();
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _imagem.Dispose();
        base.Dispose(disposing);
    }
}
