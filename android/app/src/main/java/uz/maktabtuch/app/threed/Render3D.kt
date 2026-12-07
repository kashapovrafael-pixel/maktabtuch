package uz.maktabtuch.app.threed

import android.graphics.Bitmap
import android.util.Base64
import uz.maktabtuch.app.Settings
import uz.maktabtuch.app.board.ModelItem
import java.io.File
import kotlin.math.ceil
import kotlin.math.floor
import kotlin.math.max
import kotlin.math.min
import kotlin.math.pow
import kotlin.math.sqrt
import kotlin.math.tan

/**
 * Программная отрисовка 3D (без OpenGL): z-буфер и плавное затенение с тем же светом,
 * что в WPF-версии (рассеянный + два направленных + блик). Работает на любых панелях.
 */
object Render3D {
    private val cache = LinkedHashMap<String, Model3>(16, 0.75f, true)

    val userDir: File get() = File(Settings.docs, "3D")

    /** Свои модели учителя (.glb) из папки «Мои модели»; подпапки — разделы. */
    fun userModels(): List<ModelInfo> {
        val root = userDir
        if (!root.isDirectory) return emptyList()
        return root.walkTopDown().filter { it.isFile && it.name.endsWith(".glb", true) }
            .sortedBy { it.path.lowercase() }
            .map { f ->
                val cat = if (f.parentFile?.absolutePath == root.absolutePath) "catMyModels" else f.parentFile?.name ?: "catMyModels"
                ModelInfo(f.nameWithoutExtension, cat, f) { Glb.load(f.readBytes()) }
            }.toList()
    }

    @Synchronized
    fun model(key: String, glb: String = ""): Model3? {
        val ck = if (glb.isNotEmpty()) "glb:${glb.length}:${glb.hashCode()}" else key
        cache[ck]?.let { return it }
        val m = try {
            if (glb.isNotEmpty()) Glb.load(Base64.decode(glb, Base64.DEFAULT))
            else Shapes3D.library.firstOrNull { it.key == key }?.build?.invoke()?.normalize()
                ?: userModels().firstOrNull { it.key == key }?.build?.invoke()
        } catch (e: Throwable) { null } ?: return null
        cache[ck] = m
        while (cache.size > 12) cache.remove(cache.keys.first())
        return m
    }

    @Synchronized
    fun put(key: String, m: Model3) { cache[key] = m }

    /** Картинка модели на доске (с прозрачным фоном). */
    fun renderItem(m: ModelItem, w: Int, h: Int): Bitmap? {
        val model = model(m.key, m.glb) ?: return null
        val ss = if (w.toLong() * h * 4 <= 2_500_000L) 2 else 1
        return render(model, w, h, m.yaw.toDouble(), m.pitch.toDouble(), m.distance.toDouble(), 0, ss)
    }

    // Свет как в Model3DWindow.cs: ambient #606068, направленные #D0D0D0 (-1,-1,-2) и #505058 (1,0.5,1)
    private val l1 = V(1.0, 1.0, 2.0).norm()
    private val l2 = V(-1.0, -0.5, -1.0).norm()
    private const val L1 = 0.816; private const val L2 = 0.314
    private const val AMB = 0.376; private const val AMB_B = 0.408

