package uz.maktabtuch.app.threed

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import org.json.JSONArray
import org.json.JSONObject
import java.nio.ByteBuffer
import java.nio.ByteOrder

/**
 * Загрузка моделей glTF 2.0 в бинарном виде (.glb). Берём треугольники, нормали, базовый цвет
 * материала и, если есть, цвет текстуры в вершинах (простое затенение, как на Windows).
 */
object Glb {
    fun isGlb(b: ByteArray) = b.size > 20 && b[0] == 'g'.code.toByte() && b[1] == 'l'.code.toByte() && b[2] == 'T'.code.toByte() && b[3] == 'F'.code.toByte()

    fun load(bytes: ByteArray): Model3 {
        val bb = ByteBuffer.wrap(bytes).order(ByteOrder.LITTLE_ENDIAN)
        var json: JSONObject? = null
        var bin: ByteBuffer? = null
        if (isGlb(bytes)) {
            var off = 12
            while (off + 8 <= bytes.size) {
                val len = bb.getInt(off); val type = bb.getInt(off + 4)
                if (len < 0 || off + 8 + len > bytes.size) break
                if (type == 0x4E4F534A) json = JSONObject(String(bytes, off + 8, len, Charsets.UTF_8))
                else if (type == 0x004E4942) bin = ByteBuffer.wrap(bytes, off + 8, len).slice().order(ByteOrder.LITTLE_ENDIAN)
                off += 8 + ((len + 3) and 3.inv())
            }
        } else json = JSONObject(String(bytes, Charsets.UTF_8))
        val root = json ?: throw IllegalArgumentException("no glTF json")
        return Reader(root, bin).build().normalize()
    }

    private class Reader(val j: JSONObject, val bin: ByteBuffer?) {
        val buffers = ArrayList<ByteBuffer?>()
        val accessors = j.optJSONArray("accessors") ?: JSONArray()
        val views = j.optJSONArray("bufferViews") ?: JSONArray()
        val texColors = HashMap<Int, Bitmap?>()

        init {
            val arr = j.optJSONArray("buffers") ?: JSONArray()
            for (i in 0 until arr.length()) {
                val uri = arr.getJSONObject(i).optString("uri", "")
                buffers.add(when {
                    uri.isEmpty() -> bin
                    uri.startsWith("data:") -> ByteBuffer.wrap(android.util.Base64.decode(uri.substringAfter(","), android.util.Base64.DEFAULT)).order(ByteOrder.LITTLE_ENDIAN)
                    else -> null
                })
            }
        }

        fun build(): Model3 {
            val model = Model3()
            val nodes = j.optJSONArray("nodes") ?: JSONArray()
            val scenes = j.optJSONArray("scenes")
            val rootNodes = ArrayList<Int>()
            if (scenes != null && scenes.length() > 0) {
                val sc = scenes.getJSONObject(j.optInt("scene", 0).coerceIn(0, scenes.length() - 1)).optJSONArray("nodes") ?: JSONArray()
                for (i in 0 until sc.length()) rootNodes.add(sc.getInt(i))
            } else {
                val child = HashSet<Int>()
                for (i in 0 until nodes.length()) nodes.getJSONObject(i).optJSONArray("children")?.let { c -> for (k in 0 until c.length()) child.add(c.getInt(k)) }
                for (i in 0 until nodes.length()) if (i !in child) rootNodes.add(i)
            }
            fun visit(idx: Int, parent: FloatArray, depth: Int) {
                if (depth > 64 || idx !in 0 until nodes.length()) return
                val n = nodes.getJSONObject(idx)
                val world = mul(parent, local(n))
                if (n.has("mesh")) addMesh(model, n.getInt("mesh"), world)
                n.optJSONArray("children")?.let { c -> for (k in 0 until c.length()) visit(c.getInt(k), world, depth + 1) }
            }
            for (r in rootNodes) visit(r, identity(), 0)
            if (model.parts.isEmpty()) throw IllegalArgumentException("no triangles")
            return model
        }

