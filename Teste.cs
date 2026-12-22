using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Media;

namespace FrostShot;

static class Teste
{
    public static void Rodar(string[] args)
    {
        string pasta = args[2];
        Directory.CreateDirectory(pasta);
        using var saida = new StreamWriter(Path.Combine(pasta, args[1] + ".txt")) { AutoFlush = true };
        try
        {
            if (args[1] == "editor") Editor(pasta, saida);
            else if (args[1] == "atualizar") Atualizar(pasta, saida);
            else if (args[1] == "icone")
                foreach (int t in new[] { 16, 24, 32, 48, 256 })
                    using (var b = Bandeja.DesenharIcone(t, false)) b.Save(Path.Combine(pasta, $"icone{t}.png"));
            else Video(pasta, saida, args[1], args.Skip(3).Select(int.Parse).ToArray());
        }
        catch (Exception ex) { saida.WriteLine("ERRO " + ex); }
    }

    static void Atualizar(string pasta, StreamWriter saida)
    {
        using var rede = new HttpClient();
        rede.DefaultRequestHeaders.UserAgent.ParseAdd("FrostShot");
        using var json = System.Text.Json.JsonDocument.Parse(rede.GetStringAsync("https://api.github.com/repos/kevinlg88/FrostShot/releases/latest").Result);
        var publicada = Atualizador.Ler(json.RootElement, new Version(0, 0, 1))!;
        saida.WriteLine($"versao antiga ve: {publicada.Versao}");
        saida.WriteLine($"mesma versao ve nada: {Atualizador.Ler(json.RootElement, publicada.Versao) == null}");
        saida.WriteLine($"versao maior ve nada: {Atualizador.Ler(json.RootElement, new Version(99, 0, 0)) == null}");
        string arquivo = Task.Run(() => Atualizador.Baixar(publicada)).Result;
        saida.WriteLine($"baixou e conferiu: {File.Exists(arquivo)}");
        using (var f = new FileStream(arquivo, FileMode.Open)) { f.Position = 5000; f.WriteByte(1); f.WriteByte(2); f.WriteByte(3); }
        saida.WriteLine($"adulterado recusado: {!Atualizador.Confere(arquivo, publicada.Sha256)}");
        try
        {
            _ = Task.Run(() => Atualizador.Baixar(publicada with { Sha256 = new string('0', 64) })).Result;
            saida.WriteLine("ERRO aceitou digest errado");
        }
        catch (AggregateException ex) { saida.WriteLine($"digest errado recusado: {ex.InnerException is InvalidDataException}, arquivo apagado: {!File.Exists(arquivo)}"); }
    }

