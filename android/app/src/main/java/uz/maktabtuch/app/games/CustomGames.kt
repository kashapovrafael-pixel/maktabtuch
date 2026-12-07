package uz.maktabtuch.app.games

import org.json.JSONObject
import uz.maktabtuch.app.L
import uz.maktabtuch.app.Settings
import java.io.File
import java.util.UUID
import kotlin.random.Random

/** Игра, которую учитель составил сам: по строке на задание, формат зависит от шаблона. Файл .mktgame — общий с Windows. */
class CustomGame(var id: String = UUID.randomUUID().toString().replace("-", "").take(10)) {
    var title = ""
    var template = "quiz"
    var text = ""

    fun toJson(): JSONObject = JSONObject().put("id", id).put("title", title).put("template", template).put("text", text)

    companion object {
        fun fromJson(o: JSONObject) = CustomGame(o.optString("id")).apply {
            title = o.optString("title"); template = o.optString("template", "quiz"); text = o.optString("text")
        }
    }
}

object CustomGames {
    val templates = listOf("quiz" to "?", "pairs" to "⇄", "truefalse" to "✓✗", "odd" to "✱", "sort" to "▤", "letter" to "А_")

    private val dir get() = File(Settings.dir, "Games").apply { mkdirs() }

    fun loadAll(): List<CustomGame> = (dir.listFiles { f -> f.name.endsWith(".json") } ?: emptyArray())
        .mapNotNull { try { CustomGame.fromJson(JSONObject(it.readText())) } catch (e: Exception) { null } }
        .sortedBy { it.title.lowercase() }

    fun save(g: CustomGame) = File(dir, g.id + ".json").writeText(g.toJson().toString(2))
    fun delete(g: CustomGame) { File(dir, g.id + ".json").delete() }
    fun export(g: CustomGame) = g.toJson().toString(2)

    fun import(text: String): CustomGame {
        val g = CustomGame.fromJson(JSONObject(text))
        val existing = loadAll().firstOrNull { it.id == g.id }
        if (g.id.isBlank() || (existing != null && existing.title != g.title)) g.id = UUID.randomUUID().toString().replace("-", "").take(10)
        save(g)
        return g
    }

    private fun lines(text: String) = text.replace("\r", "").split('\n').map { it.trim() }.filter { it.isNotEmpty() }

    /** «вопрос = ответ | неверный | неверный» */
    fun parseQA(text: String): List<Triple<String, String, List<String>>> = lines(text).mapNotNull { line ->
        val eq = line.indexOf('=')
        if (eq <= 0) return@mapNotNull null
        val q = line.substring(0, eq).trim()
        val parts = line.substring(eq + 1).split('|').map { it.trim() }.filter { it.isNotEmpty() }
        if (q.isEmpty() || parts.isEmpty()) null else Triple(q, parts[0], parts.drop(1))
    }

    /** «Группа: слово, слово, слово» */
    fun parseGroups(text: String): List<Pair<String, List<String>>> = lines(text).mapNotNull { line ->
        val c = line.indexOf(':')
        if (c <= 0) return@mapNotNull null
        val items = line.substring(c + 1).split(',', ';').map { it.trim() }.filter { it.isNotEmpty() }
        if (items.isEmpty()) null else line.substring(0, c).trim() to items
    }

    fun parseWords(text: String) = text.split(',', ';', '\n', '\r').map { it.trim() }.filter { it.length >= 2 }

    private val yes = setOf("да", "верно", "правда", "true", "yes", "ha", "to'g'ri", "+", "1")

    fun countTasks(g: CustomGame): Int = when (g.template) {
        "odd" -> { val gr = parseGroups(g.text); if (gr.size >= 2 && gr.any { it.second.size >= 3 }) gr.sumOf { it.second.size } else 0 }
        "sort" -> { val gr = parseGroups(g.text); if (gr.size >= 2) gr.sumOf { it.second.size } else 0 }
        "letter" -> parseWords(g.text).size
        "pairs" -> { val n = parseQA(g.text).size; if (n >= 2) n else 0 }
        else -> parseQA(g.text).size
    }

    fun makeTask(g: CustomGame, r: Random): GameTask {
        when (g.template) {
            "truefalse" -> {
                val items = parseQA(g.text)
                val (q, a, _) = items[r.nextInt(items.size)]
                return GameTask(q, listOf(L.t("gTrue"), L.t("gFalse")), if (a.lowercase() in yes) 0 else 1)
            }
            "pairs" -> {
                val items = parseQA(g.text)
                val (q, a, _) = items[r.nextInt(items.size)]
                return shuffle(q, a, items.map { it.second }.filter { it != a }.distinct().shuffled(r).take(3), r)
            }
            "odd" -> {
                val groups = parseGroups(g.text)
                val big = groups.filter { it.second.size >= 3 }
                val main = big[r.nextInt(big.size)]
                val rest = groups.filter { it.first != main.first }.flatMap { it.second }
                val odd = rest[r.nextInt(rest.size)]
                val opts = main.second.shuffled(r).take(3).toMutableList()
                opts.add(r.nextInt(opts.size + 1), odd)
                return GameTask(L.t("gOddQ"), opts, opts.indexOf(odd))
            }
            "sort" -> {
                val groups = parseGroups(g.text)
                val all = groups.flatMap { gr -> gr.second.map { it to gr.first } }
                val (item, group) = all[r.nextInt(all.size)]
                var names = groups.map { it.first }.distinct()
                if (names.size > 4) names = names.filter { it != group }.shuffled(r).take(3) + group
                names = names.shuffled(r)
                return GameTask(item, names, names.indexOf(group))
            }
            "letter" -> {
                val words = parseWords(g.text)
                val word = words[r.nextInt(words.size)]
                val letters = word.indices.filter { word[it].isLetter() }
                val pos = if (letters.isNotEmpty()) letters[r.nextInt(letters.size)] else 0
                val letter = word[pos]
                val cyr = word.any { it in 'а'..'я' || it in 'А'..'Я' }
                var alphabet = if (cyr) "абвгдеёжзийклмнопрстуфхцчшщыэюя" else "abcdefghijklmnopqrstuvwxyz"
                if (letter.isUpperCase()) alphabet = alphabet.uppercase()
                val opts = LinkedHashSet<Char>(); opts.add(letter)
                while (opts.size < 4) opts.add(alphabet[r.nextInt(alphabet.length)])
                val list = opts.shuffled(r)
                return GameTask(word.substring(0, pos) + "_" + word.substring(pos + 1), list.map { it.toString() }, list.indexOf(letter))
            }
            else -> {
                val items = parseQA(g.text)
                val (q, a, wrong) = items[r.nextInt(items.size)]
                val others = (wrong + items.map { it.second }.filter { it != a }.shuffled(r)).distinct().take(3)
                return shuffle(q, a, others, r)
            }
        }
    }

    private fun shuffle(q: String, a: String, others: List<String>, r: Random): GameTask {
        val opts = (others.filter { it != a } + a).shuffled(r)
        return GameTask(q, opts, opts.indexOf(a))
    }
}
