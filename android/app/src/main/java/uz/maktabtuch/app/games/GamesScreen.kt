package uz.maktabtuch.app.games

import android.animation.ValueAnimator
import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.DashPathEffect
import android.graphics.Paint
import android.graphics.RadialGradient
import android.graphics.RectF
import android.graphics.Shader
import android.graphics.Typeface
import android.os.SystemClock
import android.text.InputType
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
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
import uz.maktabtuch.app.lp
import uz.maktabtuch.app.main
import uz.maktabtuch.app.round
import uz.maktabtuch.app.row
import uz.maktabtuch.app.text
import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.min
import kotlin.math.sign
import kotlin.math.sin
import kotlin.random.Random

/**
 * Игры на скорость: до четырёх учеников у доски одновременно, у каждого своя часть экрана.
 * Касания обрабатываются сразу при нажатии, поэтому ученики могут нажимать одновременно.
 */
class GamesScreen(private val a: MainActivity) : Screen(a, L.t("games")) {
    private val playerColors = intArrayOf(Color.rgb(0x1E, 0x88, 0xE5), Color.rgb(0xFB, 0x8C, 0x00), Color.rgb(0x43, 0xA0, 0x47), Color.rgb(0x8E, 0x24, 0xAA))
    private val gameList = listOf("gMath" to "➕", "gCompare" to "⚖", "gOdd" to "✱", "gCount" to "●", "gLetter" to "Аа", "gSequence" to "…",
        "gAlgebra" to "x²", "gPhys" to "⚡", "gChem" to "⚗")

    private var game = "gMath"
    private var theme = "classic" // classic, basket, race
    private var custom = listOf<CustomGame>()
    private val currentCustom get() = if (game.startsWith("custom:")) custom.firstOrNull { "custom:" + it.id == game } else null
    private val gameTitle get() = currentCustom?.title ?: L.t(game)
    private var players = 2
    private var seconds = 60
    private var level = 1
    private val names = arrayOf("", "", "", "")
    private val chars = intArrayOf(0, 1, 2, 3)
    private var running = false
    private var tick: Runnable? = null
    private var zones = ArrayList<Zone>()
    private var shared = ArrayList<GameTask>()
    private var sharedIndex = -1
    private var sharedQuestion: FitText? = null
    private var clock: TextView? = null
    private var track: TrackView? = null
    private val raceTarget get() = if (currentCustom != null) max(1, shared.size) else max(5, seconds / 6)

    init {
        onClose = { stopTimers() }
        showSetup()
    }

    private fun stopTimers() { running = false; tick?.let { main.removeCallbacks(it) }; track?.stop() }

    private fun playerName(i: Int) = names[i].ifBlank { L.t("gPlayer") + " " + (i + 1) }

    fun importText(text: String) {
        try { val g = CustomGames.import(text); game = "custom:" + g.id; showSetup() }
        catch (e: Exception) { Dlg.info(a, L.t("openError") + "\n" + e.message) }
    }

    // =====================================================================
    //  Выбор игры
    // =====================================================================

