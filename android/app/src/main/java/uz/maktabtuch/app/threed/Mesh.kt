package uz.maktabtuch.app.threed

import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.sin
import kotlin.math.sqrt

/** Точка/вектор в 3D. */
data class V(val x: Double, val y: Double, val z: Double) {
    operator fun plus(o: V) = V(x + o.x, y + o.y, z + o.z)
    operator fun minus(o: V) = V(x - o.x, y - o.y, z - o.z)
    operator fun times(k: Double) = V(x * k, y * k, z * k)
    operator fun div(k: Double) = V(x / k, y / k, z / k)
    operator fun unaryMinus() = V(-x, -y, -z)
    infix fun dot(o: V) = x * o.x + y * o.y + z * o.z
    infix fun cross(o: V) = V(y * o.z - z * o.y, z * o.x - x * o.z, x * o.y - y * o.x)
    val len get() = sqrt(x * x + y * y + z * z)
    fun norm(): V { val l = len; return if (l < 1e-12) this else this / l }
    companion object { val O = V(0.0, 0.0, 0.0) }
}

/** Поворот (3×3) плюс сдвиг. */
class Xf(val m: DoubleArray = doubleArrayOf(1.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 1.0), val t: V = V.O) {
    fun rot(v: V) = V(m[0] * v.x + m[1] * v.y + m[2] * v.z, m[3] * v.x + m[4] * v.y + m[5] * v.z, m[6] * v.x + m[7] * v.y + m[8] * v.z)
    fun pt(v: V) = rot(v) + t
    /** Сначала this, потом o. */
    fun then(o: Xf): Xf {
        val r = DoubleArray(9)
        for (i in 0..2) for (j in 0..2) r[i * 3 + j] = o.m[i * 3] * m[j] + o.m[i * 3 + 1] * m[3 + j] + o.m[i * 3 + 2] * m[6 + j]
        return Xf(r, o.pt(t))
    }
    companion object {
        /** Поворот вокруг оси по правилу правой руки, угол в градусах. */
        fun rotate(axis: V, deg: Double, at: V = V.O): Xf {
            val a = axis.norm(); val th = Math.toRadians(deg); val c = cos(th); val s = sin(th); val k = 1 - c
            return Xf(doubleArrayOf(
                c + a.x * a.x * k, a.x * a.y * k - a.z * s, a.x * a.z * k + a.y * s,
                a.y * a.x * k + a.z * s, c + a.y * a.y * k, a.y * a.z * k - a.x * s,
                a.z * a.x * k - a.y * s, a.z * a.y * k + a.x * s, c + a.z * a.z * k), at)
        }
        fun move(t: V) = Xf(t = t)
    }
}

/** Треугольная сетка: позиции, нормали, индексы. */
class Mesh {
    var p = FloatArray(192); var n = FloatArray(192); var count = 0
    var idx = IntArray(192); var ni = 0

    fun vertex(v: V, nrm: V): Int {
        if (count * 3 + 3 > p.size) { p = p.copyOf(p.size * 2); n = n.copyOf(n.size * 2) }
        val i = count * 3
        p[i] = v.x.toFloat(); p[i + 1] = v.y.toFloat(); p[i + 2] = v.z.toFloat()
        n[i] = nrm.x.toFloat(); n[i + 1] = nrm.y.toFloat(); n[i + 2] = nrm.z.toFloat()
        return count++
    }

    fun t(a: Int, b: Int, c: Int) {
        if (ni + 3 > idx.size) idx = idx.copyOf(idx.size * 2)
        idx[ni++] = a; idx[ni++] = b; idx[ni++] = c
    }

    /** Плоская грань: свои вершины, чтобы рёбра были чёткими. */
    fun tri(a: V, b: V, c: V) {
        val nr = ((b - a) cross (c - a)).norm()
        val i = vertex(a, nr); vertex(b, nr); vertex(c, nr); t(i, i + 1, i + 2)
    }
    fun quad(a: V, b: V, c: V, d: V) { tri(a, b, c); tri(a, c, d) }

