package uz.maktabtuch.app.games

import uz.maktabtuch.app.L
import uz.maktabtuch.app.widgets.MathExpr
import kotlin.math.abs
import kotlin.math.max
import kotlin.random.Random

/** Одно задание игры: вопрос (текст или точки для счёта) и варианты ответа. */
class GameTask(val prompt: String, val options: List<String>, val correct: Int, val dots: Dots? = null)

/** Картинка «посчитай точки». */
class Dots(val count: Int, val color: Int, val seed: Int)

/** Генераторы заданий — те же, что в Windows-версии. */
object GameTasks {
    fun make(game: String, level: Int, r: Random, lang: String): GameTask = when (game) {
        "gCompare" -> compare(level, r)
        "gOdd" -> oddOneOut(r, lang)
        "gCount" -> count(level, r)
        "gLetter" -> missingLetter(r, lang)
        "gSequence" -> sequence(level, r)
        "gAlgebra" -> algebra(level, r)
        "gPhys" -> physics(level, r, lang)
        "gChem" -> chemistry(level, r, lang)
        else -> mathRace(level, r)
    }

    private fun choices(prompt: String, answer: Int, r: Random, dots: Dots? = null, spread: Int = 3): GameTask {
        val set = LinkedHashSet<Int>(); set.add(answer)
        var guard = 0
        while (set.size < 4 && guard++ < 100) {
            val d = r.nextInt(1, spread + 1) * (if (r.nextInt(2) == 0) -1 else 1)
            if (answer + d >= 0) set.add(answer + d)
        }
        val opts = set.shuffled(r)
        return GameTask(prompt, opts.map { it.toString() }, opts.indexOf(answer), dots)
    }

    private fun pick(prompt: String, correct: String, wrong: List<String>, r: Random): GameTask {
        val opts = arrayListOf(correct)
        for (w in wrong.distinct().filter { it != correct }.shuffled(r)) { if (opts.size == 4) break; opts.add(w) }
        val list = opts.shuffled(r)
        return GameTask(prompt, list, list.indexOf(correct))
    }

    private fun mathRace(level: Int, r: Random): GameTask {
        val mx = if (level == 1) 20 else 100
        return when (r.nextInt(if (level == 1) 2 else 4)) {
            0 -> { val a = r.nextInt(1, mx); val b = r.nextInt(1, mx - a + 1); choices("$a + $b", a + b, r) }
            1 -> { val a = r.nextInt(2, mx + 1); val b = r.nextInt(1, a); choices("$a − $b", a - b, r) }
            2 -> { val a = r.nextInt(2, 10); val b = r.nextInt(2, 10); choices("$a × $b", a * b, r, spread = 6) }
            else -> { val b = r.nextInt(2, 10); val q = r.nextInt(2, 10); choices("${b * q} ÷ $b", q, r) }
        }
    }

    private fun compare(level: Int, r: Random): GameTask {
        val mx = if (level == 1) 20 else 100
        val left: String; val lv: Int
        if (level == 2 && r.nextInt(2) == 0) { val a = r.nextInt(1, 50); val b = r.nextInt(1, 50); left = "$a + $b"; lv = a + b }
        else { lv = r.nextInt(0, mx + 1); left = lv.toString() }
        val rv = if (r.nextInt(4) == 0) lv else max(0, lv + r.nextInt(-5, 6))
        val correct = if (lv < rv) 0 else if (lv == rv) 1 else 2
        return GameTask("$left   ?   $rv", listOf("<", "=", ">"), correct)
    }

    private val dotColors = intArrayOf(0xFFE53935.toInt(), 0xFF1E88E5.toInt(), 0xFF43A047.toInt(), 0xFFFB8C00.toInt())

    private fun count(level: Int, r: Random): GameTask {
        val n = r.nextInt(3, if (level == 1) 11 else 16)
        return choices("", n, r, Dots(n, dotColors[r.nextInt(dotColors.size)], r.nextInt()), spread = 2)
    }

    private fun sequence(level: Int, r: Random): GameTask {
        val seq: List<Int> = when (r.nextInt(if (level == 1) 2 else 4)) {
            0 -> { val a = r.nextInt(1, 10); val d = r.nextInt(1, if (level == 1) 4 else 10); (0 until 5).map { a + d * it } }
            1 -> { val d = r.nextInt(1, 4); val a = r.nextInt(5 * d, 30); (0 until 5).map { a - d * it } }
            2 -> { val a = r.nextInt(1, 4); (0 until 5).map { a * (1 shl it) } }
            else -> {
                val a = r.nextInt(1, 10); val p = r.nextInt(2, 6); val m = r.nextInt(1, p)
                val l = arrayListOf(a); for (i in 1 until 5) l.add(l.last() + if (i % 2 == 1) p else -m); l
            }
        }
        return choices(seq.take(4).joinToString(",  ") + ",  ?", seq[4], r, spread = 4)
    }