    private fun showSetup() {
        stopTimers()
        titleView.text = L.t("games")
        header.visibility = View.VISIBLE
        custom = CustomGames.loadAll()
        if (game.startsWith("custom:") && currentCustom == null) game = "gMath"
        val list = a.column()
        val tiles = grid3()
        for ((key, glyph) in gameList) tiles.addView(card(key, glyph, L.t(key), L.t(key + "Desc")))
        list.addView(tiles)
        list.addView(a.text(L.t("gMyGames"), 24f, Th.fg, true).apply { setPadding(a.dp(8), a.dp(14), 0, a.dp(4)) })
        val mine = grid3()
        for (g in custom) {
            val glyph = CustomGames.templates.firstOrNull { it.first == g.template }?.second ?: "?"
            mine.addView(card("custom:" + g.id, glyph, g.title, L.t("gT_" + g.template)))
        }
        mine.addView(card("", "+", L.t("gCreate"), L.t("gCreateDesc")) { editCustom(CustomGame()) })
        list.addView(mine)
        currentCustom?.let { cg ->
            val acts = FlowLayout(a).apply { setPadding(a.dp(8), a.dp(4), 0, 0) }
            acts.addView(a.btn("edit", L.t("gEdit")) { editCustom(cg) })
            acts.addView(a.btn("file_download", L.t("saveTestFile")) {
                a.createFile(cg.title.replace(Regex("[\\\\/:*?\"<>|]"), "_") + ".mktgame", "application/octet-stream") { uri ->
                    try { a.contentResolver.openOutputStream(uri, "wt")!!.use { it.write(CustomGames.export(cg).toByteArray()) }; a.toast(L.t("saved")) }
                    catch (e: Exception) { Dlg.info(a, L.t("saveError") + "\n" + e.message) }
                }
            })
            acts.addView(a.btn("delete", L.t("delete"), danger = true) { Dlg.confirm(a, L.t("delete") + " «" + cg.title + "»?") { CustomGames.delete(cg); game = "gMath"; showSetup() } })
            list.addView(acts)
        }
        list.addView(a.btn("folder_open", L.t("gOpenFile")) {
            a.pickFile { uri -> try { importText(a.contentResolver.openInputStream(uri)!!.use { it.readBytes().toString(Charsets.UTF_8) }) } catch (e: Exception) { Dlg.info(a, L.t("openError") + "\n" + e.message) } }
        }, lp(WRAP, WRAP).apply { setMargins(a.dp(8), a.dp(10), 0, a.dp(10)) })

        val settings = FlowLayout(a).apply { setPadding(0, a.dp(12), 0, 0) }
        fun group(title: String, items: List<Triple<String, Boolean, () -> Unit>>) {
            settings.addView(a.text(title, 18f, Th.muted).apply { setPadding(a.dp(12), a.dp(14), a.dp(4), 0) })
            for ((t, on, set) in items) settings.addView(a.btn(null, t, selected = on, size = 17f) { set(); showSetup() })
        }
        group(L.t("gPlayers"), (1..4).map { n -> Triple(n.toString(), players == n) { players = n } })
        group(L.t("gTime"), listOf(30, 60, 90).map { s -> Triple("$s " + L.t("gSec"), seconds == s) { seconds = s } })
        group(L.t("gLevel"), listOf(1 to "gLevel1", 2 to "gLevel2").map { (lv, k) -> Triple(L.t(k), level == lv) { level = lv } })
        group(L.t("gTheme"), listOf("classic" to "gThClassic", "basket" to "gThBasket", "race" to "gThRace").map { (t, k) -> Triple(L.t(k), theme == t) { theme = t } })
        settings.addView(a.btn(null, L.t("gNames")) { editNames(0) })
        settings.addView(a.btn("play_arrow", L.t("gStart"), primary = true) { showCharacterPick() })

        val root = a.column()
        root.addView(ScrollView(a).apply { addView(list) }, lp(MATCH, 0, 1f))
        root.addView(settings, lp(MATCH, WRAP))
        setBody(root)
    }

    private fun grid3() = FlowLayout(a, a.dp(12))

    private fun card(key: String, glyph: String, title: String, desc: String, onTap: (() -> Unit)? = null): View {
        val sel = key.isNotEmpty() && game == key
        val w = ((a.resources.displayMetrics.widthPixels - a.dp(80)) / 3).coerceAtMost(a.dp(460))
        val c = a.column(
            a.text(glyph, 40f, Color.WHITE, true).apply { gravity = Gravity.CENTER },
            a.text(title, 24f, Color.WHITE, true).apply { gravity = Gravity.CENTER; maxLines = 1; ellipsize = android.text.TextUtils.TruncateAt.END; setPadding(0, a.dp(6), 0, a.dp(4)) },
            a.text(desc, 16f, if (sel) Color.WHITE else Th.muted).apply { gravity = Gravity.CENTER; maxLines = 3 })
        c.gravity = Gravity.CENTER
        c.setPadding(a.dp(16), a.dp(16), a.dp(16), a.dp(16))
        c.background = round(if (sel) Th.accent else Th.card, a.dp(28).toFloat())
        c.layoutParams = android.view.ViewGroup.MarginLayoutParams(w, a.dp(170))
        c.setOnClickListener { if (onTap != null) onTap() else { game = key; showSetup() } }
        return c
    }

    private fun editNames(i: Int) {
        if (i >= players) return
        Dlg.prompt(a, L.t("gNameOf") + " " + (i + 1), names[i]) { s -> names[i] = s.trim(); editNames(i + 1) }
    }

