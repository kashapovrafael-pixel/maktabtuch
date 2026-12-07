package uz.maktabtuch.app.quiz

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject
import uz.maktabtuch.app.L
import java.io.File
import java.util.UUID

enum class QType { Single, Multiple, TrueFalse, Short }

class Question(var text: String = "", var type: QType = QType.Single) {
    val options = ArrayList<String>()
    val correct = ArrayList<Int>()
    var correctText = ""

    fun isCorrect(a: StudentAnswer?): Boolean {
        if (a == null) return false
        return if (type == QType.Short) {
            val given = norm(a.text)
            given.isNotEmpty() && correctText.split(';').map { norm(it) }.any { it == given }
        } else {
            val chosen = a.choices.distinct().sorted()
            chosen.isNotEmpty() && chosen == correct.distinct().sorted()
        }
    }

    private fun norm(s: String?) = (s ?: "").trim().lowercase()
        .replace('’', '\'').replace('ʻ', '\'').replace('ʼ', '\'').replace('`', '\'').replace(',', '.')
        .split(' ').filter { it.isNotEmpty() }.joinToString(" ")

    fun toJson(): JSONObject = JSONObject().put("text", text).put("type", type.ordinal)
        .put("options", JSONArray(options)).put("correct", JSONArray(correct)).put("correctText", correctText)

    companion object {
        fun fromJson(o: JSONObject): Question {
            val q = Question(o.optString("text"))
            val t = o.opt("type")
            q.type = when (t) {
                is Number -> QType.values().getOrElse(t.toInt()) { QType.Single }
                is String -> try { QType.valueOf(t) } catch (e: Exception) { QType.Single }
                else -> QType.Single
            }
            o.optJSONArray("options")?.let { a -> for (i in 0 until a.length()) q.options.add(a.optString(i)) }
            o.optJSONArray("correct")?.let { a -> for (i in 0 until a.length()) q.correct.add(a.optInt(i)) }
            q.correctText = o.optString("correctText")
            return q
        }
    }
}

class QuizData(var id: String = UUID.randomUUID().toString().replace("-", "").take(10)) {
    var title = ""
    var showScoreToStudent = true
    var shuffle = true
    val questions = ArrayList<Question>()

    fun toJson(): JSONObject = JSONObject().put("id", id).put("title", title).put("showScoreToStudent", showScoreToStudent)
        .put("shuffle", shuffle).put("questions", JSONArray().also { a -> questions.forEach { a.put(it.toJson()) } })

    companion object {
        fun fromJson(o: JSONObject): QuizData {
            val q = QuizData(o.optString("id"))
            q.title = o.optString("title"); q.showScoreToStudent = o.optBoolean("showScoreToStudent", true); q.shuffle = o.optBoolean("shuffle", true)
            o.optJSONArray("questions")?.let { a -> for (i in 0 until a.length()) q.questions.add(Question.fromJson(a.getJSONObject(i))) }
            return q
        }
    }
}

class StudentAnswer(val choices: List<Int> = emptyList(), val text: String = "")

class StudentResult(val id: String, val name: String) {
    val joined = System.currentTimeMillis()
    var finished: Long? = null
    var answers: Map<Int, StudentAnswer> = emptyMap()
    var score = 0
}

object Grading {
    fun grade(score: Int, total: Int): Int {
        if (total <= 0) return 0
        val p = 100.0 * score / total
        return if (p >= 86) 5 else if (p >= 71) 4 else if (p >= 56) 3 else 2
    }
}

/** Тесты хранятся в папке программы (JSON, тот же формат, что .mkttest в Windows). */
object QuizStore {
    private lateinit var dir: File
    lateinit var resultsDir: File

    fun init(c: Context) {
        dir = File(c.filesDir, "Quizzes").apply { mkdirs() }
        resultsDir = File(c.getExternalFilesDir(null) ?: c.filesDir, "Results").apply { mkdirs() }
    }

    fun loadAll(): List<QuizData> = (dir.listFiles { f -> f.name.endsWith(".json") } ?: emptyArray())
        .mapNotNull { try { QuizData.fromJson(JSONObject(it.readText())) } catch (e: Exception) { null } }
        .sortedBy { it.title.lowercase() }

    fun save(q: QuizData) = File(dir, q.id + ".json").writeText(q.toJson().toString(2))

    fun delete(q: QuizData) { File(dir, q.id + ".json").delete() }

    fun export(q: QuizData): String = q.toJson().toString(2)

    fun import(text: String): QuizData {
        val q = QuizData.fromJson(JSONObject(text))
        if (q.id.isBlank() || File(dir, q.id + ".json").exists()) {
            val existing = if (q.id.isBlank()) null else loadAll().firstOrNull { it.id == q.id }
            if (existing == null || existing.title != q.title) q.id = UUID.randomUUID().toString().replace("-", "").take(10)
        }
        save(q)
        return q
    }

    fun csv(quiz: QuizData, results: List<StudentResult>): String {
        val sb = StringBuilder("﻿")
        val header = arrayListOf(L.t("qStudent"))
        for (i in quiz.questions.indices) header.add("${i + 1}")
        header.add(L.t("qScore")); header.add(L.t("qGrade"))
        sb.append(header.joinToString(";")).append("\r\n")
        for (r in results.sortedBy { it.name.lowercase() }) {
            val row = arrayListOf(cell(r.name))
            for (i in quiz.questions.indices) { val a = r.answers[i]; row.add(if (a == null) "" else if (quiz.questions[i].isCorrect(a)) "1" else "0") }
            row.add("${r.score}/${quiz.questions.size}"); row.add(Grading.grade(r.score, quiz.questions.size).toString())
            sb.append(row.joinToString(";")).append("\r\n")
        }
        return sb.toString()
    }

    private fun cell(s: String) = if (s.contains(';') || s.contains('"')) "\"" + s.replace("\"", "\"\"") + "\"" else s
}
