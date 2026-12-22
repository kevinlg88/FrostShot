using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace FrostShot;

class FonteDeAudio : IDisposable
{
    readonly WasapiCapture _captura;
    readonly WaveFileWriter _arquivo;
    readonly object _trava = new();
    readonly bool _float;
    readonly ManualResetEventSlim _parou = new();
    long _escritos;
    bool _fechado;

    public string Caminho { get; }
    public DateTime Inicio { get; }

    public FonteDeAudio(string caminho, bool microfone)
    {
        Caminho = caminho;
        if (microfone)
        {
            using var lista = new MMDeviceEnumerator();
            _captura = new WasapiCapture(lista.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications));
        }
        else _captura = new WasapiLoopbackCapture();
        var f = _captura.WaveFormat;
        _float = f.BitsPerSample == 32;
        if (!_float && f.BitsPerSample != 16) throw new NotSupportedException($"Formato de som {f}");
        _arquivo = new WaveFileWriter(caminho, new WaveFormat(f.SampleRate, 16, f.Channels));
        _captura.DataAvailable += Chegou;
        _captura.RecordingStopped += (_, _) => _parou.Set();
        Inicio = DateTime.UtcNow;
        _captura.StartRecording();
    }

    void Chegou(object? _, WaveInEventArgs e)
    {
        lock (_trava)
        {
            if (_fechado || e.BytesRecorded == 0) return;
            int canais = _arquivo.WaveFormat.Channels, taxa = _arquivo.WaveFormat.SampleRate;
            int amostras = e.BytesRecorded / (_float ? 4 : 2);
            long quadros = amostras / canais;
            long esperado = (long)((DateTime.UtcNow - Inicio).TotalSeconds * taxa) - quadros;
            if (esperado - _escritos > taxa * 0.12) Silencio(esperado - _escritos);
            if (_float)
            {
                var saida = new byte[amostras * 2];
                for (int i = 0; i < amostras; i++)
                    BitConverter.TryWriteBytes(saida.AsSpan(i * 2), (short)(Math.Clamp(BitConverter.ToSingle(e.Buffer, i * 4), -1f, 1f) * 32767));
                _arquivo.Write(saida, 0, saida.Length);
            }
            else _arquivo.Write(e.Buffer, 0, e.BytesRecorded);
            _escritos += quadros;
        }
    }

    void Silencio(long quadros)
    {
        var vazio = new byte[_arquivo.WaveFormat.AverageBytesPerSecond];
        long bytes = quadros * _arquivo.WaveFormat.BlockAlign;
        while (bytes > 0)
        {
            int n = (int)Math.Min(bytes, vazio.Length);
            _arquivo.Write(vazio, 0, n);
            bytes -= n;
        }
        _escritos += quadros;
    }

    public void Dispose()
    {
        try
        {
            _captura.StopRecording();
            _parou.Wait(1500);
        }
        catch (System.Runtime.InteropServices.COMException) { }
        lock (_trava)
        {
            if (_fechado) return;
            _fechado = true;
            _arquivo.Dispose();
        }
        _captura.Dispose();
    }
}