    private fun editCustom(g: CustomGame) {
        val scr = Screen(a, L.t("gEditor"))
        fun edit(v: String, size: Float, multi: Boolean) = EditText(a).apply {
            setText(v); textSize = size; setTextColor(Color.WHITE)
            background = round(Color.rgb(0x1B, 0x1F, 0x27), a.dp(12).toFloat()); setPadding(a.dp(12), a.dp(10), a.dp(12), a.dp(10))
            inputType = InputType.TYPE_CLASS_TEXT or (if (multi) InputType.TYPE_TEXT_FLAG_MULTI_LINE else 0)
            if (multi) { gravity = Gravity.TOP or Gravity.START; minLines = 8 }
        }
        val title = edit(g.title, 24f, false)
        val body = edit(g.text, 20f, true)
        val hint = a.text("", 17f, Th.muted)
        val count = a.text("", 17f, Th.muted).apply { setPadding(a.dp(12), 0, 0, 0) }
        val templates = FlowLayout(a)
        var tpl = g.template
        fun updateCount() { count.text = L.t("gTasksCount") + ": " + CustomGames.countTasks(CustomGame().apply { template = tpl; text = body.text.toString() }) }
        fun renderTemplates() {
            templates.removeAllViews()
            for ((k, glyph) in CustomGames.templates) templates.addView(a.btn(null, glyph + "  " + L.t("gT_$k"), selected = tpl == k, size = 16f) { tpl = k; renderTemplates() })
            hint.text = L.t("gH_$tpl")
            updateCount()
        }
        body.addTextChangedListener(object : android.text.TextWatcher {
            override fun beforeTextChanged(s: CharSequence?, st: Int, c: Int, af: Int) {}
            override fun onTextChanged(s: CharSequence?, st: Int, b: Int, c: Int) {}
            override fun afterTextChanged(s: android.text.Editable?) = updateCount()
        })
        renderTemplates()
        val col = a.column(
            a.text(L.t("gGameTitle"), 17f, Th.muted), title,
            a.text(L.t("gTemplate"), 17f, Th.muted).apply { setPadding(0, a.dp(12), 0, a.dp(4)) }, templates, hint, body,
            a.row(a.btn("save", L.t("save"), primary = true) {
                g.title = title.text.toString().trim().ifBlank { L.t("gT_$tpl") }
                g.template = tpl; g.text = body.text.toString()
                if (CustomGames.countTasks(g) < 2) { Dlg.info(a, L.t("gTooFew")); return@btn }
                CustomGames.save(g); game = "custom:" + g.id; scr.dismiss(); showSetup()
            }, a.btn(null, L.t("gExample")) { body.setText(L.t("gEx_$tpl")) }.apply { (layoutParams as? LinearLayout.LayoutParams)?.leftMargin = a.dp(8) }, count).apply { setPadding(0, a.dp(12), 0, a.dp(30)) })
        body.layoutParams = lp(MATCH, WRAP).apply { topMargin = a.dp(8) }
        scr.scrollBody(col)
        scr.show()
    }

    // =====================================================================
    //  Выбор персонажей
    // =====================================================================

    private fun showCharacterPick() {
        header.visibility = View.GONE
        val root = a.column()
        root.addView(a.row(a.text(L.t("gPickChar"), 32f, Th.fg, true).apply { layoutParams = lp(0, WRAP, 1f) },
            a.btn("arrow_back", L.t("back")) { showSetup() }.apply { (layoutParams as? LinearLayout.LayoutParams)?.rightMargin = a.dp(10) },
            a.btn("play_arrow", L.t("gGo"), primary = true) { startGame() }), lp(MATCH, WRAP).apply { bottomMargin = a.dp(12) })
        val grid = a.row(gravity = Gravity.TOP)
        for (i in 0 until players) {
            val color = playerColors[i]
            val big = Characters.CharView(a, chars[i])
            val charName = a.text(L.t(Characters.keys[chars[i]]), 20f, Color.WHITE).apply { gravity = Gravity.CENTER }
            val col = a.column(a.text(playerName(i), 26f, Color.WHITE, true).apply { gravity = Gravity.CENTER })
            col.addView(big, lp(MATCH, a.dp(150)))
            col.addView(charName, lp(MATCH, WRAP).apply { bottomMargin = a.dp(8) })
            val choices = FlowLayout(a, a.dp(6))
            val cells = ArrayList<FrameLayout>()
            for (k in 0 until Characters.COUNT) {
                val cell = FrameLayout(a)
                cell.addView(Characters.CharView(a, k), FrameLayout.LayoutParams(a.dp(70), a.dp(70), Gravity.CENTER))
                cell.layoutParams = android.view.ViewGroup.MarginLayoutParams(a.dp(86), a.dp(86))
                cell.setOnTouchListener { _, e ->
                    if (e.actionMasked == MotionEvent.ACTION_DOWN) {
                        chars[i] = k; big.kind = k; big.invalidate(); charName.text = L.t(Characters.keys[k])
                        cells.forEachIndexed { n, c -> c.background = mark(n == k, color) }
                    }
                    true
                }
                cell.background = mark(k == chars[i], color)
                cells.add(cell); choices.addView(cell)
            }
            col.addView(choices)
            col.background = round(Color.argb(0x55, Color.red(color), Color.green(color), Color.blue(color)), a.dp(28).toFloat(), a.dp(3), color)
            col.setPadding(a.dp(12), a.dp(12), a.dp(12), a.dp(12))
            grid.addView(col, lp(0, MATCH, 1f).apply { setMargins(a.dp(6), 0, a.dp(6), 0) })
        }
        root.addView(grid, lp(MATCH, 0, 1f))
        setBody(root)
    }

