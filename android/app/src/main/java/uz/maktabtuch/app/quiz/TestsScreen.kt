package uz.maktabtuch.app.quiz

import android.graphics.Color
import android.text.Editable
import android.text.InputType
import android.text.TextWatcher
import android.view.Gravity
import android.view.View
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import org.json.JSONArray
import org.json.JSONObject
import uz.maktabtuch.app.Dlg
import uz.maktabtuch.app.FlowLayout
import uz.maktabtuch.app.L
import uz.maktabtuch.app.MATCH
import uz.maktabtuch.app.MainActivity
import uz.maktabtuch.app.Screen
import uz.maktabtuch.app.Th
import uz.maktabtuch.app.WRAP
import uz.maktabtuch.app.btn
import uz.maktabtuch.app.column
import uz.maktabtuch.app.dp
import uz.maktabtuch.app.icon
import uz.maktabtuch.app.lp
import uz.maktabtuch.app.main
import uz.maktabtuch.app.margins
import uz.maktabtuch.app.round
import uz.maktabtuch.app.row
import uz.maktabtuch.app.text
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.UUID

/** Тесты: список, редактор вопросов, запуск по QR-коду. */
class TestsScreen(private val a: MainActivity) : Screen(a, L.t("tests")) {
    private var quizzes = QuizStore.loadAll().toMutableList()
    private var current: QuizData? = null
    private val list = a.column()
    private val editor = a.column()

    init {
        val left = ScrollView(a).apply { addView(list) }
        val right = ScrollView(a).apply { addView(editor) }
        val root = a.row(gravity = Gravity.TOP)
        root.addView(left, lp(a.dp(340), MATCH))
        root.addView(right, lp(0, MATCH, 1f).apply { leftMargin = a.dp(20) })
        setBody(root)
        current = quizzes.firstOrNull()
        renderList(); renderEditor()
    }

    private fun renderList() {
        list.removeAllViews()
        list.addView(a.btn("add", L.t("newTest"), primary = true) {
            val q = QuizData().apply { title = L.t("untitledTest"); questions.add(Question().apply { options.addAll(listOf("", "")); correct.add(0) }) }
            quizzes.add(q); current = q; renderList(); renderEditor()
        }, lp(MATCH, WRAP).apply { bottomMargin = a.dp(8) })
        list.addView(a.btn("folder_open", L.t("openTestFile")) {
            a.pickFile { uri ->
                try {
                    val text = a.contentResolver.openInputStream(uri)!!.use { it.readBytes().toString(Charsets.UTF_8) }
                    val q = QuizStore.import(text)
                    quizzes = QuizStore.loadAll().toMutableList(); current = quizzes.firstOrNull { it.id == q.id }
                    renderList(); renderEditor(); a.toast(L.t("testImported"))
                } catch (e: Exception) { Dlg.info(a, L.t("openError") + "\n" + e.message) }
            }
        }, lp(MATCH, WRAP).apply { bottomMargin = a.dp(16) })
        for (q in quizzes) {
            val sel = q === current
            val b = a.btn("quiz", q.title.ifBlank { L.t("untitledTest") }, selected = sel) { saveCurrent(silent = true); current = q; renderList(); renderEditor() }
            b.gravity = Gravity.START or Gravity.CENTER_VERTICAL
            list.addView(b, lp(MATCH, WRAP).apply { bottomMargin = a.dp(6) })
        }
    }

    private fun field(value: String, hint: String, size: Float = 20f, multi: Boolean = false, onChange: (String) -> Unit): EditText = EditText(a).apply {
        setText(value); this.hint = hint; textSize = size; setTextColor(Color.WHITE); setHintTextColor(Th.muted)
        background = round(Color.rgb(0x1B, 0x1F, 0x27), a.dp(12).toFloat())
        setPadding(a.dp(12), a.dp(10), a.dp(12), a.dp(10))
        inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_SENTENCES or (if (multi) InputType.TYPE_TEXT_FLAG_MULTI_LINE else 0)
        addTextChangedListener(object : TextWatcher {
            override fun beforeTextChanged(s: CharSequence?, st: Int, c: Int, af: Int) {}
            override fun onTextChanged(s: CharSequence?, st: Int, b: Int, c: Int) {}
            override fun afterTextChanged(s: Editable?) { onChange(s?.toString() ?: "") }
        })
    }

