package uz.maktabtuch.app.board

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.DashPathEffect
import android.graphics.Matrix
import android.graphics.Paint
import android.graphics.Path
import android.graphics.PointF
import android.graphics.RectF
import android.text.Layout
import android.text.StaticLayout
import android.text.TextPaint
import android.view.MotionEvent
import android.view.View
import kotlin.math.abs
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.min
import kotlin.math.sin

enum class Tool { Select, Pen, Pencil, Highlighter, Eraser, AreaErase, Shape, Text, Recognize }
enum class ShapeKind { Line, Arrow, Rectangle, Ellipse, Triangle }

/**
 * Доска: рисование несколькими пальцами одновременно, ластик, фигуры, текст, выбор и перемещение.
 * Всё неподвижное рисуется в кэш-картинку, поэтому работает плавно и на слабых панелях.
 */
class BoardView(ctx: Context) : View(ctx) {
    var page: Page = Page(); private set
    var tool = Tool.Pen
        set(v) { field = v; if (v != Tool.Select) clearSelection(); invalidate() }
    var shape = ShapeKind.Rectangle
    var penColor = Color.BLACK
    var penWidth = 4f
    var pencilColor = Color.rgb(0x3A, 0x3D, 0x42)
    var pencilWidth = 1.5f
    var hlColor = Color.rgb(0xFF, 0xEB, 0x3B)
    var hlWidth = 24f
    var eraserSize = 40f
    var eraseWholeStroke = false
    /** solid, dash, dot */
    var lineStyle = "solid"

    // ----- обратные вызовы -----
    var onChanged: (() -> Unit)? = null
    var onSelection: ((Boolean) -> Unit)? = null
    var onTextRequest: ((x: Float, y: Float, existing: TextItem?) -> Unit)? = null
    var onStrokeAdded: ((Stroke) -> Unit)? = null
    /** Ручка распознавания: штрих закончен / палец снова коснулся доски. */
    var onRecognizeStroke: ((Stroke) -> Unit)? = null
    var onInkDown: (() -> Unit)? = null
    var onStrokeRemoved: ((Stroke) -> Unit)? = null
    var onPageReset: (() -> Unit)? = null
    /** Выравнивание линии по линейке/транспортиру (может заменить точки). */
    var snapper: ((Stroke) -> Unit)? = null
    var modelRenderer: ((ModelItem, Int, Int) -> Bitmap?)? = null
    var onModelOpen: ((ModelItem) -> Unit)? = null
    var pdfRenderer: ((Page) -> Bitmap?)? = null

    /** Масштаб: пиксели экрана на единицу доски. */
    val k get() = if (width > 0) width / BOARD_W else 1f
    val boardH get() = if (width > 0) height / k else 1080f

    // ----- кэш -----
    private var cache: Bitmap? = null
    private var cacheValid = false
    private val live = HashSet<Any>()

