using System;
using System.Collections.Generic;
using System.Linq;

namespace Maktabtuch.Games
{
    /// <summary>Игры для старших классов: алгебра, физика, химия.</summary>
    public static partial class GameTasks
    {
        /// <summary>Вопрос с готовым верным ответом и списком неверных.</summary>
        private static GameTask Pick(string prompt, string correct, IEnumerable<string> wrong, Random r)
        {
            var opts = new List<string> { correct };
            foreach (var w in wrong.Distinct().Where(w => w != correct).OrderBy(_ => r.Next()))
            {
                if (opts.Count == 4) break;
                opts.Add(w);
            }
            opts = opts.OrderBy(_ => r.Next()).ToList();
            return new GameTask(prompt, null, opts.ToArray(), opts.IndexOf(correct));
        }

        private static string L(string lang, string ru, string uz, string en) => lang switch { "uz" => uz, "en" => en, _ => ru };

        // ---------- Алгебра 7–11 ----------

        private static GameTask Algebra(int level, Random r)
        {
            var levels = level == 1 ? new[] { "frac", "neg", "pct", "pow", "eq" } : new[] { "pow", "eq", "quad", "hs", "frac" };
            var (text, ans) = MathExpr.GenerateEx(levels[r.Next(levels.Length)], r);
            string correct = MathExpr.FormatAnswer(ans);
            var wrong = new List<string>();
            foreach (var d in new[] { 1.0, -1, 2, -2, 0.5, 3, -3 }.OrderBy(_ => r.Next()))
                wrong.Add(MathExpr.FormatAnswer(ans + d));
            wrong.Add(MathExpr.FormatAnswer(-ans));
            wrong.Add(MathExpr.FormatAnswer(ans * 2));
            string prompt = text.TrimEnd().EndsWith("=") ? text : text + " = ?";
            return Pick(prompt, correct, wrong, r);
        }

        // ---------- Физика ----------

        // Величина (ru, uz, en), единица (ru, международная), формула
        private static readonly (string ru, string uz, string en, string unitRu, string unit)[] Quantities =
        {
            ("Сила", "Kuch", "Force", "Н", "N"),
            ("Работа, энергия", "Ish, energiya", "Work, energy", "Дж", "J"),
            ("Мощность", "Quvvat", "Power", "Вт", "W"),
            ("Давление", "Bosim", "Pressure", "Па", "Pa"),
            ("Сила тока", "Tok kuchi", "Current", "А", "A"),
            ("Напряжение", "Kuchlanish", "Voltage", "В", "V"),
            ("Сопротивление", "Qarshilik", "Resistance", "Ом", "Ω"),
            ("Частота", "Chastota", "Frequency", "Гц", "Hz"),
            ("Электрический заряд", "Elektr zaryad", "Electric charge", "Кл", "C"),
            ("Масса", "Massa", "Mass", "кг", "kg"),
            ("Время", "Vaqt", "Time", "с", "s"),
            ("Скорость", "Tezlik", "Speed", "м/с", "m/s"),
            ("Ускорение", "Tezlanish", "Acceleration", "м/с²", "m/s²"),
            ("Плотность", "Zichlik", "Density", "кг/м³", "kg/m³"),
            ("Температура", "Harorat", "Temperature", "К", "K"),
        };

        private static readonly (string q, string a, string[] wrong)[] Formulas =
        {
            ("F = m · ?", "a", new[] { "v", "t", "g", "s" }),
            ("v = s / ?", "t", new[] { "m", "a", "F", "v" }),
            ("I = U / ?", "R", new[] { "I", "P", "t", "q" }),
            ("P = A / ?", "t", new[] { "F", "s", "m", "v" }),
            ("p = F / ?", "S", new[] { "m", "V", "t", "g" }),
            ("ρ = m / ?", "V", new[] { "S", "t", "g", "F" }),
            ("Eₖ = m · v² / ?", "2", new[] { "4", "g", "t", "3" }),
            ("Eₚ = m · g · ?", "h", new[] { "v", "t", "a", "s" }),
            ("P = U · ?", "I", new[] { "R", "t", "q", "U" }),
            ("A = F · ?", "s", new[] { "t", "v", "m", "a" }),
            ("Q = c · m · ?", "Δt", new[] { "v", "h", "g", "λ" }),
            ("E = m · ?²", "c", new[] { "v", "a", "g", "h" }),
        };