    private fun renderEditor() {
        editor.removeAllViews()
        val q = current ?: run { editor.addView(a.text(L.t("needQuestions"), 20f, Th.muted)); return }
        editor.addView(a.text(L.t("testTitle"), 16f, Th.muted))
        editor.addView(field(q.title, L.t("testTitle"), 24f) { q.title = it }, lp(MATCH, WRAP))
        val opts = FlowLayout(a).apply { setPadding(0, a.dp(10), 0, a.dp(6)) }
        opts.addView(a.btn(if (q.showScoreToStudent) "check_box" else "check_box_outline_blank", L.t("showScore"), size = 16f) { q.showScoreToStudent = !q.showScoreToStudent; renderEditor() })
        opts.addView(a.btn(if (q.shuffle) "check_box" else "check_box_outline_blank", L.t("shuffle"), size = 16f) { q.shuffle = !q.shuffle; renderEditor() })
        editor.addView(opts)
        q.questions.forEachIndexed { i, qu -> editor.addView(questionCard(q, qu, i), lp(MATCH, WRAP).apply { bottomMargin = a.dp(12) }) }
        val acts = FlowLayout(a).apply { setPadding(0, a.dp(8), 0, a.dp(40)) }
        acts.addView(a.btn("add", L.t("addQuestion")) { q.questions.add(Question().apply { options.addAll(listOf("", "")); correct.add(0) }); renderEditor() })
        acts.addView(a.btn("play_arrow", L.t("startTest"), primary = true) { start(q) })
        acts.addView(a.btn("save", L.t("save")) { saveCurrent() })
        acts.addView(a.btn("file_download", L.t("saveTestFile")) {
            saveCurrent(silent = true)
            a.createFile(safe(q.title) + ".mkttest", "application/octet-stream") { uri ->
                try { a.contentResolver.openOutputStream(uri, "wt")!!.use { it.write(QuizStore.export(q).toByteArray()) }; a.toast(L.t("saved")) }
                catch (e: Exception) { Dlg.info(a, L.t("saveError") + "\n" + e.message) }
            }
        })
        acts.addView(a.btn("delete", L.t("deleteTest"), danger = true) {
            Dlg.confirm(a, L.t("deleteTest") + " «" + q.title + "»?") { QuizStore.delete(q); quizzes.remove(q); current = quizzes.firstOrNull(); renderList(); renderEditor() }
        })
        editor.addView(acts)
    }