        private fun addMesh(model: Model3, meshIdx: Int, world: FloatArray) {
            val prims = j.getJSONArray("meshes").getJSONObject(meshIdx).optJSONArray("primitives") ?: return
            val nm = normalMatrix(world)
            for (pi in 0 until prims.length()) {
                val pr = prims.getJSONObject(pi)
                if (pr.optInt("mode", 4) != 4) continue
                val attrs = pr.optJSONObject("attributes") ?: continue
                if (!attrs.has("POSITION")) continue
                val pos = floats(attrs.getInt("POSITION")) ?: continue
                val count = pos.size / 3
                val nrm = if (attrs.has("NORMAL")) floats(attrs.getInt("NORMAL")) else null
                val uv = if (attrs.has("TEXCOORD_0")) floats(attrs.getInt("TEXCOORD_0")) else null
                val col = if (attrs.has("COLOR_0")) floats(attrs.getInt("COLOR_0")) else null
                val colN = if (attrs.has("COLOR_0")) comps(accessors.getJSONObject(attrs.getInt("COLOR_0")).optString("type")) else 0
                val idx = if (pr.has("indices")) ints(pr.getInt("indices")) else IntArray(count) { it }
                if (idx == null) continue

                // Материал: базовый цвет и, если есть, текстура
                var base = intArrayOf(200, 204, 210, 255)
                var tex: Bitmap? = null
                if (pr.has("material")) {
                    val mat = j.optJSONArray("materials")?.optJSONObject(pr.getInt("material"))
                    val pbr = mat?.optJSONObject("pbrMetallicRoughness")
                    pbr?.optJSONArray("baseColorFactor")?.let { f ->
                        base = IntArray(4) { (255 * f.optDouble(it, 1.0)).toInt().coerceIn(0, 255) }
                    }
                    pbr?.optJSONObject("baseColorTexture")?.let { t -> if (uv != null) tex = texture(t.optInt("index", -1)) }
                }

                val m = Mesh()
                for (i in 0 until count) {
                    val p = tp(world, pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2])
                    val n = if (nrm != null && nrm.size >= count * 3) tn(nm, nrm[i * 3], nrm[i * 3 + 1], nrm[i * 3 + 2]) else V.O
                    m.vertex(p, n)
                }
                for (k in 0 until idx.size / 3) {
                    val a = idx[k * 3]; val b = idx[k * 3 + 1]; val c = idx[k * 3 + 2]
                    if (a < count && b < count && c < count) m.t(a, b, c)
                }
                if (nrm == null || nrm.size < count * 3) smoothNormals(m)

                val front = (0xFF shl 24) or (base[0] shl 16) or (base[1] shl 8) or base[2]
                var vcol: IntArray? = null
                val t = tex
                if (t != null && uv != null || col != null) {
                    vcol = IntArray(count) { i ->
                        var r = base[0] / 255f; var g = base[1] / 255f; var b = base[2] / 255f
                        if (col != null && colN >= 3) { r *= col[i * colN]; g *= col[i * colN + 1]; b *= col[i * colN + 2] }
                        if (t != null && uv != null && uv.size >= count * 2) {
                            var u = uv[i * 2] % 1f; var v = uv[i * 2 + 1] % 1f
                            if (u < 0) u += 1f; if (v < 0) v += 1f
                            val px = t.getPixel((u * (t.width - 1)).toInt(), (v * (t.height - 1)).toInt())
                            r *= ((px shr 16) and 255) / 255f; g *= ((px shr 8) and 255) / 255f; b *= (px and 255) / 255f
                        }
                        (0xFF shl 24) or ((r * 255).toInt().coerceIn(0, 255) shl 16) or ((g * 255).toInt().coerceIn(0, 255) shl 8) or (b * 255).toInt().coerceIn(0, 255)
                    }
                }
                model.add(Part(m, front, front, vcol = vcol))
            }
        }

        private fun texture(texIdx: Int): Bitmap? = texColors.getOrPut(texIdx) {
            try {
                val src = j.optJSONArray("textures")?.optJSONObject(texIdx)?.optInt("source", -1) ?: -1
                val img = j.optJSONArray("images")?.optJSONObject(src) ?: return@getOrPut null
                val data: ByteArray = if (img.has("bufferView")) viewBytes(img.getInt("bufferView")) ?: return@getOrPut null
                else {
                    val uri = img.optString("uri", "")
                    if (!uri.startsWith("data:")) return@getOrPut null
                    android.util.Base64.decode(uri.substringAfter(","), android.util.Base64.DEFAULT)
                }
                val o = BitmapFactory.Options().apply { inJustDecodeBounds = true }
                BitmapFactory.decodeByteArray(data, 0, data.size, o)
                var s = 1
                while (o.outWidth / s > 512 || o.outHeight / s > 512) s *= 2
                BitmapFactory.decodeByteArray(data, 0, data.size, BitmapFactory.Options().apply { inSampleSize = s })
            } catch (e: Throwable) { null }
        }