        private static GameTask Physics(int level, Random r, string lang)
        {
            int kind = r.Next(level == 1 ? 3 : 5);
            if (kind == 0)
            {
                var q = Quantities[r.Next(Quantities.Length)];
                Func<(string ru, string uz, string en, string unitRu, string unit), string> unit = x => lang == "ru" ? x.unitRu : x.unit;
                return Pick(L(lang, "Единица: ", "Birligi: ", "Unit: ") + L(lang, q.ru, q.uz, q.en),
                    unit(q), Quantities.Select(unit), r);
            }
            if (kind == 1)
            {
                var f = Formulas[r.Next(Formulas.Length)];
                return Pick(f.q, f.a, f.wrong, r);
            }
            if (kind == 2)
            {
                var conv = new (string q, int a)[]
                {
                    (L(lang, "1 км = ? м", "1 km = ? m", "1 km = ? m"), 1000),
                    (L(lang, "1 ч = ? мин", "1 soat = ? daqiqa", "1 h = ? min"), 60),
                    (L(lang, "1 мин = ? с", "1 daqiqa = ? s", "1 min = ? s"), 60),
                    (L(lang, "1 ч = ? с", "1 soat = ? s", "1 h = ? s"), 3600),
                    (L(lang, "1 т = ? кг", "1 t = ? kg", "1 t = ? kg"), 1000),
                    (L(lang, "1 м = ? см", "1 m = ? sm", "1 m = ? cm"), 100),
                    (L(lang, "1 кВт = ? Вт", "1 kVt = ? Vt", "1 kW = ? W"), 1000),
                    (L(lang, "36 км/ч = ? м/с", "36 km/soat = ? m/s", "36 km/h = ? m/s"), 10),
                    (L(lang, "72 км/ч = ? м/с", "72 km/soat = ? m/s", "72 km/h = ? m/s"), 20),
                };
                var c = conv[r.Next(conv.Length)];
                var wrong = new[] { c.a * 10, c.a / 10, c.a * 100, c.a + 10, c.a / 2, c.a * 6 }.Where(x => x > 0).Select(x => x.ToString());
                return Pick(c.q, c.a.ToString(), wrong, r);
            }
            // Расчёт по формуле
            string N(string ru, string intl) => lang == "ru" ? ru : intl;
            switch (r.Next(4))
            {
                case 0:
                {
                    int m = r.Next(2, 11), a = r.Next(2, 10);
                    return Choices($"m = {m} {N("кг", "kg")},  a = {a} {N("м/с²", "m/s²")}.   F = ? {N("Н", "N")}", m * a, r, spread: 6);
                }
                case 1:
                {
                    int t = r.Next(2, 10), v = r.Next(2, 20);
                    return Choices($"s = {v * t} {N("м", "m")},  t = {t} {N("с", "s")}.   v = ? {N("м/с", "m/s")}", v, r);
                }
                case 2:
                {
                    int R = r.Next(2, 12), I = r.Next(1, 6);
                    return Choices($"U = {R * I} {N("В", "V")},  R = {R} {N("Ом", "Ω")}.   I = ? {N("А", "A")}", I, r, spread: 2);
                }
                default:
                {
                    int U = new[] { 6, 12, 24, 110, 220 }[r.Next(5)], I = r.Next(1, 6);
                    return Choices($"U = {U} {N("В", "V")},  I = {I} {N("А", "A")}.   P = ? {N("Вт", "W")}", U * I, r, spread: 5);
                }
            }
        }

        // ---------- Химия ----------