    private val categories = mapOf(
        "ru" to listOf(
            listOf("яблоко", "груша", "банан", "слива", "персик", "вишня", "лимон", "арбуз"),
            listOf("кошка", "собака", "корова", "лошадь", "заяц", "волк", "лиса", "медведь"),
            listOf("автобус", "поезд", "самолёт", "машина", "корабль", "трамвай", "велосипед"),
            listOf("ручка", "тетрадь", "книга", "линейка", "пенал", "портфель", "карандаш"),
            listOf("красный", "синий", "зелёный", "жёлтый", "белый", "чёрный", "оранжевый")),
        "uz" to listOf(
            listOf("olma", "nok", "banan", "olxo'ri", "shaftoli", "gilos", "limon", "tarvuz"),
            listOf("mushuk", "it", "sigir", "ot", "quyon", "bo'ri", "tulki", "ayiq"),
            listOf("avtobus", "poyezd", "samolyot", "mashina", "kema", "tramvay", "velosiped"),
            listOf("ruchka", "daftar", "kitob", "chizg'ich", "penal", "portfel", "qalam"),
            listOf("qizil", "ko'k", "yashil", "sariq", "oq", "qora", "jigarrang")),
        "en" to listOf(
            listOf("apple", "pear", "banana", "plum", "peach", "cherry", "lemon", "melon"),
            listOf("cat", "dog", "cow", "horse", "rabbit", "wolf", "fox", "bear"),
            listOf("bus", "train", "plane", "car", "ship", "tram", "bicycle"),
            listOf("pen", "notebook", "book", "ruler", "pencil", "bag", "eraser"),
            listOf("red", "blue", "green", "yellow", "white", "black", "orange")),
    )

    private fun cats(lang: String) = categories[lang] ?: categories["ru"]!!

    private fun oddOneOut(r: Random, lang: String): GameTask {
        val c = cats(lang)
        val main = r.nextInt(c.size)
        var other: Int
        do other = r.nextInt(c.size) while (other == main)
        val items = c[main].shuffled(r).take(3).toMutableList()
        val odd = c[other][r.nextInt(c[other].size)]
        items.add(r.nextInt(4), odd)
        return GameTask(L.t("gOddQ"), items, items.indexOf(odd))
    }

    private fun missingLetter(r: Random, lang: String): GameTask {
        val words = cats(lang).flatten().filter { w -> w.length >= 4 && w.all { it.isLetter() } }
        val word = words[r.nextInt(words.size)]
        val pos = r.nextInt(word.length)
        val letter = word[pos]
        val alphabet = when (lang) { "en" -> "abcdefghijklmnopqrstuvwxyz"; "uz" -> "abdefghijklmnopqrstuvxyz"; else -> "абвгдеёжзийклмнопрстуфхцчшщыэюя" }
        val opts = LinkedHashSet<Char>(); opts.add(letter)
        while (opts.size < 4) opts.add(alphabet[r.nextInt(alphabet.length)])
        val list = opts.shuffled(r)
        return GameTask(word.substring(0, pos) + "_" + word.substring(pos + 1), list.map { it.toString() }, list.indexOf(letter))
    }

    private fun tr(lang: String, ru: String, uz: String, en: String) = when (lang) { "uz" -> uz; "en" -> en; else -> ru }

    // ---------- Алгебра 7–11 ----------

    private fun algebra(level: Int, r: Random): GameTask {
        val levels = if (level == 1) listOf("frac", "neg", "pct", "pow", "eq") else listOf("pow", "eq", "quad", "hs", "frac")
        val (text, ans) = MathExpr.generateEx(levels[r.nextInt(levels.size)], r)
        val correct = MathExpr.formatAnswer(ans)
        val wrong = ArrayList<String>()
        for (d in listOf(1.0, -1.0, 2.0, -2.0, 0.5, 3.0, -3.0).shuffled(r)) wrong.add(MathExpr.formatAnswer(ans + d))
        wrong.add(MathExpr.formatAnswer(-ans)); wrong.add(MathExpr.formatAnswer(ans * 2))
        val prompt = if (text.trimEnd().endsWith("=")) text else "$text = ?"
        return pick(prompt, correct, wrong, r)
    }

    // ---------- Физика ----------

    private class Qn(val ru: String, val uz: String, val en: String, val unitRu: String, val unit: String)

