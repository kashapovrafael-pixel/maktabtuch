package uz.maktabtuch.app.games

import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Path
import android.graphics.RectF
import android.view.View

/** Собственные мультяшные персонажи для игр (те же, что в Windows-версии), нарисованные простыми фигурами. */
object Characters {
    const val COUNT = 8
    val keys = listOf("chFox", "chBear", "chBunny", "chCat", "chOwl", "chRobot", "chDragon", "chPenguin")

    private val p = Paint(Paint.ANTI_ALIAS_FLAG)
    private const val DARK = 0xFF26272B.toInt()
    private const val WHITE = Color.WHITE

    private fun c(rgb: Int) = (0xFF000000.toInt() or rgb)

    private fun e(cv: Canvas, x: Float, y: Float, w: Float, h: Float, fill: Int) {
        p.style = Paint.Style.FILL; p.color = fill; cv.drawOval(RectF(x, y, x + w, y + h), p)
    }

    /** Путь в формате «M x,y L x,y Q x,y x,y Z» (как в XAML). */
    private fun path(d: String): Path {
        val path = Path()
        val t = Regex("[MLQZ]|-?[0-9.]+").findAll(d).map { it.value }.toList()
        var i = 0
        var cmd = 'M'
        while (i < t.size) {
            val tok = t[i]
            if (tok[0] in "MLQZ") { cmd = tok[0]; i++; if (cmd == 'Z') path.close(); continue }
            when (cmd) {
                'M' -> { path.moveTo(tok.toFloat(), t[i + 1].toFloat()); i += 2 }
                'L' -> { path.lineTo(tok.toFloat(), t[i + 1].toFloat()); i += 2 }
                'Q' -> { path.quadTo(tok.toFloat(), t[i + 1].toFloat(), t[i + 2].toFloat(), t[i + 3].toFloat()); i += 4 }
                else -> i++
            }
        }
        return path
    }

    private fun pth(cv: Canvas, d: String, fill: Int, stroke: Int = 0, th: Float = 0f) {
        val path = path(d)
        if (fill != 0) { p.style = Paint.Style.FILL; p.color = fill; cv.drawPath(path, p) }
        if (th > 0) { p.style = Paint.Style.STROKE; p.color = stroke; p.strokeWidth = th; p.strokeJoin = Paint.Join.ROUND; cv.drawPath(path, p) }
    }

    private fun line(cv: Canvas, x1: Float, y1: Float, x2: Float, y2: Float, color: Int, th: Float) {
        p.style = Paint.Style.STROKE; p.color = color; p.strokeWidth = th; cv.drawLine(x1, y1, x2, y2, p)
    }

    private fun rect(cv: Canvas, x: Float, y: Float, w: Float, h: Float, r: Float, fill: Int, stroke: Int = 0, th: Float = 0f) {
        p.style = Paint.Style.FILL; p.color = fill; cv.drawRoundRect(RectF(x, y, x + w, y + h), r, r, p)
        if (th > 0) { p.style = Paint.Style.STROKE; p.color = stroke; p.strokeWidth = th; cv.drawRoundRect(RectF(x, y, x + w, y + h), r, r, p) }
    }

    private fun eyes(cv: Canvas, y: Float, r: Float = 7f, gap: Float = 17f) {
        e(cv, 50 - gap - r - 3, y - r - 3, r * 2 + 6, r * 2 + 6, WHITE)
        e(cv, 50 + gap - r - 3, y - r - 3, r * 2 + 6, r * 2 + 6, WHITE)
        e(cv, 50 - gap - r + 2, y - r + 1, r * 2, r * 2, DARK)
        e(cv, 50 + gap - r + 2, y - r + 1, r * 2, r * 2, DARK)
        e(cv, 50 - gap + 2, y - 4, 4f, 4f, WHITE)
        e(cv, 50 + gap + 2, y - 4, 4f, 4f, WHITE)
    }

    private fun smile(cv: Canvas, y: Float) = pth(cv, "M40,$y Q50,${y + 9} 60,$y", 0, DARK, 3f)

