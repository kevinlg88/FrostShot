using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace FrostShot;

record VersaoNova(Version Versao, string Url, string Sha256);

static class Atualizador
{
    const string Endereco = "https://api.github.com/repos/kevinlg88/FrostShot/releases/latest";
    const string Prefixo = "https://github.com/kevinlg88/FrostShot/releases/download/";

    public static Version Atual { get; } = Curta(Assembly.GetExecutingAssembly().GetName().Version!);
    static readonly HttpClient Rede = CriarRede();

    public static bool Instalado => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    static Version Curta(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    static HttpClient CriarRede()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("FrostShot", Atual.ToString()));
        return c;
    }

    public static async Task<VersaoNova?> Procurar()
    {
        using var json = JsonDocument.Parse(await Rede.GetStringAsync(Endereco));
        return Ler(json.RootElement, Atual);
    }

    public static VersaoNova? Ler(JsonElement release, Version atual)
    {
        if (!Version.TryParse(release.GetProperty("tag_name").GetString()?.TrimStart('v'), out var v)) return null;
        v = Curta(v);
        if (v <= atual) return null;
        foreach (var a in release.GetProperty("assets").EnumerateArray())
        {
            string url = a.GetProperty("browser_download_url").GetString() ?? "";
            string digest = a.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
            if (a.GetProperty("name").GetString() == $"FrostShot-Setup-{v}.exe" && url.StartsWith(Prefixo) && digest.StartsWith("sha256:"))
                return new VersaoNova(v, url, digest[7..]);
        }
        return null;
    }

    public static async Task<string> Baixar(VersaoNova nova)
    {
        string pasta = Path.Combine(Path.GetTempPath(), "FrostShot", "atualizacao");
        if (Directory.Exists(pasta)) Directory.Delete(pasta, true);
        Directory.CreateDirectory(pasta);
        string arquivo = Path.Combine(pasta, $"FrostShot-Setup-{nova.Versao}.exe");
        await using (var origem = await Rede.GetStreamAsync(nova.Url))
        await using (var destino = File.Create(arquivo))
            await origem.CopyToAsync(destino);
        if (Confere(arquivo, nova.Sha256)) return arquivo;
        File.Delete(arquivo);
        throw new InvalidDataException("O arquivo baixado não confere com o publicado.");
    }

    public static bool Confere(string arquivo, string sha256)
    {
        using var f = File.OpenRead(arquivo);
        return Convert.ToHexString(SHA256.HashData(f)).Equals(sha256, StringComparison.OrdinalIgnoreCase);
    }

    public static void Instalar(string arquivo, bool iniciarComWindows) =>
        Process.Start(new ProcessStartInfo(arquivo, $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /MERGETASKS=\"{(iniciarComWindows ? "" : "!")}inicio\"") { UseShellExecute = false });
}