    private fun questionCard(quiz: QuizData, q: Question, i: Int): View {
        val card = a.column()
        card.background = round(Th.card, a.dp(22).toFloat())
        card.setPadding(a.dp(16), a.dp(14), a.dp(16), a.dp(14))
        card.addView(a.row(a.text("${L.t("question")} ${i + 1}", 18f, Th.fg, true).apply { layoutParams = lp(0, WRAP, 1f) },
            a.btn("delete", null) { quiz.questions.removeAt(i); renderEditor() }))
        card.addView(field(q.text, L.t("question"), 20f, true) { q.text = it }, lp(MATCH, WRAP).apply { topMargin = a.dp(6) })
        val types = FlowLayout(a).apply { setPadding(0, a.dp(10), 0, a.dp(6)) }
        for ((t, key) in listOf(QType.Single to "qtSingle", QType.Multiple to "qtMultiple", QType.TrueFalse to "qtTrueFalse", QType.Short to "qtShort")) {
            types.addView(a.btn(null, L.t(key), selected = q.type == t, size = 15f) {
                q.type = t
                if (t == QType.TrueFalse) { q.correct.clear(); q.correct.add(0) }
                if ((t == QType.Single || t == QType.Multiple) && q.options.size < 2) { q.options.clear(); q.options.addAll(listOf("", "")) }
                if (t == QType.Single && q.correct.size != 1) { q.correct.clear(); q.correct.add(0) }
                renderEditor()
            })
        }
        card.addView(types)
        when (q.type) {
            QType.Single, QType.Multiple -> {
                card.addView(a.text(L.t("optionsHint"), 15f, Th.muted))
                q.options.forEachIndexed { k, o ->
                    val on = k in q.correct
                    val mark = a.icon(if (q.type == QType.Single) (if (on) "radio_button_checked" else "radio_button_unchecked") else (if (on) "check_box" else "check_box_outline_blank"), 32f, if (on) Th.ok else Th.muted)
                    mark.setPadding(a.dp(6), a.dp(6), a.dp(10), a.dp(6))
                    mark.setOnClickListener {
                        if (q.type == QType.Single) { q.correct.clear(); q.correct.add(k) } else if (on) q.correct.remove(k) else q.correct.add(k)
                        renderEditor()
                    }
                    val f = field(o, "${k + 1}", 18f) { q.options[k] = it }
                    val del = a.icon("close", 24f, Th.muted).apply { setPadding(a.dp(10), a.dp(6), a.dp(6), a.dp(6)) }
                    del.setOnClickListener {
                        if (q.options.size <= 2) return@setOnClickListener
                        q.options.removeAt(k)
                        val nc = q.correct.filter { it != k }.map { if (it > k) it - 1 else it }
                        q.correct.clear(); q.correct.addAll(nc)
                        if (q.correct.isEmpty() && q.type == QType.Single) q.correct.add(0)
                        renderEditor()
                    }
                    card.addView(a.row(mark, f.apply { layoutParams = lp(0, WRAP, 1f) }, del), lp(MATCH, WRAP).apply { topMargin = a.dp(6) })
                }
                if (q.options.size < 8) card.addView(a.btn("add", L.t("addOption"), size = 15f) { q.options.add(""); renderEditor() }.apply { margins(0, 8, 0, 0) }, lp(WRAP, WRAP))
            }
            QType.TrueFalse -> {
                card.addView(a.text(L.t("correctAnswer"), 15f, Th.muted))
                val r = FlowLayout(a)
                r.addView(a.btn(null, L.t("true"), selected = q.correct.firstOrNull() == 0) { q.correct.clear(); q.correct.add(0); renderEditor() })
                r.addView(a.btn(null, L.t("false"), selected = q.correct.firstOrNull() == 1) { q.correct.clear(); q.correct.add(1); renderEditor() })
                card.addView(r)
            }
            QType.Short -> {
                card.addView(a.text(L.t("shortHint"), 15f, Th.muted))
                card.addView(field(q.correctText, L.t("correctAnswer"), 18f) { q.correctText = it }, lp(MATCH, WRAP))
            }
        }
        return card
    }

    private fun safe(s: String) = s.replace(Regex("[\\\\/:*?\"<>|]"), "_").ifBlank { "test" }

    private fun saveCurrent(silent: Boolean = false) {
        val q = current ?: return
        try { QuizStore.save(q); if (!silent) a.toast(L.t("saved")) } catch (e: Exception) { if (!silent) Dlg.info(a, L.t("saveError") + "\n" + e.message) }
        if (!silent) renderList()
    }

    private fun incomplete(q: Question) = q.text.isBlank() ||
        (q.type == QType.Short && q.correctText.isBlank()) ||
        ((q.type == QType.Single || q.type == QType.Multiple) && (q.options.count { it.isNotBlank() } < 2 || q.correct.isEmpty() || q.correct.any { it >= q.options.size || q.options[it].isBlank() }))

    private fun start(q: QuizData) {
        if (q.questions.isEmpty()) { Dlg.info(a, L.t("needQuestions")); return }
        val bad = q.questions.indexOfFirst { incomplete(it) }
        if (bad >= 0) { Dlg.info(a, L.t("questionIncomplete").replace("{0}", (bad + 1).toString())); return }
        saveCurrent(silent = true)
        QuizRunScreen(a, q).show()
    }
}

