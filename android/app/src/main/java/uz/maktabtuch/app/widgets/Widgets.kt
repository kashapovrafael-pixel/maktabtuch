package uz.maktabtuch.app.widgets

import android.annotation.SuppressLint
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Matrix
import android.graphics.Paint
import android.graphics.Path
import android.graphics.RectF
import android.graphics.Typeface
import android.media.AudioManager
import android.media.ToneGenerator
import android.os.SystemClock
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup
import android.widget.FrameLayout
import android.widget.GridLayout
import android.widget.LinearLayout
import android.widget.TextView
import uz.maktabtuch.app.Dlg
import uz.maktabtuch.app.FlowLayout
import uz.maktabtuch.app.Icons
import uz.maktabtuch.app.L
import uz.maktabtuch.app.MATCH
import uz.maktabtuch.app.MainActivity
import uz.maktabtuch.app.Settings
import uz.maktabtuch.app.Th
import uz.maktabtuch.app.WRAP
import uz.maktabtuch.app.board.Stroke
import uz.maktabtuch.app.column
import uz.maktabtuch.app.dp
import uz.maktabtuch.app.icon
import uz.maktabtuch.app.lighter
import uz.maktabtuch.app.lp
import uz.maktabtuch.app.main
import uz.maktabtuch.app.pressable
import uz.maktabtuch.app.round
import uz.maktabtuch.app.row
import uz.maktabtuch.app.text
import kotlin.math.abs
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.min
import kotlin.math.sin
import kotlin.random.Random

/** Линии и дуга, к которым «прилипает» линия ручки (в координатах тела инструмента, пиксели). */
class SnapShape {
    val lines = ArrayList<FloatArray>() // x1, y1, x2, y2
    var arcCx = 0f
    var arcCy = 0f
    var arcR = 0f
}

/**
 * Плавающий инструмент на доске. Линейку и транспортир двигают за ручку со стрелками или двумя пальцами,
 * поворачивают за круглую ручку; одним пальцем их тело не двигается, чтобы не мешать рисовать.
 * Панели с кнопками (секундомер и т.п.) двигаются перетаскиванием за фон.
 */
@SuppressLint("ViewConstructor", "ClickableViewAccessibility")
class FloatingWidget(val act: MainActivity, val body: View, private val rotatable: Boolean, var snap: SnapShape? = null, private val onStop: () -> Unit = {}) : FrameLayout(act) {
    private var lastX = 0f
    private var lastY = 0f
    private var startAngle = 0f
    private var startRotation = 0f
    private var startDist = 0f
    private var startScale = 1f
    private var twoFinger = false

    init {
        clipChildren = false
        val pad = dp(6)
        addView(body, (body.layoutParams?.let { LayoutParams(it.width, it.height) } ?: LayoutParams(WRAP, WRAP)).apply { setMargins(pad, if (rotatable) dp(4) else dp(50), pad, if (rotatable) dp(56) else pad) })
        val top = LinearLayout(act).apply { orientation = LinearLayout.HORIZONTAL }
        top.addView(small("remove") { setScale(scaleX / 1.15f) })
        top.addView(small("add") { setScale(scaleX * 1.15f) })
        top.addView(small("close", Th.bad) { close() })
        addView(top, LayoutParams(WRAP, WRAP, Gravity.END or Gravity.TOP).apply { setMargins(0, dp(6), dp(6), 0) })
        if (rotatable) {
            val mover = handle("open_with")
            mover.setOnTouchListener { _, e -> dragByRaw(e); true }
            addView(mover, LayoutParams(dp(52), dp(52), Gravity.START or Gravity.BOTTOM))
            val rotator = handle("rotate_right")
            rotator.setOnTouchListener { _, e -> rotateByRaw(e); true }
            addView(rotator, LayoutParams(dp(52), dp(52), Gravity.END or Gravity.BOTTOM))
        } else {
            background = round(Color.argb(0xEE, 0x20, 0x24, 0x30), dp(26).toFloat())
        }
    }

    private fun small(ic: String, bg: Int = Color.argb(0xDD, 0x20, 0x24, 0x2B), act0: () -> Unit) = act.icon(ic, 22f, Color.WHITE).apply {
        background = pressable(round(bg, dp(20).toFloat()), round(lighter(bg), dp(20).toFloat()))
        layoutParams = LinearLayout.LayoutParams(dp(48), dp(42)).apply { leftMargin = dp(4) }
        setOnClickListener { act0() }
    }

    private fun handle(ic: String) = act.icon(ic, 26f, Color.WHITE).apply {
        background = round(Color.argb(0xDD, 0x15, 0x65, 0xC0), dp(26).toFloat())
    }

    fun close() {
        onStop()
        (parent as? ViewGroup)?.removeView(this)
    }

    fun setScale(s: Float) { val v = s.coerceIn(0.4f, 3f); scaleX = v; scaleY = v }