    private val quantities = listOf(
        Qn("Сила", "Kuch", "Force", "Н", "N"), Qn("Работа, энергия", "Ish, energiya", "Work, energy", "Дж", "J"),
        Qn("Мощность", "Quvvat", "Power", "Вт", "W"), Qn("Давление", "Bosim", "Pressure", "Па", "Pa"),
        Qn("Сила тока", "Tok kuchi", "Current", "А", "A"), Qn("Напряжение", "Kuchlanish", "Voltage", "В", "V"),
        Qn("Сопротивление", "Qarshilik", "Resistance", "Ом", "Ω"), Qn("Частота", "Chastota", "Frequency", "Гц", "Hz"),
        Qn("Электрический заряд", "Elektr zaryad", "Electric charge", "Кл", "C"), Qn("Масса", "Massa", "Mass", "кг", "kg"),
        Qn("Время", "Vaqt", "Time", "с", "s"), Qn("Скорость", "Tezlik", "Speed", "м/с", "m/s"),
        Qn("Ускорение", "Tezlanish", "Acceleration", "м/с²", "m/s²"), Qn("Плотность", "Zichlik", "Density", "кг/м³", "kg/m³"),
        Qn("Температура", "Harorat", "Temperature", "К", "K"),
    )

    private val formulas = listOf(
        Triple("F = m · ?", "a", listOf("v", "t", "g", "s")), Triple("v = s / ?", "t", listOf("m", "a", "F", "v")),
        Triple("I = U / ?", "R", listOf("I", "P", "t", "q")), Triple("P = A / ?", "t", listOf("F", "s", "m", "v")),
        Triple("p = F / ?", "S", listOf("m", "V", "t", "g")), Triple("ρ = m / ?", "V", listOf("S", "t", "g", "F")),
        Triple("Eₖ = m · v² / ?", "2", listOf("4", "g", "t", "3")), Triple("Eₚ = m · g · ?", "h", listOf("v", "t", "a", "s")),
        Triple("P = U · ?", "I", listOf("R", "t", "q", "U")), Triple("A = F · ?", "s", listOf("t", "v", "m", "a")),
        Triple("Q = c · m · ?", "Δt", listOf("v", "h", "g", "λ")), Triple("E = m · ?²", "c", listOf("v", "a", "g", "h")),
    )

    private fun physics(level: Int, r: Random, lang: String): GameTask {
        when (r.nextInt(if (level == 1) 3 else 5)) {
            0 -> {
                val q = quantities[r.nextInt(quantities.size)]
                val unit = { x: Qn -> if (lang == "ru") x.unitRu else x.unit }
                return pick(tr(lang, "Единица: ", "Birligi: ", "Unit: ") + tr(lang, q.ru, q.uz, q.en), unit(q), quantities.map(unit), r)
            }
            1 -> { val f = formulas[r.nextInt(formulas.size)]; return pick(f.first, f.second, f.third, r) }
            2 -> {
                val conv = listOf(
                    tr(lang, "1 км = ? м", "1 km = ? m", "1 km = ? m") to 1000, tr(lang, "1 ч = ? мин", "1 soat = ? daqiqa", "1 h = ? min") to 60,
                    tr(lang, "1 мин = ? с", "1 daqiqa = ? s", "1 min = ? s") to 60, tr(lang, "1 ч = ? с", "1 soat = ? s", "1 h = ? s") to 3600,
                    tr(lang, "1 т = ? кг", "1 t = ? kg", "1 t = ? kg") to 1000, tr(lang, "1 м = ? см", "1 m = ? sm", "1 m = ? cm") to 100,
                    tr(lang, "1 кВт = ? Вт", "1 kVt = ? Vt", "1 kW = ? W") to 1000, tr(lang, "36 км/ч = ? м/с", "36 km/soat = ? m/s", "36 km/h = ? m/s") to 10,
                    tr(lang, "72 км/ч = ? м/с", "72 km/soat = ? m/s", "72 km/h = ? m/s") to 20)
                val c = conv[r.nextInt(conv.size)]
                val wrong = listOf(c.second * 10, c.second / 10, c.second * 100, c.second + 10, c.second / 2, c.second * 6).filter { it > 0 }.map { it.toString() }
                return pick(c.first, c.second.toString(), wrong, r)
            }
        }
        fun n(ru: String, intl: String) = if (lang == "ru") ru else intl
        return when (r.nextInt(4)) {
            0 -> { val m = r.nextInt(2, 11); val a = r.nextInt(2, 10); choices("m = $m ${n("кг", "kg")},  a = $a ${n("м/с²", "m/s²")}.   F = ? ${n("Н", "N")}", m * a, r, spread = 6) }
            1 -> { val t = r.nextInt(2, 10); val v = r.nextInt(2, 20); choices("s = ${v * t} ${n("м", "m")},  t = $t ${n("с", "s")}.   v = ? ${n("м/с", "m/s")}", v, r) }
            2 -> { val rr = r.nextInt(2, 12); val i = r.nextInt(1, 6); choices("U = ${rr * i} ${n("В", "V")},  R = $rr ${n("Ом", "Ω")}.   I = ? ${n("А", "A")}", i, r, spread = 2) }
            else -> { val u = intArrayOf(6, 12, 24, 110, 220)[r.nextInt(5)]; val i = r.nextInt(1, 6); choices("U = $u ${n("В", "V")},  I = $i ${n("А", "A")}.   P = ? ${n("Вт", "W")}", u * i, r, spread = 5) }
        }
    }