    /** Рисует персонажа kind в квадрат size×size с левым верхним углом (x, y). */
    fun draw(cv: Canvas, kind: Int, x: Float, y: Float, size: Float) {
        cv.save(); cv.translate(x, y); cv.scale(size / 100f, size / 100f)
        when (kind) {
            0 -> { // лисёнок
                pth(cv, "M18,40 L22,6 L44,28 Z", c(0xF57C00)); pth(cv, "M82,40 L78,6 L56,28 Z", c(0xF57C00))
                pth(cv, "M24,30 L25,14 L37,27 Z", c(0x4E2A12)); pth(cv, "M76,30 L75,14 L63,27 Z", c(0x4E2A12))
                e(cv, 12f, 22f, 76f, 70f, c(0xFB8C00))
                pth(cv, "M22,62 Q50,98 78,62 Q64,70 50,70 Q36,70 22,62 Z", WHITE)
                eyes(cv, 50f, 6f); e(cv, 44f, 66f, 12f, 9f, DARK)
            }
            1 -> { // медвежонок
                e(cv, 10f, 12f, 28f, 28f, c(0x8D5A3B)); e(cv, 62f, 12f, 28f, 28f, c(0x8D5A3B))
                e(cv, 17f, 19f, 14f, 14f, c(0xD7A47F)); e(cv, 69f, 19f, 14f, 14f, c(0xD7A47F))
                e(cv, 11f, 22f, 78f, 72f, c(0xA0693F)); e(cv, 32f, 60f, 36f, 26f, c(0xE3BC96))
                eyes(cv, 48f, 6f); e(cv, 43f, 63f, 14f, 10f, DARK); smile(cv, 76f)
            }
            2 -> { // зайчик
                e(cv, 24f, 0f, 20f, 52f, c(0xE0E3E8)); e(cv, 56f, 0f, 20f, 52f, c(0xE0E3E8))
                e(cv, 29f, 8f, 10f, 38f, c(0xF8BBD0)); e(cv, 61f, 8f, 10f, 38f, c(0xF8BBD0))
                e(cv, 13f, 30f, 74f, 66f, c(0xEEF0F3)); eyes(cv, 58f, 6f)
                e(cv, 45f, 70f, 10f, 8f, c(0xEC407A)); e(cv, 20f, 74f, 12f, 8f, c(0xF8BBD0)); e(cv, 68f, 74f, 12f, 8f, c(0xF8BBD0))
            }
            3 -> { // котик
                pth(cv, "M14,46 L18,10 L42,30 Z", c(0x78909C)); pth(cv, "M86,46 L82,10 L58,30 Z", c(0x78909C))
                e(cv, 11f, 24f, 78f, 68f, c(0x90A4AE)); eyes(cv, 52f, 7f)
                pth(cv, "M45,66 L55,66 L50,72 Z", c(0xF48FB1))
                for (yy in listOf(68f, 74f)) { line(cv, 6f, yy, 32f, yy + 1, DARK, 1.5f); line(cv, 68f, yy + 1, 94f, yy, DARK, 1.5f) }
                smile(cv, 76f)
            }
            4 -> { // совёнок
                pth(cv, "M16,28 L22,8 L36,22 Z", c(0x6D4C41)); pth(cv, "M84,28 L78,8 L64,22 Z", c(0x6D4C41))
                e(cv, 10f, 14f, 80f, 80f, c(0x8D6E63)); e(cv, 15f, 30f, 34f, 34f, c(0xFFE0B2)); e(cv, 51f, 30f, 34f, 34f, c(0xFFE0B2))
                e(cv, 23f, 38f, 18f, 18f, DARK); e(cv, 59f, 38f, 18f, 18f, DARK); e(cv, 32f, 41f, 5f, 5f, WHITE); e(cv, 68f, 41f, 5f, 5f, WHITE)
                pth(cv, "M44,62 L56,62 L50,74 Z", c(0xFFA000))
            }
            5 -> { // робот
                line(cv, 50f, 4f, 50f, 20f, c(0x90A4AE), 3f); e(cv, 44f, 0f, 12f, 12f, c(0xEF5350))
                rect(cv, 12f, 20f, 76f, 68f, 14f, c(0xB0BEC5), c(0x78909C), 3f)
                rect(cv, 4f, 42f, 8f, 22f, 3f, c(0x78909C)); rect(cv, 88f, 42f, 8f, 22f, 3f, c(0x78909C))
                rect(cv, 24f, 36f, 22f, 18f, 5f, c(0x263238)); rect(cv, 54f, 36f, 22f, 18f, 5f, c(0x263238))
                e(cv, 30f, 40f, 10f, 10f, c(0x4FC3F7)); e(cv, 60f, 40f, 10f, 10f, c(0x4FC3F7))
                for (i in 0 until 5) rect(cv, 35f + i * 6, 68f, 6f, 8f, 0f, if (i % 2 == 0) WHITE else c(0x263238))
            }
            6 -> { // дракончик
                pth(cv, "M26,30 L22,8 L38,24 Z", c(0xFFD54F)); pth(cv, "M74,30 L78,8 L62,24 Z", c(0xFFD54F))
                pth(cv, "M8,46 L2,30 L20,38 Z", c(0x388E3C)); pth(cv, "M92,46 L98,30 L80,38 Z", c(0x388E3C))
                e(cv, 10f, 20f, 80f, 72f, c(0x43A047)); e(cv, 25f, 60f, 50f, 30f, c(0xA5D6A7))
                eyes(cv, 46f, 7f); e(cv, 42f, 68f, 5f, 5f, DARK); e(cv, 53f, 68f, 5f, 5f, DARK); smile(cv, 76f)
            }
            else -> { // пингвин
                e(cv, 9f, 12f, 82f, 80f, c(0x263238))
                pth(cv, "M24,42 Q24,26 40,28 Q50,34 60,28 Q76,26 76,42 Q80,86 50,90 Q20,86 24,42 Z", WHITE)
                eyes(cv, 46f, 6f, 14f)
                pth(cv, "M41,60 L59,60 L50,72 Z", c(0xFFA726))
                e(cv, 24f, 64f, 12f, 7f, c(0xF8BBD0)); e(cv, 64f, 64f, 12f, 7f, c(0xF8BBD0))
            }
        }
        cv.restore()
    }

    /** Персонаж как отдельный элемент интерфейса. */
    class CharView(ctx: Context, var kind: Int) : View(ctx) {
        override fun onDraw(c: Canvas) {
            val s = minOf(width, height).toFloat()
            draw(c, kind, (width - s) / 2, (height - s) / 2, s)
        }
    }
}
