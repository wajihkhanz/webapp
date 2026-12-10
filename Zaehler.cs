namespace WebApp;

// Der Ordner, in dem die App ihre Daten ablegt (Zähler und Protokoll).
// Gibt es /daten (zum Beispiel ein Docker-Volume mit -v daten:/daten), überleben die Daten einen neuen Container.
// Die Umgebungsvariable Datenordner ist nur zum Testen auf dem eigenen Rechner gedacht.
public static class Datenordner
{
    public static readonly string Pfad = Environment.GetEnvironmentVariable("Datenordner") ?? "/daten";

    public static bool Vorhanden => Directory.Exists(Pfad);

    // Macht aus einem App-Namen einen sicheren Dateinamen (nur Buchstaben, Ziffern, - und _)
    public static string Dateiname(string name) =>
        new(name.Trim().Select(z => char.IsLetterOrDigit(z) || z is '-' or '_' ? z : '_').ToArray());
}

// Zählt die Aufrufe der Startseite.
// Mit Ordner /daten steht der Zähler in /daten/aufrufe.txt. Alle Apps, die denselben Ordner
// eingehängt haben, zählen gemeinsam: Bei jedem Aufruf wird die Zahl aus der Datei gelesen,
// um eins erhöht und zurückgeschrieben. Rufen zwei Apps genau gleichzeitig auf, kann ein Aufruf
// verloren gehen. Für die Demo ist das egal.
// Ohne den Ordner zählt die App nur im Arbeitsspeicher und fängt nach jedem Start bei 1 an.
public static class Zaehler
{
    private static readonly object Sperre = new();
    private static int imSpeicher;

    private static string Datei => Path.Combine(Datenordner.Pfad, "aufrufe.txt");

    // Gibt die neue Zahl zurück und ob sie in der Datei gespeichert wurde
    public static (int Anzahl, bool Gespeichert) Weiterzaehlen()
    {
        lock (Sperre)
        {
            if (Datenordner.Vorhanden)
            {
                try
                {
                    var bisher = File.Exists(Datei) && int.TryParse(File.ReadAllText(Datei).Trim(), out var n) ? n : 0;
                    File.WriteAllText(Datei, (bisher + 1).ToString());
                    return (bisher + 1, true);
                }
                catch (Exception)
                {
                    // Ordner da, aber nicht beschreibbar: dann wie bisher im Arbeitsspeicher zählen
                }
            }
            return (++imSpeicher, false);
        }
    }
}

// Schreibt jeden Aufruf als eine Zeile in ein eigenes Protokoll pro App:
//   mit AppName=demoapp1  →  /daten/protokoll-demoapp1.txt
//   ohne AppName          →  /daten/protokoll-<Rechnername>.txt (im Container die Container-ID)
// Anders als docker logs bleibt die Datei, wenn der Container gelöscht wird.
public static class Zugriffsprotokoll
{
    public static string Datei(string app) =>
        Path.Combine(Datenordner.Pfad, $"protokoll-{Datenordner.Dateiname(app)}.txt");

    public static void Schreiben(string app, int nummer, string adresse)
    {
        if (!Datenordner.Vorhanden) return;

        var jetzt = DateTime.Now;
        // Container laufen meistens auf Weltzeit, das soll man in der Datei sehen
        var zeit = jetzt.ToString("dd.MM.yyyy HH:mm:ss")
                   + (TimeZoneInfo.Local.GetUtcOffset(jetzt) == TimeSpan.Zero ? " UTC" : "");
        try
        {
            File.AppendAllText(Datei(app), $"{zeit}  {app}  Aufruf Nr. {nummer} von {adresse}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // Nicht schreibbar: dann eben ohne Protokolldatei
        }
    }

    public static string[] LetzteZeilen(string app, int anzahl)
    {
        try
        {
            var datei = Datei(app);
            return File.Exists(datei) ? File.ReadLines(datei).TakeLast(anzahl).Reverse().ToArray() : [];
        }
        catch (Exception)
        {
            return [];
        }
    }
}
