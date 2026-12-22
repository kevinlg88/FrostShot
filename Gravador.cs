using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FrostShot;

partial class Gravador
{
    record Trecho(string Video, DateTime InicioVideo, List<(string Arquivo, DateTime Inicio)> Sons);

    readonly Rectangle _area;
    readonly Config _config;
    readonly string _temp;
    readonly List<Trecho> _trechos = [];
    readonly List<FonteDeAudio> _fontes = [];
    readonly StringBuilder _registro = new();
    Process? _ffmpeg;
    DateTime? _inicioVideo;
    bool _semPlaca, _parando;
    string _videoAtual = "";
    int _numero;

    public event Action<string>? Falhou;
    public event Action<string>? Avisar;
    public event Action? Comecou;

    public bool Pausado { get; private set; }
    public string PastaTemporaria => _temp;

    public Gravador(Rectangle area, Config config)
    {
        area.Width -= area.Width % 2;
        area.Height -= area.Height % 2;
        _area = area;
        _config = config;
        _semPlaca = area.Width < 160 || area.Height < 64 || area.Width > 4096 || area.Height > 4096;
        _temp = Path.Combine(Path.GetTempPath(), "FrostShot", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_temp);
    }

    public static string? AcharFfmpeg()
    {
        var pastas = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Links"));
        return pastas.Select(p => Path.Combine(p.Trim('"'), "ffmpeg.exe")).FirstOrDefault(File.Exists);
    }

    [GeneratedRegex(@"\[Eval @ [^\]]+\]\s*(\d+\.\d+)")]
    private static partial Regex CarimboInicio();

