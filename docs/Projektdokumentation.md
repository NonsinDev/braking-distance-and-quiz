# Projektdokumentation Braking Distance & Quiz

Stand: 30.11.2026

## 1. Projektüberblick

Das Projekt **Braking Distance & Quiz** verbindet zwei eigenständige Anwendungen zum Thema Verkehrssicherheit: einen Desktop-Rechner für Anhaltewege und eine Live-Quiz-Plattform für Gruppen. Beide liegen in einem gemeinsamen Git-Repository und teilen sich die fachliche Grundlage – Fahrphysik und sicheres Verhalten im Straßenverkehr.

**Ziel** ist es, Lernenden anschaulich zu zeigen, wie stark Geschwindigkeit, Reaktionszeit und Fahrbahnzustand den Anhalteweg beeinflussen, und dieses Wissen anschließend spielerisch in einer Gruppe abzufragen.

| Teilanwendung | Zweck | Technologie | Zielgruppe |
| --- | --- | --- | --- |
| AnhaltewegRechner | Berechnung und Visualisierung von Reaktions-, Brems- und Anhalteweg sowie Aufprallgeschwindigkeit | C#, WPF, .NET 8, MVVM | Einzelne Lernende, Lehrkräfte im Unterricht |
| QuizHub | Live-Multiplayer-Quiz im Kahoot-Stil mit Raumcode und QR-Code | ASP.NET Core 8, SignalR, Vue 3, Vite, SQLite | Gruppen, Schulungen, Events |

Der AnhaltewegRechner ist eine Neuentwicklung einer älteren Windows-Anwendung. Deren Berechnungslogik war nicht dokumentiert und wurde durch systematisches Testen der Altanwendung rekonstruiert. QuizHub ist eine Neuentwicklung; seine Fragenkataloge sind thematisch breit (u. a. Fahrsicherheit, Allgemeinwissen, Geografie, Wissenschaft), sodass die Plattform über das Verkehrsthema hinaus einsetzbar ist.

## 2. Systemarchitektur

Das Repository enthält zwei voneinander unabhängige Anwendungen: den AnhaltewegRechner als lokale Windows-Anwendung und QuizHub als Client-Server-Webanwendung. Sie teilen keinen Code und keine Daten.

![Systemarchitektur: AnhaltewegRechner und QuizHub](Systemarchitektur.png)

Im QuizHub sprechen die Browser der Quizleitung und der Spieler über SignalR und REST mit dem Backend. Das Backend hält laufende Spiele im Arbeitsspeicher und liest die Quizinhalte über das `FallbackQuizRepository` – zuerst aus der SQLite-Datenbank, bei einer Störung aus den JSON-Dateien.

## 3. AnhaltewegRechner (WPF-Desktopanwendung)

Der AnhaltewegRechner berechnet bei jeder Eingabeänderung sofort Reaktionsweg, Bremsweg, Anhalteweg und Aufprallgeschwindigkeit – einmal für die eigene und einmal für die zulässige Geschwindigkeit. Er läuft unter Windows 10/11 mit .NET 8 und WPF.

### 3.1 Eingaben

| Eingabe | Steuerelement | Wertebereich | Schrittweite | Startwert |
| --- | --- | --- | --- | --- |
| Zulässige Höchstgeschwindigkeit | Schieberegler | 10–130 km/h | 10 km/h | 30 km/h |
| Eigene Geschwindigkeit | Schieberegler | 10–200 km/h | 10 km/h | 50 km/h |
| Reaktionszeit | Schieberegler | 0,5–2,5 s | 0,1 s | 1,0 s |
| Fahrbahnzustand | Umschalter | trocken / nass | – | trocken |

### 3.2 Berechnungsformeln

Die Geschwindigkeit wird zunächst von km/h in m/s umgerechnet (v = km/h ÷ 3,6). Als Bremsverzögerung a gelten 7,5 m/s² bei trockener und 5,0 m/s² bei nasser Fahrbahn – typische Richtwerte der Verkehrspädagogik für eine Vollbremsung.

$$
s_{Reaktion} = v \cdot t_{Reaktion} \qquad s_{Brems} = \frac{v^2}{2a} \qquad s_{Anhalte} = s_{Reaktion} + s_{Brems}
$$

Die **Aufprallgeschwindigkeit** ist die Geschwindigkeit, mit der das eigene Fahrzeug noch an der Stelle fährt, an der ein Fahrzeug mit zulässiger Höchstgeschwindigkeit bereits stehen würde. Liegt dieser Punkt noch innerhalb des eigenen Reaktionswegs, entspricht sie der Ausgangsgeschwindigkeit; sonst gilt:

$$
v_{Aufprall} = \sqrt{v_{eigen}^2 - 2a \cdot (s_{Anhalte,zul} - s_{Reaktion,eigen})} \cdot 3{,}6
$$

Ist der Ausdruck unter der Wurzel kleiner oder gleich null, wäre auch das eigene Fahrzeug rechtzeitig zum Stehen gekommen; die Aufprallgeschwindigkeit ist dann 0 km/h. Beispiel mit den Startwerten (50 statt 30 km/h, 1,0 s, trocken): Anhalteweg 26,7 m statt 13,0 m.

Der Code folgt dem MVVM-Muster: `StoppingDistanceCalculator` enthält die reine Rechenlogik, `MainViewModel` hält Eingaben und Ergebnisse und rechnet bei jeder Änderung neu, `MainWindow.xaml` zeigt Ergebniskarten, Warnhinweis bei Überschreitung, Balkenvergleich und Bremsanimation. Die Dialoge „Formeln“ und „Hilfe“ liegen unter `Views/`.

## 4. QuizHub-Backend

Das Backend ist eine ASP.NET-Core-8-Anwendung, die Quizzes per REST-API ausliefert und den gesamten Spielablauf über einen SignalR-Hub in Echtzeit steuert. Alle Lobbys liegen im Arbeitsspeicher; nur die Quizinhalte werden dauerhaft gespeichert (siehe Kapitel 6).

### 4.1 Endpunkte

| Pfad | Art | Ergebnis |
| --- | --- | --- |
| `/health` | GET | Statusmeldung `{ status: "ok" }` |
| `/api/quizzes` | GET | Liste aller Quizzes mit Id, Name, Beschreibung und Fragenanzahl |
| `/api/quizzes/{id}` | GET | Ein Quiz mit allen Fragen und Antworten |
| `/quizHub` | SignalR (WebSocket) | Echtzeitkommunikation zwischen Quizleitung und Spielern |

### 4.2 Hub-Methoden und Ereignisse

| Methode (Client → Server) | Aufrufer | Wirkung | Ereignis (Server → Client) |
| --- | --- | --- | --- |
| `GetAvailableQuizzes` | Quizleitung | Liefert die Quizliste | – |
| `CreateLobby(quizId, sekunden, maxSpieler)` | Quizleitung | Erzeugt Raum mit zufälligem 4-stelligem Code | – |
| `JoinLobby(code, name)` | Spieler | Tritt dem Raum bei | `PlayerJoined` (an Leitung), `LobbyJoined` (an Spieler) |
| `StartNextQuestion(code, index)` | Quizleitung | Startet eine Frage, setzt den Timer | `QuestionStarted` (an alle), `AnswersUpdated` |
| `SubmitAnswer(code, auswahl[])` | Spieler | Wertet Antwort aus | `AnswerAccepted` (an Spieler), `AnswersUpdated`, `ScoresUpdated` (an Leitung) |
| `RevealQuestion(code)` | Quizleitung | Löst die Frage auf | `QuestionEnded` mit richtigen Indizes |
| `EndQuiz(code)` | Quizleitung | Beendet das Quiz | `QuizEnded` mit Rangliste |

### 4.3 Punktevergabe

Schnelle richtige Antworten bringen mehr Punkte. Die Grundpunktzahl sinkt linear von 1000 auf 500 über die Fragezeit, beträgt aber mindestens 100:

$$
P_{Basis} = \max\left(100,\; 1000 - \frac{t_{Antwort}}{t_{Frage}} \cdot 500\right)
$$

- **Vollständig richtig** (genau die richtigen Optionen gewählt): volle Grundpunktzahl.
- **Teilweise richtig** (bei Mehrfachauswahl nur richtige, aber nicht alle Optionen): Grundpunktzahl × Anteil der gefundenen richtigen Optionen.
- **Falsch oder zu spät**: 0 Punkte. Eine einzige falsche Option macht die ganze Antwort falsch.

## 5. QuizHub-Frontend

Das Frontend ist eine Single-Page-Anwendung mit Vue 3 und Vite. Sie läuft im Browser auf Smartphone, Tablet oder Laptop, ohne Installation. Die Startseite bietet zwei Wege: **Quiz Hosten** für die Quizleitung und **Quiz Beitreten** für Spieler.

### 5.1 Spielablauf aus Sicht der Quizleitung