    private val strokePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; strokeCap = Paint.Cap.ROUND; strokeJoin = Paint.Join.ROUND
    }
    private val textPaint = TextPaint(Paint.ANTI_ALIAS_FLAG)
    private val bmpPaint = Paint(Paint.FILTER_BITMAP_FLAG or Paint.ANTI_ALIAS_FLAG)
    private val linePaint = Paint(Paint.ANTI_ALIAS_FLAG)
    private val selPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE; color = Color.rgb(0x15, 0x65, 0xC0); strokeWidth = 3f
        pathEffect = DashPathEffect(floatArrayOf(14f, 10f), 0f)
    }
    private val handlePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.rgb(0x15, 0x65, 0xC0) }

    fun setPage(p: Page) {
        page = p
        clearSelection()
        active.clear()
        cacheValid = false
        invalidate()
    }

    fun refresh() { cacheValid = false; invalidate() }

    // =====================================================================
    //  Рисование
    // =====================================================================

    override fun onSizeChanged(w: Int, h: Int, ow: Int, oh: Int) {
        cache?.recycle(); cache = null; cacheValid = false
    }

    override fun onDraw(c: Canvas) {
        if (width == 0 || height == 0) return
        if (!cacheValid) rebuildCache()
        cache?.let { c.drawBitmap(it, 0f, 0f, null) }
        c.save()
        c.scale(k, k)
        // Объекты, которые сейчас двигают
        if (live.isNotEmpty()) {
            for (it in page.items) if (it in live) drawItem(c, it)
            for (s in page.strokes) if (s in live) drawStroke(c, s)
        }
        for (s in active.values) drawStroke(c, s.stroke)
        drawOverlay(c)
        c.restore()
    }

    private fun rebuildCache() {
        if (cache == null || cache!!.width != width || cache!!.height != height) {
            cache?.recycle()
            cache = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888)
        }
        val c = Canvas(cache!!)
        c.save(); c.scale(k, k)
        drawPageContent(c, page, live)
        c.restore()
        cacheValid = true
    }

    /** Рисует страницу целиком (для кэша, миниатюр, экспорта в PNG/PDF). */
    fun drawPageContent(c: Canvas, p: Page, skip: Set<Any> = emptySet(), h: Float = boardH) {
        Backgrounds.draw(c, p.bg, BOARD_W, h, linePaint)
        if (p.pdf != null) {
            val bmp = p.pdfBitmap ?: pdfRenderer?.invoke(p)
            if (bmp != null) {
                val s = min(BOARD_W / bmp.width, h / bmp.height)
                val w = bmp.width * s; val hh = bmp.height * s
                val dst = RectF((BOARD_W - w) / 2, (h - hh) / 2, (BOARD_W + w) / 2, (h + hh) / 2)
                c.drawBitmap(bmp, null, dst, bmpPaint)
            }
        }
        for (it in p.items) if (it !is TextItem && it !in skip) drawItem(c, it)
        for (s in p.strokes) if (s !in skip) drawStroke(c, s)
        for (it in p.items) if (it is TextItem && it !in skip) drawItem(c, it)
    }

    fun drawStroke(c: Canvas, s: Stroke) {
        strokePaint.color = if (s.highlighter) Color.argb(0x80, Color.red(s.color), Color.green(s.color), Color.blue(s.color)) else s.color
        strokePaint.strokeWidth = s.width
        strokePaint.strokeCap = if (s.highlighter) Paint.Cap.SQUARE else Paint.Cap.ROUND
        c.drawPath(s.path(), strokePaint)
    }

    fun drawItem(c: Canvas, it: Item) {
        when (it) {
            is ImageItem -> it.bmp()?.let { b -> c.drawBitmap(b, null, it.bounds(), bmpPaint) }
            is TextItem -> drawText(c, it)
            is ModelItem -> {
                val pw = max(16, (it.w * k).toInt()); val ph = max(16, (it.h * k).toInt())
                val key = "${it.yaw}|${it.pitch}|${it.distance}|$pw|$ph"
                if (it.cache == null || it.cacheKey != key) {
                    it.cache = modelRenderer?.invoke(it, pw, ph); it.cacheKey = key
                }
                it.cache?.let { b -> c.drawBitmap(b, null, it.bounds(), bmpPaint) }
            }
        }
    }

    fun layoutFor(t: TextItem): StaticLayout {
        textPaint.textSize = t.size
        textPaint.color = t.color
        val lines = t.text.split('\n')
        val natural = lines.maxOf { textPaint.measureText(it) }.coerceAtLeast(1f)
        val w = if (t.width > 0) t.width else natural + 2
        @Suppress("DEPRECATION")
        val l = StaticLayout(t.text, textPaint, w.toInt().coerceAtLeast(10), Layout.Alignment.ALIGN_NORMAL, 1.05f, 0f, false)
        t.measuredW = w; t.measuredH = l.height.toFloat()
        return l
    }

    private fun drawText(c: Canvas, t: TextItem) {
        val l = layoutFor(t)
        c.save(); c.translate(t.x, t.y); l.draw(c); c.restore()
    }

    private fun drawOverlay(c: Canvas) {
        // Предпросмотр фигуры
        shapeStart?.let { a ->
            val b = shapeEnd ?: return@let
            strokePaint.color = penColor; strokePaint.strokeWidth = penWidth; strokePaint.strokeCap = Paint.Cap.ROUND
            for (poly in ShapeOutline.build(shape, a.x, a.y, b.x, b.y)) {
                val p = Path(); p.moveTo(poly[0], poly[1])
                var i = 2
                while (i < poly.size) { p.lineTo(poly[i], poly[i + 1]); i += 2 }
                c.drawPath(p, strokePaint)
            }
        }
        // Рамка выделения или стирания области
        rectStart?.let { a ->
            val b = rectEnd ?: return@let
            val r = RectF(min(a.x, b.x), min(a.y, b.y), max(a.x, b.x), max(a.y, b.y))
            selPaint.color = if (tool == Tool.AreaErase) Color.rgb(0xE5, 0x39, 0x35) else Color.rgb(0x15, 0x65, 0xC0)
            selPaint.strokeWidth = 3f / k
            c.drawRect(r, selPaint)
        }
        // Выделенные объекты
        val sb = selectionBounds()
        if (sb != null) {
            selPaint.color = Color.rgb(0x15, 0x65, 0xC0); selPaint.strokeWidth = 3f / k
            c.drawRect(sb, selPaint)
            val hr = handleR()
            c.drawCircle(sb.right, sb.bottom, hr, handlePaint)
            handlePaint.color = Color.WHITE
            c.drawCircle(sb.right, sb.bottom, hr * 0.45f, handlePaint)
            handlePaint.color = Color.rgb(0x15, 0x65, 0xC0)
        }
        // Курсор ластика
        eraserAt?.let { e ->
            linePaint.style = Paint.Style.STROKE; linePaint.color = Color.argb(0xAA, 0x80, 0x80, 0x80); linePaint.strokeWidth = 2f / k
            c.drawCircle(e.x, e.y, eraserSize / 2, linePaint)
            linePaint.style = Paint.Style.FILL
        }
    }

    private fun handleR() = 22f / k * resources.displayMetrics.density.coerceAtLeast(1f)

    // =====================================================================
    //  Касания
    // =====================================================================

    private class Active(val stroke: Stroke, var lastX: Float, var lastY: Float) {
        val pts = ArrayList<Float>()
    }

    private val active = HashMap<Int, Active>()
    private var shapeStart: PointF? = null
    private var shapeEnd: PointF? = null
    private var rectStart: PointF? = null
    private var rectEnd: PointF? = null
    private var eraserAt: PointF? = null
    private var gesturePointer = -1

    // Ластик: изменения за один жест — одно действие отмены
    private val eraseRemoved = ArrayList<Stroke>()
    private val eraseAdded = ArrayList<Stroke>()
    private val eraseItems = ArrayList<Item>()

    // Выбор
    val selStrokes = LinkedHashSet<Stroke>()
    val selItems = LinkedHashSet<Item>()
    private var dragMode = 0 // 0 нет, 1 перемещение, 2 масштаб, 3 вращение модели
    private var dragStart = PointF()
    private var dragLast = PointF()
    private var moved = PointF()
    private var scaleTotal = 1f
    private var scaleCenter = PointF()
    private var startDist = 0f
    private var downTime = 0L
    private var lastTapTime = 0L
    private var lastTapItem: Item? = null

    private fun bx(e: MotionEvent, i: Int) = e.getX(i) / k
    private fun by(e: MotionEvent, i: Int) = e.getY(i) / k

    @SuppressLint("ClickableViewAccessibility")
    override fun onTouchEvent(e: MotionEvent): Boolean {
        when (tool) {
            Tool.Pen, Tool.Pencil, Tool.Highlighter, Tool.Recognize -> inkTouch(e)
            Tool.Eraser -> eraserTouch(e)
            Tool.Shape -> shapeTouch(e)
            Tool.AreaErase, Tool.Select -> selectTouch(e)
            Tool.Text -> textTouch(e)
        }
        return true
    }

    // ----- Рисование линий (каждый палец — своя линия) -----

    private fun inkTouch(e: MotionEvent) {
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN, MotionEvent.ACTION_POINTER_DOWN -> {
                val i = e.actionIndex
                val id = e.getPointerId(i)
                val x = bx(e, i); val y = by(e, i)
                onInkDown?.invoke()
                val s = when (tool) {
                    Tool.Pencil -> Stroke(floatArrayOf(x, y), Color.argb(0xC8, Color.red(pencilColor), Color.green(pencilColor), Color.blue(pencilColor)), pencilWidth, pencil = true)
                    Tool.Highlighter -> Stroke(floatArrayOf(x, y), hlColor, hlWidth, highlighter = true)
                    else -> Stroke(floatArrayOf(x, y), penColor, penWidth)
                }
                val a = Active(s, x, y)
                a.pts.add(x); a.pts.add(y)
                active[id] = a
                invalidate()
            }
            MotionEvent.ACTION_MOVE -> {
                for (i in 0 until e.pointerCount) {
                    val a = active[e.getPointerId(i)] ?: continue
                    for (h in 0 until e.historySize) addPoint(a, e.getHistoricalX(i, h) / k, e.getHistoricalY(i, h) / k)
                    addPoint(a, bx(e, i), by(e, i))
                    a.stroke.pts = a.pts.toFloatArray()
                    a.stroke.invalidate()
                }
                invalidate()
            }
            MotionEvent.ACTION_UP, MotionEvent.ACTION_POINTER_UP -> {
                val id = e.getPointerId(e.actionIndex)
                active.remove(id)?.let { finishStroke(it.stroke) }
                invalidate()
            }
            MotionEvent.ACTION_CANCEL -> { active.values.forEach { finishStroke(it.stroke) }; active.clear(); invalidate() }
        }
    }

    private fun addPoint(a: Active, x: Float, y: Float) {
        val minStep = if (tool == Tool.Highlighter) 2f else 1f
        if (abs(x - a.lastX) + abs(y - a.lastY) < minStep) return
        a.pts.add(x); a.pts.add(y); a.lastX = x; a.lastY = y
    }

    private fun finishStroke(s: Stroke) {
        if (tool == Tool.Recognize) { addStrokes(listOf(s)); onRecognizeStroke?.invoke(s); return }
        snapper?.invoke(s)
        val pieces = if (!s.highlighter && lineStyle != "solid") Dashes.split(s, lineStyle) else listOf(s)
        addStrokes(pieces)
    }

    fun addStrokes(list: List<Stroke>, record: Boolean = true) {
        if (list.isEmpty()) return
        val p = page
        p.strokes.addAll(list)
        list.forEach { onStrokeAdded?.invoke(it) }
        if (record) push(Action(
            undo = { p.strokes.removeAll(list.toSet()); list.forEach { onStrokeRemoved?.invoke(it) } },
            redo = { p.strokes.addAll(list); list.forEach { onStrokeAdded?.invoke(it) } }
        ))
        if (cacheValid && cache != null && p === page) {
            val c = Canvas(cache!!); c.save(); c.scale(k, k)
            list.forEach { drawStroke(c, it) }
            // текст рисуется поверх линий
            if (p.items.any { it is TextItem }) cacheValid = false
            c.restore()
        } else cacheValid = false
        changed()
    }

    // ----- Ластик -----

    private fun eraserTouch(e: MotionEvent) {
        val i = e.actionIndex
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                eraseRemoved.clear(); eraseAdded.clear(); eraseItems.clear()
                gesturePointer = e.getPointerId(0)
                eraseAt(bx(e, 0), by(e, 0))
            }
            MotionEvent.ACTION_MOVE -> {
                val pi = e.findPointerIndex(gesturePointer).takeIf { it >= 0 } ?: return
                for (h in 0 until e.historySize) eraseAt(e.getHistoricalX(pi, h) / k, e.getHistoricalY(pi, h) / k)
                eraseAt(bx(e, pi), by(e, pi))
            }
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                eraserAt = null
                commitErase()
                invalidate()
            }
        }
        if (i < 0) return
    }

    private fun eraseAt(x: Float, y: Float) {
        eraserAt = PointF(x, y)
        val r = eraserSize / 2
        var any = false
        val it = page.strokes.listIterator()
        val newPieces = ArrayList<Stroke>()
        while (it.hasNext()) {
            val s = it.next()
            if (!s.hits(x, y, r)) continue
            it.remove(); any = true
            onStrokeRemoved?.invoke(s)
            if (eraseAdded.remove(s)) { /* кусок, созданный в этом же жесте */ } else eraseRemoved.add(s)
            if (!eraseWholeStroke) newPieces.addAll(cut(s, x, y, r))
        }
        if (newPieces.isNotEmpty()) { page.strokes.addAll(newPieces); eraseAdded.addAll(newPieces); newPieces.forEach { onStrokeAdded?.invoke(it) } }
        // Ластик стирает и текст с картинками
        val items = page.items.filter { (it is TextItem || it is ImageItem) && it.bounds().contains(x, y) }
        if (items.isNotEmpty()) { page.items.removeAll(items.toSet()); eraseItems.addAll(items); any = true }
        if (any) cacheValid = false
        invalidate()
    }

    private fun cut(s: Stroke, x: Float, y: Float, r: Float): List<Stroke> {
        val res = ArrayList<Stroke>()
        val pts = densify(s.pts, max(2f, r / 4))
        var cur = ArrayList<Float>()
        val rr = r + s.width / 3
        var i = 0
        while (i < pts.size) {
            val inside = hypot(pts[i] - x, pts[i + 1] - y) <= rr
            if (!inside) { cur.add(pts[i]); cur.add(pts[i + 1]) }
            else if (cur.size >= 4) { res.add(Stroke(cur.toFloatArray(), s.color, s.width, s.highlighter, s.pencil)); cur = ArrayList() }
            else cur.clear()
            i += 2
        }
        if (cur.size >= 4) res.add(Stroke(cur.toFloatArray(), s.color, s.width, s.highlighter, s.pencil))
        return res
    }

    private fun densify(p: FloatArray, step: Float): FloatArray {
        if (p.size < 4) return p
        val out = ArrayList<Float>(p.size)
        out.add(p[0]); out.add(p[1])
        var i = 2
        while (i < p.size) {
            val ax = p[i - 2]; val ay = p[i - 1]; val bx = p[i]; val by = p[i + 1]
            val n = (hypot(bx - ax, by - ay) / step).toInt()
            for (s in 1 until n) { val t = s.toFloat() / n; out.add(ax + (bx - ax) * t); out.add(ay + (by - ay) * t) }
            out.add(bx); out.add(by)
            i += 2
        }
        return out.toFloatArray()
    }

    private fun commitErase() {
        if (eraseRemoved.isEmpty() && eraseAdded.isEmpty() && eraseItems.isEmpty()) return
        val p = page
        val removed = eraseRemoved.toList(); val added = eraseAdded.toList(); val items = eraseItems.toList()
        push(Action(
            undo = {
                p.strokes.removeAll(added.toSet()); added.forEach { onStrokeRemoved?.invoke(it) }
                p.strokes.addAll(removed); removed.forEach { onStrokeAdded?.invoke(it) }
                p.items.addAll(items)
            },
            redo = {
                p.strokes.removeAll(removed.toSet()); removed.forEach { onStrokeRemoved?.invoke(it) }
                p.strokes.addAll(added); added.forEach { onStrokeAdded?.invoke(it) }
                p.items.removeAll(items.toSet())
            }
        ))
        eraseRemoved.clear(); eraseAdded.clear(); eraseItems.clear()
        changed()
    }

    // ----- Фигуры -----

    private fun shapeTouch(e: MotionEvent) {
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> { shapeStart = PointF(bx(e, 0), by(e, 0)); shapeEnd = PointF(bx(e, 0), by(e, 0)); invalidate() }
            MotionEvent.ACTION_MOVE -> { shapeEnd = PointF(bx(e, 0), by(e, 0)); invalidate() }
            MotionEvent.ACTION_UP -> {
                val a = shapeStart; val b = shapeEnd
                shapeStart = null; shapeEnd = null
                if (a != null && b != null && hypot(a.x - b.x, a.y - b.y) > 6) addShape(shape, a.x, a.y, b.x, b.y, penColor, penWidth)
                invalidate()
            }
            MotionEvent.ACTION_CANCEL -> { shapeStart = null; shapeEnd = null; invalidate() }
        }
    }

    fun addShape(kind: ShapeKind, x1: Float, y1: Float, x2: Float, y2: Float, color: Int, w: Float, record: Boolean = true) {
        val list = ShapeOutline.build(kind, x1, y1, x2, y2).map { Stroke(densify(it, 6f), color, w) }
        addStrokes(list, record)
    }

    // ----- Текст -----

    private fun textTouch(e: MotionEvent) {
        if (e.actionMasked != MotionEvent.ACTION_UP) return
        val x = bx(e, 0); val y = by(e, 0)
        val hit = page.items.lastOrNull { it is TextItem && it.bounds().contains(x, y) } as TextItem?
        onTextRequest?.invoke(x, y, hit)
    }

    /** Заменяет рукописные штрихи печатным текстом (одно действие отмены). */
    fun replaceStrokesWithText(strokes: List<Stroke>, item: TextItem) {
        val p = page
        val list = strokes.filter { it in p.strokes }
        p.strokes.removeAll(list.toSet()); list.forEach { onStrokeRemoved?.invoke(it) }
        p.items.add(item)
        push(Action(
            undo = { p.items.remove(item); p.strokes.addAll(list); list.forEach { onStrokeAdded?.invoke(it) } },
            redo = { p.strokes.removeAll(list.toSet()); list.forEach { onStrokeRemoved?.invoke(it) }; p.items.add(item) }
        ))
        cacheValid = false; invalidate(); changed()
    }

    fun addItem(item: Item, record: Boolean = true) {
        val p = page
        p.items.add(item)
        if (record) push(Action(undo = { p.items.remove(item) }, redo = { p.items.add(item) }))
        cacheValid = false; invalidate(); changed()
    }

    fun editText(t: TextItem, newText: String) {
        val old = t.text
        if (old == newText) return
        val p = page
        if (newText.isBlank()) {
            p.items.remove(t)
            push(Action(undo = { p.items.add(t) }, redo = { p.items.remove(t) }))
        } else {
            t.text = newText
            push(Action(undo = { t.text = old }, redo = { t.text = newText }))
        }
        cacheValid = false; invalidate(); changed()
    }

    // ----- Выбор, перемещение, масштаб, стирание области -----

    fun clearSelection() {
        val had = selStrokes.isNotEmpty() || selItems.isNotEmpty()
        selStrokes.clear(); selItems.clear()
        if (had) { onSelection?.invoke(false); invalidate() }
    }

    val hasSelection get() = selStrokes.isNotEmpty() || selItems.isNotEmpty()

    fun selectionBounds(): RectF? {
        if (!hasSelection) return null
        val r = RectF()
        var first = true
        for (s in selStrokes) { if (first) r.set(s.bounds()) else r.union(s.bounds()); first = false }
        for (it in selItems) { if (first) r.set(it.bounds()) else r.union(it.bounds()); first = false }
        return r
    }

    fun selectAllInRect(r: RectF) {
        selStrokes.clear(); selItems.clear()
        for (s in page.strokes) {
            var inside = 0
            var i = 0
            while (i < s.pts.size) { if (r.contains(s.pts[i], s.pts[i + 1])) inside++; i += 2 }
            if (inside * 2 >= s.count) selStrokes.add(s)
        }
        for (it in page.items) { val b = it.bounds(); if (r.contains(b.centerX(), b.centerY())) selItems.add(it) }
        onSelection?.invoke(hasSelection)
        invalidate()
    }

    private fun selectTouch(e: MotionEvent) {
        val x = bx(e, 0); val y = by(e, 0)
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                downTime = System.currentTimeMillis()
                dragStart.set(x, y); dragLast.set(x, y); moved.set(0f, 0f); scaleTotal = 1f
                dragMode = 0
                if (tool == Tool.AreaErase) { rectStart = PointF(x, y); rectEnd = PointF(x, y); return }
                val sb = selectionBounds()
                val hr = handleR() * 1.6f
                if (sb != null && hypot(x - sb.right, y - sb.bottom) <= hr) {
                    dragMode = 2; scaleCenter.set(sb.left, sb.top); startDist = max(1f, hypot(x - sb.left, y - sb.top))
                    beginLive(); return
                }
                // Касание 3D-модели вращает её (если она не выделена для перемещения)
                val model = page.items.lastOrNull { it is ModelItem && it.bounds().contains(x, y) } as ModelItem?
                if (model != null && !(sb != null && sb.contains(x, y) && model in selItems)) {
                    selStrokes.clear(); selItems.clear(); onSelection?.invoke(false)
                    rotating = model; dragMode = 3
                    beginLive(setOf(model)); return
                }
                if (sb != null && sb.contains(x, y)) { dragMode = 1; beginLive(); return }
                // Касание объекта — выделяем его сразу
                val item = page.items.lastOrNull { it.bounds().contains(x, y) }
                val stroke = if (item == null) page.strokes.lastOrNull { it.hits(x, y, 12f) } else null
                if (item != null || stroke != null) {
                    selStrokes.clear(); selItems.clear()
                    item?.let { selItems.add(it) }; stroke?.let { selStrokes.add(it) }
                    onSelection?.invoke(true)
                    dragMode = 1; beginLive(); return
                }
                clearSelection()
                rectStart = PointF(x, y); rectEnd = PointF(x, y)
            }
            MotionEvent.ACTION_POINTER_DOWN -> {
                if (e.pointerCount == 2 && hasSelection && dragMode == 1) {
                    dragMode = 2
                    val sb = selectionBounds()!!
                    scaleCenter.set(sb.centerX(), sb.centerY())
                    startDist = max(1f, hypot(bx(e, 0) - bx(e, 1), by(e, 0) - by(e, 1)))
                    pinch = true
                }
            }
            MotionEvent.ACTION_MOVE -> {
                when (dragMode) {
                    1 -> {
                        val dx = x - dragLast.x; val dy = y - dragLast.y
                        translateSelection(dx, dy); moved.offset(dx, dy)
                    }
                    2 -> {
                        val d = if (pinch && e.pointerCount >= 2) hypot(bx(e, 0) - bx(e, 1), by(e, 0) - by(e, 1)) else hypot(x - scaleCenter.x, y - scaleCenter.y)
                        val target = (d / startDist).coerceIn(0.1f, 20f)
                        val step = target / scaleTotal
                        if (abs(step - 1) > 0.002f) { scaleSelection(scaleCenter.x, scaleCenter.y, step); scaleTotal = target }
                    }
                    3 -> rotating?.let { m ->
                        m.yaw += (x - dragLast.x) * 0.5f
                        m.pitch = (m.pitch + (y - dragLast.y) * 0.5f).coerceIn(-89f, 89f)
                    }
                    else -> rectEnd = PointF(x, y)
                }
                dragLast.set(x, y)
                invalidate()
            }
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                when (dragMode) {
                    1 -> if (abs(moved.x) + abs(moved.y) > 0.5f) recordMove(moved.x, moved.y)
                        else maybeDoubleTap()
                    2 -> if (abs(scaleTotal - 1) > 0.002f) recordScale(scaleCenter.x, scaleCenter.y, scaleTotal)
                    3 -> { rotating?.let { m -> if (hypot(x - dragStart.x, y - dragStart.y) < 8) { selItems.clear(); selStrokes.clear(); selItems.add(m); onSelection?.invoke(true) } else changed() }; rotating = null }
                }
                pinch = false
                if (dragMode == 0) {
                    val a = rectStart; val b = rectEnd
                    if (a != null && b != null) {
                        val r = RectF(min(a.x, b.x), min(a.y, b.y), max(a.x, b.x), max(a.y, b.y))
                        if (r.width() > 8 || r.height() > 8) {
                            if (tool == Tool.AreaErase) eraseRect(r) else selectAllInRect(r)
                        }
                    }
                }
                rectStart = null; rectEnd = null
                dragMode = 0
                endLive()
                invalidate()
            }
        }
    }

    private var pinch = false
    private var rotating: ModelItem? = null

    private fun maybeDoubleTap() {
        val item = selItems.singleOrNull() ?: return
        val now = System.currentTimeMillis()
        if (now - lastTapTime < 400 && lastTapItem === item) {
            when (item) {
                is TextItem -> onTextRequest?.invoke(item.x, item.y, item)
                is ModelItem -> onModelOpen?.invoke(item)
                else -> {}
            }
            lastTapTime = 0
        } else { lastTapTime = now; lastTapItem = item }
    }

    private fun beginLive(set: Set<Any>? = null) {
        live.clear()
        live.addAll(set ?: (selStrokes + selItems))
        cacheValid = false
        invalidate()
    }

    private fun endLive() {
        if (live.isEmpty()) return
        live.clear(); cacheValid = false
    }

    private fun translateSelection(dx: Float, dy: Float) {
        selStrokes.forEach { it.translate(dx, dy) }
        selItems.forEach { it.x += dx; it.y += dy }
    }

    private fun scaleSelection(cx: Float, cy: Float, s: Float) {
        selStrokes.forEach { it.scale(cx, cy, s) }
        for (it in selItems) {
            it.x = cx + (it.x - cx) * s; it.y = cy + (it.y - cy) * s
            when (it) {
                is ImageItem -> { it.w *= s; it.h *= s }
                is ModelItem -> { it.w *= s; it.h *= s }
                is TextItem -> { it.size *= s; it.width *= s }
            }
        }
    }

    private fun recordMove(dx: Float, dy: Float) {
        val st = selStrokes.toList(); val its = selItems.toList()
        push(Action(
            undo = { st.forEach { it.translate(-dx, -dy) }; its.forEach { it.x -= dx; it.y -= dy }; resync(st) },
            redo = { st.forEach { it.translate(dx, dy) }; its.forEach { it.x += dx; it.y += dy }; resync(st) }
        ))
        resync(st)
        changed()
    }

    private fun recordScale(cx: Float, cy: Float, s: Float) {
        val st = selStrokes.toList(); val its = selItems.toList()
        fun apply(f: Float) {
            st.forEach { it.scale(cx, cy, f) }
            for (it in its) {
                it.x = cx + (it.x - cx) * f; it.y = cy + (it.y - cy) * f
                when (it) { is ImageItem -> { it.w *= f; it.h *= f }; is ModelItem -> { it.w *= f; it.h *= f }; is TextItem -> { it.size *= f; it.width *= f } }
            }
        }
        push(Action(undo = { apply(1 / s); resync(st) }, redo = { apply(s); resync(st) }))
        resync(st)
        changed()
    }

    /** Общая доска: изменённые линии отправляем заново. */
    private fun resync(st: List<Stroke>) {
        st.forEach { onStrokeRemoved?.invoke(it); onStrokeAdded?.invoke(it) }
    }

    private fun eraseRect(r: RectF) {
        val st = page.strokes.filter { s ->
            var inside = 0; var i = 0
            while (i < s.pts.size) { if (r.contains(s.pts[i], s.pts[i + 1])) inside++; i += 2 }
            inside > 0
        }
        val its = page.items.filter { RectF.intersects(r, it.bounds()) }
        removeObjects(st, its)
    }

    fun deleteSelection() {
        removeObjects(selStrokes.toList(), selItems.toList())
        clearSelection()
    }

    fun removeObjects(st: List<Stroke>, its: List<Item>) {
        if (st.isEmpty() && its.isEmpty()) return
        val p = page
        p.strokes.removeAll(st.toSet()); p.items.removeAll(its.toSet())
        st.forEach { onStrokeRemoved?.invoke(it) }
        push(Action(
            undo = { p.strokes.addAll(st); p.items.addAll(its); st.forEach { onStrokeAdded?.invoke(it) } },
            redo = { p.strokes.removeAll(st.toSet()); p.items.removeAll(its.toSet()); st.forEach { onStrokeRemoved?.invoke(it) } }
        ))
        cacheValid = false; invalidate(); changed()
    }

    fun duplicateSelection() {
        if (!hasSelection) return
        val st = selStrokes.map { it.copy().apply { translate(40f, 40f) } }
        val its = selItems.map { it.copy().apply { x += 40f; y += 40f } }
        val p = page
        p.strokes.addAll(st); p.items.addAll(its)
        st.forEach { onStrokeAdded?.invoke(it) }
        push(Action(
            undo = { p.strokes.removeAll(st.toSet()); p.items.removeAll(its.toSet()); st.forEach { onStrokeRemoved?.invoke(it) } },
            redo = { p.strokes.addAll(st); p.items.addAll(its); st.forEach { onStrokeAdded?.invoke(it) } }
        ))
        selStrokes.clear(); selItems.clear(); selStrokes.addAll(st); selItems.addAll(its)
        onSelection?.invoke(true)
        cacheValid = false; invalidate(); changed()
    }

    fun clearPage() {
        val p = page
        val st = p.strokes.toList(); val its = p.items.toList(); val isf = p.isfInk
        if (st.isEmpty() && its.isEmpty() && isf.isEmpty()) return
        p.strokes.clear(); p.items.clear(); p.isfInk = ""
        push(Action(undo = { p.strokes.addAll(st); p.items.addAll(its); p.isfInk = isf; onPageReset?.invoke() },
            redo = { p.strokes.clear(); p.items.clear(); p.isfInk = ""; onPageReset?.invoke() }))
        clearSelection()
        onPageReset?.invoke()
        cacheValid = false; invalidate(); changed()
    }

    fun setBackground(bg: Bg) {
        val p = page; val old = p.bg
        if (old == bg) return
        p.bg = bg
        push(Action(undo = { p.bg = old }, redo = { p.bg = bg }))
        cacheValid = false; invalidate(); changed()
    }

    // ----- Отмена -----

    private fun push(a: Action) { page.undo.addLast(a); page.redo.clear(); if (page.undo.size > 300) page.undo.removeFirst() }

    fun undo() {
        val a = page.undo.removeLastOrNull() ?: return
        clearSelection(); a.undo(); page.redo.addLast(a)
        cacheValid = false; invalidate(); changed()
    }

    fun redo() {
        val a = page.redo.removeLastOrNull() ?: return
        clearSelection(); a.redo(); page.undo.addLast(a)
        cacheValid = false; invalidate(); changed()
    }

    fun changed() = onChanged?.invoke()

    /** Снимок страницы в картинку (экспорт PNG/PDF, миниатюры). */
    fun renderPage(p: Page, w: Int, h: Int): Bitmap {
        val bmp = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888)
        val c = Canvas(bmp)
        val s = w / BOARD_W
        c.scale(s, s)
        drawPageContent(c, p, emptySet(), h / s)
        return bmp
    }
}

