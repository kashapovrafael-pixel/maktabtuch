using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Maktabtuch.Quiz
{
    public enum QuestionType { Single, Multiple, TrueFalse, Short }

    public class Question
    {
        public string Text { get; set; } = "";
        public QuestionType Type { get; set; } = QuestionType.Single;
        public List<string> Options { get; set; } = new();
        /// <summary>Индексы правильных вариантов (для Single/Multiple/TrueFalse).</summary>
        public List<int> Correct { get; set; } = new();
        /// <summary>Правильный короткий ответ; варианты через «;».</summary>
        public string CorrectText { get; set; } = "";

        public bool IsCorrect(StudentAnswer? a)
        {
            if (a == null) return false;
            switch (Type)
            {
                case QuestionType.Short:
                    var given = Normalize(a.Text);
                    return given.Length > 0 && CorrectText.Split(';').Select(Normalize).Any(c => c == given);
                default:
                    var chosen = a.Choices.Distinct().OrderBy(x => x).ToList();
                    return chosen.Count > 0 && chosen.SequenceEqual(Correct.Distinct().OrderBy(x => x));
            }
        }

        private static string Normalize(string? s) =>
            string.Join(" ", (s ?? "").Trim().ToLowerInvariant()
                .Replace('’', '\'').Replace('ʻ', '\'').Replace('ʼ', '\'').Replace('`', '\'').Replace(',', '.')
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public class QuizData
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 10);
        public string Title { get; set; } = "";
        public bool ShowScoreToStudent { get; set; } = true;
        public bool Shuffle { get; set; } = true;
        public List<Question> Questions { get; set; } = new();
    }

    public class StudentAnswer
    {
        public List<int> Choices { get; set; } = new();
        public string Text { get; set; } = "";
    }

    public class StudentResult
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public DateTime Joined { get; set; } = DateTime.Now;
        public DateTime? Finished { get; set; }
        public Dictionary<int, StudentAnswer> Answers { get; set; } = new();
        public int Score { get; set; }
    }

    public static class Grading
    {
        /// <summary>Оценка по 5-балльной шкале.</summary>
        public static int Grade(int score, int total)
        {
            if (total <= 0) return 0;
            double p = 100.0 * score / total;
            return p >= 86 ? 5 : p >= 71 ? 4 : p >= 56 ? 3 : 2;
        }
    }

    public static class QuizStore
    {
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public static string Dir => Path.Combine(App.SettingsDir, "Quizzes");
        public static string ResultsDir => Path.Combine(App.SettingsDir, "Results");

        public static List<QuizData> LoadAll()
        {
            var list = new List<QuizData>();
            if (!Directory.Exists(Dir)) return list;
            foreach (var f in Directory.GetFiles(Dir, "*.json"))
            {
                try
                {
                    var q = JsonSerializer.Deserialize<QuizData>(File.ReadAllText(f), Json);
                    if (q != null) list.Add(q);
                }
                catch { /* повреждённый файл пропускаем */ }
            }
            return list.OrderBy(q => q.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static void Save(QuizData q)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Path.Combine(Dir, q.Id + ".json"), JsonSerializer.Serialize(q, Json));
        }

        /// <summary>Сохраняет тест в отдельный файл .mkttest (например, на флешку).</summary>
        public static void Export(QuizData q, string path) => File.WriteAllText(path, JsonSerializer.Serialize(q, Json));

        /// <summary>Добавляет тест из файла .mkttest в список тестов этого компьютера.</summary>
        public static QuizData Import(string path)
        {
            var q = JsonSerializer.Deserialize<QuizData>(File.ReadAllText(path), Json) ?? throw new InvalidDataException();
            if (string.IsNullOrWhiteSpace(q.Id) || File.Exists(Path.Combine(Dir, q.Id + ".json")))
            {
                // Тест с таким номером уже есть: если он такой же, просто заменяем, иначе сохраняем копией
                var existing = string.IsNullOrWhiteSpace(q.Id) ? null : LoadAll().FirstOrDefault(x => x.Id == q.Id);
                if (existing == null || existing.Title != q.Title) q.Id = Guid.NewGuid().ToString("N").Substring(0, 10);
            }
            q.Questions ??= new();
            Save(q);
            return q;
        }

        public static void Delete(QuizData q)
        {
            try { File.Delete(Path.Combine(Dir, q.Id + ".json")); } catch { }
        }

        public static string SaveCsv(QuizData quiz, IEnumerable<StudentResult> results)
        {
            Directory.CreateDirectory(ResultsDir);
            var safe = string.Concat(quiz.Title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            var path = Path.Combine(ResultsDir, $"{safe} {DateTime.Now:yyyy-MM-dd HH-mm}.csv");
            using var w = new StreamWriter(path, false, new System.Text.UTF8Encoding(true));
            var header = new List<string> { Loc.T("qStudent") };
            for (int i = 0; i < quiz.Questions.Count; i++) header.Add($"{i + 1}");
            header.Add(Loc.T("qScore"));
            header.Add(Loc.T("qGrade"));
            w.WriteLine(string.Join(";", header));
            foreach (var r in results.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var row = new List<string> { Csv(r.Name) };
                for (int i = 0; i < quiz.Questions.Count; i++)
                {
                    r.Answers.TryGetValue(i, out var a);
                    row.Add(a == null ? "" : quiz.Questions[i].IsCorrect(a) ? "1" : "0");
                }
                row.Add($"{r.Score}/{quiz.Questions.Count}");
                row.Add(Grading.Grade(r.Score, quiz.Questions.Count).ToString());
                w.WriteLine(string.Join(";", row));
            }
            return path;
        }

        private static string Csv(string s) => s.Contains(';') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