1. **Einstellungen:** Quiz aus der Liste wählen, Zeit pro Frage (Standard 20 s) und maximale Spielerzahl (Standard 20) festlegen, Raum erstellen.
2. **Warteraum:** Raumcode und QR-Code werden angezeigt; beitretende Spieler erscheinen live in der Teilnehmerliste.
3. **Frage:** Frage und Antworten (A–D) mit Countdown und Zähler „beantwortet / gesamt“. Haben alle geantwortet oder ist die Zeit abgelaufen, wird die richtige Antwort aufgedeckt.
4. **Übergang:** Nach einem kurzen Countdown startet automatisch die nächste Frage; die Leitung kann auch manuell weiterschalten.
5. **Ergebnis:** Nach der letzten Frage wird das Siegerpodest schrittweise aufgedeckt – Platz 3, dann 2, dann 1.

### 5.2 Spielablauf aus Sicht der Spieler

1. Raumcode und Namen eingeben (oder QR-Code scannen, der den Code mitliefert) und beitreten.
2. Bei jeder Frage die Antwort-Kacheln A–D antippen. Bei Mehrfachauswahl werden mehrere Kacheln markiert und dann abgeschickt; der Hinweis auf mehrere richtige Antworten wird deutlich angezeigt.
3. Direkte Rückmeldung nach der Antwort, z. B. „Richtig! +869 P“, sowie das Endergebnis mit Platzierung.

## 6. Datenhaltung: SQLite-Datenbank mit JSON-Rückfall

Quizfragen und Antworten werden standardmäßig aus einer SQLite-Datenbank geladen. Ist sie nicht erreichbar oder leer, verwendet das Backend automatisch die JSON-Dateien im Ordner `QuizHub/quizzes/`. Für Spieler und Quizleitung ist kein Unterschied sichtbar.

### 6.1 Datenbankschema

Das Schema steht in `backend/database/schema.sql`, wird als Ressource in die Anwendung eingebettet und beim Start angewendet. Alle Anweisungen nutzen `IF NOT EXISTS` und dürfen beliebig oft laufen.

| Tabelle | Wichtige Spalten | Beziehung |
| --- | --- | --- |
| `quizzes` | `id` (Text, Primärschlüssel = JSON-Dateiname), `name`, `description`, `created_at`, `updated_at` | – |
| `questions` | `id`, `quiz_id`, `position`, `question_text`, `media_url`, `time_limit_seconds` | gehört zu genau einem Quiz; eindeutig je (`quiz_id`, `position`) |
| `answer_options` | `id`, `question_id`, `position`, `answer_text`, `is_correct` (0/1) | gehört zu genau einer Frage; eindeutig je (`question_id`, `position`) |

### 6.2 Import aus JSON

Beim Start liest das Backend alle `*.json`-Dateien im Quizordner und übernimmt jedes Quiz, dessen Id noch nicht in der Datenbank steht. Bestehende Einträge werden nie überschrieben. Jedes Quiz wird in einer eigenen Transaktion geschrieben. Das JSON-Format bleibt unverändert und ist in `QuizHub/README.md` beschrieben.

Fragen mit weniger als zwei Antworten und Quizzes ohne Fragen werden in beiden Quellen gleich ausgefiltert. Aktuell enthalten sind 8 Quizzes mit zusammen 65 Fragen.

### 6.3 Rückfall-Logik

Das `FallbackQuizRepository` fragt bei jeder Anfrage zuerst die Datenbank. Wirft sie einen Fehler (Datei nicht anlegbar, beschädigt, gesperrt) oder liefert sie keine Quizzes, kommen die Daten aus den JSON-Dateien. Weil die Datenbank jedes Mal neu versucht wird, wird sie nach einer Störung automatisch wieder genutzt. Ins Log schreibt das Backend nur den Wechsel zwischen den Quellen, damit es bei längeren Störungen nicht vollschreibt. Scheitert schon die Einrichtung beim Start, startet die Anwendung trotzdem.

### 6.4 Konfiguration

Die Einstellungen stehen in `backend/appsettings.json` im Abschnitt `QuizStorage`:

| Schlüssel | Standard | Bedeutung |
| --- | --- | --- |
| `Provider` | `Sqlite` | `Sqlite` = Datenbank mit JSON-Rückfall; `Json` = nur JSON-Dateien |
| `SqlitePath` | `data/quizhub.db` | Pfad zur Datenbankdatei, relativ zum Backend-Ordner oder absolut |
| `ImportJsonOnStartup` | `true` | Fehlende JSON-Quizzes beim Start in die Datenbank übernehmen |