    // ---------- Химия ----------

    private class El(val sym: String, val num: Int, val ru: String, val uz: String, val en: String)

    private val elements = listOf(
        El("H", 1, "Водород", "Vodorod", "Hydrogen"), El("He", 2, "Гелий", "Geliy", "Helium"), El("Li", 3, "Литий", "Litiy", "Lithium"),
        El("C", 6, "Углерод", "Uglerod", "Carbon"), El("N", 7, "Азот", "Azot", "Nitrogen"), El("O", 8, "Кислород", "Kislorod", "Oxygen"),
        El("F", 9, "Фтор", "Ftor", "Fluorine"), El("Ne", 10, "Неон", "Neon", "Neon"), El("Na", 11, "Натрий", "Natriy", "Sodium"),
        El("Mg", 12, "Магний", "Magniy", "Magnesium"), El("Al", 13, "Алюминий", "Alyuminiy", "Aluminium"), El("Si", 14, "Кремний", "Kremniy", "Silicon"),
        El("P", 15, "Фосфор", "Fosfor", "Phosphorus"), El("S", 16, "Сера", "Oltingugurt", "Sulfur"), El("Cl", 17, "Хлор", "Xlor", "Chlorine"),
        El("K", 19, "Калий", "Kaliy", "Potassium"), El("Ca", 20, "Кальций", "Kalsiy", "Calcium"), El("Fe", 26, "Железо", "Temir", "Iron"),
        El("Cu", 29, "Медь", "Mis", "Copper"), El("Zn", 30, "Цинк", "Rux", "Zinc"), El("Ag", 47, "Серебро", "Kumush", "Silver"),
        El("Au", 79, "Золото", "Oltin", "Gold"), El("Hg", 80, "Ртуть", "Simob", "Mercury"), El("Pb", 82, "Свинец", "Qo'rg'oshin", "Lead"),
    )

    private val substances = listOf(
        listOf("H₂O", "Вода", "Suv", "Water"), listOf("CO₂", "Углекислый газ", "Karbonat angidrid", "Carbon dioxide"),
        listOf("NaCl", "Поваренная соль", "Osh tuzi", "Table salt"), listOf("H₂SO₄", "Серная кислота", "Sulfat kislota", "Sulfuric acid"),
        listOf("HCl", "Соляная кислота", "Xlorid kislota", "Hydrochloric acid"), listOf("NH₃", "Аммиак", "Ammiak", "Ammonia"),
        listOf("CH₄", "Метан", "Metan", "Methane"), listOf("CaCO₃", "Мел, известняк", "Bo'r, ohaktosh", "Chalk, limestone"),
        listOf("O₃", "Озон", "Ozon", "Ozone"), listOf("NaOH", "Едкий натр", "O'yuvchi natriy", "Sodium hydroxide"),
        listOf("C₆H₁₂O₆", "Глюкоза", "Glyukoza", "Glucose"), listOf("C₂H₅OH", "Этиловый спирт", "Etil spirti", "Ethanol"),
    )

    private fun chemistry(level: Int, r: Random, lang: String): GameTask {
        val name = { e: El -> tr(lang, e.ru, e.uz, e.en) }
        val el = elements[r.nextInt(elements.size)]
        return when (r.nextInt(if (level == 1) 3 else 5)) {
            0 -> pick(tr(lang, "Знак элемента: ", "Element belgisi: ", "Symbol of ") + name(el), el.sym, elements.map { it.sym }, r)
            1 -> pick(el.sym + "  — ?", name(el), elements.map(name), r)
            2 -> { val s = substances[r.nextInt(substances.size)]; pick(tr(lang, "Формула: ", "Formulasi: ", "Formula: ") + tr(lang, s[1], s[2], s[3]), s[0], substances.map { it[0] }, r) }
            3 -> pick(tr(lang, "Порядковый номер ", "Tartib raqami: ", "Atomic number of ") + el.sym, el.num.toString(),
                elements.sortedBy { abs(it.num - el.num) }.take(6).map { it.num.toString() }, r)
            else -> {
                val mol = listOf("H₂O" to 3, "CO₂" to 3, "NH₃" to 4, "CH₄" to 5, "H₂SO₄" to 7, "O₃" to 3, "NaCl" to 2, "CaCO₃" to 5, "HNO₃" to 5, "C₂H₆" to 8)
                val m = mol[r.nextInt(mol.size)]
                choices(tr(lang, "Сколько атомов в ", "Nechta atom bor: ", "Atoms in ") + m.first + " ?", m.second, r, spread = 2)
            }
        }
    }
}