        private fun viewBytes(v: Int): ByteArray? {
            val bv = views.getJSONObject(v)
            val buf = buffers.getOrNull(bv.optInt("buffer", 0)) ?: return null
            val off = bv.optInt("byteOffset", 0); val len = bv.getInt("byteLength")
            val out = ByteArray(len)
            for (i in 0 until len) out[i] = buf.get(off + i)
            return out
        }

        private fun comps(type: String) = when (type) { "SCALAR" -> 1; "VEC2" -> 2; "VEC3" -> 3; "VEC4" -> 4; "MAT4" -> 16; else -> 1 }
        private fun size(ct: Int) = when (ct) { 5120, 5121 -> 1; 5122, 5123 -> 2; else -> 4 }

        private fun read(buf: ByteBuffer, at: Int, ct: Int, normalized: Boolean): Float = when (ct) {
            5126 -> buf.getFloat(at)
            5121 -> (buf.get(at).toInt() and 0xFF).let { if (normalized) it / 255f else it.toFloat() }
            5120 -> buf.get(at).toFloat().let { if (normalized) maxOf(it / 127f, -1f) else it }
            5123 -> (buf.getShort(at).toInt() and 0xFFFF).let { if (normalized) it / 65535f else it.toFloat() }
            5122 -> buf.getShort(at).toFloat().let { if (normalized) maxOf(it / 32767f, -1f) else it }
            5125 -> (buf.getInt(at).toLong() and 0xFFFFFFFFL).toFloat()
            else -> 0f
        }

        fun floats(a: Int): FloatArray? {
            val acc = accessors.optJSONObject(a) ?: return null
            val n = comps(acc.optString("type")); val count = acc.getInt("count"); val ct = acc.getInt("componentType")
            val out = FloatArray(count * n)
            if (!acc.has("bufferView")) return out
            val bv = views.getJSONObject(acc.getInt("bufferView"))
            val buf = buffers.getOrNull(bv.optInt("buffer", 0)) ?: return null
            val start = bv.optInt("byteOffset", 0) + acc.optInt("byteOffset", 0)
            val stride = bv.optInt("byteStride", 0).let { if (it > 0) it else n * size(ct) }
            val norm = acc.optBoolean("normalized", false)
            for (i in 0 until count) for (c in 0 until n) out[i * n + c] = read(buf, start + i * stride + c * size(ct), ct, norm)
            return out
        }

