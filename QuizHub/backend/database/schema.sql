-- QuizHub – SQLite-Schema für Quizzes, Fragen und Antworten.
-- Wird beim Start automatisch angewendet, wenn "QuizStorage:Provider" = "Sqlite" ist.
-- Alle Anweisungen sind idempotent (IF NOT EXISTS) und dürfen mehrfach laufen.

PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS quizzes (
    id          TEXT    NOT NULL PRIMARY KEY,          -- entspricht dem JSON-Dateinamen, z. B. "fahrsicherheit"
    name        TEXT    NOT NULL,
    description TEXT,
    created_at  TEXT    NOT NULL DEFAULT (datetime('now')),
    updated_at  TEXT    NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS questions (
    id                 INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    quiz_id            TEXT    NOT NULL REFERENCES quizzes(id) ON DELETE CASCADE,
    position           INTEGER NOT NULL,               -- Reihenfolge innerhalb des Quiz (0-basiert)
    question_text      TEXT    NOT NULL,
    media_url          TEXT,
    time_limit_seconds INTEGER,                        -- optional, NULL = Standard der Lobby
    UNIQUE (quiz_id, position)
);

CREATE TABLE IF NOT EXISTS answer_options (
    id          INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    question_id INTEGER NOT NULL REFERENCES questions(id) ON DELETE CASCADE,
    position    INTEGER NOT NULL,                      -- Reihenfolge der Antwort (0-basiert)
    answer_text TEXT    NOT NULL,
    is_correct  INTEGER NOT NULL DEFAULT 0 CHECK (is_correct IN (0, 1)),
    UNIQUE (question_id, position)
);

CREATE INDEX IF NOT EXISTS ix_questions_quiz_id         ON questions(quiz_id);
CREATE INDEX IF NOT EXISTS ix_answer_options_question_id ON answer_options(question_id);