    private fun mark(on: Boolean, color: Int) = if (on) round(Color.WHITE, a.dp(20).toFloat(), a.dp(3), color) else round(Color.argb(0x40, 0xFF, 0xFF, 0xFF), a.dp(20).toFloat())

    // =====================================================================
    //  Игра
    // =====================================================================

    private inner class Zone(val index: Int) {
        var score = 0
        val rnd = Random(SystemClock.uptimeMillis() + index * 7919)
        var task: GameTask? = null
        var locked = false
        lateinit var scoreText: TextView
        var question: FitText? = null
        lateinit var options: LinearLayout
        var court: CourtView? = null
        val tiles = ArrayList<View>()
    }

    private fun startGame() {
        header.visibility = View.GONE
        stopTimers()
        zones = ArrayList()
        val cg = currentCustom
        if (cg != null) {
            // Своя игра учителя: до 10 разных вопросов, один вопрос для всех сразу
            val r = Random.Default
            shared = ArrayList(); val seen = HashSet<String>()
            var k = 0
            while (k++ < 300 && shared.size < 10) {
                val t = CustomGames.makeTask(cg, r)
                val key = if (cg.template == "odd") t.options.sorted().joinToString("|") else t.prompt
                if (seen.add(key)) shared.add(t)
            }
            sharedIndex = -1
        }
        val root = a.column()
        val clockV = a.text("", 40f, Th.fg, true).apply { gravity = Gravity.CENTER }
        clock = clockV
        root.addView(a.row(a.text(gameTitle, 24f, Th.muted).apply { layoutParams = lp(0, WRAP, 1f) }, clockV.apply { layoutParams = lp(0, WRAP, 1f) },
            a.row(a.btn("stop", L.t("gStop"), danger = true) { finish() }, gravity = Gravity.END).apply { layoutParams = lp(0, WRAP, 1f) }), lp(MATCH, WRAP))
        if (cg != null) {
            val q = FitText(a, 64f).apply { background = round(Color.rgb(0xFA, 0xFB, 0xFD), a.dp(26).toFloat()) }
            sharedQuestion = q
            root.addView(q, lp(MATCH, a.dp(130)).apply { setMargins(a.dp(14), a.dp(4), a.dp(14), a.dp(4)) })
        } else sharedQuestion = null
        if (theme == "race") {
            val tv = TrackView(a, players, chars.copyOf(), playerColors) { raceTarget }
            track = tv
            root.addView(tv, lp(MATCH, a.dp(if (cg != null) 150 else 190)))
        } else track = null
        val grid = a.row(gravity = Gravity.TOP)
        for (i in 0 until players) {
            val z = Zone(i)
            val color = playerColors[i]
            val panel = a.column()
            z.scoreText = a.text("0", 40f, Color.WHITE, true)
            val head = a.row()
            head.addView(Characters.CharView(a, chars[i]), lp(a.dp(52), a.dp(52)).apply { rightMargin = a.dp(8) })
            head.addView(a.text(playerName(i), 26f, Color.WHITE, true).apply { maxLines = 1; layoutParams = lp(0, WRAP, 1f) })
            head.addView(z.scoreText)
            panel.addView(head, lp(MATCH, WRAP).apply { bottomMargin = a.dp(8) })
            if (theme == "basket") { val cv = CourtView(a, color); z.court = cv; panel.addView(cv, lp(MATCH, a.dp(120)).apply { bottomMargin = a.dp(8) }) }
            if (cg == null) {
                val q = FitText(a, 64f).apply { background = round(Color.rgb(0xFA, 0xFB, 0xFD), a.dp(24).toFloat()) }
                z.question = q
                panel.addView(q, lp(MATCH, 0, 1f).apply { bottomMargin = a.dp(10) })
            }
            z.options = a.column()
            panel.addView(z.options, if (cg == null) lp(MATCH, a.dp(300)) else lp(MATCH, 0, 1f))
            panel.background = round(Color.argb(0x55, Color.red(color), Color.green(color), Color.blue(color)), a.dp(28).toFloat(), a.dp(3), color)
            panel.setPadding(a.dp(12), a.dp(12), a.dp(12), a.dp(12))
            grid.addView(panel, lp(0, MATCH, 1f).apply { setMargins(a.dp(6), a.dp(6), a.dp(6), a.dp(6)) })
            zones.add(z)
        }
        root.addView(grid, lp(MATCH, 0, 1f))
        setBody(root)
        running = true
        if (cg != null) { nextShared(); return }
        zones.forEach { nextTask(it) }
        val end = SystemClock.elapsedRealtime() + seconds * 1000L
        val t = object : Runnable {
            override fun run() {
                if (!running) return
                val left = end - SystemClock.elapsedRealtime()
                if (left <= 0) { finish(); return }
                clockV.text = ((left + 999) / 1000).toString()
                clockV.setTextColor(if (left <= 10_000) Color.rgb(0xEF, 0x53, 0x50) else Th.fg)
                main.postDelayed(this, 200)
            }
        }
        tick = t
        main.post(t)
    }