    private fun dragByRaw(e: MotionEvent) {
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> { lastX = e.rawX; lastY = e.rawY }
            MotionEvent.ACTION_MOVE -> { translationX += e.rawX - lastX; translationY += e.rawY - lastY; lastX = e.rawX; lastY = e.rawY }
        }
    }

    private fun centerOnScreen(): Pair<Float, Float> {
        val loc = IntArray(2); (parent as View).getLocationOnScreen(loc)
        return Pair(loc[0] + left + translationX + width / 2f, loc[1] + top + translationY + height / 2f)
    }

    private fun rotateByRaw(e: MotionEvent) {
        val (cx, cy) = centerOnScreen()
        val a = Math.toDegrees(atan2((e.rawY - cy).toDouble(), (e.rawX - cx).toDouble())).toFloat()
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> { startAngle = a; startRotation = rotation }
            MotionEvent.ACTION_MOVE -> {
                var r = startRotation + (a - startAngle)
                // Прилипание к 0°, 45°, 90°…
                val near = Math.round(r / 45f) * 45f
                if (abs(r - near) < 3) r = near
                rotation = r
            }
        }
    }

    /** Координаты касания в системе родителя (слоя инструментов). */
    private fun parentPoints(e: MotionEvent): FloatArray {
        val pts = FloatArray(e.pointerCount * 2)
        for (i in 0 until e.pointerCount) { pts[i * 2] = e.getX(i); pts[i * 2 + 1] = e.getY(i) }
        matrix.mapPoints(pts)
        for (i in 0 until e.pointerCount) { pts[i * 2] += left; pts[i * 2 + 1] += top }
        return pts
    }

    override fun onTouchEvent(e: MotionEvent): Boolean {
        val p = parentPoints(e)
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                twoFinger = false
                lastX = e.rawX; lastY = e.rawY
                return true
            }
            MotionEvent.ACTION_POINTER_DOWN -> if (e.pointerCount == 2) {
                twoFinger = true
                lastX = (p[0] + p[2]) / 2; lastY = (p[1] + p[3]) / 2
                startAngle = Math.toDegrees(atan2((p[3] - p[1]).toDouble(), (p[2] - p[0]).toDouble())).toFloat()
                startRotation = rotation
                startDist = max(1f, hypot(p[2] - p[0], p[3] - p[1])); startScale = scaleX
            }
            MotionEvent.ACTION_MOVE -> {
                if (twoFinger && e.pointerCount >= 2) {
                    val cx = (p[0] + p[2]) / 2; val cy = (p[1] + p[3]) / 2
                    translationX += cx - lastX; translationY += cy - lastY
                    lastX = cx; lastY = cy
                    if (rotatable) {
                        val a = Math.toDegrees(atan2((p[3] - p[1]).toDouble(), (p[2] - p[0]).toDouble())).toFloat()
                        rotation = startRotation + (a - startAngle)
                    }
                    setScale(startScale * hypot(p[2] - p[0], p[3] - p[1]) / startDist)
                    // После поворота пересчитываем опорную точку в новой системе
                    val np = parentPoints(e); lastX = (np[0] + np[2]) / 2; lastY = (np[1] + np[3]) / 2
                } else if (!rotatable && !twoFinger) {
                    translationX += e.rawX - lastX; translationY += e.rawY - lastY
                    lastX = e.rawX; lastY = e.rawY
                }
            }
            MotionEvent.ACTION_POINTER_UP -> if (e.pointerCount <= 2) twoFinger = false
        }
        return true
    }

    /** Отображение точки тела инструмента в координаты доски. */
    fun bodyToBoard(x: Float, y: Float, k: Float): FloatArray {
        val pt = floatArrayOf(x + body.left, y + body.top)
        matrix.mapPoints(pt)
        pt[0] = (pt[0] + left) / k; pt[1] = (pt[1] + top) / k
        return pt
    }

    fun place(x: Float, y: Float) {
        post {
            translationX = x - width / 2f
            translationY = y - height / 2f
        }
    }
}

/** Инструменты на доске: линейка, транспортир, циркуль, таймер, секундомер, кубики и др. */
object Widgets {
    /** Пикселей экрана на сантиметр — как в Windows-версии (96 DIP на дюйм), с учётом масштаба доски. */
    fun pxPerCm(a: MainActivity) = 96f / 2.54f * a.board.k

    private fun add(a: MainActivity, w: FloatingWidget) {
        a.widgetLayer.addView(w, FrameLayout.LayoutParams(WRAP, WRAP))
        val layer = a.widgetLayer
        w.place(layer.width / 2f + Random.nextInt(-60, 60), layer.height / 2.4f + Random.nextInt(-40, 40))
    }

    // ---------- Линейка и транспортир ----------

