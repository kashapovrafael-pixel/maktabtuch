package uz.maktabtuch.app.collab

import android.graphics.Color
import android.view.Gravity
import android.widget.FrameLayout
import org.json.JSONArray
import org.json.JSONObject
import uz.maktabtuch.app.L
import uz.maktabtuch.app.MainActivity
import uz.maktabtuch.app.WRAP
import uz.maktabtuch.app.board.BOARD_W
import uz.maktabtuch.app.board.Stroke
import uz.maktabtuch.app.btn
import uz.maktabtuch.app.column
import uz.maktabtuch.app.dp
import uz.maktabtuch.app.lp
import uz.maktabtuch.app.main
import uz.maktabtuch.app.quiz.JoinPanel
import uz.maktabtuch.app.quiz.MiniHttp
import uz.maktabtuch.app.quiz.Net
import uz.maktabtuch.app.quiz.Resp
import uz.maktabtuch.app.round
import uz.maktabtuch.app.text
import uz.maktabtuch.app.widgets.FloatingWidget
import java.util.IdentityHashMap
import kotlin.math.abs

/** Линия на общей доске. Координаты — целые 0…10000 по ширине и высоте доски (как в Windows-версии). */
private class Shared(var v: Int, var t: String, val id: Int, val p: IntArray, val c: String, val w: Double, val h: Boolean, var sid: String? = null) {
    fun toJson(): JSONObject = JSONObject().put("v", v).put("t", t).put("id", id).put("p", JSONArray(p.toList())).put("c", c).put("w", w).put("h", h).also { if (sid != null) it.put("sid", sid) }
}

/**
 * Совместная доска по Wi-Fi: ученики открывают страницу по QR-коду, видят всё, что пишет учитель,
 * и могут рисовать сами — их линии появляются на доске панели. Страница для телефонов — та же board.html.
 */
class Collab(private val a: MainActivity) {
    private val lock = Any()
    private val ops = ArrayList<Shared>()
    private val clients = HashMap<String, Long>()
    private var version = 0
    private var resetVersion = 0
    private var aspect = 16.0 / 9
    @Volatile var allowDraw = true
    private val server = MiniHttp(intArrayOf(8095, 8096, 8097, 8098, 8185, 8285)) { m, p, b -> route(m, p, b) }
    private val ids = IdentityHashMap<Stroke, Int>()
    private val studentSids = IdentityHashMap<Stroke, String>()
    private var nextId = 0

    val port get() = server.port
    val url get() = "http://${Net.localIp()}:${server.port}/"

    fun start() { server.start(); resetPage() }

    fun stop() { server.stop() }

    val connected: Int get() = synchronized(lock) { val now = System.currentTimeMillis(); clients.values.count { now - it < 6000 } }

    private fun boardAspect(): Double = if (a.board.width > 10 && a.board.height > 10) a.board.width.toDouble() / a.board.height else 16.0 / 9

    private fun toShared(s: Stroke): Shared {
        val id = ids.getOrPut(s) { ++nextId }
        val w = BOARD_W.toDouble(); val h = a.board.boardH.toDouble()
        val list = ArrayList<Int>()
        var lx = -100000; var ly = -100000
        var i = 0
        while (i < s.pts.size && list.size < 4000) {
            val x = Math.round((s.pts[i] / w).coerceIn(-0.2, 1.2) * 10000).toInt()
            val y = Math.round((s.pts[i + 1] / h).coerceIn(-0.2, 1.2) * 10000).toInt()
            i += 2
            if (abs(x - lx) + abs(y - ly) < 6) continue
            list.add(x); list.add(y); lx = x; ly = y
        }
        val c = s.color
        return Shared(0, "add", id, list.toIntArray(), String.format("#%02X%02X%02X", Color.red(c), Color.green(c), Color.blue(c)),
            s.width / w * 10000, s.highlighter || Color.alpha(c) < 200)
    }

    /** Новая страница или очистка: ученики получают всю страницу заново. */
    fun resetPage() {
        val strokes = a.board.page.strokes.map { toShared(it) }
        synchronized(lock) {
            ops.clear()
            aspect = boardAspect()
            resetVersion = ++version
            for (s in strokes) { s.v = ++version; s.t = "add"; ops.add(s) }
        }
    }

    fun strokeAdded(s: Stroke) {
        val sh = toShared(s)
        studentSids.remove(s)?.let { sh.sid = it }
        synchronized(lock) { sh.v = ++version; sh.t = "add"; ops.add(sh) }
    }

    fun strokeRemoved(s: Stroke) {
        val id = ids[s] ?: return
        synchronized(lock) {
            ops.removeAll { it.id == id && it.t == "add" }
            ops.add(Shared(++version, "del", id, IntArray(0), "#000000", 0.0, false))
        }
    }