    private fun nextTask(z: Zone) {
        val cg = currentCustom
        val t = if (cg != null) CustomGames.makeTask(cg, z.rnd) else GameTasks.make(game, level, z.rnd, L.lang)
        z.task = t; z.locked = false
        z.question?.set(t.prompt, t.dots)
        renderOptions(z, t)
    }

    private fun nextShared() {
        sharedIndex++
        if (sharedIndex >= shared.size) { finish(); return }
        val t = shared[sharedIndex]
        clock?.text = "${L.t("gQuestion")} ${sharedIndex + 1} / ${shared.size}"
        sharedQuestion?.set(t.prompt, t.dots)
        for (z in zones) { z.task = t; z.locked = false; renderOptions(z, t) }
    }

    @SuppressLint("ClickableViewAccessibility")
    private fun renderOptions(z: Zone, t: GameTask) {
        z.options.removeAllViews(); z.tiles.clear()
        val n = t.options.size
        val cols = if (n <= 3) n else 2
        val rows = (n + cols - 1) / cols
        for (r in 0 until rows) {
            val row = LinearLayout(a).apply { orientation = LinearLayout.HORIZONTAL }
            for (c in 0 until cols) {
                val idx = r * cols + c
                if (idx >= n) { row.addView(View(a), lp(0, MATCH, 1f)); continue }
                val tile = FitText(a, 52f, Color.WHITE).apply { set(t.options[idx], null); background = round(Color.rgb(0x2F, 0x35, 0x40), a.dp(26).toFloat()) }
                tile.setOnTouchListener { _, e -> if (e.actionMasked == MotionEvent.ACTION_DOWN) answer(z, idx, tile); true }
                z.tiles.add(tile)
                row.addView(tile, lp(0, MATCH, 1f).apply { setMargins(a.dp(5), a.dp(5), a.dp(5), a.dp(5)) })
            }
            z.options.addView(row, lp(MATCH, 0, 1f))
        }
    }

    private fun answer(z: Zone, idx: Int, tile: View) {
        val t = z.task ?: return
        if (z.locked || !running) return
        z.locked = true
        val ok = idx == t.correct
        tile.background = round(if (ok) Color.rgb(0x43, 0xA0, 0x47) else Color.rgb(0xE5, 0x39, 0x35), a.dp(26).toFloat())
        if (ok) { z.score += if (theme == "basket") 2 else 1; z.scoreText.text = z.score.toString() }
        z.court?.shoot(ok)
        track?.setScore(z.index, z.score)
        if (theme == "race" && ok && currentCustom == null && z.score >= raceTarget) main.postDelayed({ if (running) finish() }, 700)
        if (currentCustom != null && shared.isNotEmpty()) {
            if (ok) {
                // Очко получает первый, кто ответил верно; остальные ждут следующий вопрос
                zones.forEach { it.locked = true }
                sharedQuestion?.background = round(playerColors[z.index], a.dp(26).toFloat())
                main.postDelayed({ if (!running) return@postDelayed; sharedQuestion?.background = round(Color.rgb(0xFA, 0xFB, 0xFD), a.dp(26).toFloat()); nextShared() }, 1300)
            } else if (zones.all { it.locked }) {
                // Никто не ответил верно — показываем правильный ответ
                zones.forEach { o -> o.tiles.getOrNull(t.correct)?.background = round(Color.rgb(0x43, 0xA0, 0x47), a.dp(26).toFloat()) }
                main.postDelayed({ if (running) nextShared() }, 1800)
            }
            return
        }
        // После верного ответа — сразу следующее задание, после ошибки — короткая пауза
        main.postDelayed({ if (running) nextTask(z) }, if (ok) 250L else 900L)
    }

