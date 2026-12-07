package uz.maktabtuch.app.board

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Color
import android.graphics.Path
import android.graphics.RectF
import android.util.Base64
import org.json.JSONArray
import org.json.JSONObject
import uz.maktabtuch.app.argbHex
import uz.maktabtuch.app.parseColor
import java.io.File
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.min

enum class Bg { White, Grid, Lines, Dots, Coord, Music, Green, Black;
    val dark get() = this == Green || this == Black
}

/** Логическая ширина доски. Высота = ширина × (высота экрана / ширина экрана). Так урок выглядит одинаково на разных панелях. */
const val BOARD_W = 1920f

/** Рукописная линия: точки (x, y по очереди) в координатах доски. */
class Stroke(var pts: FloatArray, var color: Int, var width: Float, var highlighter: Boolean = false, var pencil: Boolean = false) {
    private var cachedPath: Path? = null
    private var cachedBounds: RectF? = null

    val count get() = pts.size / 2

    fun path(): Path {
        cachedPath?.let { return it }
        val p = Path()
        if (pts.size >= 2) {
            p.moveTo(pts[0], pts[1])
            if (pts.size == 2) p.lineTo(pts[0] + 0.1f, pts[1] + 0.1f)
            else if (highlighter || pencil || pts.size < 6) {
                var i = 2
                while (i < pts.size) { p.lineTo(pts[i], pts[i + 1]); i += 2 }
            } else {
                // Сглаживание: квадратичные кривые через середины отрезков
                var i = 2
                while (i < pts.size - 2) {
                    val mx = (pts[i] + pts[i + 2]) / 2; val my = (pts[i + 1] + pts[i + 3]) / 2
                    p.quadTo(pts[i], pts[i + 1], mx, my)
                    i += 2
                }
                p.lineTo(pts[pts.size - 2], pts[pts.size - 1])
            }
        }
        cachedPath = p
        return p
    }

    fun bounds(): RectF {
        cachedBounds?.let { return it }
        var x1 = Float.MAX_VALUE; var y1 = Float.MAX_VALUE; var x2 = -Float.MAX_VALUE; var y2 = -Float.MAX_VALUE
        var i = 0
        while (i < pts.size) { x1 = min(x1, pts[i]); x2 = max(x2, pts[i]); y1 = min(y1, pts[i + 1]); y2 = max(y2, pts[i + 1]); i += 2 }
        val h = width / 2
        return RectF(x1 - h, y1 - h, x2 + h, y2 + h).also { cachedBounds = it }
    }

    fun invalidate() { cachedPath = null; cachedBounds = null }

    fun translate(dx: Float, dy: Float) {
        var i = 0
        while (i < pts.size) { pts[i] += dx; pts[i + 1] += dy; i += 2 }
        invalidate()
    }

    fun scale(cx: Float, cy: Float, k: Float) {
        var i = 0
        while (i < pts.size) { pts[i] = cx + (pts[i] - cx) * k; pts[i + 1] = cy + (pts[i + 1] - cy) * k; i += 2 }
        width *= k
        invalidate()
    }

    /** Проходит ли линия рядом с точкой (для ластика «линию целиком» и выбора касанием). */
    fun hits(x: Float, y: Float, r: Float): Boolean {
        val b = bounds()
        if (x < b.left - r || x > b.right + r || y < b.top - r || y > b.bottom + r) return false
        val rr = r + width / 2
        if (pts.size == 2) return hypot(pts[0] - x, pts[1] - y) <= rr
        var i = 2
        while (i < pts.size) {
            if (segDist(x, y, pts[i - 2], pts[i - 1], pts[i], pts[i + 1]) <= rr) return true
            i += 2
        }
        return false
    }

    fun copy() = Stroke(pts.copyOf(), color, width, highlighter, pencil)

    fun toJson(): JSONObject = JSONObject().apply {
        put("c", argbHex(color)); put("w", width.toDouble())
        if (highlighter) put("h", true)
        if (pencil) put("pc", true)
        val a = JSONArray()
        for (v in pts) a.put(Math.round(v * 10) / 10.0)
        put("p", a)
    }

    companion object {
        fun segDist(px: Float, py: Float, ax: Float, ay: Float, bx: Float, by: Float): Float {
            val dx = bx - ax; val dy = by - ay
            val l2 = dx * dx + dy * dy
            if (l2 < 1e-6f) return hypot(px - ax, py - ay)
            val t = (((px - ax) * dx + (py - ay) * dy) / l2).coerceIn(0f, 1f)
            return hypot(px - (ax + t * dx), py - (ay + t * dy))
        }

        fun fromJson(o: JSONObject): Stroke? {
            val a = o.optJSONArray("p") ?: return null
            if (a.length() < 2) return null
            val pts = FloatArray(a.length() and 1.inv()) { a.optDouble(it).toFloat() }
            return Stroke(pts, parseColor(o.optString("c"), Color.BLACK), o.optDouble("w", 4.0).toFloat(), o.optBoolean("h"), o.optBoolean("pc"))
        }
    }
}