    fun transform(x: Xf) {
        for (i in 0 until count) {
            val j = i * 3
            val q = x.pt(V(p[j].toDouble(), p[j + 1].toDouble(), p[j + 2].toDouble()))
            val r = x.rot(V(n[j].toDouble(), n[j + 1].toDouble(), n[j + 2].toDouble()))
            p[j] = q.x.toFloat(); p[j + 1] = q.y.toFloat(); p[j + 2] = q.z.toFloat()
            n[j] = r.x.toFloat(); n[j + 1] = r.y.toFloat(); n[j + 2] = r.z.toFloat()
        }
    }
}

/** Часть модели одного цвета (снаружи front, изнутри back). vcol — цвета вершин (для GLB). */
class Part(val mesh: Mesh, val front: Int, val back: Int = front, val emissive: Boolean = false, var vcol: IntArray? = null) {
    fun xf(x: Xf): Part { mesh.transform(x); return this }
}

class Model3(val parts: ArrayList<Part> = ArrayList()) {
    fun add(p: Part) = parts.add(p)
    fun xf(x: Xf): Model3 { parts.forEach { it.xf(x) }; return this }

    /** Центрирует модель и приводит наибольший размер к 2 (как в Windows-версии). */
    fun normalize(): Model3 {
        var minX = Float.MAX_VALUE; var minY = Float.MAX_VALUE; var minZ = Float.MAX_VALUE
        var maxX = -Float.MAX_VALUE; var maxY = -Float.MAX_VALUE; var maxZ = -Float.MAX_VALUE
        for (pt in parts) { val m = pt.mesh; for (i in 0 until m.count) {
            val x = m.p[i * 3]; val y = m.p[i * 3 + 1]; val z = m.p[i * 3 + 2]
            if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; if (z < minZ) minZ = z; if (z > maxZ) maxZ = z
        } }
        if (minX > maxX) return this
        val size = maxOf(maxX - minX, maxY - minY, maxZ - minZ)
        val k = if (size > 0) 2f / size else 1f
        val cx = (minX + maxX) / 2; val cy = (minY + maxY) / 2; val cz = (minZ + maxZ) / 2
        for (pt in parts) { val m = pt.mesh; for (i in 0 until m.count) {
            m.p[i * 3] = (m.p[i * 3] - cx) * k; m.p[i * 3 + 1] = (m.p[i * 3 + 1] - cy) * k; m.p[i * 3 + 2] = (m.p[i * 3 + 2] - cz) * k
        } }
        return this
    }
}

/** Построение сеток (порт ThreeD/Shapes3D.cs). */
object Geo {
    fun box(w: Double, h: Double, d: Double): Mesh {
        val x = w / 2; val y = h / 2; val z = d / 2
        val p = arrayOf(V(-x, -y, -z), V(x, -y, -z), V(x, y, -z), V(-x, y, -z), V(-x, -y, z), V(x, -y, z), V(x, y, z), V(-x, y, z))
        return Mesh().apply {
            quad(p[4], p[5], p[6], p[7]); quad(p[1], p[0], p[3], p[2]); quad(p[0], p[4], p[7], p[3])
            quad(p[5], p[1], p[2], p[6]); quad(p[7], p[6], p[2], p[3]); quad(p[0], p[1], p[5], p[4])
        }
    }

    fun sphere(c: V, r: Double, slices: Int, stacks: Int): Mesh {
        val m = Mesh()
        for (i in 0..stacks) {
            val phi = Math.PI * i / stacks
            for (j in 0..slices) {
                val th = 2 * Math.PI * j / slices
                val n = V(sin(phi) * cos(th), cos(phi), sin(phi) * sin(th))
                m.vertex(c + n * r, n)
            }
        }
        val row = slices + 1
        for (i in 0 until stacks) for (j in 0 until slices) {
            val a = i * row + j; val b = a + row
            m.t(a, a + 1, b); m.t(a + 1, b + 1, b)
        }
        return m
    }