/** Идущий тест: QR-код, кто ответил, результаты по вопросам и оценки. */
class QuizRunScreen(private val a: MainActivity, private val quiz: QuizData) : Screen(a, quiz.title) {
    private val students = LinkedHashMap<String, StudentResult>()
    @Volatile private var open = true
    private var showResults = false
    private val rightCol = a.column()
    private val actions = FlowLayout(a)
    private var server: MiniHttp? = null
    private val lock = Any()

    init {
        val left = JoinPanel(a, { server?.let { "http://${Net.localIp()}:${it.port}/" } ?: "" }, L.t("joinHint"), { server?.port ?: 0 })
        val rightScroll = ScrollView(a).apply { addView(rightCol) }
        val main0 = a.row(gravity = Gravity.TOP)
        main0.addView(ScrollView(a).apply { addView(left) }, lp(a.dp(460), MATCH))
        main0.addView(rightScroll, lp(0, MATCH, 1f).apply { leftMargin = a.dp(24) })
        val root = a.column()
        root.addView(main0, lp(MATCH, 0, 1f))
        root.addView(actions, lp(MATCH, WRAP).apply { topMargin = a.dp(10) })
        setBody(root)
        try {
            server = MiniHttp(intArrayOf(8090, 8091, 8092, 8093, 8180, 8280)) { m, p, b -> route(m, p, b) }.also { it.start() }
        } catch (e: Exception) {
            left.addView(a.text(L.t("serverError") + "\n" + e.message, 20f, Color.rgb(0xFF, 0x70, 0x43)))
        }
        left.render()
        onClose = { server?.stop() }
        renderActions(); render()
    }

    private fun renderActions() {
        actions.removeAllViews()
        actions.addView(a.btn("bar_chart", L.t("showResults"), selected = showResults) { showResults = !showResults; renderActions(); render() })
        actions.addView(a.btn(if (open) "lock" else "lock_open", L.t(if (open) "closeTest" else "reopenTest"), selected = !open) { open = !open; renderActions() })
        actions.addView(a.btn("table_view", L.t("exportResults")) { export() })
    }

    private fun snapshot(): List<StudentResult> = synchronized(lock) { students.values.toList() }

    private fun route(method: String, path: String, body: String): Resp {
        val p = path.substringBefore('?')
        if (method == "GET" && (p == "/" || p == "/index.html")) return Resp.html(a.assets.open("student.html").readBytes())
        if (method == "GET" && p == "/api/quiz") {
            val qs = JSONArray()
            quiz.questions.forEachIndexed { i, q -> qs.put(JSONObject().put("index", i).put("text", q.text).put("type", q.type.name).put("options", JSONArray(q.options))) }
            return Resp.json(JSONObject().put("title", quiz.title).put("lang", L.lang).put("open", open).put("shuffle", quiz.shuffle).put("questions", qs).toString())
        }
        if (method == "POST" && p == "/api/join") {
            var name = JSONObject(body).optString("name").trim()
            if (name.isEmpty()) return Resp.bad()
            if (name.length > 60) name = name.take(60)
            if (!open) return Resp.json("{\"closed\":true}")
            val r: StudentResult
            synchronized(lock) {
                if (students.size >= 300) return Resp.bad()
                r = StudentResult(UUID.randomUUID().toString().replace("-", ""), name)
                students[r.id] = r
            }
            changed()
            return Resp.json(JSONObject().put("id", r.id).toString())
        }
        if (method == "POST" && p == "/api/submit") {
            val o = JSONObject(body)
            val total = quiz.questions.size
            synchronized(lock) {
                val r = students[o.optString("id")] ?: return Resp.bad()
                if (r.finished != null) return Resp.json(JSONObject().put("score", r.score).put("total", total).put("show", quiz.showScoreToStudent).toString())
                if (!open) return Resp.json("{\"closed\":true}")
                val ans = HashMap<Int, StudentAnswer>()
                o.optJSONObject("answers")?.let { m ->
                    for (k in m.keys()) {
                        val idx = k.toIntOrNull() ?: continue
                        if (idx < 0 || idx >= total) continue
                        val av = m.optJSONObject(k)
                        val ch = ArrayList<Int>(); av?.optJSONArray("choices")?.let { c -> for (j in 0 until c.length()) ch.add(c.optInt(j)) }
                        ans[idx] = StudentAnswer(ch, av?.optString("text") ?: "")
                    }
                }
                r.answers = ans
                r.score = quiz.questions.indices.count { quiz.questions[it].isCorrect(ans[it]) }
                r.finished = System.currentTimeMillis()
                changed()
                return Resp.json(JSONObject().put("score", r.score).put("total", total).put("show", quiz.showScoreToStudent).toString())
            }
        }
        return Resp.notFound()
    }