    private fun route(method: String, path: String, body: String): Resp {
        val p = path.substringBefore('?')
        if (method == "GET" && (p == "/" || p == "/index.html")) return Resp.html(a.assets.open("board.html").readBytes())
        if (method == "GET" && p == "/api/board") {
            val q = MiniHttp.query(path)
            val since = q["since"]?.toIntOrNull() ?: 0
            val cid = q["cid"] ?: ""
            synchronized(lock) {
                if (cid.length in 1..39 && (clients.containsKey(cid) || clients.size < 200)) clients[cid] = System.currentTimeMillis()
                val reset = since < resetVersion || since > version
                val list = if (reset) ops.filter { it.t == "add" } else ops.filter { it.v > since }
                val arr = JSONArray(); list.forEach { arr.put(it.toJson()) }
                return Resp.json(JSONObject().put("v", version).put("reset", reset).put("aspect", aspect).put("draw", allowDraw).put("lang", L.lang).put("ops", arr).toString())
            }
        }
        if (method == "POST" && p == "/api/draw") {
            if (!allowDraw) return Resp.json("{\"ok\":false}")
            val o = JSONObject(body)
            val pa = o.optJSONArray("p") ?: return Resp.bad()
            if (pa.length() < 2 || pa.length() > 4000) return Resp.bad()
            val pts = IntArray(pa.length()) { pa.optInt(it) }
            var c = o.optString("c", "#1565C0"); if (c.length != 7 || c[0] != '#') c = "#1565C0"
            val w = o.optDouble("w", 30.0).coerceIn(5.0, 400.0)
            val sid = if (o.isNull("sid")) null else o.optString("sid")
            main.post { addStudentStroke(pts, c, w, sid) }
            return Resp.json("{\"ok\":true}")
        }
        return Resp.notFound()
    }

    private fun addStudentStroke(p: IntArray, c: String, w: Double, sid: String?) {
        val bw = BOARD_W; val bh = a.board.boardH
        val n = p.size / 2
        if (n == 0) return
        val pts = FloatArray(maxOf(2, n) * 2)
        for (i in 0 until n) { pts[i * 2] = p[i * 2] / 10000f * bw; pts[i * 2 + 1] = p[i * 2 + 1] / 10000f * bh }
        if (n == 1) { pts[2] = pts[0] + 0.3f; pts[3] = pts[1] + 0.3f }
        val color = try { Color.parseColor(c) } catch (e: Exception) { Color.BLACK }
        val s = Stroke(pts, color, maxOf(1f, (w / 10000 * bw).toFloat()))
        if (sid != null) studentSids[s] = sid
        a.board.addStrokes(listOf(s))
    }

    companion object {
        fun show(a: MainActivity) {
            if (a.collab != null) { a.toast(L.t("collab")); return }
            val c = Collab(a)
            try { c.start() } catch (e: Exception) { a.toast(L.t("serverError") + " " + e.message); return }
            a.collab = c
            val count = a.text(L.t("collabStudents").replace("{0}", "0"), 18f, Color.WHITE)
            lateinit var allow: android.view.View
            fun allowBtn(): android.view.View = a.btn(if (c.allowDraw) "check_box" else "check_box_outline_blank", L.t("collabAllowDraw"), size = 16f) {
                c.allowDraw = !c.allowDraw
                val parent = allow.parent as android.view.ViewGroup
                val i = parent.indexOfChild(allow); parent.removeViewAt(i); allow = allowBtn(); parent.addView(allow, i)
            }
            allow = allowBtn()
            val join = JoinPanel(a, { c.url }, L.t("collabHint"), { c.port })
            val panel = a.column(a.text(L.t("collab"), 24f, Color.WHITE, true), join, count, allow)
            panel.setPadding(a.dp(8), 0, a.dp(8), a.dp(8))
            join.render()
            val tick = object : Runnable {
                override fun run() {
                    if (a.collab !== c) return
                    count.text = L.t("collabStudents").replace("{0}", c.connected.toString())
                    synchronized(c.lock) { c.aspect = c.boardAspect() }
                    main.postDelayed(this, 1000)
                }
            }
            main.post(tick)
            val w = FloatingWidget(a, panel, false) { c.stop(); a.collab = null; main.removeCallbacks(tick) }
            a.widgetLayer.addView(w, FrameLayout.LayoutParams(WRAP, WRAP, Gravity.END or Gravity.TOP))
            panel.minimumWidth = a.dp(540)
            w.background = round(Color.argb(0xF0, 0x20, 0x24, 0x2B), a.dp(26).toFloat())
        }
    }
}
