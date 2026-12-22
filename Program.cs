using System.Diagnostics;
using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace FrostShot;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length > 1 && args[0] == "--teste")
        {
            Teste.Rodar(args);
            return;
        }
        using var chamada = new EventWaitHandle(false, EventResetMode.AutoReset, "FrostShot.Abrir", out bool primeiro);
        if (!primeiro)
        {
            chamada.Set();
            return;
        }
        Application.Run(new Bandeja(chamada));
    }
}

class Atalhos : NativeWindow, IDisposable
{
    public event Action? Print, Video;
    public bool Ok { get; }

    public Atalhos()
    {
        CreateHandle(new CreateParams());
        bool a = Nativo.RegisterHotKey(Handle, 1, Nativo.ModNoRepeat, (uint)Keys.PrintScreen);
        bool b = Nativo.RegisterHotKey(Handle, 2, Nativo.ModNoRepeat | Nativo.ModShift, (uint)Keys.PrintScreen);
        Ok = a && b;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Nativo.WM_HOTKEY)
        {
            if (m.WParam == 1) Print?.Invoke();
            else Video?.Invoke();
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        Nativo.UnregisterHotKey(Handle, 1);
        Nativo.UnregisterHotKey(Handle, 2);
        DestroyHandle();
    }
}

class Bandeja : ApplicationContext
{
    const string ChaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly Config _config = Config.Carregar();
    readonly NotifyIcon _icone;
    readonly Atalhos _atalhos = new();
    readonly Control _tela = new();
    Overlay? _overlay;
    Gravador? _gravador;
    BarraGravacao? _barra;
    bool _ocupado;
    string? _ultimoVideo;
    readonly System.Windows.Forms.Timer _relogioAtualizacao = new() { Interval = 15000 };
    DateTime _proximaBusca = DateTime.UtcNow.AddSeconds(10);
    bool _buscando;
    (string Arquivo, Version Versao)? _pronta;