    private var pending = false
    private fun changed() {
        if (pending) return
        pending = true
        main.postDelayed({ pending = false; render() }, 400)
    }

    private fun render() {
        rightCol.removeAllViews()
        val results = snapshot()
        val finished = results.count { it.finished != null }
        rightCol.addView(a.text(L.t("answeredCount").replace("{0}", finished.toString()).replace("{1}", results.size.toString()), 24f, Th.fg, true).apply { setPadding(0, 0, 0, a.dp(10)) })
        if (!showResults) {
            // Кто подключился и кто уже ответил (без оценок, чтобы не стыдить учеников)
            val wrap = FlowLayout(a)
            for (r in results.sortedBy { it.joined }) {
                val done = r.finished != null
                val chip = a.row(a.icon(if (done) "check_circle" else "hourglass_empty", 20f, if (done) Color.rgb(0x90, 0xEE, 0x90) else Th.muted), a.text(r.name, 20f).apply { setPadding(a.dp(8), 0, 0, 0) })
                chip.background = round(if (done) Color.rgb(0x24, 0x4A, 0x2C) else Th.card, a.dp(10).toFloat())
                chip.setPadding(a.dp(14), a.dp(10), a.dp(14), a.dp(10))
                wrap.addView(chip)
            }
            rightCol.addView(wrap)
            return
        }
        val done = results.filter { it.finished != null }
        val total = quiz.questions.size
        quiz.questions.forEachIndexed { i, q ->
            val card = a.column()
            card.background = round(Th.card, a.dp(24).toFloat()); card.setPadding(a.dp(16), a.dp(16), a.dp(16), a.dp(16))
            val correct = done.count { q.isCorrect(it.answers[i]) }
            val pct = if (done.isEmpty()) 0.0 else 100.0 * correct / done.size
            card.addView(a.text("${i + 1}. ${q.text}", 20f, Th.fg, true))
            card.addView(a.text(L.t("correctPct").replace("{0}", String.format("%.0f", pct)), 17f,
                if (pct >= 70) Color.rgb(0x90, 0xEE, 0x90) else if (pct >= 40) Color.rgb(0xF0, 0xE6, 0x8C) else Color.rgb(0xFA, 0x80, 0x72)))
            if (q.type != QType.Short) {
                val opts = if (q.type == QType.TrueFalse) listOf(L.t("true"), L.t("false")) else q.options
                opts.forEachIndexed { k, o ->
                    val cnt = done.count { r -> r.answers[i]?.choices?.contains(k) == true }
                    val w = if (done.isEmpty()) 0f else cnt.toFloat() / done.size
                    val right0 = k in q.correct
                    val track = FrameLayout(a).apply { background = round(Color.rgb(0x3A, 0x42, 0x50), a.dp(6).toFloat()) }
                    val fill = View(a).apply { background = round(if (right0) Color.rgb(0x2E, 0x7D, 0x32) else Color.rgb(0x5C, 0x6B, 0x80), a.dp(6).toFloat()) }
                    track.addView(fill, FrameLayout.LayoutParams(0, MATCH))
                    track.addOnLayoutChangeListener { v, _, _, _, _, _, _, _, _ -> val lpF = fill.layoutParams; val nw = (v.width * w).toInt(); if (lpF.width != nw) { lpF.width = nw; fill.post { fill.layoutParams = lpF } } }
                    val label = a.text(o, 17f, Th.fg, right0).apply { maxLines = 1 }
                    card.addView(a.row(label.apply { layoutParams = lp(a.dp(260), WRAP) }, track.apply { layoutParams = lp(0, a.dp(26), 1f).apply { setMargins(a.dp(8), 0, a.dp(8), 0) } },
                        a.text(cnt.toString(), 17f).apply { layoutParams = lp(a.dp(50), WRAP) }), lp(MATCH, WRAP).apply { topMargin = a.dp(6) })
                }
            }
            rightCol.addView(card, lp(MATCH, WRAP).apply { bottomMargin = a.dp(10) })
        }
        val table = a.column()
        table.background = round(Th.card, a.dp(24).toFloat()); table.setPadding(a.dp(16), a.dp(16), a.dp(16), a.dp(16))
        fun rowOf(n: String, s: String, g: String, bold: Boolean) = a.row(a.text(n, 19f, Th.fg, bold).apply { layoutParams = lp(0, WRAP, 1f) },
            a.text(s, 19f, Th.fg, bold).apply { layoutParams = lp(a.dp(140), WRAP) }, a.text(g, 19f, Th.fg, true).apply { layoutParams = lp(a.dp(110), WRAP) }).apply { setPadding(0, a.dp(6), 0, a.dp(6)) }
        table.addView(rowOf(L.t("qStudent"), L.t("qScore"), L.t("qGrade"), true))
        for (r in done.sortedBy { it.name.lowercase() }) table.addView(rowOf(r.name, "${r.score} / $total", Grading.grade(r.score, total).toString(), false))
        rightCol.addView(table, lp(MATCH, WRAP).apply { bottomMargin = a.dp(20) })
    }