## 7. Installation, Start und Konfiguration

Für beide Anwendungen genügen das .NET 8 SDK und – für das QuizHub-Frontend – Node.js ab Version 20 mit npm. Alle Befehle werden im Repository-Ordner `braking-distance-and-quiz` ausgeführt.

### 7.1 AnhaltewegRechner starten

```powershell
dotnet run --project AnhaltewegRechner/AnhaltewegRechner.csproj
```

Alternativ `AnhaltewegRechner/AnhaltewegRechner.sln` in Visual Studio öffnen und mit F5 starten.

### 7.2 QuizHub starten

1. Backend starten (Port 5000):

```powershell
dotnet run --project QuizHub/backend/QuizHub.Api.csproj --urls http://localhost:5000
```

2. In einem zweiten Terminal das Frontend starten (Port 5173):

```powershell
cd QuizHub/frontend
npm install
npm run dev
```

3. Im Browser `http://localhost:5173` öffnen. Spieler im selben Netzwerk erreichen die Seite über die IP-Adresse des Rechners, da der Entwicklungsserver auf allen Netzwerkschnittstellen lauscht.

Beim ersten Backend-Start entsteht `QuizHub/backend/data/quizhub.db` und wird mit den JSON-Quizzes befüllt.

### 7.3 Neues Quiz hinzufügen

1. Eine neue Datei `QuizHub/quizzes/<id>.json` im Format aus Kapitel 6.2 anlegen. Der Dateiname wird zur Quiz-Id.
2. Backend neu starten. Das Quiz wird automatisch in die Datenbank übernommen und erscheint in der Auswahl.

## 8. Tests, Einschränkungen und Ausblick

Das Projekt hat noch keine automatisierten Tests; geprüft wurde manuell über die API und im Browser. Die Ergebnisse der Prüfung vom 30.11.2026 zur Datenbank-Erweiterung fasst die folgende Liste zusammen.

### 8.1 Durchgeführte Prüfungen

- **API-Vergleich:** Alle 8 Quizzes wurden mit Datenbank, ohne erreichbare Datenbank, mit beschädigter Datenbankdatei und im reinen JSON-Modus abgefragt. Die Ausgabe war jedes Mal byte-identisch zur ursprünglichen JSON-Version; ein zweiter Start importierte nichts doppelt.
- **Browser mit Datenbank:** Raum erstellt, Spieler in zweitem Tab beigetreten, Frage beantwortet – Frage bei Leitung und Spieler sichtbar, Wertung „Richtig! +869 P“.
- **Browser ohne Datenbank:** Backend startet mit Warnung, Quizliste und erste Frage kommen aus den JSON-Dateien.

Nicht geprüft wurden ein vollständiger Durchlauf bis zum Siegerpodest, ein Ausfall der Datenbank während des laufenden Spiels und der AnhaltewegRechner.

### 8.2 Bekannte Einschränkungen

- **Lobbys nur im Arbeitsspeicher:** Ein Neustart des Backends beendet alle laufenden Räume.
- **Zeitlimit pro Frage wird nicht genutzt:** Die README beschreibt `timeLimitSeconds` je Frage, der Hub verwendet aber immer die für den Raum eingestellte Zeit. Die Datenbankspalte `time_limit_seconds` bleibt daher leer.
- **Keine Anmeldung:** Wer die Seite erreicht, kann einen Raum erstellen; die Leitung wird nur über ihre Verbindung erkannt.
- **Geänderte JSON-Dateien** werden nach dem ersten Import nicht in die Datenbank übernommen. Zum Aktualisieren muss das Quiz in der Datenbank gelöscht oder die Datenbankdatei entfernt werden.
- **Kein Bearbeitungswerkzeug:** Quizzes werden als JSON-Dateien gepflegt, eine Oberfläche zum Bearbeiten in der Datenbank fehlt.

### 8.3 Ausblick

- Automatisierte Tests: Unit-Tests für `StoppingDistanceCalculator` und die Punktevergabe, Integrationstests für Datenbank und Rückfall.
- Zeitlimit je Frage aus JSON bzw. Datenbank im Hub berücksichtigen.
- Verwaltungsoberfläche zum Anlegen und Bearbeiten von Quizzes direkt in der Datenbank.
- Abgleich geänderter JSON-Dateien mit der Datenbank, z. B. über einen Zeitstempel- oder Prüfsummenvergleich.
- Verknüpfung beider Teilprojekte, z. B. Quizfragen, deren Werte direkt aus dem AnhaltewegRechner stammen.
