package uz.maktabtuch.app

import android.graphics.Color
import android.view.Gravity
import uz.maktabtuch.app.board.BOARD_W
import uz.maktabtuch.app.board.Bg
import uz.maktabtuch.app.board.Page
import uz.maktabtuch.app.board.ShapeKind
import uz.maktabtuch.app.board.ShapeOutline
import uz.maktabtuch.app.board.Stroke
import uz.maktabtuch.app.board.TextItem
import uz.maktabtuch.app.board.Tool
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import kotlin.math.max
import kotlin.math.min

/** Шаблоны уроков — те же, что в Windows-версии. */
object Templates {
    private val ink = Color.rgb(0x1C, 0x2A, 0x3D)
    private val accentC = Color.rgb(0x16, 0x65, 0xC0)
    private val frame = Color.rgb(0x8A, 0x9B, 0xB0)

    class Tpl(val key: String, val desc: String, val icon: String, val build: (Float, Float) -> List<Page>)

    fun list(): List<Tpl> = listOf(
        Tpl("tplNewTopic", "tplNewTopicD", "school") { w, h -> listOf(
            titlePage(w, h, L.t("tTitle")),
            listPage(L.t("tGoals"), listOf(L.t("tGoal1"), L.t("tGoal2"), "3. …")),
            headPage(L.t("tTheory"), Bg.Lines),
            headPage(L.t("tExample"), Bg.Grid),
            listPage(L.t("tQuestions"), listOf("1. …?", "2. …?", "3. …?")),
            listPage(L.t("tSummary"), listOf("• …", "• …"), L.t("tHomework"), h),
        ) },
        Tpl("tplRevision", "tplRevisionD", "replay") { w, h -> listOf(
            listPage(L.t("tWarmup"), listOf("1. …", "2. …", "3. …")),
            cardsPage(w, h),
            columnsPage(w, h, L.t("tSort"), L.t("tGroupA"), L.t("tGroupB")),
            matchPage(w, h),
        ) },
        Tpl("tplGame", "tplGameD", "emoji_events") { w, h -> listOf(
            listPage(L.t("tGaps"), listOf("1. ______ …", "2. … ______ …", "3. ______ …")),
            columnsPage(w, h, L.t("tTF"), L.t("true"), L.t("false")),
            columnsPage(w, h, L.t("tTeams"), L.t("tTeam1"), L.t("tTeam2")),
        ) },
        Tpl("tplMath", "tplMathD", "functions") { _, _ -> listOf(
            headPage(L.t("tCoord"), Bg.Coord),
            headPage(L.t("tGraph"), Bg.Coord),
            listPage(L.t("tProblems"), listOf("1. …", "2. …"), bg = Bg.Grid),
        ) },
        Tpl("tplMusic", "tplMusicD", "music_note") { _, _ -> listOf(headPage(L.t("tStaff"), Bg.Music), headPage(L.t("tStaff"), Bg.Music), headPage(L.t("tStaff"), Bg.Music)) },
        Tpl("tplReflection", "tplReflectionD", "lightbulb") { _, _ -> listOf(
            listPage(L.t("tProject"), listOf("1. …", "2. …", "3. …")),
            headPage(L.t("tLearned"), Bg.Dots),
            headPage(L.t("tHard"), Bg.Dots),
        ) },
    )

    private fun text(p: Page, x: Float, y: Float, s: String, size: Float, color: Int) {
        p.items.add(TextItem(s, color, size).apply { this.x = x; this.y = y })
    }

    private fun headPage(heading: String, bg: Bg = Bg.White) = Page().also { it.bg = bg; text(it, 60f, 30f, heading, 48f, accentC) }

    private fun titlePage(w: Float, h: Float, s: String) = Page().also {
        text(it, w * 0.12f, h * 0.36f, s, 72f, accentC)
        text(it, w * 0.12f, h * 0.36f + 110, SimpleDateFormat("dd.MM.yyyy", Locale.US).format(Date()), 32f, ink)
    }

    private fun listPage(heading: String, lines: List<String>, second: String? = null, h: Float = 0f, bg: Bg = Bg.White): Page {
        val p = headPage(heading, bg)
        lines.forEachIndexed { i, s -> text(p, 90f, 140f + i * 80, s, 36f, ink) }
        if (second != null) text(p, 60f, max(400f, h * 0.6f), second, 44f, accentC)
        return p
    }

    private fun shape(p: Page, k: ShapeKind, x1: Float, y1: Float, x2: Float, y2: Float) {
        ShapeOutline.build(k, x1, y1, x2, y2).forEach { p.strokes.add(Stroke(it, frame, 3f)) }
    }

    private fun columnsPage(w: Float, h: Float, heading: String, left: String, right: String): Page {
        val p = headPage(heading)
        shape(p, ShapeKind.Line, w / 2, 130f, w / 2, h - 40)
        text(p, w * 0.2f, 130f, left, 40f, ink)
        text(p, w * 0.7f, 130f, right, 40f, ink)
        return p
    }

    private fun cardsPage(w: Float, h: Float): Page {
        val p = headPage(L.t("tCards"))
        val cw = (w - 200) / 3; val ch = min(220f, (h - 220) / 2)
        for (r in 0 until 2) for (c in 0 until 3) {
            val ax = 60 + c * (cw + 40); val ay = 140 + r * (ch + 40)
            shape(p, ShapeKind.Rectangle, ax, ay, ax + cw, ay + ch)
        }
        return p
    }

    private fun matchPage(w: Float, h: Float): Page {
        val p = headPage(L.t("tMatch"))
        val right = if (L.lang == "ru") listOf("А", "Б", "В", "Г") else listOf("A", "B", "C", "D")
        for (i in 0 until 4) {
            val y = 150 + i * min(120f, (h - 200) / 4)
            text(p, 90f, y, "${i + 1}. …", 36f, ink)
            text(p, w * 0.6f, y, "${right[i]}. …", 36f, ink)
        }
        return p
    }

    fun show(a: MainActivity) {
        val scr = Screen(a, L.t("tplTitle"))
        val grid = FlowLayout(a, a.dp(12))
        for (t in list()) {
            val card = a.column(
                a.icon(t.icon, 36f, Th.fg).apply { gravity = Gravity.START },
                a.text(L.t(t.key), 22f, Th.fg, true).apply { setPadding(0, a.dp(8), 0, 0) },
                a.text(L.t(t.desc), 16f, Th.muted).apply { setPadding(0, a.dp(6), 0, 0) },
            )
            card.setPadding(a.dp(18), a.dp(18), a.dp(18), a.dp(18))
            card.background = pressable(round(Th.card, a.dp(22).toFloat()), round(lighter(Th.card), a.dp(22).toFloat()))
            card.layoutParams = android.view.ViewGroup.MarginLayoutParams(a.dp(300), a.dp(190))
            card.setOnClickListener {
                scr.dismiss()
                a.confirmDiscard {
                    a.resetDocument(t.build(BOARD_W, a.board.boardH), null, null)
                    a.setTool(Tool.Pen)
                }
            }
            grid.addView(card)
        }
        scr.scrollBody(grid)
        scr.show()
    }
}