/** Объект на доске, который можно двигать: текст, картинка, 3D-модель. */
sealed class Item {
    var x = 0f
    var y = 0f
    abstract fun bounds(): RectF
    abstract fun copy(): Item
}

class TextItem(var text: String, var color: Int, var size: Float, var width: Float = 0f) : Item() {
    var measuredW = 0f
    var measuredH = 0f
    override fun bounds() = RectF(x, y, x + max(measuredW, 40f), y + max(measuredH, size * 1.3f))
    override fun copy() = TextItem(text, color, size, width).also { it.x = x; it.y = y; it.measuredW = measuredW; it.measuredH = measuredH }
}

class ImageItem(var bytes: ByteArray, var w: Float, var h: Float) : Item() {
    @Transient var bitmap: Bitmap? = null
    fun bmp(): Bitmap? {
        if (bitmap == null) bitmap = decodeScaled(bytes, 2048)
        return bitmap
    }
    override fun bounds() = RectF(x, y, x + w, y + h)
    override fun copy() = ImageItem(bytes, w, h).also { it.x = x; it.y = y; it.bitmap = bitmap }

    companion object {
        fun decodeScaled(bytes: ByteArray, maxSide: Int): Bitmap? {
            val o = BitmapFactory.Options().apply { inJustDecodeBounds = true }
            BitmapFactory.decodeByteArray(bytes, 0, bytes.size, o)
            var s = 1
            while (max(o.outWidth, o.outHeight) / s > maxSide) s *= 2
            return BitmapFactory.decodeByteArray(bytes, 0, bytes.size, BitmapFactory.Options().apply { inSampleSize = s })
        }
    }
}

/** 3D-модель на странице (формат общий с Windows: MktModel). */
class ModelItem(var key: String, var title: String, var w: Float, var h: Float) : Item() {
    var yaw = 25f
    var pitch = 15f
    var distance = 5.5f
    var glb = ""
    var locked = false
    @Transient var cache: Bitmap? = null
    @Transient var cacheKey = ""
    override fun bounds() = RectF(x, y, x + w, y + h)
    override fun copy() = ModelItem(key, title, w, h).also {
        it.x = x; it.y = y; it.yaw = yaw; it.pitch = pitch; it.distance = distance; it.glb = glb; it.locked = locked
    }
}

/** Действие для отмены/возврата. */
class Action(val undo: () -> Unit, val redo: () -> Unit)

class Page {
    val strokes = ArrayList<Stroke>()
    val items = ArrayList<Item>()
    var bg = Bg.White
    var pdf: String? = null
    var pdfPage = 0
    /** Чернила из Windows-файла (ISF), которые Android не умеет показать — сохраняем как есть. */
    var isfInk = ""
    val undo = ArrayDeque<Action>()
    val redo = ArrayDeque<Action>()
    @Transient var pdfBitmap: Bitmap? = null

    fun isEmpty() = strokes.isEmpty() && items.isEmpty() && pdf == null && isfInk.isEmpty()
}

/**
 * Файл урока .mkt — JSON, общий с Windows-версией.
 * Windows хранит чернила в формате ISF (поле ink); Android пишет линии в переносимое поле strokes,
 * которое понимает и Windows-версия.
 */
object MktFile {
    fun save(file: File, pages: List<Page>) {
        val tmp = File(file.path + ".tmp")
        tmp.writeText(toJson(pages).toString(), Charsets.UTF_8)
        if (!tmp.renameTo(file)) { file.delete(); tmp.renameTo(file) }
    }