    fun render(model: Model3, w: Int, h: Int, yawDeg: Double, pitchDeg: Double, distance: Double, bg: Int = 0, ss: Int = 1, zoom: Double = 1.0): Bitmap {
        val W = max(1, w * ss); val H = max(1, h * ss)
        val px = IntArray(W * H); if (bg != 0) px.fill(bg)
        val zb = FloatArray(W * H)
        val rot = Xf.rotate(V(0.0, 1.0, 0.0), yawDeg).then(Xf.rotate(V(1.0, 0.0, 0.0), pitchDeg))
        val r = rot.m
        // Поле зрения 40° по горизонтали (как в WPF), но в широком окне — по высоте, чтобы модель не вылезала
        val f = zoom * minOf(W / 2.0, H / 2.0 * 4.0 / 3.0) / tan(Math.toRadians(20.0))
        val cx = W / 2.0; val cy = H / 2.0

        for (part in model.parts) {
            val m = part.mesh; val n = m.count
            if (n == 0) continue
            val sx = FloatArray(n); val sy = FloatArray(n); val iz = FloatArray(n)
            val lr = FloatArray(n); val lg = FloatArray(n); val lb = FloatArray(n); val sp = FloatArray(n)
            for (i in 0 until n) {
                val x0 = m.p[i * 3].toDouble(); val y0 = m.p[i * 3 + 1].toDouble(); val z0 = m.p[i * 3 + 2].toDouble()
                val x = r[0] * x0 + r[1] * y0 + r[2] * z0; val y = r[3] * x0 + r[4] * y0 + r[5] * z0; val z = r[6] * x0 + r[7] * y0 + r[8] * z0
                val depth = distance - z
                if (depth < 0.05) { iz[i] = -1f; continue }
                iz[i] = (1 / depth).toFloat()
                sx[i] = (cx + f * x / depth).toFloat(); sy[i] = (cy - f * y / depth).toFloat()
                if (part.emissive) continue
                val a0 = m.n[i * 3].toDouble(); val b0 = m.n[i * 3 + 1].toDouble(); val c0 = m.n[i * 3 + 2].toDouble()
                var nx = r[0] * a0 + r[1] * b0 + r[2] * c0; var ny = r[3] * a0 + r[4] * b0 + r[5] * c0; var nz = r[6] * a0 + r[7] * b0 + r[8] * c0
                // К зрителю
                var ex = -x; var ey = -y; var ez = distance - z
                val el = sqrt(ex * ex + ey * ey + ez * ez); ex /= el; ey /= el; ez /= el
                if (nx * ex + ny * ey + nz * ez < 0) { nx = -nx; ny = -ny; nz = -nz }
                val d1 = nx * l1.x + ny * l1.y + nz * l1.z; val d2 = nx * l2.x + ny * l2.y + nz * l2.z
                val dif = max(0.0, d1) * L1 + max(0.0, d2) * L2
                lr[i] = (AMB + dif).toFloat(); lg[i] = lr[i]; lb[i] = (AMB_B + dif).toFloat()
                var s = 0.0
                if (d1 > 0) { val hx = l1.x + ex; val hy = l1.y + ey; val hz = l1.z + ez; val hl = sqrt(hx * hx + hy * hy + hz * hz)
                    s += L1 * max(0.0, (nx * hx + ny * hy + nz * hz) / hl).pow(40) }
                if (d2 > 0) { val hx = l2.x + ex; val hy = l2.y + ey; val hz = l2.z + ez; val hl = sqrt(hx * hx + hy * hy + hz * hz)
                    s += L2 * max(0.0, (nx * hx + ny * hy + nz * hz) / hl).pow(40) }
                sp[i] = (s * 0.35 * 255).toFloat()
            }
            val vcol = part.vcol
            val cr = FloatArray(3); val cg = FloatArray(3); val cb = FloatArray(3)
            var t = 0
            while (t + 2 < m.ni) {
                val a = m.idx[t]; val b = m.idx[t + 1]; val c = m.idx[t + 2]; t += 3
                if (iz[a] < 0 || iz[b] < 0 || iz[c] < 0) continue
                val x0 = sx[a]; val y0 = sy[a]; val x1 = sx[b]; val y1 = sy[b]; val x2 = sx[c]; val y2 = sy[c]
                val area = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0)
                if (area > -1e-4f && area < 1e-4f) continue
                val minX = max(0, floor(min(x0, min(x1, x2))).toInt()); val maxX = min(W - 1, ceil(max(x0, max(x1, x2))).toInt())
                val minY = max(0, floor(min(y0, min(y1, y2))).toInt()); val maxY = min(H - 1, ceil(max(y0, max(y1, y2))).toInt())
                if (minX > maxX || minY > maxY) continue
                val base = if (area < 0) part.front else part.back
                val vs = intArrayOf(a, b, c)
                for (k in 0..2) {
                    val v = vs[k]
                    val col = vcol?.getOrNull(v) ?: base
                    val r0 = (col shr 16) and 255; val g0 = (col shr 8) and 255; val b0 = col and 255
                    if (part.emissive) { cr[k] = r0.toFloat(); cg[k] = g0.toFloat(); cb[k] = b0.toFloat() }
                    else { cr[k] = r0 * lr[v] + sp[v]; cg[k] = g0 * lg[v] + sp[v]; cb[k] = b0 * lb[v] + sp[v] }
                }
                val inv = 1f / area
                val z0 = iz[a]; val z1 = iz[b]; val z2 = iz[c]
                // Барицентрические веса: w0 у вершины a и т. д., шаг по x
                val dw0 = -(y2 - y1) * inv; val dw1 = -(y0 - y2) * inv; val dw2 = -(y1 - y0) * inv
                for (py in minY..maxY) {
                    val fy = py + 0.5f; val fx = minX + 0.5f
                    var w0 = ((x2 - x1) * (fy - y1) - (y2 - y1) * (fx - x1)) * inv
                    var w1 = ((x0 - x2) * (fy - y2) - (y0 - y2) * (fx - x2)) * inv
                    var w2 = ((x1 - x0) * (fy - y0) - (y1 - y0) * (fx - x0)) * inv
                    var o = py * W + minX
                    for (pxi in minX..maxX) {
                        if (w0 >= 0f && w1 >= 0f && w2 >= 0f) {
                            val z = w0 * z0 + w1 * z1 + w2 * z2
                            if (z > zb[o]) {
                                zb[o] = z
                                val rr = (w0 * cr[0] + w1 * cr[1] + w2 * cr[2]).toInt().coerceIn(0, 255)
                                val gg = (w0 * cg[0] + w1 * cg[1] + w2 * cg[2]).toInt().coerceIn(0, 255)
                                val bb = (w0 * cb[0] + w1 * cb[1] + w2 * cb[2]).toInt().coerceIn(0, 255)
                                px[o] = (0xFF shl 24) or (rr shl 16) or (gg shl 8) or bb
                            }
                        }
                        w0 += dw0; w1 += dw1; w2 += dw2; o++
                    }
                }
            }
        }
        val bmp = Bitmap.createBitmap(px, W, H, Bitmap.Config.ARGB_8888)
        if (ss == 1) return bmp
        val out = Bitmap.createScaledBitmap(bmp, w, h, true)
        bmp.recycle()
        return out
    }
}