    private fun export() {
        val results = snapshot().filter { it.finished != null }
        val name = quiz.title.replace(Regex("[\\\\/:*?\"<>|]"), "_") + " " + SimpleDateFormat("yyyy-MM-dd HH-mm", Locale.US).format(Date()) + ".csv"
        a.createFile(name, "text/csv") { uri ->
            try { a.contentResolver.openOutputStream(uri, "wt")!!.use { it.write(QuizStore.csv(quiz, results).toByteArray()) }; a.toast(L.t("saved")) }
            catch (e: Exception) { Dlg.info(a, L.t("saveError") + "\n" + e.message) }
        }
    }
}

/** Как подключиться: QR-код страницы, кнопка своей точки доступа Wi-Fi. */
class JoinPanel(private val a: MainActivity, private val url: () -> String, hint: String?, private val port: () -> Int = { 0 }) : LinearLayout(a) {
    private val content = a.column()
    private val remoteBtn = FrameLayout(a)
    private var remoteBusy = false
    private val note = a.text("", 15f, Color.rgb(0xFF, 0xB7, 0x4D))
    private val hotspotBtn = FrameLayout(a)
    private var busy = false

    init {
        orientation = VERTICAL
        addView(content)
        addView(hotspotBtn, lp(WRAP, WRAP).apply { topMargin = a.dp(12) })
        addView(remoteBtn, lp(WRAP, WRAP).apply { topMargin = a.dp(8) })
        addView(note)
        if (hint != null) addView(a.text(hint, 17f, Color.rgb(0xB8, 0xC0, 0xCC)).apply { setPadding(0, a.dp(8), 0, 0) })
        // Нет сети — сразу предлагаем свою точку доступа
        post { if (!Hotspot.active && !Net.hasLocalNetwork() && Hotspot.supported) toggle() }
    }

    private fun toggle() {
        if (busy) return
        if (Hotspot.active) { Hotspot.stop(); note.text = ""; render(); return }
        val perms = Hotspot.needsPermission(a)
        if (perms.isNotEmpty()) { a.requestPermissions(perms, 77); note.text = L.t("hotspotPermission"); return }
        busy = true; note.text = L.t("hotspotStarting")
        Hotspot.start(a) { err ->
            busy = false
            note.text = if (err == null) "" else L.t("hotspotFailed") + " ($err)"
            render()
        }
    }