    /** Тело вращения по профилю (радиус, высота). */
    fun lathe(profile: Array<Pair<Double, Double>>, slices: Int, capBottom: Boolean, capTop: Boolean): Mesh {
        val m = Mesh()
        for (s in 0 until profile.size - 1) {
            val (r1, y1) = profile[s]; val (r2, y2) = profile[s + 1]
            val slope = (r1 - r2) / maxOf(1e-6, y2 - y1)
            val base = m.count
            for (j in 0..slices) {
                val th = 2 * Math.PI * j / slices; val cx = cos(th); val cz = sin(th)
                val n = V(cx, slope, cz).norm()
                m.vertex(V(r1 * cx, y1, r1 * cz), n); m.vertex(V(r2 * cx, y2, r2 * cz), n)
            }
            for (j in 0 until slices) { val a = base + j * 2; m.t(a, a + 1, a + 2); m.t(a + 1, a + 3, a + 2) }
        }
        fun cap(r: Double, y: Double, up: Boolean) {
            if (r <= 0) return
            val c = V(0.0, y, 0.0)
            for (j in 0 until slices) {
                val t1 = 2 * Math.PI * j / slices; val t2 = 2 * Math.PI * (j + 1) / slices
                val p1 = V(r * cos(t1), y, r * sin(t1)); val p2 = V(r * cos(t2), y, r * sin(t2))
                if (up) m.tri(c, p2, p1) else m.tri(c, p1, p2)
            }
        }
        if (capBottom) cap(profile[0].first, profile[0].second, false)
        if (capTop) cap(profile.last().first, profile.last().second, true)
        return m
    }

    fun ring(n: Int, r: Double, y: Double, phase: Double = 0.0) = Array(n) { i ->
        val t = phase + 2 * Math.PI * i / n; V(r * cos(t), y, r * sin(t))
    }

    fun pyramid(sides: Int, r: Double, h: Double): Mesh {
        val m = Mesh(); val b = ring(sides, r, -h / 3, Math.PI / sides); val apex = V(0.0, h * 2 / 3, 0.0)
        for (i in 0 until sides) m.tri(b[i], apex, b[(i + 1) % sides])
        for (i in 1 until sides - 1) m.tri(b[0], b[i + 1], b[i])
        return m
    }

    fun prism(sides: Int, r: Double, h: Double): Mesh {
        val m = Mesh(); val lo = ring(sides, r, -h / 2, Math.PI / 2); val hi = ring(sides, r, h / 2, Math.PI / 2)
        for (i in 0 until sides) { val k = (i + 1) % sides; m.quad(lo[i], hi[i], hi[k], lo[k]) }
        for (i in 1 until sides - 1) { m.tri(lo[0], lo[i + 1], lo[i]); m.tri(hi[0], hi[i], hi[i + 1]) }
        return m
    }

    fun octahedron(r: Double): Mesh {
        val m = Mesh(); val top = V(0.0, r, 0.0); val bottom = V(0.0, -r, 0.0); val rg = ring(4, r, 0.0)
        for (i in 0 until 4) { val k = (i + 1) % 4; m.tri(rg[i], top, rg[k]); m.tri(rg[k], bottom, rg[i]) }
        return m
    }

    fun torus(R: Double, r: Double, seg: Int, sides: Int): Mesh {
        val m = Mesh()
        for (i in 0..seg) {
            val u = 2 * Math.PI * i / seg
            for (j in 0..sides) {
                val v = 2 * Math.PI * j / sides
                m.vertex(V((R + r * cos(v)) * cos(u), r * sin(v), (R + r * cos(v)) * sin(u)), V(cos(v) * cos(u), sin(v), cos(v) * sin(u)))
            }
        }
        val row = sides + 1
        for (i in 0 until seg) for (j in 0 until sides) {
            val a = i * row + j; val b = a + row
            m.t(a, b, a + 1); m.t(a + 1, b, b + 1)
        }
        return m
    }

