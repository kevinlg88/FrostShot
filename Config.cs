using System.Text.Json;

namespace FrostShot;

class Config
{
    public string Cor { get; set; } = "#ff0000";
    public int Espessura { get; set; } = 5;
    public int Escurecer { get; set; } = 188;
    public string PastaPrints { get; set; } = "";
    public string PastaVideos { get; set; } = "";
    public bool SomDoPc { get; set; } = true;
    public bool Microfone { get; set; }
    public int Fps { get; set; } = 60;
    public bool AtualizarSozinho { get; set; } = true;
    public string UltimaVersao { get; set; } = "";
    public string VersaoTentada { get; set; } = "";

    static string Pasta => Environment.GetEnvironmentVariable("FROSTSHOT_PASTA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FrostShot");

    static string Arquivo => Path.Combine(Pasta, "config.json");

    public static Config Carregar()
    {
        Config c = new();
        try
        {
            if (File.Exists(Arquivo)) c = JsonSerializer.Deserialize<Config>(File.ReadAllText(Arquivo)) ?? c;
        }
        catch (JsonException) { }
        if (!Directory.Exists(c.PastaPrints))
            c.PastaPrints = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (!Directory.Exists(c.PastaVideos))
            c.PastaVideos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        return c;
    }

    public void Salvar()
    {
        Directory.CreateDirectory(Pasta);
        File.WriteAllText(Arquivo, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
