using QuizHub.Api;

var builder = WebApplication.CreateBuilder(args);

const string corsPolicy = "quiz-frontend";
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://localhost:4173"];

builder.Services.AddCors(options => options.AddPolicy(corsPolicy, policy =>
{
    policy.WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials();
}));

// Quiz-Quelle: "Sqlite" (Standard, Datenbank mit automatischem Rückfall auf JSON) oder "Json" (nur Dateien im Ordner quizzes/).
var useDatabase = !string.Equals(builder.Configuration["QuizStorage:Provider"], "Json", StringComparison.OrdinalIgnoreCase);
if (useDatabase)
{
    builder.Services.AddSingleton<QuizDatabase>();
    builder.Services.AddSingleton<QuizRepository>();
    builder.Services.AddSingleton<SqliteQuizRepository>();
    builder.Services.AddSingleton<IQuizRepository, FallbackQuizRepository>();
}
else
{
    builder.Services.AddSingleton<IQuizRepository, QuizRepository>();
}
builder.Services.AddSignalR(options => options.EnableDetailedErrors = builder.Environment.IsDevelopment());

var app = builder.Build();

if (useDatabase)
{
    // Schema anlegen und fehlende Quizzes einmalig aus den JSON-Dateien übernehmen.
    // Schlägt das fehl, startet die App trotzdem – das FallbackQuizRepository nutzt dann die JSON-Dateien.
    try
    {
        var database = app.Services.GetRequiredService<QuizDatabase>();
        database.EnsureSchema();
        if (builder.Configuration.GetValue("QuizStorage:ImportJsonOnStartup", true))
            database.ImportMissingFromJson(app.Services.GetRequiredService<QuizRepository>().QuizzesDirectory);
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Quiz-Datenbank konnte nicht initialisiert werden – JSON-Dateien werden als Rückfall verwendet.");
    }
}
app.UseCors(corsPolicy);
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/api/quizzes", (IQuizRepository repo) => Results.Ok(repo.GetAvailableQuizzes()));
app.MapGet("/api/quizzes/{id}", (string id, IQuizRepository repo) =>
{
    var quiz = repo.GetQuiz(id);
    return quiz is not null ? Results.Ok(quiz) : Results.NotFound();
});
app.MapHub<global::QuizHub.Api.QuizHub>("/quizHub");
app.Run();
