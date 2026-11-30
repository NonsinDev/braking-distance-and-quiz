namespace QuizHub.Api;

/// <summary>
/// Liest Quizzes aus der SQLite-Datenbank. Verhält sich nach außen identisch zu <see cref="QuizRepository"/>
/// (gleiche Filterregeln, gleiche Fallbacks in <see cref="GetQuiz"/>).
/// </summary>
public sealed class SqliteQuizRepository(QuizDatabase database) : IQuizRepository
{
    public string QuizzesDirectory => database.DatabasePath;

    public IReadOnlyList<QuizSummaryDto> GetAvailableQuizzes()
    {
        return LoadAllQuizzes()
            .Select(q => new QuizSummaryDto(q.Id, q.Name, q.Description, q.Questions.Count))
            .ToList();
    }

    public Quiz? GetQuiz(string? id)
    {
        var quizzes = LoadAllQuizzes();
        if (quizzes.Count == 0)
            return null;

        if (string.IsNullOrWhiteSpace(id))
            return quizzes[0];

        return quizzes.FirstOrDefault(q => q.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
            ?? quizzes.FirstOrDefault(q => q.Name.Equals(id, StringComparison.OrdinalIgnoreCase))
            ?? quizzes[0];
    }

    private List<Quiz> LoadAllQuizzes()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT z.id, z.name, z.description,
                   q.id, q.question_text, q.media_url,
                   o.answer_text, o.is_correct
            FROM quizzes z
            JOIN questions q       ON q.quiz_id = z.id
            JOIN answer_options o  ON o.question_id = q.id
            ORDER BY z.id, q.position, o.position
            """;

        var quizzes = new List<Quiz>();
        Quiz? currentQuiz = null;
        long? currentQuestionId = null;
        List<QuizOption>? currentOptions = null;

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var quizId = reader.GetString(0);
            if (currentQuiz is null || currentQuiz.Id != quizId)
            {
                currentQuiz = new Quiz(quizId, reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), []);
                quizzes.Add(currentQuiz);
                currentQuestionId = null;
            }

            var questionId = reader.GetInt64(3);
            if (currentQuestionId != questionId)
            {
                currentOptions = [];
                currentQuiz.Questions.Add(new QuizQuestion(
                    reader.GetString(4), currentOptions, reader.IsDBNull(5) ? null : reader.GetString(5)));
                currentQuestionId = questionId;
            }

            currentOptions!.Add(new QuizOption(reader.GetString(6), reader.GetInt64(7) != 0));
        }

        // Gleiche Regeln wie beim JSON-Import: Fragen brauchen mind. 2 Antworten, Quizzes mind. 1 Frage.
        foreach (var quiz in quizzes)
            quiz.Questions.RemoveAll(q => q.Options.Count < 2);
        quizzes.RemoveAll(q => q.Questions.Count == 0);

        return quizzes;
    }
}