    /** Цилиндр между двумя точками. */
    fun rod(a: V, b: V, r: Double, slices: Int = 16): Mesh {
        val m = Mesh(); val axis0 = b - a; val len = axis0.len
        if (len < 1e-6) return m
        val axis = axis0 / len
        val tmp = if (abs(axis.y) < 0.9) V(0.0, 1.0, 0.0) else V(1.0, 0.0, 0.0)
        val u = (axis cross tmp).norm(); val v = axis cross u
        for (j in 0..slices) {
            val t = 2 * Math.PI * j / slices; val n = u * cos(t) + v * sin(t)
            m.vertex(a + n * r, n); m.vertex(b + n * r, n)
        }
        for (j in 0 until slices) { val i = j * 2; m.t(i, i + 2, i + 1); m.t(i + 1, i + 2, i + 3) }
        return m
    }

    /** Параметрическая поверхность f(u, v), u и v от 0 до 1. */
    fun surface(nu: Int, nv: Int, f: (Double, Double) -> V): Mesh {
        val m = Mesh(); val e = 1e-3
        for (i in 0..nu) {
            val u = i.toDouble() / nu
            for (j in 0..nv) {
                val v = j.toDouble() / nv
                val vv = v.coerceIn(2 * e, 1 - 2 * e); val uu = u.coerceIn(2 * e, 1 - 2 * e)
                val n = ((f(uu, vv + e) - f(uu, vv - e)) cross (f(uu + e, vv) - f(uu - e, vv))).norm()
                m.vertex(f(u, v), n)
            }
        }
        val row = nv + 1
        for (i in 0 until nu) for (j in 0 until nv) {
            val a = i * row + j; val b = a + row
            m.t(a, a + 1, b); m.t(a + 1, b + 1, b)
        }
        return m
    }

    fun ellipsoid(c: V, rx: Double, ry: Double, rz: Double, slices: Int = 32, stacks: Int = 20, uFrom: Double = 0.0, uTo: Double = 1.0) =
        surface(slices, stacks) { u, v ->
            val a = 2 * Math.PI * (uFrom + (uTo - uFrom) * u); val b = Math.PI * v
            V(c.x + rx * sin(b) * sin(a), c.y + ry * cos(b), c.z + rz * sin(b) * cos(a))
        }

    /** Трубка вдоль кривой curve(t), t от 0 до 1. */
    fun tube(segments: Int, sides: Int = 10, radius: (Double) -> Double, curve: (Double) -> V): Mesh {
        val pts = Array(segments + 1) { curve(it.toDouble() / segments) }
        val m = Mesh()
        val t0 = (pts[1] - pts[0]).norm()
        var normal = (t0 cross (if (abs(t0.y) < 0.9) V(0.0, 1.0, 0.0) else V(1.0, 0.0, 0.0))).norm()
        for (i in 0..segments) {
            val t = (if (i < segments) pts[i + 1] - pts[i] else pts[i] - pts[i - 1]).norm()
            normal = normal - t * (normal dot t)
            if (normal.len < 1e-9) normal = t cross V(0.0, 0.0, 1.0)
            normal = normal.norm()
            val bin = t cross normal
            val r = radius(i.toDouble() / segments)
            for (j in 0..sides) {
                val a = 2 * Math.PI * j / sides
                val n = normal * cos(a) + bin * sin(a)
                m.vertex(pts[i] + n * r, n)
            }
        }
        val row = sides + 1
        for (i in 0 until segments) for (j in 0 until sides) {
            val a = i * row + j; val b = a + row
            m.t(a, a + 1, b); m.t(a + 1, b + 1, b)
        }
        return m
    }
}