        private static readonly (string sym, int num, string ru, string uz, string en)[] Elements =
        {
            ("H", 1, "Водород", "Vodorod", "Hydrogen"), ("He", 2, "Гелий", "Geliy", "Helium"),
            ("Li", 3, "Литий", "Litiy", "Lithium"), ("C", 6, "Углерод", "Uglerod", "Carbon"),
            ("N", 7, "Азот", "Azot", "Nitrogen"), ("O", 8, "Кислород", "Kislorod", "Oxygen"),
            ("F", 9, "Фтор", "Ftor", "Fluorine"), ("Ne", 10, "Неон", "Neon", "Neon"),
            ("Na", 11, "Натрий", "Natriy", "Sodium"), ("Mg", 12, "Магний", "Magniy", "Magnesium"),
            ("Al", 13, "Алюминий", "Alyuminiy", "Aluminium"), ("Si", 14, "Кремний", "Kremniy", "Silicon"),
            ("P", 15, "Фосфор", "Fosfor", "Phosphorus"), ("S", 16, "Сера", "Oltingugurt", "Sulfur"),
            ("Cl", 17, "Хлор", "Xlor", "Chlorine"), ("K", 19, "Калий", "Kaliy", "Potassium"),
            ("Ca", 20, "Кальций", "Kalsiy", "Calcium"), ("Fe", 26, "Железо", "Temir", "Iron"),
            ("Cu", 29, "Медь", "Mis", "Copper"), ("Zn", 30, "Цинк", "Rux", "Zinc"),
            ("Ag", 47, "Серебро", "Kumush", "Silver"), ("Au", 79, "Золото", "Oltin", "Gold"),
            ("Hg", 80, "Ртуть", "Simob", "Mercury"), ("Pb", 82, "Свинец", "Qo'rg'oshin", "Lead"),
        };

        private static readonly (string f, string ru, string uz, string en)[] Substances =
        {
            ("H₂O", "Вода", "Suv", "Water"),
            ("CO₂", "Углекислый газ", "Karbonat angidrid", "Carbon dioxide"),
            ("NaCl", "Поваренная соль", "Osh tuzi", "Table salt"),
            ("H₂SO₄", "Серная кислота", "Sulfat kislota", "Sulfuric acid"),
            ("HCl", "Соляная кислота", "Xlorid kislota", "Hydrochloric acid"),
            ("NH₃", "Аммиак", "Ammiak", "Ammonia"),
            ("CH₄", "Метан", "Metan", "Methane"),
            ("CaCO₃", "Мел, известняк", "Bo'r, ohaktosh", "Chalk, limestone"),
            ("O₃", "Озон", "Ozon", "Ozone"),
            ("NaOH", "Едкий натр", "O'yuvchi natriy", "Sodium hydroxide"),
            ("C₆H₁₂O₆", "Глюкоза", "Glyukoza", "Glucose"),
            ("C₂H₅OH", "Этиловый спирт", "Etil spirti", "Ethanol"),
        };

        private static GameTask Chemistry(int level, Random r, string lang)
        {
            string Name((string sym, int num, string ru, string uz, string en) e) => L(lang, e.ru, e.uz, e.en);
            int kind = r.Next(level == 1 ? 3 : 5);
            var el = Elements[r.Next(Elements.Length)];
            switch (kind)
            {
                case 0:
                    return Pick(L(lang, "Знак элемента: ", "Element belgisi: ", "Symbol of ") + Name(el), el.sym, Elements.Select(e => e.sym), r);
                case 1:
                    return Pick(el.sym + "  — ?", Name(el), Elements.Select(Name), r);
                case 2:
                {
                    var s = Substances[r.Next(Substances.Length)];
                    return Pick(L(lang, "Формула: ", "Formulasi: ", "Formula: ") + L(lang, s.ru, s.uz, s.en), s.f, Substances.Select(x => x.f), r);
                }
                case 3:
                    return Pick(L(lang, "Порядковый номер ", "Tartib raqami: ", "Atomic number of ") + el.sym,
                        el.num.ToString(), Elements.OrderBy(e => Math.Abs(e.num - el.num)).Take(6).Select(e => e.num.ToString()), r);
                default:
                {
                    // Сколько атомов в молекуле
                    var mol = new (string f, int atoms)[] { ("H₂O", 3), ("CO₂", 3), ("NH₃", 4), ("CH₄", 5), ("H₂SO₄", 7), ("O₃", 3), ("NaCl", 2), ("CaCO₃", 5), ("HNO₃", 5), ("C₂H₆", 8) };
                    var m = mol[r.Next(mol.Length)];
                    return Choices(L(lang, "Сколько атомов в ", "Nechta atom bor: ", "Atoms in ") + m.f + " ?", m.atoms, r, spread: 2);
                }
            }
        }
    }
}
