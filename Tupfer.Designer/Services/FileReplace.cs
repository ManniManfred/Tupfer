namespace Tupfer.Designer.Services;

/// <summary>
/// Ersetzt eine Datei durch eine fertig geschriebene. Unter Windows halten Virenscanner oder Suchindex eine gerade
/// geschriebene Datei manchmal kurz offen; das Ersetzen scheitert dann mit „Zugriff verweigert“. Deshalb wird es
/// dort knapp eine Sekunde lang wiederholt.
/// </summary>
public static class FileReplace
{
    const int Attempts = 9;

    /// <summary>Wartezeit nach dem Versuch: 20, 40 … 160 ms, zusammen 0,72 s.</summary>
    static int Delay(int attempt) => 20 * attempt;

    static bool Retry(Exception ex, int attempt) =>
        attempt < Attempts && OperatingSystem.IsWindows() && (ex is IOException or UnauthorizedAccessException);

    public static void Move(string temp, string target)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temp, target, overwrite: true);
                return;
            }
            catch (Exception ex) when (Retry(ex, attempt))
            {
                Thread.Sleep(Delay(attempt));
            }
        }
    }

    /// <summary>Wie <see cref="Move"/>, wartet aber, ohne die Oberfläche anzuhalten.</summary>
    public static async Task MoveAsync(string temp, string target)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temp, target, overwrite: true);
                return;
            }
            catch (Exception ex) when (Retry(ex, attempt))
            {
                await Task.Delay(Delay(attempt));
            }
        }
    }
}