    fun ruler(a: MainActivity) {
        val cm = 30
        val ppc = pxPerCm(a)
        val w = cm * ppc + a.dp(40); val h = max(a.dp(80).toFloat(), 96 * a.board.k)
        val snap = SnapShape()
        snap.lines.add(floatArrayOf(0f, 0f, w, 0f)); snap.lines.add(floatArrayOf(0f, h, w, h))
        val v = object : View(a) {
            val glass = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.argb(0xC8, 0xE3, 0xF2, 0xFD) }
            val border = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.STROKE; color = Color.rgb(0x64, 0x8C, 0xB4); strokeWidth = 2f }
            val ink = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.rgb(0x1C, 0x24, 0x30); textSize = max(12f, 14 * a.board.k * 1.3f); textAlign = Paint.Align.CENTER }
            override fun onDraw(c: Canvas) {
                c.drawRoundRect(RectF(0f, 0f, w, h), 8f, 8f, glass)
                c.drawRoundRect(RectF(1f, 1f, w - 1, h - 1), 8f, 8f, border)
                val x0 = a.dp(20).toFloat()
                for (mm in 0..cm * 10) {
                    val x = x0 + mm * ppc / 10
                    val len = (if (mm % 10 == 0) 28 else if (mm % 5 == 0) 20 else 12) * a.board.k * 1.2f
                    ink.strokeWidth = if (mm % 10 == 0) 1.8f else 1f
                    c.drawLine(x, 0f, x, len, ink)
                    if (mm % 10 == 0) c.drawText((mm / 10).toString(), x, len + ink.textSize + 2, ink)
                }
                c.drawText("cm", x0 + ppc * 1.5f, h - a.dp(10), ink)
            }
        }
        v.layoutParams = FrameLayout.LayoutParams(w.toInt(), h.toInt())
        add(a, FloatingWidget(a, v, true, snap))
        a.toast(L.t("toolsHint"))
    }

    fun protractor(a: MainActivity) {
        val r = max(a.dp(220).toFloat(), 280 * a.board.k)
        val w = r * 2 + 20; val h = r + 50
        val cx = w / 2; val cy = r + 20
        val snap = SnapShape().apply { lines.add(floatArrayOf(cx - r, cy, cx + r, cy)); arcCx = cx; arcCy = cy; arcR = r }
        val v = object : View(a) {
            val glass = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.argb(0xC8, 0xE3, 0xF2, 0xFD) }
            val border = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.STROKE; color = Color.rgb(0x64, 0x8C, 0xB4); strokeWidth = 2f }
            val ink = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.rgb(0x1C, 0x24, 0x30); textAlign = Paint.Align.CENTER }
            override fun onDraw(c: Canvas) {
                val path = Path().apply { arcTo(RectF(cx - r, cy - r, cx + r, cy + r), 180f, 180f); close() }
                c.drawPath(path, glass); c.drawPath(path, border)
                val s = r / 280f
                for (deg in 0..180) {
                    val ang = Math.PI * deg / 180
                    val len = (if (deg % 10 == 0) 26 else if (deg % 5 == 0) 18 else 10) * s
                    ink.strokeWidth = if (deg % 10 == 0) 1.6f else 0.9f
                    val ca = cos(ang).toFloat(); val sa = sin(ang).toFloat()
                    c.drawLine(cx - r * ca, cy - r * sa, cx - (r - len) * ca, cy - (r - len) * sa, ink)
                    if (deg % 10 == 0) {
                        ink.textSize = 15 * s; ink.color = Color.rgb(0x1C, 0x24, 0x30)
                        c.drawText(deg.toString(), cx - (r - 40 * s) * ca, cy - (r - 40 * s) * sa + 5 * s, ink)
                        ink.textSize = 12 * s; ink.color = Color.rgb(0xC6, 0x28, 0x28)
                        c.drawText((180 - deg).toString(), cx - (r - 62 * s) * ca, cy - (r - 62 * s) * sa + 4 * s, ink)
                        ink.color = Color.rgb(0x1C, 0x24, 0x30)
                    }
                }
                ink.strokeWidth = 1.6f
                c.drawLine(cx - r, cy, cx + r, cy, ink); c.drawLine(cx, cy, cx, cy - 30 * s, ink)
                c.drawCircle(cx, cy, 4f, ink)
            }
        }
        v.layoutParams = FrameLayout.LayoutParams(w.toInt(), h.toInt())
        add(a, FloatingWidget(a, v, true, snap))
        a.toast(L.t("toolsHint"))
    }

    /** Линия, проведённая вдоль края линейки или дуги транспортира, становится ровной. */
    fun snap(a: MainActivity, s: Stroke) {
        if (s.pts.size < 4) return
        val k = a.board.k
        for (i in 0 until a.widgetLayer.childCount) {
            val w = a.widgetLayer.getChildAt(i) as? FloatingWidget ?: continue
            val sh = w.snap ?: continue
            val tol = 30f
            for (l in sh.lines) {
                val p1 = w.bodyToBoard(l[0], l[1], k); val p2 = w.bodyToBoard(l[2], l[3], k)
                snapLine(s.pts, p1[0], p1[1], p2[0], p2[1], tol)?.let { s.pts = it; s.invalidate(); return }
            }
            if (sh.arcR > 0) {
                val c = w.bodyToBoard(sh.arcCx, sh.arcCy, k)
                val e = w.bodyToBoard(sh.arcCx + sh.arcR, sh.arcCy, k)
                val r = hypot(e[0] - c[0], e[1] - c[1])
                snapArc(s.pts, c[0], c[1], r, tol)?.let { s.pts = it; s.invalidate(); return }
            }
        }
    }

    private fun snapLine(p: FloatArray, ax: Float, ay: Float, bx: Float, by: Float, tol: Float): FloatArray? {
        val len = hypot(bx - ax, by - ay)
        if (len < 1) return null
        val dx = (bx - ax) / len; val dy = (by - ay) / len
        var tMin = Float.MAX_VALUE; var tMax = -Float.MAX_VALUE
        var i = 0
        while (i < p.size) {
            val vx = p[i] - ax; val vy = p[i + 1] - ay
            val along = vx * dx + vy * dy
            val perp = abs(vx * dy - vy * dx)
            if (perp > tol || along < -tol || along > len + tol) return null
            tMin = min(tMin, along); tMax = max(tMax, along)
            i += 2
        }
        if (tMax - tMin < 12) return null
        tMin = max(0f, tMin); tMax = min(len, tMax)
        val first = (p[0] - ax) * dx + (p[1] - ay) * dy
        val fwd = first <= (tMin + tMax) / 2
        val t1 = if (fwd) tMin else tMax; val t2 = if (fwd) tMax else tMin
        return floatArrayOf(ax + dx * t1, ay + dy * t1, ax + dx * t2, ay + dy * t2)
    }

    private fun snapArc(p: FloatArray, cx: Float, cy: Float, r: Float, tol: Float): FloatArray? {
        var prev = 0.0; var total = 0.0; var start = 0.0; var mn = 0.0; var mx = 0.0
        var i = 0
        while (i < p.size) {
            val vx = p[i] - cx; val vy = p[i + 1] - cy
            if (abs(hypot(vx, vy) - r) > tol) return null
            val ang = atan2(vy.toDouble(), vx.toDouble())
            if (i == 0) { start = ang; prev = ang } else {
                var d = ang - prev
                if (d > Math.PI) d -= 2 * Math.PI
                if (d < -Math.PI) d += 2 * Math.PI
                total += d; prev = ang
                mn = min(mn, total); mx = max(mx, total)
            }
            i += 2
        }
        if ((mx - mn) * r < 12) return null
        return arcPoints(cx, cy, r, start, total)
    }

    fun arcPoints(cx: Float, cy: Float, r: Float, start: Double, sweep: Double): FloatArray {
        val n = max(8, (abs(sweep) * r / 4).toInt())
        val res = FloatArray((n + 1) * 2)
        for (j in 0..n) {
            val ang = start + sweep * j / n
            res[j * 2] = (cx + r * cos(ang)).toFloat(); res[j * 2 + 1] = (cy + r * sin(ang)).toFloat()
        }
        return res
    }

    // ---------- Циркуль ----------

    fun compass(a: MainActivity) {
        for (i in 0 until a.widgetLayer.childCount) if (a.widgetLayer.getChildAt(i) is CompassView) return
        a.widgetLayer.addView(CompassView(a), FrameLayout.LayoutParams(MATCH, MATCH))
    }

    // ---------- Панели с кнопками ----------

    private fun panelBtn(a: MainActivity, label: String, iconName: String? = null, bg: Int = Color.rgb(0x33, 0x3A, 0x46), onClick: () -> Unit): View {
        val v: TextView = if (iconName != null) a.icon(iconName, 24f, Color.WHITE) else a.text(label, 20f, Color.WHITE).apply { gravity = Gravity.CENTER }
        v.minWidth = a.dp(64); v.minHeight = a.dp(56)
        v.setPadding(a.dp(12), a.dp(6), a.dp(12), a.dp(6))
        v.background = pressable(round(bg, a.dp(18).toFloat()), round(lighter(bg), a.dp(18).toFloat()))
        v.layoutParams = LinearLayout.LayoutParams(WRAP, WRAP).apply { setMargins(a.dp(3), a.dp(3), a.dp(3), a.dp(3)) }
        v.setOnClickListener { onClick() }
        return v
    }

    private fun title(a: MainActivity, key: String) = a.text(L.t(key), 16f, Color.LTGRAY).apply { gravity = Gravity.CENTER }

    fun stopwatch(a: MainActivity) {
        var start = 0L; var acc = 0L; var running = false
        val t = a.text("00:00.0", 64f, Color.WHITE, true).apply { gravity = Gravity.CENTER; typeface = Typeface.MONOSPACE }
        val tick = object : Runnable {
            override fun run() {
                val ms = acc + if (running) SystemClock.elapsedRealtime() - start else 0
                t.text = String.format("%02d:%02d.%d", ms / 60000, (ms / 1000) % 60, (ms / 100) % 10)
                if (running) main.postDelayed(this, 100)
            }
        }
        lateinit var play: TextView
        play = panelBtn(a, "", "play_arrow") {
            if (running) { acc += SystemClock.elapsedRealtime() - start; running = false; play.text = Icons.ch("play_arrow") }
            else { start = SystemClock.elapsedRealtime(); running = true; play.text = Icons.ch("pause"); main.post(tick) }
        } as TextView
        val reset = panelBtn(a, "", "replay") { acc = 0; start = SystemClock.elapsedRealtime(); if (!running) tick.run() }
        val col = a.column(title(a, "stopwatch"), t, a.row(play, reset, gravity = Gravity.CENTER))
        add(a, FloatingWidget(a, col, false) { running = false; main.removeCallbacks(tick) })
    }

    fun timer(a: MainActivity) {
        var left = 5 * 60; var set = left; var running = false
        val t = a.text("05:00", 72f, Color.WHITE, true).apply { gravity = Gravity.CENTER; typeface = Typeface.MONOSPACE }
        fun show() { t.text = String.format("%02d:%02d", left / 60, left % 60) }
        lateinit var play: TextView
        val tick = object : Runnable {
            override fun run() {
                if (!running) return
                left--
                if (left <= 0) {
                    left = 0; running = false; play.text = Icons.ch("play_arrow"); t.setTextColor(Color.rgb(0xFF, 0x52, 0x52))
                    try { ToneGenerator(AudioManager.STREAM_ALARM, 90).startTone(ToneGenerator.TONE_CDMA_ALERT_CALL_GUARD, 1500) } catch (e: Exception) { }
                } else main.postDelayed(this, 1000)
                show()
            }
        }
        fun adjust(d: Int) { left = (left + d).coerceIn(0, 99 * 60); if (!running) set = left; t.setTextColor(Color.WHITE); show() }
        play = panelBtn(a, "", "play_arrow") {
            if (running) { running = false; main.removeCallbacks(tick); play.text = Icons.ch("play_arrow") }
            else if (left > 0) { running = true; t.setTextColor(Color.WHITE); play.text = Icons.ch("pause"); main.postDelayed(tick, 1000) }
        } as TextView
        val reset = panelBtn(a, "", "replay") { running = false; main.removeCallbacks(tick); play.text = Icons.ch("play_arrow"); left = set; t.setTextColor(Color.WHITE); show() }
        val col = a.column(title(a, "timer"), t,
            a.row(panelBtn(a, "−1") { adjust(-60) }, panelBtn(a, "+1") { adjust(60) }, panelBtn(a, "+10″") { adjust(10) }, play, reset, gravity = Gravity.CENTER))
        add(a, FloatingWidget(a, col, false) { running = false; main.removeCallbacks(tick) })
    }

    fun randomStudent(a: MainActivity) {
        var names = Settings.students.split('\n').map { it.trim() }.filter { it.isNotEmpty() }
        val used = HashSet<String>()
        val big = a.text("?", 54f, Color.WHITE, true).apply { gravity = Gravity.CENTER; minWidth = a.dp(360); maxWidth = a.dp(560) }
        var ticks = 0
        val anim = object : Runnable {
            override fun run() {
                if (names.isEmpty()) return
                big.text = names.random()
                if (++ticks < 18) { main.postDelayed(this, 70); return }
                var pool = names.filter { it !in used }
                if (pool.isEmpty()) { used.clear(); pool = names }
                val pick = pool.random(); used.add(pick)
                big.text = pick; big.setTextColor(Color.rgb(0xFF, 0xD5, 0x4F))
            }
        }
        fun edit(then: () -> Unit = {}) = Dlg.prompt(a, L.t("studentsPrompt"), names.joinToString("\n"), multiline = true) { s ->
            names = s.split('\n').map { it.trim() }.filter { it.isNotEmpty() }
            used.clear(); Settings.students = names.joinToString("\n"); then()
        }
        fun pick() { big.setTextColor(Color.WHITE); ticks = 0; main.removeCallbacks(anim); main.post(anim) }
        val col = a.column(title(a, "randomStudent"), big,
            a.row(panelBtn(a, L.t("pick")) { if (names.isEmpty()) edit { if (names.isNotEmpty()) pick() } else pick() }, panelBtn(a, L.t("editList")) { edit() }, gravity = Gravity.CENTER))
        add(a, FloatingWidget(a, col, false) { main.removeCallbacks(anim) })
    }

    fun dice(a: MainActivity) {
        val values = intArrayOf(1, 1); var count = 2
        val faces = Array(2) { DiceFace(a) }
        val sum = a.text("", 30f, Color.WHITE).apply { gravity = Gravity.CENTER }
        fun show() {
            for (i in 0 until 2) { faces[i].visibility = if (i < count) View.VISIBLE else View.GONE; faces[i].value = values[i]; faces[i].invalidate() }
            sum.text = if (count == 2) "${values[0]} + ${values[1]} = ${values[0] + values[1]}" else values[0].toString()
        }
        var ticks = 0
        val anim = object : Runnable { override fun run() { values[0] = Random.nextInt(1, 7); values[1] = Random.nextInt(1, 7); show(); if (++ticks < 12) main.postDelayed(this, 60) } }
        val row = a.row(gravity = Gravity.CENTER)
        faces.forEach { row.addView(it, LinearLayout.LayoutParams(a.dp(120), a.dp(120)).apply { setMargins(a.dp(8), a.dp(8), a.dp(8), a.dp(8)) }) }
        val col = a.column(row, sum, a.row(panelBtn(a, L.t("roll")) { ticks = 0; main.removeCallbacks(anim); main.post(anim) },
            panelBtn(a, "1") { count = 1; show() }, panelBtn(a, "2") { count = 2; show() }, gravity = Gravity.CENTER))
        show()
        add(a, FloatingWidget(a, col, false) { main.removeCallbacks(anim) })
    }

    private class DiceFace(a: MainActivity) : View(a) {
        var value = 1
        private val p = Paint(Paint.ANTI_ALIAS_FLAG)
        override fun onDraw(c: Canvas) {
            val s = width / 120f
            p.color = Color.WHITE; c.drawRoundRect(RectF(0f, 0f, width.toFloat(), height.toFloat()), 18 * s, 18 * s, p)
            val pos = mapOf(
                1 to listOf(60 to 60), 2 to listOf(32 to 32, 88 to 88), 3 to listOf(30 to 30, 60 to 60, 90 to 90),
                4 to listOf(32 to 32, 88 to 32, 32 to 88, 88 to 88), 5 to listOf(30 to 30, 90 to 30, 60 to 60, 30 to 90, 90 to 90),
                6 to listOf(32 to 28, 88 to 28, 32 to 60, 88 to 60, 32 to 92, 88 to 92))
            p.color = if (value == 1) Color.rgb(0xDC, 0x14, 0x3C) else Color.rgb(0x1C, 0x24, 0x30)
            for ((x, y) in pos[value] ?: emptyList()) c.drawCircle(x * s, y * s, 11 * s, p)
        }
    }

    fun calculator(a: MainActivity) {
        var expr = ""; var shown = false
        val display = a.text("0", 44f, Color.WHITE).apply { gravity = Gravity.END; maxLines = 1 }
        val history = a.text("", 18f, Color.rgb(0xA0, 0xA9, 0xB8)).apply { gravity = Gravity.END; minHeight = a.dp(24) }
        val screen = a.column(history, display).apply {
            background = round(Color.rgb(0x14, 0x18, 0x1F), a.dp(10).toFloat()); setPadding(a.dp(10), a.dp(8), a.dp(10), a.dp(8))
        }
        fun show() { display.text = if (expr.isEmpty()) "0" else expr }
        fun press(k: String) {
            when (k) {
                "C" -> { expr = ""; history.text = "" }
                "⌫" -> if (expr.isNotEmpty()) expr = expr.dropLast(1)
                "=" -> {
                    val v = MathExpr.evaluate(expr.replace("%", "÷100"))
                    history.text = "$expr ="
                    if (v == null) { expr = ""; display.text = L.t("calcError"); shown = true; return }
                    expr = MathExpr.format(v).replace(" ", "").replace("-", "−")
                }
                else -> { if (shown && (k[0].isDigit() || k == "√" || k == "(")) expr = ""; expr += k }
            }
            shown = k == "="
            show()
        }
        val keys = listOf("C", "(", ")", "⌫", "√", "²", "^", "÷", "7", "8", "9", "×", "4", "5", "6", "−", "1", "2", "3", "+", "%", "0", ",", "=")
        val grid = GridLayout(a).apply { columnCount = 4 }
        for (k in keys) {
            val bg = if (k == "=") Th.accent else if (!k[0].isDigit() && k != ",") Color.rgb(0x3D, 0x45, 0x54) else Color.rgb(0x33, 0x3A, 0x46)
            val b = panelBtn(a, k, bg = bg) { press(k) }
            b.layoutParams = GridLayout.LayoutParams().apply { width = a.dp(94); height = a.dp(60); setMargins(a.dp(3), a.dp(3), a.dp(3), a.dp(3)) }
            grid.addView(b)
        }
        val col = a.column(screen, grid)
        screen.layoutParams = lp(a.dp(400), WRAP).apply { bottomMargin = a.dp(8) }
        add(a, FloatingWidget(a, col, false))
    }

    fun mathExample(a: MainActivity) {
        var level = "add20"
        var example = ""; var answer: Double? = null; var typed = ""
        val expr = a.text("", 64f, Color.WHITE, true)
        val slot = a.text("?", 64f, Color.rgb(0xB0, 0xB8, 0xC4), true).apply {
            gravity = Gravity.CENTER; minWidth = a.dp(220)
            background = round(Color.WHITE, a.dp(12).toFloat(), a.dp(4), Color.rgb(0x90, 0xA4, 0xAE))
        }
        val verdict = a.text("", 56f, Color.WHITE, true).apply { minWidth = a.dp(60); setPadding(a.dp(14), 0, 0, 0) }
        fun reset() {
            typed = ""; slot.text = "?"; slot.setTextColor(Color.rgb(0xB0, 0xB8, 0xC4)); verdict.text = ""
            slot.background = round(Color.WHITE, a.dp(12).toFloat(), a.dp(4), Color.rgb(0x90, 0xA4, 0xAE))
        }
        fun setExample(e: String, ans: Double?) {
            example = if (ans == null) MathExpr.normalize(e) else e
            answer = ans ?: MathExpr.evaluate(example)
            expr.text = if (example.trimEnd().endsWith("=")) example else "$example ="
            expr.textSize = if (expr.text.length > 18) 44f else 64f
            reset()
        }
        fun verdict(ok: Boolean) {
            verdict.text = if (ok) "✓" else "✗"
            val c = if (ok) Th.ok else Th.bad
            verdict.setTextColor(c)
            slot.background = round(Color.WHITE, a.dp(12).toFloat(), a.dp(4), c)
        }
        fun newRandom() { val g = MathExpr.generateEx(level, Random.Default); setExample(g.first, g.second) }
        fun type(s: String) { typed = s; slot.text = if (s.isEmpty()) "?" else s; slot.setTextColor(if (s.isEmpty()) Color.rgb(0xB0, 0xB8, 0xC4) else Color.rgb(0x15, 0x3E, 0x9E)); verdict.text = "" }

        val actions = FlowLayout(a)
        actions.addView(panelBtn(a, L.t("mathCheck")) {
            val c = answer ?: return@panelBtn
            val g = MathExpr.parseAnswer(typed)
            verdict(g != null && abs(g - c) < 1e-6 + abs(c) * 1e-9)
        })
        actions.addView(panelBtn(a, L.t("mathAnswer")) { val c = answer ?: return@panelBtn; type(MathExpr.formatAnswer(c)); verdict(true) })
        actions.addView(panelBtn(a, "", "replay") { reset() })
        actions.addView(panelBtn(a, L.t("mathNext")) { newRandom() })
        actions.addView(panelBtn(a, L.t("mathOwn")) {
            Dlg.prompt(a, L.t("mathOwnPrompt"), example) { s -> if (MathExpr.evaluate(s) == null) Dlg.info(a, L.t("mathBad")) else setExample(s, null) }
        })
        val levels = FlowLayout(a)
        val levelViews = ArrayList<Pair<View, String>>()
        for ((code, key) in listOf("add20" to "mathAdd20", "add100" to "mathAdd100", "mul" to "mathMul", "div" to "mathDiv", "big" to "mathBig",
            "frac" to "mathFrac", "neg" to "mathNeg", "pct" to "mathPct", "pow" to "mathPow", "eq" to "mathEq", "quad" to "mathQuad", "hs" to "mathHs")) {
            lateinit var b: View
            b = panelBtn(a, L.t(key)) {
                level = code
                for ((v, c) in levelViews) v.background = round(if (c == level) Th.accent else Color.rgb(0x33, 0x3A, 0x46), a.dp(18).toFloat())
                newRandom()
            }
            b.background = round(if (code == level) Th.accent else Color.rgb(0x33, 0x3A, 0x46), a.dp(18).toFloat())
            levelViews.add(b to code); levels.addView(b)
        }
        val keys = FlowLayout(a)
        for (k in listOf("1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "−", ",", "/")) keys.addView(panelBtn(a, k) { type(typed + k) })
        keys.addView(panelBtn(a, "", "backspace") { type(typed.dropLast(1)) })
        val top = a.row(expr, slot, verdict)
        val col = a.column(top, actions, levels, keys)
        for (v in listOf(actions, levels, keys)) v.layoutParams = lp(a.dp(760), WRAP).apply { topMargin = a.dp(8) }
        newRandom()
        add(a, FloatingWidget(a, col, false))
    }

    // ---------- Шторка ----------

    fun curtain(a: MainActivity) {
        for (i in 0 until a.widgetLayer.childCount) if (a.widgetLayer.getChildAt(i) is Curtain) return
        a.widgetLayer.addView(Curtain(a), FrameLayout.LayoutParams(MATCH, MATCH))
    }

    /** Шторка закрывает доску; её тянут за ручку снизу вверх, открывая часть урока. */
    @SuppressLint("ViewConstructor", "ClickableViewAccessibility")
    private class Curtain(val a: MainActivity) : FrameLayout(a) {
        private var cover = 1f
        private val sheet = View(a).apply { background = round(Color.rgb(0x26, 0x32, 0x38), 0f) }
        private val handle: LinearLayout

        init {
            addView(sheet, LayoutParams(MATCH, 0))
            handle = a.row(a.icon("unfold_more", 30f, Color.WHITE), a.text(L.t("curtain"), 18f, Color.WHITE), gravity = Gravity.CENTER).apply {
                background = round(Color.rgb(0x15, 0x65, 0xC0), a.dp(26).toFloat()); setPadding(a.dp(20), a.dp(8), a.dp(20), a.dp(8))
            }
            addView(handle, LayoutParams(WRAP, WRAP, Gravity.CENTER_HORIZONTAL))
            val close = a.icon("close", 24f, Color.WHITE).apply { background = round(Th.bad, a.dp(22).toFloat()) }
            close.setOnClickListener { (parent as? ViewGroup)?.removeView(this) }
            addView(close, LayoutParams(a.dp(48), a.dp(44), Gravity.END).apply { setMargins(0, a.dp(8), a.dp(8), 0) })
            var lastY = 0f
            handle.setOnTouchListener { _, e ->
                when (e.actionMasked) {
                    MotionEvent.ACTION_DOWN -> lastY = e.rawY
                    MotionEvent.ACTION_MOVE -> { cover = (cover + (e.rawY - lastY) / max(1, height)).coerceIn(0.05f, 1f); lastY = e.rawY; requestLayout() }
                }
                true
            }
            isClickable = false
        }

        override fun onLayout(changed: Boolean, l: Int, t: Int, r: Int, b: Int) {
            val h = ((b - t) * cover).toInt()
            sheet.layout(0, 0, r - l, h)
            val hw = handle.measuredWidth; val hh = handle.measuredHeight
            val hy = (h - hh - a.dp(10)).coerceAtLeast(0)
            handle.layout((r - l - hw) / 2, hy, (r - l + hw) / 2, hy + hh)
            for (i in 0 until childCount) {
                val c = getChildAt(i)
                if (c !== sheet && c !== handle) { val lp = c.layoutParams as LayoutParams; c.layout(r - l - c.measuredWidth - lp.rightMargin, lp.topMargin, r - l - lp.rightMargin, lp.topMargin + c.measuredHeight) }
            }
        }

        override fun onTouchEvent(e: MotionEvent): Boolean = e.y <= height * cover // под шторкой не рисуем
    }
}

/** Циркуль: синяя точка (игла) двигает весь циркуль, зелёная меняет радиус, оранжевая — карандаш. */
@SuppressLint("ViewConstructor", "ClickableViewAccessibility")
class CompassView(val a: MainActivity) : View(a) {
    private var cx = -1f
    private var cy = 0f
    private var radius = 3 * Widgets.pxPerCm(a)
    private var angle = 0.0
    private var drag: String? = null
    private var lastX = 0f
    private var lastY = 0f
    private var arcStart = 0.0
    private var arcSweep = 0.0
    private val p = Paint(Paint.ANTI_ALIAS_FLAG)
    private val knobR = a.dp(22).toFloat()
    private var circleBtn = RectF()
    private var closeBtn = RectF()

    private fun tip() = Pair((cx + radius * cos(angle)).toFloat(), (cy + radius * sin(angle)).toFloat())
    private fun radiusKnob(): Pair<Float, Float> { val (tx, ty) = tip(); return Pair(cx + (tx - cx) * 0.55f, cy + (ty - cy) * 0.55f) }

    override fun onDraw(c: Canvas) {
        if (cx < 0) { cx = width / 2f; cy = height / 2f }
        val (tx, ty) = tip()
        // направляющая окружность
        p.style = Paint.Style.STROKE; p.strokeWidth = 2f; p.color = Color.argb(0x55, 0x16, 0x65, 0xC0)
        p.pathEffect = android.graphics.DashPathEffect(floatArrayOf(8f, 8f), 0f)
        c.drawCircle(cx, cy, radius, p)
        p.pathEffect = null
        if (drag == "pencil" && abs(arcSweep) > 0) {
            p.color = Color.argb(0xAA, 0xE6, 0x4A, 0x19); p.strokeWidth = 4f
            val pts = Widgets.arcPoints(cx, cy, radius, arcStart, arcSweep)
            val path = Path(); path.moveTo(pts[0], pts[1]); var i = 2; while (i < pts.size) { path.lineTo(pts[i], pts[i + 1]); i += 2 }
            c.drawPath(path, p)
        }
        // ножки и шарнир
        val mx = (cx + tx) / 2; val my = (cy + ty) / 2
        var nx = -(ty - cy); var ny = tx - cx
        val nl = hypot(nx, ny).coerceAtLeast(1f); nx /= nl; ny /= nl
        if (ny > 0) { nx = -nx; ny = -ny }
        val hd = max(60f, radius * 0.6f)
        val hx = mx + nx * hd; val hy = my + ny * hd
        p.color = Color.rgb(0x78, 0x90, 0x9C); p.strokeWidth = 10f; p.strokeCap = Paint.Cap.ROUND
        c.drawLine(hx, hy, cx, cy, p); c.drawLine(hx, hy, tx, ty, p)
        p.style = Paint.Style.FILL; p.color = Color.rgb(0x45, 0x5A, 0x64); c.drawCircle(hx, hy, 15f, p)
        knob(c, cx, cy, Color.rgb(0x16, 0x65, 0xC0))
        val (rx, ry) = radiusKnob(); knob(c, rx, ry, Color.rgb(0x43, 0xA0, 0x47))
        knob(c, tx, ty, Color.rgb(0xFB, 0x8C, 0x00))
        // подпись радиуса
        p.color = Color.argb(0xDD, 0x20, 0x24, 0x2B)
        val label = String.format("r = %.1f cm", radius / Widgets.pxPerCm(a))
        p.textSize = a.dp(16).toFloat()
        val lw = p.measureText(label)
        c.drawRoundRect(RectF(hx + 18, hy - 30, hx + 34 + lw, hy + 8), 10f, 10f, p)
        p.color = Color.WHITE; c.drawText(label, hx + 26, hy - 4, p)
        // кнопки «окружность» и «закрыть»
        val bt = L.t("compassCircle")
        val bw = p.measureText(bt) + a.dp(24)
        circleBtn = RectF(cx - bw / 2 - a.dp(30), cy + a.dp(36), cx + bw / 2 - a.dp(30), cy + a.dp(80))
        closeBtn = RectF(circleBtn.right + a.dp(8), circleBtn.top, circleBtn.right + a.dp(56), circleBtn.bottom)
        p.color = Color.argb(0xDD, 0x20, 0x24, 0x2B); c.drawRoundRect(circleBtn, 18f, 18f, p)
        p.color = Th.bad; c.drawRoundRect(closeBtn, 18f, 18f, p)
        p.color = Color.WHITE; p.textAlign = Paint.Align.CENTER
        c.drawText(bt, circleBtn.centerX(), circleBtn.centerY() + p.textSize / 3, p)
        p.typeface = Icons.font; c.drawText(Icons.ch("close"), closeBtn.centerX(), closeBtn.centerY() + p.textSize / 2.5f, p)
        p.typeface = Typeface.DEFAULT; p.textAlign = Paint.Align.LEFT
    }

    private fun knob(c: Canvas, x: Float, y: Float, color: Int) {
        p.style = Paint.Style.FILL; p.color = color; c.drawCircle(x, y, knobR, p)
        p.style = Paint.Style.STROKE; p.color = Color.WHITE; p.strokeWidth = 3f; c.drawCircle(x, y, knobR, p)
        p.style = Paint.Style.FILL
    }

    override fun onTouchEvent(e: MotionEvent): Boolean {
        val x = e.x; val y = e.y
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                if (circleBtn.contains(x, y)) { drawArc(0.0, 2 * Math.PI); return true }
                if (closeBtn.contains(x, y)) { (parent as? ViewGroup)?.removeView(this); return true }
                val (tx, ty) = tip(); val (rx, ry) = radiusKnob()
                val r = knobR * 1.5f
                drag = when {
                    hypot(x - tx, y - ty) < r -> "pencil"
                    hypot(x - rx, y - ry) < r -> "radius"
                    hypot(x - cx, y - cy) < r -> "needle"
                    else -> return false // касание мимо циркуля уходит на доску
                }
                if (drag == "pencil") { arcStart = angle; arcSweep = 0.0 }
                lastX = x; lastY = y
            }
            MotionEvent.ACTION_MOVE -> {
                when (drag) {
                    "needle" -> { cx += x - lastX; cy += y - lastY }
                    "radius" -> radius = (hypot(x - cx, y - cy) / 0.55f).coerceIn(0.5f * Widgets.pxPerCm(a), 25 * Widgets.pxPerCm(a))
                    "pencil" -> {
                        val ang = atan2((y - cy).toDouble(), (x - cx).toDouble())
                        var d = ang - angle
                        while (d > Math.PI) d -= 2 * Math.PI
                        while (d < -Math.PI) d += 2 * Math.PI
                        angle += d
                        arcSweep = (arcSweep + d).coerceIn(-2 * Math.PI, 2 * Math.PI)
                    }
                }
                lastX = x; lastY = y
                invalidate()
            }
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                if (drag == "pencil" && abs(arcSweep) * radius > 4) drawArc(arcStart, arcSweep)
                drag = null; arcSweep = 0.0
                invalidate()
            }
        }
        return true
    }

    private fun drawArc(start: Double, sweep: Double) {
        val k = a.board.k
        val pts = Widgets.arcPoints(cx / k, cy / k, radius / k, start, sweep)
        a.board.addStrokes(listOf(Stroke(pts, a.board.penColor, a.board.penWidth)))
    }
}

/** Устранение предупреждения о неиспользуемом классе Matrix в старых версиях Kotlin. */
@Suppress("unused")
private val unusedMatrix = Matrix::class