/** Контуры фигур — как в Windows-версии (ShapeBuilder.Outline). */
object ShapeOutline {
    fun build(kind: ShapeKind, ax: Float, ay: Float, bx: Float, by: Float): List<FloatArray> {
        val x1 = min(ax, bx); val y1 = min(ay, by); val x2 = max(ax, bx); val y2 = max(ay, by)
        return when (kind) {
            ShapeKind.Line -> listOf(floatArrayOf(ax, ay, bx, by))
            ShapeKind.Arrow -> {
                val res = arrayListOf(floatArrayOf(ax, ay, bx, by))
                val len = hypot(ax - bx, ay - by)
                if (len > 1) {
                    val vx = (ax - bx) / len; val vy = (ay - by) / len
                    val head = min(40f, max(16f, len * 0.25f))
                    fun rot(deg: Double): Pair<Float, Float> {
                        val r = Math.toRadians(deg); val c = cos(r).toFloat(); val s = sin(r).toFloat()
                        return Pair(vx * c - vy * s, vx * s + vy * c)
                    }
                    val (p1x, p1y) = rot(28.0); val (p2x, p2y) = rot(-28.0)
                    res.add(floatArrayOf(bx + p1x * head, by + p1y * head, bx, by, bx + p2x * head, by + p2y * head))
                }
                res
            }
            ShapeKind.Rectangle -> listOf(floatArrayOf(x1, y1, x2, y1, x2, y2, x1, y2, x1, y1))
            ShapeKind.Triangle -> listOf(floatArrayOf((x1 + x2) / 2, y1, x2, y2, x1, y2, (x1 + x2) / 2, y1))
            ShapeKind.Ellipse -> {
                val cx = (x1 + x2) / 2; val cy = (y1 + y2) / 2; val rx = (x2 - x1) / 2; val ry = (y2 - y1) / 2
                val n = 72
                val pts = FloatArray((n + 1) * 2)
                for (i in 0..n) {
                    val t = 2 * Math.PI * i / n
                    pts[i * 2] = (cx + rx * cos(t)).toFloat(); pts[i * 2 + 1] = (cy + ry * sin(t)).toFloat()
                }
                listOf(pts)
            }
        }
    }
}