    public Bandeja(EventWaitHandle chamada)
    {
        _ = _tela.Handle;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Tirar print\tPrintScreen", null, (_, _) => Abrir(false));
        menu.Items.Add("Gravar vídeo\tShift+PrintScreen", null, (_, _) => AlternarVideo());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Abrir pasta dos prints", null, (_, _) => AbrirPasta(_config.PastaPrints));
        menu.Items.Add("Abrir pasta dos vídeos", null, (_, _) => AbrirPasta(_config.PastaVideos));
        menu.Items.Add("Mudar pasta dos vídeos...", null, (_, _) => EscolherPasta());
        var inicio = new ToolStripMenuItem("Iniciar com o Windows") { Checked = IniciaComWindows(), CheckOnClick = true };
        inicio.CheckedChanged += (_, _) => MudarInicio(inicio.Checked);
        menu.Items.Add(inicio);
        var sozinho = new ToolStripMenuItem("Atualizar sozinho") { Checked = _config.AtualizarSozinho, CheckOnClick = true };
        sozinho.CheckedChanged += (_, _) => { _config.AtualizarSozinho = sozinho.Checked; _config.Salvar(); };
        menu.Items.Add(sozinho);
        menu.Items.Add($"Procurar atualização (versão {Atualizador.Atual})", null, (_, _) => _ = Procurar(true));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => Sair());
        _icone = new NotifyIcon { Icon = CriarIcone(false), Text = "FrostShot", ContextMenuStrip = menu, Visible = true };
        _icone.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Abrir(false); };
        _icone.BalloonTipClicked += (_, _) => { if (_ultimoVideo != null) Process.Start("explorer.exe", $"/select,\"{_ultimoVideo}\""); };
        _atalhos.Print += () => Abrir(false);
        _atalhos.Video += AlternarVideo;
        ThreadPool.RegisterWaitForSingleObject(chamada, (_, _) => _tela.BeginInvoke(() => Abrir(false)), null, -1, false);
        AvisarSeAtualizou();
        _relogioAtualizacao.Tick += (_, _) => CuidarDaAtualizacao();
        _relogioAtualizacao.Start();
        if (!_atalhos.Ok) Avisar("Outro programa está usando a tecla PrintScreen. Feche-o e abra o FrostShot de novo.");
    }

    bool Livre => _overlay == null && _gravador == null && Application.OpenForms.Count == 0;

    void AvisarSeAtualizou()
    {
        string atual = Atualizador.Atual.ToString();
        if (_config.UltimaVersao == atual) return;
        if (_config.UltimaVersao != "") Avisar($"FrostShot atualizado para a versão {atual}.");
        _config.UltimaVersao = atual;
        _config.Salvar();
    }

    void CuidarDaAtualizacao()
    {
        if (_pronta is { } p)
        {
            if (Livre) InstalarAtualizacao(p.Arquivo, p.Versao);
            return;
        }
        if (_config.AtualizarSozinho && Atualizador.Instalado && DateTime.UtcNow >= _proximaBusca) _ = Procurar(false);
    }

    async Task Procurar(bool pedido)
    {
        if (_buscando) return;
        _buscando = true;
        _proximaBusca = DateTime.UtcNow.AddHours(4);
        try
        {
            var nova = await Atualizador.Procurar();
            if (nova == null)
            {
                if (pedido) Avisar($"Você já está na versão mais nova, a {Atualizador.Atual}.");
                return;
            }
            if (!Atualizador.Instalado)
            {
                if (pedido) Avisar($"Existe a versão {nova.Versao}. Esta cópia não foi instalada, então baixe pelo GitHub.");
                return;
            }
            if (!pedido && _config.VersaoTentada == nova.Versao.ToString()) return;
            if (pedido) Avisar($"Baixando a versão {nova.Versao}. O FrostShot reabre sozinho.");
            _pronta = (await Atualizador.Baixar(nova), nova.Versao);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException or KeyNotFoundException)
        {
            if (pedido) Avisar("Não consegui buscar a atualização agora. Tente mais tarde.");
        }
        finally { _buscando = false; }
    }

    void InstalarAtualizacao(string arquivo, Version versao)
    {
        _pronta = null;
        _config.VersaoTentada = versao.ToString();
        _config.Salvar();
        try { Atualizador.Instalar(arquivo, IniciaComWindows()); }
        catch (System.ComponentModel.Win32Exception) { Avisar("Não consegui abrir o instalador da atualização."); }
    }

    void Avisar(string texto)
    {
        _ultimoVideo = null;
        _icone.ShowBalloonTip(4000, "FrostShot", texto, ToolTipIcon.Info);
    }

    void AbrirPasta(string pasta) => Process.Start("explorer.exe", $"\"{pasta}\"");

    void EscolherPasta()
    {
        using var d = new FolderBrowserDialog { SelectedPath = _config.PastaVideos };
        if (d.ShowDialog() != DialogResult.OK) return;
        _config.PastaVideos = d.SelectedPath;
        _config.Salvar();
    }

    static bool IniciaComWindows()
    {
        using var k = Registry.CurrentUser.OpenSubKey(ChaveInicio);
        return k?.GetValue("FrostShot") != null;
    }

    static void MudarInicio(bool ligar)
    {
        using var k = Registry.CurrentUser.CreateSubKey(ChaveInicio);
        if (ligar) k.SetValue("FrostShot", $"\"{Environment.ProcessPath}\"");
        else k.DeleteValue("FrostShot", false);
    }

    void Abrir(bool video)
    {
        if (_overlay != null) return;
        var area = SystemInformation.VirtualScreen;
        _overlay = new Overlay(Overlay.CapturarTela(area), area, Screen.AllScreens.Select(s => s.Bounds).ToArray(), _config, video);
        _overlay.Avisar += Avisar;
        _overlay.PedirFixar += (b, p) => new Fixado(b, p).Show();
        _overlay.PedirGravacao += r => _tela.BeginInvoke(() => _ = Gravar(r));
        _overlay.FormClosed += (_, _) =>
        {
            var velho = _overlay;
            _overlay = null;
            _config.Salvar();
            _tela.BeginInvoke(() => velho?.Dispose());
        };
        _overlay.Show();
    }

    void AlternarVideo()
    {
        if (_gravador != null) _ = PararGravacao();
        else Abrir(true);
    }

    async Task Gravar(Rectangle area)
    {
        if (_gravador != null)
        {
            Avisar("Já existe uma gravação em andamento.");
            return;
        }
        if (Gravador.AcharFfmpeg() == null)
        {
            OferecerFfmpeg();
            return;
        }
        var g = _gravador = new Gravador(area, _config);
        var barra = _barra = new BarraGravacao(area);
        g.Avisar += t => _tela.BeginInvoke(() => Avisar(t));
        g.Comecou += () => _tela.BeginInvoke(() => { if (_gravador == g && !_ocupado) barra.Rodando(); });
        g.Falhou += t => _tela.BeginInvoke(() => _ = PararGravacao(t));
        barra.Parar += () => _ = PararGravacao();
        barra.Pausar += () => _ = AlternarPausa();
        barra.Descartar += () => _ = Descartar();
        barra.Mostrar();
        _icone.Icon = CriarIcone(true);
        await Task.Delay(150);
        await Task.Run(g.Iniciar);
    }

    void OferecerFfmpeg()
    {
        var resposta = MessageBox.Show("Para gravar vídeo, o FrostShot precisa do ffmpeg, um programa gratuito que não está neste PC.\n\nQuer instalar agora pelo winget, o instalador do Windows? Quando terminar, é só gravar de novo.", "FrostShot", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (resposta != DialogResult.Yes) return;
        try { Process.Start(new ProcessStartInfo("winget", "install --id Gyan.FFmpeg -e") { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { Avisar("Não achei o winget. Baixe o ffmpeg em ffmpeg.org e coloque no PATH."); }
    }

    async Task AlternarPausa()
    {
        if (_ocupado || _gravador is not { } g) return;
        _ocupado = true;
        try
        {
            if (g.Pausado)
            {
                _barra?.Ocupada("voltando");
                _ocupado = false;
                await Task.Run(g.Iniciar);
            }
            else
            {
                _barra?.Ocupada("pausando");
                await Task.Run(g.Pausar);
                _barra?.Pausada();
            }
        }
        finally { _ocupado = false; }
    }

    async Task Descartar()
    {
        if (_ocupado || _gravador is not { } g) return;
        _ocupado = true;
        _barra?.Ocupada("apagando");
        await Task.Run(g.Descartar);
        Encerrar();
    }

    async Task PararGravacao(string? motivo = null)
    {
        if (_ocupado || _gravador is not { } g) return;
        _ocupado = true;
        _barra?.Ocupada("salvando");
        try
        {
            string video = await Task.Run(g.Finalizar);
            bool copiado = true;
            try { AreaDeTransferencia.Arquivo(video); }
            catch (System.Runtime.InteropServices.ExternalException) { copiado = false; }
            _ultimoVideo = video;
            _icone.ShowBalloonTip(5000, "FrostShot", $"{(motivo == null ? "" : motivo + " ")}Vídeo salvo{(copiado ? " e copiado, é só colar" : "")}. Clique para abrir a pasta.", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            g.SalvarRegistro();
            Avisar($"{motivo} {ex.Message} Detalhes em {g.PastaTemporaria}".Trim());
        }
        finally { Encerrar(); }
    }

    void Encerrar()
    {
        _barra?.Dispose();
        _barra = null;
        _gravador = null;
        _ocupado = false;
        _icone.Icon = CriarIcone(false);
    }

    async void Sair()
    {
        if (_gravador != null) await PararGravacao();
        _relogioAtualizacao.Stop();
        _icone.Visible = false;
        _icone.Dispose();
        _atalhos.Dispose();
        ExitThread();
    }

    static Icon CriarIcone(bool gravando)
    {
        using var b = DesenharIcone(32, gravando);
        return Icon.FromHandle(b.GetHicon());
    }

    public static Bitmap DesenharIcone(int tamanho, bool gravando)
    {
        var b = new Bitmap(tamanho, tamanho);
        using (var g = Graphics.FromImage(b))
        {
            g.ScaleTransform(tamanho / 32f, tamanho / 32f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var fundo = new SolidBrush(gravando ? Color.FromArgb(215, 45, 45) : Color.FromArgb(38, 92, 150));
            g.FillEllipse(fundo, 0, 0, 31, 31);
            using var pen = new Pen(Color.White, 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            for (int i = 0; i < 6; i++)
            {
                var estado = g.Save();
                g.TranslateTransform(15.5f, 15.5f);
                g.RotateTransform(i * 60);
                g.DrawLine(pen, 0, 0, 0, -11);
                g.DrawLines(pen, [new Point(-3, -10), new Point(0, -7), new Point(3, -10)]);
                g.Restore(estado);
            }
        }
        return b;
    }
}