    static void Editor(string pasta, StreamWriter saida)
    {
        var area = new Rectangle(-1920, 0, 5360, 1440);
        Rectangle[] monitores = [new(0, 0, 3440, 1440), new(-1920, 179, 1920, 1080)];
        var tela = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(tela))
        {
            using var grad = new LinearGradientBrush(new Rectangle(Point.Empty, area.Size), Color.SteelBlue, Color.Wheat, 20f);
            g.FillRectangle(grad, 0, 0, area.Width, area.Height);
            using var fonte = new Font("Segoe UI", 22, GraphicsUnit.Pixel);
            for (int y = 0; y < area.Height; y += 40)
                for (int x = 0; x < area.Width; x += 260) g.DrawString($"texto {x},{y}", fonte, Brushes.Black, x, y);
        }
        var config = new Config();
        using var o = new Overlay((Bitmap)tela.Clone(), area, monitores, config, false);
        void Foto(string nome, Rectangle r)
        {
            using var b = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
            var t = System.Diagnostics.Stopwatch.StartNew();
            using (var g = Graphics.FromImage(b)) o.Desenhar(g, new Rectangle(Point.Empty, area.Size));
            saida.WriteLine($"{nome}: desenho completo em {t.ElapsedMilliseconds} ms");
            using var c = b.Clone(r, b.PixelFormat);
            c.Save(Path.Combine(pasta, nome + ".png"));
        }
        void Arrastar(params Point[] p)
        {
            o._segurandoTeste = true;
            o.Apertar(p[0], MouseButtons.Left);
            foreach (var q in p.Skip(1)) o.Mover(q, false);
            o._segurandoTeste = false;
            o.Soltar(p[^1], MouseButtons.Left);
        }
        Foto("0-ajuda", new Rectangle(0, 0, 5360, 1440));
        Arrastar(new(2200, 300), new(3300, 900));
        o.Tecla(Keys.A); Arrastar(new(2300, 400), new(2500, 500));
        o.Tecla(Keys.R); Arrastar(new(2550, 380), new(2750, 480));
        o.Tecla(Keys.C); Arrastar(new(2800, 380), new(3000, 480));
        o.Tecla(Keys.D); Arrastar(new(2300, 550), new(2500, 600));
        o.Tecla(Keys.M); Arrastar(new(2550, 575), new(2750, 575));
        o.Tecla(Keys.B); Arrastar(new(2800, 540), new(3100, 640));
        o.Tecla(Keys.N); Arrastar(new Point(2320, 700)); Arrastar(new Point(2400, 700));
        o.Tecla(Keys.P); Arrastar(new(2500, 700), new(2540, 740), new(2600, 680), new(2660, 740));
        Foto("1-anotado", new Rectangle(2100, 200, 1300, 850));
        o.Tecla(Keys.Control | Keys.Z);
        Foto("2-desfeito", new Rectangle(2100, 200, 1300, 850));
        using (var r = o.Resultado())
        {
            saida.WriteLine($"resultado {r.Width}x{r.Height}, esperado 1100x600");
            bool igual = r.GetPixel(50, 20).ToArgb() == tela.GetPixel(2250, 320).ToArgb();
            saida.WriteLine($"pixel fora das anotacoes igual ao original: {igual}");
            r.Save(Path.Combine(pasta, "3-resultado.png"));
        }
        using var o2 = new Overlay((Bitmap)tela.Clone(), area, monitores, config, true);
        o2.Mover(new Point(500, 600), false);
        o2.Tecla(Keys.Control | Keys.A);
        using var v = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(v)) o2.Desenhar(g, new Rectangle(Point.Empty, area.Size));
        using var cv = v.Clone(new Rectangle(0, 100, 2100, 1260), v.PixelFormat);
        cv.Save(Path.Combine(pasta, "4-video-monitor2.png"));
    }

    static void Video(string pasta, StreamWriter saida, string nome, int[] n)
    {
        var area = new Rectangle(n[0], n[1], n[2], n[3]);
        bool pausa = n.Length > 4 && n[4] == 1;
        bool anima = n.Length > 5 && n[5] == 1;
        var config = new Config { PastaVideos = pasta, SomDoPc = true, Microfone = false };
        using var alvo = new JanelaTeste(area);
        alvo.Show();
        using var barra = new BarraGravacao(area);
        if (n.Length < 7 || n[6] == 0) barra.Mostrar();
        var g = new Gravador(area, config);
        g.Falhou += t => saida.WriteLine("FALHOU " + t);
        g.Avisar += t => saida.WriteLine("AVISO " + t);
        DateTime? comecou = null;
        g.Comecou += () => comecou = DateTime.UtcNow;
        void Esperar(double s)
        {
            var fim = DateTime.UtcNow.AddSeconds(s);
            while (DateTime.UtcNow < fim) { if (anima) alvo.Animar(); Application.DoEvents(); Thread.Sleep(3); }
        }
        void Trecho()
        {
            comecou = null;
            alvo.Apagar();
            Esperar(0.1);
            g.Iniciar();
            var limite = DateTime.UtcNow.AddSeconds(8);
            while (comecou == null && DateTime.UtcNow < limite) Esperar(0.02);
            saida.WriteLine($"comecou: {comecou != null}");
            Esperar(1.5);
            alvo.Piscar();
            Esperar(1.5);
        }
        Trecho();
        if (pausa) { g.Pausar(); Esperar(1); Trecho(); }
        g.SalvarRegistro();
        File.Copy(Path.Combine(g.PastaTemporaria, "registro.txt"), Path.Combine(pasta, nome + "-ffmpeg.txt"), true);
        string video = g.Finalizar();
        string destino = Path.Combine(pasta, nome + ".mp4");
        File.Move(video, destino, true);
        saida.WriteLine($"ok {destino} temporarios apagados: {!Directory.Exists(g.PastaTemporaria)}");
    }

    class JanelaTeste : Form
    {
        readonly SoundPlayer _som = new(Tom());

        public JanelaTeste(Rectangle r)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Bounds = r;
            BackColor = Color.FromArgb(200, 40, 40);
            DoubleBuffered = true;
            _som.Load();
        }

        protected override bool ShowWithoutActivation => true;

        int _passo;

        public void Animar()
        {
            _passo++;
            Invalidate();
            Update();
        }

        public void Apagar()
        {
            BackColor = Color.FromArgb(200, 40, 40);
            Refresh();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_passo > 0) e.Graphics.FillRectangle(Brushes.Navy, _passo * 9 % Width, Height / 3, 200, 200);
        }

        public void Piscar()
        {
            BackColor = Color.White;
            Refresh();
            _som.Play();
        }

        static MemoryStream Tom()
        {
            var m = new MemoryStream();
            using var w = new BinaryWriter(m, System.Text.Encoding.ASCII, true);
            int n = 44100 / 4;
            w.Write("RIFF"u8); w.Write(36 + n * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(44100); w.Write(88200); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(n * 2);
            for (int i = 0; i < n; i++) w.Write((short)(Math.Sin(i * 2 * Math.PI * 880 / 44100) * 5000));
            m.Position = 0;
            return m;
        }
    }
}
