namespace QuizHub.Api;

/// <summary>
/// Liest Quizzes primär aus der Datenbank. Ist die Datenbank nicht erreichbar (Fehler beim Öffnen/Lesen)
/// oder enthält sie keine Quizzes, werden die JSON-Dateien aus dem Ordner quizzes/ verwendet.
/// Die Datenbank wird bei jedem Aufruf erneut versucht, sodass sie nach einer Störung automatisch wieder genutzt wird.
/// </summary>
public sealed class FallbackQuizRepository(
    SqliteQuizRepository database,
    QuizRepository json,
    ILogger<FallbackQuizRepository> logger) : IQuizRepository
{
    private int _usingFallback = -1; // -1 = unbekannt, 0 = Datenbank, 1 = JSON

    public string QuizzesDirectory => _usingFallback == 1 ? json.QuizzesDirectory : database.QuizzesDirectory;

    public IReadOnlyList<QuizSummaryDto> GetAvailableQuizzes()
        => Execute(database.GetAvailableQuizzes, json.GetAvailableQuizzes, result => result.Count > 0);

    public Quiz? GetQuiz(string? id)
        => Execute(() => database.GetQuiz(id), () => json.GetQuiz(id), result => result is not null);

    private T Execute<T>(Func<T> fromDatabase, Func<T> fromJson, Func<T, bool> hasData)
    {
        try
        {
            var result = fromDatabase();
            if (hasData(result))
            {
                ReportState(fallback: false, reason: null);
                return result;
            }
            ReportState(fallback: true, reason: "Die Datenbank enthält keine Quizzes.");
        }
        catch (Exception ex)
        {
            ReportState(fallback: true, reason: ex.Message);
        }

        return fromJson();
    }

    // Loggt nur bei Zustandswechseln, damit das Log bei einer längeren Störung nicht überläuft.
    private void ReportState(bool fallback, string? reason)
    {
        var newState = fallback ? 1 : 0;
        if (Interlocked.Exchange(ref _usingFallback, newState) == newState)
            return;

        if (fallback)
            logger.LogWarning("Quiz-Datenbank nicht verfügbar – verwende JSON-Dateien aus {Directory}. Grund: {Reason}",
                json.QuizzesDirectory, reason);
        else
            logger.LogInformation("Quizzes werden aus der Datenbank geladen: {Path}", database.QuizzesDirectory);
    }
}
