using System.Reflection;
using Microsoft.Data.Sqlite;

namespace QuizHub.Api;

/// <summary>
/// Kapselt Verbindung, Schema und JSON-Import der SQLite-Quizdatenbank.
/// Wird nur verwendet, wenn "QuizStorage:Provider" = "Sqlite" konfiguriert ist.
/// </summary>
public sealed class QuizDatabase
{
    private readonly ILogger<QuizDatabase> _logger;

    public string DatabasePath { get; }
    public string ConnectionString { get; }

    public QuizDatabase(IWebHostEnvironment environment, IConfiguration configuration, ILogger<QuizDatabase> logger)
    {
        _logger = logger;
        var configured = configuration["QuizStorage:SqlitePath"];
        DatabasePath = Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(environment.ContentRootPath, "data", "quizhub.db")
            : Path.IsPathRooted(configured) ? configured : Path.Combine(environment.ContentRootPath, configured));

        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            ForeignKeys = true
        }.ToString();
    }

    public SqliteConnection OpenConnection()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        return connection;
    }

    /// <summary>Legt Tabellen an, falls sie noch nicht existieren.</summary>
    public void EnsureSchema()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = ReadSchemaScript();
        command.ExecuteNonQuery();
        _logger.LogInformation("Quiz database ready: {Path}", DatabasePath);
    }

    /// <summary>
    /// Importiert alle JSON-Quizzes aus <paramref name="quizzesDirectory"/>, deren Id noch nicht in der
    /// Datenbank existiert. Bestehende Datenbankeinträge werden nie überschrieben.
    /// </summary>
    public int ImportMissingFromJson(string quizzesDirectory)
    {
        if (!Directory.Exists(quizzesDirectory))
            return 0;

        var imported = 0;
        using var connection = OpenConnection();

        foreach (var file in Directory.GetFiles(quizzesDirectory, "*.json", SearchOption.TopDirectoryOnly))
        {
            Quiz? quiz;
            try
            {
                quiz = QuizRepository.ParseQuizFile(file);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipping quiz file during import: {File}", file);
                continue;
            }

            if (quiz is null || quiz.Questions.Count == 0 || QuizExists(connection, quiz.Id))
                continue;

            InsertQuiz(connection, quiz);
            imported++;
            _logger.LogInformation("Imported quiz '{Id}' ({Count} questions) into database", quiz.Id, quiz.Questions.Count);
        }

        return imported;
    }

    private static bool QuizExists(SqliteConnection connection, string id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM quizzes WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteScalar() is not null;
    }

    public static void InsertQuiz(SqliteConnection connection, Quiz quiz)
    {
        using var transaction = connection.BeginTransaction();

        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = "INSERT INTO quizzes (id, name, description) VALUES ($id, $name, $description)";
            command.Parameters.AddWithValue("$id", quiz.Id);
            command.Parameters.AddWithValue("$name", quiz.Name);
            command.Parameters.AddWithValue("$description", (object?)quiz.Description ?? DBNull.Value);
            command.ExecuteNonQuery();
        }

        for (var q = 0; q < quiz.Questions.Count; q++)
        {
            var question = quiz.Questions[q];
            long questionId;
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = """
                    INSERT INTO questions (quiz_id, position, question_text, media_url)
                    VALUES ($quizId, $position, $text, $mediaUrl);
                    SELECT last_insert_rowid();
                    """;
                command.Parameters.AddWithValue("$quizId", quiz.Id);
                command.Parameters.AddWithValue("$position", q);
                command.Parameters.AddWithValue("$text", question.Question);
                command.Parameters.AddWithValue("$mediaUrl", (object?)question.MediaUrl ?? DBNull.Value);
                questionId = (long)command.ExecuteScalar()!;
            }

            for (var o = 0; o < question.Options.Count; o++)
            {
                var option = question.Options[o];
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = """
                    INSERT INTO answer_options (question_id, position, answer_text, is_correct)
                    VALUES ($questionId, $position, $text, $isCorrect)
                    """;
                command.Parameters.AddWithValue("$questionId", questionId);
                command.Parameters.AddWithValue("$position", o);
                command.Parameters.AddWithValue("$text", option.Text);
                command.Parameters.AddWithValue("$isCorrect", option.IsCorrect ? 1 : 0);
                command.ExecuteNonQuery();
            }
        }

        transaction.Commit();
    }

    private static string ReadSchemaScript()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .First(name => name.EndsWith("schema.sql", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