        fun ints(a: Int): IntArray? {
            val acc = accessors.optJSONObject(a) ?: return null
            val count = acc.getInt("count"); val ct = acc.getInt("componentType")
            if (!acc.has("bufferView")) return null
            val bv = views.getJSONObject(acc.getInt("bufferView"))
            val buf = buffers.getOrNull(bv.optInt("buffer", 0)) ?: return null
            val start = bv.optInt("byteOffset", 0) + acc.optInt("byteOffset", 0)
            val sz = size(ct)
            return IntArray(count) { i ->
                val at = start + i * sz
                when (ct) { 5121 -> buf.get(at).toInt() and 0xFF; 5123 -> buf.getShort(at).toInt() and 0xFFFF; else -> buf.getInt(at) }
            }
        }
    }

    // ---- матрицы 4×4 по столбцам, как в glTF ----

    private fun identity() = floatArrayOf(1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f)

    private fun mul(a: FloatArray, b: FloatArray): FloatArray {
        val r = FloatArray(16)
        for (c in 0..3) for (row in 0..3) {
            var s = 0f
            for (k in 0..3) s += a[k * 4 + row] * b[c * 4 + k]
            r[c * 4 + row] = s
        }
        return r
    }

    private fun local(n: JSONObject): FloatArray {
        n.optJSONArray("matrix")?.let { m -> if (m.length() == 16) return FloatArray(16) { m.optDouble(it, 0.0).toFloat() } }
        val t = n.optJSONArray("translation"); val q = n.optJSONArray("rotation"); val s = n.optJSONArray("scale")
        val tx = t?.optDouble(0, 0.0)?.toFloat() ?: 0f; val ty = t?.optDouble(1, 0.0)?.toFloat() ?: 0f; val tz = t?.optDouble(2, 0.0)?.toFloat() ?: 0f
        val x = q?.optDouble(0, 0.0)?.toFloat() ?: 0f; val y = q?.optDouble(1, 0.0)?.toFloat() ?: 0f
        val z = q?.optDouble(2, 0.0)?.toFloat() ?: 0f; val w = q?.optDouble(3, 1.0)?.toFloat() ?: 1f
        val sx = s?.optDouble(0, 1.0)?.toFloat() ?: 1f; val sy = s?.optDouble(1, 1.0)?.toFloat() ?: 1f; val sz = s?.optDouble(2, 1.0)?.toFloat() ?: 1f
        return floatArrayOf(
            (1 - 2 * (y * y + z * z)) * sx, (2 * (x * y + z * w)) * sx, (2 * (x * z - y * w)) * sx, 0f,
            (2 * (x * y - z * w)) * sy, (1 - 2 * (x * x + z * z)) * sy, (2 * (y * z + x * w)) * sy, 0f,
            (2 * (x * z + y * w)) * sz, (2 * (y * z - x * w)) * sz, (1 - 2 * (x * x + y * y)) * sz, 0f,
            tx, ty, tz, 1f)
    }

    private fun tp(m: FloatArray, x: Float, y: Float, z: Float) = V(
        (m[0] * x + m[4] * y + m[8] * z + m[12]).toDouble(), (m[1] * x + m[5] * y + m[9] * z + m[13]).toDouble(), (m[2] * x + m[6] * y + m[10] * z + m[14]).toDouble())

    /** Обратная транспонированная 3×3 (по строкам) для нормалей. */
    private fun normalMatrix(m: FloatArray): DoubleArray {
        val a = m[0].toDouble(); val b = m[4].toDouble(); val c = m[8].toDouble()
        val d = m[1].toDouble(); val e = m[5].toDouble(); val f = m[9].toDouble()
        val g = m[2].toDouble(); val h = m[6].toDouble(); val i = m[10].toDouble()
        val det = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g)
        val k = if (kotlin.math.abs(det) < 1e-12) 1.0 else 1 / det
        // cofactor matrix = (inverse)^T * det
        return doubleArrayOf(
            (e * i - f * h) * k, -(d * i - f * g) * k, (d * h - e * g) * k,
            -(b * i - c * h) * k, (a * i - c * g) * k, -(a * h - b * g) * k,
            (b * f - c * e) * k, -(a * f - c * d) * k, (a * e - b * d) * k)
    }

    private fun tn(n: DoubleArray, x: Float, y: Float, z: Float) =
        V(n[0] * x + n[1] * y + n[2] * z, n[3] * x + n[4] * y + n[5] * z, n[6] * x + n[7] * y + n[8] * z).norm()

    private fun smoothNormals(m: Mesh) {
        val acc = FloatArray(m.count * 3)
        for (k in 0 until m.ni / 3) {
            val a = m.idx[k * 3]; val b = m.idx[k * 3 + 1]; val c = m.idx[k * 3 + 2]
            val pa = V(m.p[a * 3].toDouble(), m.p[a * 3 + 1].toDouble(), m.p[a * 3 + 2].toDouble())
            val pb = V(m.p[b * 3].toDouble(), m.p[b * 3 + 1].toDouble(), m.p[b * 3 + 2].toDouble())
            val pc = V(m.p[c * 3].toDouble(), m.p[c * 3 + 1].toDouble(), m.p[c * 3 + 2].toDouble())
            val n = (pb - pa) cross (pc - pa)
            for (v in intArrayOf(a, b, c)) { acc[v * 3] += n.x.toFloat(); acc[v * 3 + 1] += n.y.toFloat(); acc[v * 3 + 2] += n.z.toFloat() }
        }
        for (v in 0 until m.count) {
            val n = V(acc[v * 3].toDouble(), acc[v * 3 + 1].toDouble(), acc[v * 3 + 2].toDouble()).norm()
            m.n[v * 3] = n.x.toFloat(); m.n[v * 3 + 1] = n.y.toFloat(); m.n[v * 3 + 2] = n.z.toFloat()
        }
    }
}