    /** Доступ из дома: ссылка через интернет (туннель Cloudflare). */
    private fun toggleRemote() {
        if (remoteBusy) return
        if (RemoteTunnel.url != null) { RemoteTunnel.stop(); note.text = ""; render(); return }
        val p = port()
        if (p <= 0) return
        remoteBusy = true; note.text = L.t("hotspotStarting"); render()
        RemoteTunnel.start(a, p) { u, err ->
            remoteBusy = false
            note.text = if (u != null) "" else L.t("remoteFailed") + (if (err != null) " ($err)" else "")
            render()
        }
    }

    override fun onDetachedFromWindow() { super.onDetachedFromWindow(); RemoteTunnel.stop() }

    fun render() {
        content.removeAllViews()
        hotspotBtn.removeAllViews()
        remoteBtn.removeAllViews()
        if (port() > 0 && RemoteTunnel.available(a)) remoteBtn.addView(a.btn("public", L.t(if (RemoteTunnel.url != null) "remoteOn" else "remoteOff"), selected = RemoteTunnel.url != null) { toggleRemote() })
        RemoteTunnel.url?.let { remote ->
            content.addView(a.text(L.t("remoteTitle"), 18f, Color.WHITE, true).apply { setPadding(0, 0, 0, a.dp(8)) })
            content.addView(qrBox(remote, a.dp(300)))
            content.addView(a.text(remote, 22f, Color.WHITE, true).apply { setPadding(0, a.dp(12), 0, 0); setTextIsSelectable(true) })
            content.addView(a.btn("content_copy", L.t("copy")) {
                (a.getSystemService(android.content.Context.CLIPBOARD_SERVICE) as android.content.ClipboardManager)
                    .setPrimaryClip(android.content.ClipData.newPlainText("url", remote))
                Dlg.toast(a, L.t("copied"))
            }, lp(WRAP, WRAP).apply { topMargin = a.dp(8) })
            content.addView(a.text(L.t("remoteHint"), 15f, Color.rgb(0xB8, 0xC0, 0xCC)).apply { setPadding(0, a.dp(8), 0, a.dp(16)) })
        }
        if (Hotspot.supported) hotspotBtn.addView(a.btn("wifi_tethering", L.t(if (Hotspot.active) "hotspotOn" else "hotspotOff"), selected = Hotspot.active) { toggle() })
        val u = url()
        if (Hotspot.active) {
            val s = a.dp(220)
            content.addView(step("1. " + L.t("hotspotStep1"), Hotspot.wifiQr, s, "${Hotspot.ssid}\n${L.t("hotspotPass")}: ${Hotspot.password}"))
            content.addView(step("2. " + L.t("hotspotStep2"), u, s, u), lp(WRAP, WRAP).apply { topMargin = a.dp(14) })
        } else {
            content.addView(qrBox(u, a.dp(380)))
            content.addView(a.text(u, 28f, Color.WHITE, true).apply { setPadding(0, a.dp(14), 0, 0); setTextIsSelectable(true) })
        }
    }

    private fun step(title: String, qr: String, size: Int, caption: String) = a.column(
        a.text(title, 18f, Color.WHITE, true).apply { setPadding(0, 0, 0, a.dp(8)) },
        qrBox(qr, size),
        a.text(caption, 18f, Color.WHITE, true).apply { setPadding(0, a.dp(10), 0, 0) })

    private fun qrBox(text: String, size: Int): View = FrameLayout(a).apply {
        background = round(Color.WHITE, a.dp(26).toFloat())
        setPadding(a.dp(12), a.dp(12), a.dp(12), a.dp(12))
        if (text.isNotEmpty()) addView(ImageView(a).apply { setImageBitmap(Net.qr(text, size)) }, FrameLayout.LayoutParams(size, size))
        layoutParams = lp(WRAP, WRAP)
    }
}