/** Пунктир и точки: линию режем на короткие штрихи. */
object Dashes {
    fun split(s: Stroke, style: String): List<Stroke> {
        val w = max(1.5f, s.width)
        val dash = if (style == "dot") 0.01f else w * 4 + 8
        val gap = if (style == "dot") w * 2 + 6 else w * 2.5f + 6
        val p = s.pts
        if (p.size < 4) return listOf(s)
        val res = ArrayList<Stroke>()
        var cur = arrayListOf(p[0], p[1])
        var drawing = true
        var run = 0f
        var i = 2
        while (i < p.size) {
            val ax = p[i - 2]; val ay = p[i - 1]; val bx = p[i]; val by = p[i + 1]
            val seg = hypot(bx - ax, by - ay)
            var pos = 0f
            while (seg - pos > 1e-4f) {
                val limit = if (drawing) dash else gap
                val step = min(limit - run, seg - pos)
                pos += step; run += step
                val t = pos / seg
                val x = ax + (bx - ax) * t; val y = ay + (by - ay) * t
                if (drawing) { cur.add(x); cur.add(y) }
                if (run >= limit - 1e-4f) {
                    if (drawing) { res.add(piece(cur, s)); cur = ArrayList() } else { cur.add(x); cur.add(y) }
                    drawing = !drawing; run = 0f
                }
            }
            i += 2
        }
        if (drawing && cur.size >= 2) res.add(piece(cur, s))
        return if (res.size < 2) listOf(s) else res
    }