    fun toJson(pages: List<Page>): JSONObject {
        val root = JSONObject().put("format", "maktabtuch").put("version", 1).put("boardWidth", BOARD_W.toDouble())
        val arr = JSONArray()
        for (p in pages) {
            val o = JSONObject()
            o.put("background", p.bg.name)
            o.put("ink", p.isfInk)
            val st = JSONArray(); p.strokes.forEach { st.put(it.toJson()) }
            o.put("strokes", st)
            val texts = JSONArray(); val images = JSONArray(); val models = JSONArray()
            for (it in p.items) when (it) {
                is TextItem -> if (it.text.isNotBlank()) texts.put(JSONObject().put("x", it.x.toDouble()).put("y", it.y.toDouble())
                    .put("width", it.width.toDouble()).put("text", it.text).put("color", argbHex(it.color)).put("size", it.size.toDouble()))
                is ImageItem -> images.put(JSONObject().put("x", it.x.toDouble()).put("y", it.y.toDouble()).put("w", it.w.toDouble()).put("h", it.h.toDouble())
                    .put("data", Base64.encodeToString(it.bytes, Base64.NO_WRAP)))
                is ModelItem -> models.put(JSONObject().put("x", it.x.toDouble()).put("y", it.y.toDouble()).put("w", it.w.toDouble()).put("h", it.h.toDouble())
                    .put("yaw", it.yaw.toDouble()).put("pitch", it.pitch.toDouble()).put("distance", it.distance.toDouble())
                    .put("key", it.key).put("title", it.title).put("glb", it.glb).put("locked", it.locked))
            }
            o.put("texts", texts); o.put("images", images); o.put("models", models)
            if (p.pdf != null) o.put("pdf", p.pdf)
            o.put("pdfPage", p.pdfPage)
            arr.put(o)
        }
        return root.put("pages", arr)
    }

    fun load(text: String): List<Page> {
        val root = JSONObject(text)
        if (root.optString("format") != "maktabtuch") throw IllegalArgumentException("not a Maktabtuch file")
        val pages = ArrayList<Page>()
        val arr = root.optJSONArray("pages") ?: JSONArray()
        // Урок с доски другой ширины (Windows-панель) приводим к логической ширине 1920
        val bw = root.optDouble("boardWidth", 0.0)
        val k = if (bw > 0) (BOARD_W / bw).toFloat() else 1f
        for (i in 0 until arr.length()) {
            val o = arr.getJSONObject(i)
            val p = Page()
            p.bg = try { Bg.valueOf(o.optString("background", "White")) } catch (e: Exception) { Bg.White }
            p.pdf = if (o.isNull("pdf")) null else o.optString("pdf").ifEmpty { null }
            p.pdfPage = o.optInt("pdfPage")
            val st = o.optJSONArray("strokes")
            if (st != null) for (k in 0 until st.length()) Stroke.fromJson(st.getJSONObject(k))?.let { p.strokes.add(it) }
            // ISF без strokes (старые Windows-файлы): сохраняем, чтобы не потерять при пересохранении
            if (st == null || st.length() == 0) p.isfInk = o.optString("ink", "")
            o.optJSONArray("images")?.let { a ->
                for (k in 0 until a.length()) {
                    val m = a.getJSONObject(k)
                    val bytes = try { Base64.decode(m.optString("data"), Base64.DEFAULT) } catch (e: Exception) { continue }
                    p.items.add(ImageItem(bytes, m.optDouble("w", 300.0).toFloat(), m.optDouble("h", 200.0).toFloat()).apply {
                        x = m.optDouble("x").toFloat(); y = m.optDouble("y").toFloat()
                    })
                }
            }
            o.optJSONArray("texts")?.let { a ->
                for (k in 0 until a.length()) {
                    val m = a.getJSONObject(k)
                    p.items.add(TextItem(m.optString("text"), parseColor(m.optString("color"), Color.BLACK), m.optDouble("size", 32.0).toFloat(), m.optDouble("width", 0.0).toFloat()).apply {
                        x = m.optDouble("x").toFloat(); y = m.optDouble("y").toFloat()
                    })
                }
            }
            o.optJSONArray("models")?.let { a ->
                for (k in 0 until a.length()) {
                    val m = a.getJSONObject(k)
                    p.items.add(ModelItem(m.optString("key"), m.optString("title"), m.optDouble("w", 400.0).toFloat(), m.optDouble("h", 400.0).toFloat()).apply {
                        x = m.optDouble("x").toFloat(); y = m.optDouble("y").toFloat()
                        yaw = m.optDouble("yaw", 25.0).toFloat(); pitch = m.optDouble("pitch", 15.0).toFloat()
                        distance = m.optDouble("distance", 5.5).toFloat(); glb = m.optString("glb"); locked = m.optBoolean("locked")
                    })
                }
            }
            if (kotlin.math.abs(k - 1f) > 0.01f) {
                p.strokes.forEach { it.scale(0f, 0f, k) }
                for (it in p.items) {
                    it.x *= k; it.y *= k
                    when (it) { is ImageItem -> { it.w *= k; it.h *= k }; is ModelItem -> { it.w *= k; it.h *= k }; is TextItem -> { it.size *= k; it.width *= k } }
                }
            }
            pages.add(p)
        }
        if (pages.isEmpty()) pages.add(Page())
        return pages
    }
}