    private fun finish() {
        stopTimers()
        header.visibility = View.GONE
        val root = a.column().apply { gravity = Gravity.CENTER_HORIZONTAL }
        val best = zones.maxOfOrNull { it.score } ?: 0
        val winners = zones.filter { it.score == best && best > 0 }
        if (winners.isNotEmpty())
            root.addView(a.text((if (winners.size == 1) L.t("gWinner") else L.t("gDraw")) + ": " + winners.joinToString(", ") { playerName(it.index) }, 38f, Th.gold, true).apply { gravity = Gravity.CENTER })
        root.addView(a.text(L.t("gResults"), 44f, Th.fg, true).apply { gravity = Gravity.CENTER; setPadding(0, 0, 0, a.dp(20)) })
        val medals = listOf("🥇", "🥈", "🥉")
        var place = 0; var prev = Int.MIN_VALUE; var shown = 0
        for (z in zones.sortedByDescending { it.score }) {
            shown++
            if (z.score != prev) place = shown
            prev = z.score
            val color = playerColors[z.index]
            val row = a.row()
            row.addView(Characters.CharView(a, chars[z.index]), lp(a.dp(if (place == 1) 84 else 60), a.dp(if (place == 1) 84 else 60)).apply { rightMargin = a.dp(14) })
            row.addView(a.text("$place.  ${playerName(z.index)}  ${if (place <= 3) medals[place - 1] else ""}", 32f, Color.WHITE).apply { layoutParams = lp(0, WRAP, 1f) })
            row.addView(a.text(z.score.toString(), 40f, Color.WHITE, true))
            row.background = round(Color.argb(0x66, Color.red(color), Color.green(color), Color.blue(color)), a.dp(24).toFloat(), a.dp(2), color)
            row.setPadding(a.dp(20), a.dp(10), a.dp(20), a.dp(10))
            root.addView(row, lp(a.dp(620), WRAP).apply { setMargins(0, a.dp(6), 0, a.dp(6)) })
        }
        root.addView(a.row(a.btn("replay", L.t("gAgain"), primary = true) { startGame() },
            a.btn("apps", L.t("gOther")) { showSetup() }.apply { (layoutParams as? LinearLayout.LayoutParams)?.leftMargin = a.dp(10) },
            a.btn("close", L.t("close"), danger = true) { dismiss() }, gravity = Gravity.CENTER).apply { setPadding(0, a.dp(24), 0, 0) })
        for (i in 0 until (root.getChildAt(root.childCount - 1) as LinearLayout).childCount)
            ((root.getChildAt(root.childCount - 1) as LinearLayout).getChildAt(i).layoutParams as? LinearLayout.LayoutParams)?.setMargins(a.dp(6), 0, a.dp(6), 0)
        setBody(ScrollView(a).apply { addView(root, FrameLayout.LayoutParams(MATCH, WRAP)) })
    }
}

/** Текст или картинка с точками, которые уменьшаются, чтобы поместиться (как Viewbox в Windows-версии). */
class FitText(ctx: Context, private val maxSize: Float, private val color: Int = Color.rgb(0x1C, 0x24, 0x30)) : View(ctx) {
    private var text = ""
    private var dots: Dots? = null
    private val p = Paint(Paint.ANTI_ALIAS_FLAG).apply { typeface = Typeface.DEFAULT_BOLD; textAlign = Paint.Align.CENTER }

    fun set(t: String, d: Dots?) { text = t; dots = d; invalidate() }

    override fun onDraw(c: Canvas) {
        val w = width.toFloat(); val h = height.toFloat()
        val d = dots
        if (d != null) {
            // Точки «посчитай»: поле 400×240, как в Windows-версии
            val s = min(w / 400f, h / 240f) * 0.95f
            c.save(); c.translate((w - 400 * s) / 2, (h - 240 * s) / 2); c.scale(s, s)
            val rr = Random(d.seed)
            val placed = ArrayList<Pair<Int, Int>>()
            p.color = d.color
            for (i in 0 until d.count) {
                var pt = 0 to 0
                for (tries in 0 until 200) {
                    pt = rr.nextInt(30, 370) to rr.nextInt(30, 210)
                    if (placed.all { q -> hypot((q.first - pt.first).toFloat(), (q.second - pt.second).toFloat()) > 52 }) break
                }
                placed.add(pt)
                c.drawCircle(pt.first.toFloat(), pt.second.toFloat(), 21f, p)
            }
            c.restore()
            return
        }
        if (text.isEmpty()) return
        val dm = resources.displayMetrics
        var size = maxSize * dm.scaledDensity
        p.color = color
        val lines = wrap(text, w * 0.94f, size)
        p.textSize = size
        // Уменьшаем шрифт, пока текст не поместится
        var ls = lines
        while (size > 10) {
            p.textSize = size
            ls = wrap(text, w * 0.94f, size)
            val th = ls.size * size * 1.2f
            if (th <= h * 0.92f && ls.all { p.measureText(it) <= w * 0.94f }) break
            size *= 0.9f
        }
        val total = ls.size * size * 1.2f
        var y = (h - total) / 2 + size
        for (l in ls) { c.drawText(l, w / 2, y, p); y += size * 1.2f }
    }