    private fun piece(c: List<Float>, s: Stroke): Stroke {
        val a = if (c.size == 2) floatArrayOf(c[0], c[1], c[0] + 0.3f, c[1] + 0.3f) else c.toFloatArray()
        return Stroke(a, s.color, s.width, s.highlighter, s.pencil)
    }
}

/** Фоны доски — как в Windows-версии. */
object Backgrounds {
    fun draw(c: Canvas, bg: Bg, w: Float, h: Float, p: Paint) {
        p.style = Paint.Style.FILL
        when (bg) {
            Bg.Green -> { c.drawColor(Color.rgb(0x1E, 0x4D, 0x3A)); return }
            Bg.Black -> { c.drawColor(Color.rgb(0x14, 0x16, 0x1A)); return }
            else -> c.drawColor(Color.WHITE)
        }
        p.strokeWidth = 1.2f
        when (bg) {
            Bg.Grid -> grid(c, w, h, 40f, Color.rgb(0xCF, 0xDD, 0xEE), true, p)
            Bg.Lines -> grid(c, w, h, 48f, Color.rgb(0xBF, 0xD0, 0xE6), false, p)
            Bg.Coord -> {
                grid(c, w, h, 40f, Color.rgb(0xDD, 0xE6, 0xF2), true, p)
                val cx = (Math.round(w / 2 / 40) * 40).toFloat(); val cy = (Math.round(h / 2 / 40) * 40).toFloat()
                p.color = Color.rgb(0x37, 0x47, 0x5A); p.strokeWidth = 2.5f
                c.drawLine(0f, cy, w, cy, p); c.drawLine(cx, 0f, cx, h, p)
                // стрелки и подписи осей
                c.drawLine(w - 18, cy - 9, w - 2, cy, p); c.drawLine(w - 18, cy + 9, w - 2, cy, p)
                c.drawLine(cx - 9, 18f, cx, 2f, p); c.drawLine(cx + 9, 18f, cx, 2f, p)
                p.textSize = 16f; p.strokeWidth = 1f
                var i = -40
                while (i <= 40) {
                    if (i != 0) {
                        val x = cx + i * 40; val y = cy + i * 40
                        if (x in 10f..w - 30) { c.drawLine(x, cy - 5, x, cy + 5, p); c.drawText(i.toString(), x - 6, cy + 22, p) }
                        if (y in 30f..h - 10) { c.drawLine(cx - 5, y, cx + 5, y, p); c.drawText((-i).toString(), cx + 8, y + 5, p) }
                    }
                    i++
                }
                p.textSize = 22f
                c.drawText("x", w - 24, cy - 14, p); c.drawText("y", cx + 14, 22f, p); c.drawText("0", cx - 16, cy + 22, p)
            }
            Bg.Dots -> {
                p.color = Color.rgb(0xA9, 0xB8, 0xCC)
                var y = 40f
                while (y < h) { var x = 40f; while (x < w) { c.drawCircle(x, y, 2.4f, p); x += 40f }; y += 40f }
            }
            Bg.Music -> {
                p.color = Color.rgb(0x9A, 0xA8, 0xBA); p.strokeWidth = 1.6f
                var top = 90f
                while (top + 4 * 14 < h - 40) {
                    for (l in 0 until 5) c.drawLine(60f, top + l * 14, w - 60, top + l * 14, p)
                    top += 130f
                }
            }
            else -> {}
        }
    }

    private fun grid(c: Canvas, w: Float, h: Float, step: Float, color: Int, vertical: Boolean, p: Paint) {
        p.color = color
        var y = step
        while (y < h) { c.drawLine(0f, y, w, y, p); y += step }
        if (vertical) { var x = step; while (x < w) { c.drawLine(x, 0f, x, h, p); x += step } }
    }

    fun preview(bg: Bg, w: Int, h: Int): Bitmap {
        val b = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888)
        val c = Canvas(b)
        val s = w / 240f
        c.scale(s, s)
        draw(c, bg, 240f, h / s, Paint(Paint.ANTI_ALIAS_FLAG))
        return b
    }
}

@Suppress("unused")
private fun Matrix.mapPoint(x: Float, y: Float): PointF { val a = floatArrayOf(x, y); mapPoints(a); return PointF(a[0], a[1]) }

@Suppress("unused")
private fun angle(ax: Float, ay: Float, bx: Float, by: Float) = atan2(by - ay, bx - ax)