    static string N(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    string Entrada()
    {
        const string final = "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p,setpts='PTS-STARTPTS+0*if(eq(N,0),print(RTCTIME,32),0)'";
        var meio = new Point(_area.X + _area.Width / 2, _area.Y + _area.Height / 2);
        var m = Screen.FromPoint(meio).Bounds;
        if (m.Contains(_area))
            return $"-filter_complex \"gfxcapture=hmonitor={Nativo.Monitor(_area)}:crop_left={_area.X - m.X}:crop_top={_area.Y - m.Y}:crop_right={m.Right - _area.Right}:crop_bottom={m.Bottom - _area.Bottom}:max_framerate={_config.Fps},hwdownload,format=bgra,{final}\"";
        return $"-f gdigrab -framerate {_config.Fps} -offset_x {_area.X} -offset_y {_area.Y} -video_size {_area.Width}x{_area.Height} -draw_mouse 1 -i desktop -vf \"{final}\"";
    }

    public void Iniciar()
    {
        Pausado = false;
        _parando = false;
        _inicioVideo = null;
        _numero++;
        _videoAtual = Path.Combine(_temp, $"v{_numero}.mkv");
        LigarSom(_config.SomDoPc, false, "O som do PC");
        LigarSom(_config.Microfone, true, "O microfone");
        AbrirFfmpeg();
    }

    void LigarSom(bool ligado, bool microfone, string nome)
    {
        if (!ligado) return;
        try
        {
            _fontes.Add(new FonteDeAudio(Path.Combine(_temp, $"{(microfone ? "m" : "s")}{_numero}.wav"), microfone));
        }
        catch (Exception ex)
        {
            _registro.AppendLine(ex.ToString());
            Avisar?.Invoke($"{nome} não abriu. A gravação segue sem ele.");
        }
    }

    void AbrirFfmpeg()
    {
        string codec = _semPlaca
            ? "-c:v libx264 -preset veryfast -crf 20"
            : "-c:v h264_nvenc -preset p4 -tune hq -rc vbr -cq 21 -b:v 0";
        var info = new ProcessStartInfo(AcharFfmpeg()!,
            $"-hide_banner -nostats -y {Entrada()} -r {_config.Fps} -fps_mode cfr {codec} -g {_config.Fps * 2} -color_primaries bt709 -color_trc bt709 -colorspace bt709 \"{_videoAtual}\"")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true
        };
        var p = new Process { StartInfo = info, EnableRaisingEvents = true };
        p.ErrorDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            lock (_registro) _registro.AppendLine(e.Data);
            var c = CarimboInicio().Match(e.Data);
            if (!c.Success || _inicioVideo != null) return;
            _inicioVideo = DateTime.UnixEpoch.AddMicroseconds(double.Parse(c.Groups[1].Value, CultureInfo.InvariantCulture));
            Comecou?.Invoke();
        };
        p.Exited += (_, _) => Morreu(p);
        _ffmpeg = p;
        p.Start();
        p.BeginErrorReadLine();
    }

    void Morreu(Process p)
    {
        if (_parando || p != _ffmpeg) return;
        p.WaitForExit();
        bool nadaGravado = !File.Exists(_videoAtual) || new FileInfo(_videoAtual).Length == 0;
        if (nadaGravado && FfmpegAntigo())
        {
            Falhou?.Invoke("O ffmpeg deste PC é antigo. Atualize com: winget upgrade Gyan.FFmpeg");
            return;
        }
        if (nadaGravado && !_semPlaca)
        {
            _semPlaca = true;
            _inicioVideo = null;
            AbrirFfmpeg();
            return;
        }
        Falhou?.Invoke("A gravação parou sozinha.");
    }

    bool FfmpegAntigo()
    {
        lock (_registro) return _registro.ToString().Contains("No such filter: 'gfxcapture'");
    }

    void FecharTrecho()
    {
        _parando = true;
        if (_ffmpeg is { } p)
        {
            try
            {
                if (!p.HasExited)
                {
                    p.StandardInput.Write('q');
                    p.StandardInput.Flush();
                    Pulso.Ate(_area, () => p.HasExited, 8000);
                    if (!p.HasExited) p.Kill();
                }
                p.WaitForExit();
            }
            catch (IOException) { p.WaitForExit(3000); }
            p.Dispose();
            _ffmpeg = null;
        }
        foreach (var f in _fontes) f.Dispose();
        if (_inicioVideo is { } inicio && File.Exists(_videoAtual))
            _trechos.Add(new Trecho(_videoAtual, inicio, _fontes.Select(f => (f.Caminho, f.Inicio)).ToList()));
        _fontes.Clear();
    }

    public void Pausar()
    {
        if (Pausado) return;
        FecharTrecho();
        Pausado = true;
    }

    public void Descartar()
    {
        if (!Pausado) FecharTrecho();
        ApagarTemporarios();
    }

    public string Finalizar()
    {
        if (!Pausado) FecharTrecho();
        if (_trechos.Count == 0) throw new InvalidOperationException("Nenhum vídeo foi gravado.");
        bool comSom = _trechos.Any(t => t.Sons.Count > 0);
        var prontos = _trechos.Select((t, i) => Juntar(t, i, comSom)).ToList();
        Directory.CreateDirectory(_config.PastaVideos);
        string destino = Path.Combine(_config.PastaVideos, $"FrostShot {DateTime.Now:yyyy-MM-dd HH-mm-ss}.mp4");
        string lista = Path.Combine(_temp, "lista.txt");
        File.WriteAllLines(lista, prontos.Select(p => $"file '{p.Replace("'", @"'\''")}'"));
        Rodar($"-f concat -safe 0 -i \"{lista}\" -c copy -movflags +faststart \"{destino}\"");
        ApagarTemporarios();
        return destino;
    }

    string Juntar(Trecho t, int i, bool comSom)
    {
        string saida = Path.Combine(_temp, $"p{i}.mkv");
        if (!comSom) return t.Video;
        var entradas = new StringBuilder($"-i \"{t.Video}\" ");
        var filtros = new StringBuilder();
        var nomes = new StringBuilder();
        int n = 0;
        foreach (var (arquivo, inicio) in t.Sons)
        {
            entradas.Append($"-i \"{arquivo}\" ");
            double corte = (t.InicioVideo - inicio).TotalSeconds;
            string ajuste = corte >= 0 ? $"atrim=start={N(corte)},asetpts=PTS-STARTPTS" : $"adelay={N(-corte * 1000)}:all=1";
            filtros.Append($"[{++n}:a]aresample=48000,aformat=channel_layouts=stereo,{ajuste}[a{n}];");
            nomes.Append($"[a{n}]");
        }
        if (n == 0) filtros.Append("anullsrc=r=48000:cl=stereo[f]");
        else filtros.Append($"{nomes}amix=inputs={n}:normalize=0,alimiter=limit=0.97:level=0,apad[f]");
        Rodar($"{entradas}-filter_complex \"{filtros}\" -map 0:v -map \"[f]\" -c:v copy -c:a aac -b:a 192k -t {N(Duracao(t.Video))} \"{saida}\"");
        return saida;
    }

    double Duracao(string video)
    {
        var texto = Rodar($"-i \"{video}\" -map 0:v -c copy -f null -");
        var m = Regex.Match(texto, @"Duration: (\d+):(\d+):(\d+\.\d+)");
        if (!m.Success) throw new InvalidOperationException("Não consegui ler o vídeo gravado.");
        double V(int k) => double.Parse(m.Groups[k].Value, CultureInfo.InvariantCulture);
        return V(1) * 3600 + V(2) * 60 + V(3);
    }

    string Rodar(string argumentos)
    {
        var info = new ProcessStartInfo(AcharFfmpeg()!, $"-hide_banner -nostats -nostdin -y {argumentos}")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
        };
        using var p = Process.Start(info)!;
        string texto = p.StandardError.ReadToEnd();
        p.WaitForExit();
        lock (_registro) _registro.AppendLine(texto);
        if (p.ExitCode != 0)
        {
            SalvarRegistro();
            throw new InvalidOperationException($"Não consegui montar o vídeo. Os pedaços ficaram em {_temp}");
        }
        return texto;
    }

    public void SalvarRegistro()
    {
        lock (_registro) File.WriteAllText(Path.Combine(_temp, "registro.txt"), _registro.ToString());
    }

    void ApagarTemporarios()
    {
        try { Directory.Delete(_temp, true); }
        catch (IOException) { }
    }
}