    private fun wrap(t: String, maxW: Float, size: Float): List<String> {
        p.textSize = size
        if (p.measureText(t) <= maxW) return listOf(t)
        val words = t.split(' ')
        val res = ArrayList<String>(); var cur = ""
        for (wd in words) {
            val cand = if (cur.isEmpty()) wd else "$cur $wd"
            if (p.measureText(cand) <= maxW || cur.isEmpty()) cur = cand else { res.add(cur); cur = wd }
        }
        if (cur.isNotEmpty()) res.add(cur)
        return res
    }
}

/** Баскетбольная площадка: мяч летит в кольцо после верного ответа и бьётся о дужку после ошибки. */
class CourtView(ctx: Context, private val player: Int) : View(ctx) {
    private val p = Paint(Paint.ANTI_ALIAS_FLAG)
    private var ballT = -1f
    private var score = false
    private var plusT = -1f

    fun shoot(ok: Boolean) {
        score = ok
        ValueAnimator.ofFloat(0f, 1f).apply {
            duration = 650
            addUpdateListener { ballT = it.animatedValue as Float; invalidate() }
            addListener(object : android.animation.AnimatorListenerAdapter() {
                override fun onAnimationEnd(an: android.animation.Animator) {
                    ballT = -1f
                    if (ok) ValueAnimator.ofFloat(0f, 1f).apply { duration = 700; addUpdateListener { v -> plusT = v.animatedValue as Float; invalidate() }; start() }
                    invalidate()
                }
            })
            start()
        }
    }

    private fun lerpKeys(t: Float, keys: List<Pair<Float, Float>>): Float {
        for (i in 1 until keys.size) if (t <= keys[i].first) {
            val (t0, v0) = keys[i - 1]; val (t1, v1) = keys[i]
            val k = ((t - t0) / (t1 - t0)).coerceIn(0f, 1f)
            val e = if (i == 1) 1 - (1 - k) * (1 - k) else k * k
            return v0 + (v1 - v0) * e
        }
        return keys.last().second
    }

    override fun onDraw(c: Canvas) {
        val s = min(width / 400f, height / 140f)
        c.save(); c.translate((width - 400 * s) / 2, (height - 140 * s) / 2); c.scale(s, s)
        p.style = Paint.Style.FILL; p.color = Color.rgb(0xC9, 0x8B, 0x4E)
        c.drawRoundRect(RectF(0f, 0f, 400f, 140f), 10f, 10f, p)
        p.color = Color.argb(0xB3, 0xFF, 0xFF, 0xFF); c.drawRect(0f, 120f, 400f, 126f, p)
        p.style = Paint.Style.STROKE; p.strokeWidth = 3f; c.drawOval(RectF(-40f, 100f, 80f, 140f), p)
        p.style = Paint.Style.FILL; p.color = Color.rgb(0x55, 0x5B, 0x66); c.drawRect(372f, 20f, 380f, 130f, p)
        p.color = Color.WHITE; c.drawRect(360f, 10f, 370f, 70f, p)
        p.style = Paint.Style.STROKE; p.color = player; p.strokeWidth = 3f; c.drawRect(360f, 10f, 370f, 70f, p)
        p.color = Color.WHITE; p.strokeWidth = 2f
        for (i in 0 until 5) c.drawLine(322f + i * 9, 50f, 328f + i * 6, 78f, p)
        p.color = Color.rgb(0xE6, 0x4A, 0x19); p.strokeWidth = 4f; c.drawOval(RectF(316f, 44f, 362f, 56f), p)
        if (ballT >= 0) {
            val xs = if (score) listOf(0f to 20f, 0.45f to 180f, 0.8f to 324f, 1f to 324f) else listOf(0f to 20f, 0.45f to 180f, 0.75f to 300f, 1f to 250f)
            val ys = if (score) listOf(0f to 96f, 0.45f to -10f, 0.8f to 36f, 1f to 110f) else listOf(0f to 96f, 0.45f to -10f, 0.75f to 30f, 1f to 110f)
            val x = lerpKeys(ballT, xs) + 15; val y = lerpKeys(ballT, ys) + 15
            p.style = Paint.Style.FILL
            p.shader = RadialGradient(x - 4, y - 4, 16f, Color.rgb(0xFF, 0xA7, 0x26), Color.rgb(0xE6, 0x5C, 0x00), Shader.TileMode.CLAMP)
            c.drawCircle(x, y, 15f, p); p.shader = null
            p.style = Paint.Style.STROKE; p.strokeWidth = 1.5f; p.color = Color.rgb(0x5D, 0x2B, 0x00); c.drawCircle(x, y, 15f, p)
        }
        if (plusT in 0f..0.999f) {
            p.style = Paint.Style.FILL; p.color = Color.argb(((1 - plusT) * 255).toInt(), 255, 255, 255); p.textSize = 34f; p.typeface = Typeface.DEFAULT_BOLD
            c.drawText("+2", 250f, 50f, p)
        }
        c.restore()
    }
}

