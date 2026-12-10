using System.Text.Json;

namespace WebApp;

public enum Betriebsart { EigenerRechner, AzureVm, AppService, Container }

public record Umgebung(Betriebsart Art, string Titel, string Beschreibung, string? Rechenzentrum, string? Groesse)
{
    // Wie viele Schichten (von oben gezählt) man selbst betreut – wie im Bild "Wer kümmert sich um was?"
    public int EigeneSchichten => Art switch
    {
        Betriebsart.AppService => 2,
        Betriebsart.AzureVm => 5,
        _ => 9
    };

    // Im Container stecken Anwendung, Laufzeitumgebung und Zusatzsoftware im Image (Schicht 2 bis 4)
    public bool ImImage(int schicht) => Art == Betriebsart.Container && schicht is >= 1 and <= 3;

    // Hinweis, wenn die Uhr auf Weltzeit (UTC) steht
    public string UtcHinweis => Art switch
    {
        Betriebsart.Container => "Container laufen meistens auf Weltzeit (UTC), egal wie der Server eingestellt ist.",
        Betriebsart.EigenerRechner => "Dieser Rechner läuft auf Weltzeit (UTC).",
        _ => "Server in der Cloud laufen meistens auf Weltzeit (UTC)."
    };
}

// Findet heraus, wo die App gerade läuft: eigener Rechner, Azure-VM (IaaS), App Service (PaaS) oder Container.
public sealed class ServerInfo
{
    private static readonly HttpClient Metadaten = new() { Timeout = TimeSpan.FromSeconds(1) };
    private readonly Lazy<Task<Umgebung>> umgebung = new(ErmittleAsync);

    public Task<Umgebung> UmgebungAsync() => umgebung.Value;

    private static async Task<Umgebung> ErmittleAsync()
    {
        // Diese Variablen setzt nur der App Service
        if (Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME") is not null)
        {
            return new Umgebung(Betriebsart.AppService,
                "PaaS – Azure App Service",
                "Ich habe nur meinen Code hochgeladen. Um den Rest kümmert sich Microsoft.",
                Regionsname(Environment.GetEnvironmentVariable("REGION_NAME")),
                Environment.GetEnvironmentVariable("WEBSITE_SKU"));
        }

        // Docker legt in jedem Container die Datei /.dockerenv an, Podman /run/.containerenv.
        // Die Images von Microsoft setzen zusätzlich DOTNET_RUNNING_IN_CONTAINER.
        // Erst nach dem App Service prüfen: Der läuft unter Linux selbst in einem Container.
        if (File.Exists("/.dockerenv") || File.Exists("/run/.containerenv")
            || Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true")
        {
            return new Umgebung(Betriebsart.Container,
                "Container – eine Kiste auf meinem Server",
                "Die App und alles, was sie braucht, steckt in einem Image. Der Server darunter gehört mir.",
                null, null);
        }

        // Jede Azure-VM kann unter dieser Adresse Infos über sich selbst abfragen
        try
        {
            using var anfrage = new HttpRequestMessage(HttpMethod.Get,
                "http://169.254.169.254/metadata/instance/compute?api-version=2021-02-01");
            anfrage.Headers.Add("Metadata", "true");
            using var antwort = await Metadaten.SendAsync(anfrage);
            antwort.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await antwort.Content.ReadAsStringAsync());
            return new Umgebung(Betriebsart.AzureVm,
                "IaaS – virtuelle Maschine in Azure",
                "Ich habe einen Server gemietet und alles darauf selbst eingerichtet.",
                Regionsname(json.RootElement.GetProperty("location").GetString()),
                json.RootElement.GetProperty("vmSize").GetString());
        }
        catch
        {
            return new Umgebung(Betriebsart.EigenerRechner,
                "On-Premises – eigener Rechner",
                "Diese Seite läuft auf einem Rechner, um den ich mich komplett selbst kümmere.",
                null, null);
        }
    }

    private static string? Regionsname(string? region) =>
        region?.Replace(" ", "").ToLowerInvariant() switch
        {
            null => null,
            "westeurope" => "Westeuropa (Niederlande)",
            "northeurope" => "Nordeuropa (Irland)",
            "germanywestcentral" => "Deutschland (Frankfurt)",
            "germanynorth" => "Deutschland (Berlin)",
            "swedencentral" => "Schweden (Gävle)",
            "francecentral" => "Frankreich (Paris)",
            "switzerlandnorth" => "Schweiz (Zürich)",
            "eastus" => "USA Ost (Virginia)",
            _ => region
        };
}