/** Овальная трасса: каждый верный ответ продвигает машинку игрока. Круг = target ответов. */
class TrackView(ctx: Context, private val players: Int, private val chars: IntArray, private val colors: IntArray, private val target: () -> Int) : View(ctx) {
    private val shown = FloatArray(4)
    private val scores = IntArray(4)
    private val p = Paint(Paint.ANTI_ALIAS_FLAG)
    private val anim = object : Runnable {
        override fun run() {
            var moving = false
            for (i in 0 until players) if (abs(shown[i] - scores[i]) > 0.01f) {
                shown[i] += sign(scores[i] - shown[i]) * min(0.06f, abs(scores[i] - shown[i])); moving = true
            }
            if (moving) invalidate()
            main.postDelayed(this, 30)
        }
    }

    init { main.post(anim) }
    fun stop() = main.removeCallbacks(anim)
    fun setScore(i: Int, s: Int) { scores[i] = s }

    override fun onDraw(c: Canvas) {
        val W = 1200f; val H = 230f
        val s = min(width / W, height / H)
        c.save(); c.translate((width - W * s) / 2, (height - H * s) / 2); c.scale(s, s)
        val cx = W / 2; val cy = H / 2; val rx = 540f; val ry = 82f
        p.style = Paint.Style.FILL; p.color = Color.rgb(0x5A, 0x8F, 0x3C)
        c.drawOval(RectF(cx - rx - 60, cy - ry - 60, cx + rx + 60, cy + ry + 60), p)
        p.style = Paint.Style.STROKE; p.color = Color.rgb(0x4A, 0x4F, 0x58); p.strokeWidth = 78f
        c.drawOval(RectF(cx - rx, cy - ry, cx + rx, cy + ry), p)
        p.color = Color.WHITE; p.strokeWidth = 2f; p.pathEffect = DashPathEffect(floatArrayOf(16f, 16f), 0f)
        c.drawOval(RectF(cx - rx, cy - ry, cx + rx, cy + ry), p); p.pathEffect = null
        p.style = Paint.Style.FILL
        for (k in 0 until 8) for (m in 0 until 2) {
            p.color = if ((k + m) % 2 == 0) Color.WHITE else Color.BLACK
            c.drawRect(cx - 10 + m * 10, cy + ry - 40 + k * 10, cx + m * 10, cy + ry - 30 + k * 10, p)
        }
        p.color = Color.WHITE; p.textSize = 26f; p.typeface = Typeface.DEFAULT_BOLD
        c.drawText(L.t("gFinishAt") + " " + target(), cx - 90, cy + 8, p)
        val tgt = max(1, target())
        for (i in 0 until players) {
            val lane = -27f + 18 * i
            val t = min(1f, shown[i] / tgt)
            val ang = Math.PI / 2 - 2 * Math.PI * t
            val x = cx + (rx + lane) * cos(ang).toFloat(); val y = cy + (ry + lane) * sin(ang).toFloat()
            val dx = (rx + lane) * sin(ang).toFloat(); val dy = -(ry + lane) * cos(ang).toFloat()
            c.save(); c.translate(x, y); c.rotate(Math.toDegrees(Math.atan2(dy.toDouble(), dx.toDouble())).toFloat())
            p.color = colors[i]; c.drawRoundRect(RectF(-23f, -12f, 23f, 12f), 8f, 8f, p)
            p.style = Paint.Style.STROKE; p.color = Color.WHITE; p.strokeWidth = 1.5f; c.drawRoundRect(RectF(-23f, -12f, 23f, 12f), 8f, 8f, p)
            p.style = Paint.Style.FILL; p.color = Color.argb(0xCC, 0xE3, 0xF2, 0xFD); c.drawRoundRect(RectF(2f, -8f, 14f, 8f), 3f, 3f, p)
            Characters.draw(c, chars[i], -20f, -11f, 22f)
            c.restore()
        }
        c.restore()
    }
}
