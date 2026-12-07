package uz.maktabtuch.app.threed

import uz.maktabtuch.app.threed.Geo.box
import uz.maktabtuch.app.threed.Geo.ellipsoid
import uz.maktabtuch.app.threed.Geo.lathe
import uz.maktabtuch.app.threed.Geo.octahedron
import uz.maktabtuch.app.threed.Geo.prism
import uz.maktabtuch.app.threed.Geo.pyramid
import uz.maktabtuch.app.threed.Geo.rod
import uz.maktabtuch.app.threed.Geo.sphere
import uz.maktabtuch.app.threed.Geo.surface
import uz.maktabtuch.app.threed.Geo.torus
import uz.maktabtuch.app.threed.Geo.tube
import java.util.Random
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.max
import kotlin.math.pow
import kotlin.math.sign
import kotlin.math.sin
import kotlin.math.sqrt

class ModelInfo(val key: String, val category: String, val file: java.io.File? = null, val build: () -> Model3)

/**
 * Встроенная библиотека 3D-моделей, построенных программно (порт ThreeD/Shapes3D*.cs).
 * Ключи те же, что в Windows-версии, поэтому уроки .mkt открываются на обеих.
 */
object Shapes3D {
    private fun rgb(hex: Int) = 0xFF000000.toInt() or hex
    private fun solid(m: Mesh, c: Int) = Model3().apply { add(Part(m, rgb(c))) }
    private fun part(m: Mesh, front: Int, back: Int = front) = Part(m, rgb(front), rgb(back))
    private fun pr(vararg v: Double): Array<Pair<Double, Double>> = Array(v.size / 2) { v[it * 2] to v[it * 2 + 1] }
    private fun orient(at: V, axis: V, angle: Double) = Xf.rotate(axis, angle).then(Xf.move(at))

    val library: List<ModelInfo> = listOf(
        ModelInfo("mCube", "catGeometry") { solid(box(1.0, 1.0, 1.0), 0x42A5F5) },
        ModelInfo("mCuboid", "catGeometry") { solid(box(1.4, 0.8, 0.9), 0x26A69A) },
        ModelInfo("mSphere", "catGeometry") { solid(sphere(V.O, 0.8, 48, 32), 0xEF5350) },
        ModelInfo("mCylinder", "catGeometry") { solid(lathe(pr(0.6, -0.7, 0.6, 0.7), 64, true, true), 0xFFA726) },
        ModelInfo("mCone", "catGeometry") { solid(lathe(pr(0.7, -0.7, 0.0, 0.7), 64, true, false), 0xAB47BC) },
        ModelInfo("mFrustum", "catGeometry") { solid(lathe(pr(0.7, -0.6, 0.35, 0.6), 64, true, true), 0x5C6BC0) },
        ModelInfo("mPyramid", "catGeometry") { solid(pyramid(4, 0.75, 1.3), 0xFFCA28) },
        ModelInfo("mTetra", "catGeometry") { solid(pyramid(3, 0.8, 1.1), 0x66BB6A) },
        ModelInfo("mOcta", "catGeometry") { solid(octahedron(0.9), 0x29B6F6) },
        ModelInfo("mTriPrism", "catGeometry") { solid(prism(3, 0.7, 1.2), 0xEC407A) },
        ModelInfo("mPrism", "catGeometry") { solid(prism(6, 0.65, 1.2), 0x8D6E63) },
        ModelInfo("mTorus", "catGeometry") { solid(torus(0.6, 0.25, 64, 24), 0xFF7043) },

        ModelInfo("mH2O", "catChemistry") { molecule(listOf(A("O", 0.0, 0.0, 0.0), A("H", 0.76, 0.59, 0.0), A("H", -0.76, 0.59, 0.0)), listOf(0 to 1, 0 to 2)) },
        ModelInfo("mCO2", "catChemistry") { molecule(listOf(A("C", 0.0, 0.0, 0.0), A("O", 1.16, 0.0, 0.0), A("O", -1.16, 0.0, 0.0)), listOf(0 to 1, 0 to 2), true) },
        ModelInfo("mCH4", "catChemistry") { molecule(listOf(A("C", 0.0, 0.0, 0.0), A("H", 0.63, 0.63, 0.63), A("H", -0.63, -0.63, 0.63), A("H", -0.63, 0.63, -0.63), A("H", 0.63, -0.63, -0.63)), listOf(0 to 1, 0 to 2, 0 to 3, 0 to 4)) },
        ModelInfo("mNH3", "catChemistry") { molecule(listOf(A("N", 0.0, 0.3, 0.0), A("H", 0.94, -0.08, 0.0), A("H", -0.47, -0.08, 0.81), A("H", -0.47, -0.08, -0.81)), listOf(0 to 1, 0 to 2, 0 to 3)) },
        ModelInfo("mO2", "catChemistry") { molecule(listOf(A("O", -0.6, 0.0, 0.0), A("O", 0.6, 0.0, 0.0)), listOf(0 to 1), true) },
        ModelInfo("mC2H5OH", "catChemistry") {
            molecule(listOf(A("C", -1.2, -0.2, 0.0), A("C", 0.2, 0.4, 0.0), A("O", 1.2, -0.5, 0.0), A("H", 2.0, 0.0, 0.0),
                A("H", -1.2, -0.9, 0.85), A("H", -1.2, -0.9, -0.85), A("H", -2.0, 0.5, 0.0), A("H", 0.25, 1.1, 0.85), A("H", 0.25, 1.1, -0.85)),
                listOf(0 to 1, 1 to 2, 2 to 3, 0 to 4, 0 to 5, 0 to 6, 1 to 7, 1 to 8))
        },
        ModelInfo("mNaCl", "catChemistry") { naCl() },
        ModelInfo("mBenzene", "catChemistry") { benzene() },
        ModelInfo("mDiamond", "catChemistry") { diamond() },
        ModelInfo("mGraphite", "catChemistry") { graphite() },

        ModelInfo("mDNA", "catBiology") { dna() },
        ModelInfo("mAnimalCell", "catBiology") { animalCell() },
        ModelInfo("mPlantCell", "catBiology") { plantCell() },
        ModelInfo("mVirus", "catBiology") { virus() },
        ModelInfo("mNeuron", "catBiology") { neuron() },
        ModelInfo("mBlood", "catBiology") { redBloodCells() },

        ModelInfo("mEye", "catAnatomy") { eye() },
        ModelInfo("mTooth", "catAnatomy") { tooth() },

        ModelInfo("mEarthLayers", "catGeography") { earthLayers() },

        ModelInfo("mAtom", "catAstronomy") { atom() },
        ModelInfo("mSolar", "catAstronomy") { solarSystem() },
    )

    // ---------------- химия ----------------

    class A(val el: String, val x: Double, val y: Double, val z: Double) { val p get() = V(x, y, z) }

    private val elements = mapOf(
        "H" to (0xF5F5F5 to 0.25), "C" to (0x424242 to 0.38), "N" to (0x3050F8 to 0.37),
        "O" to (0xE53935 to 0.36), "Na" to (0xAB5CF2 to 0.32), "Cl" to (0x1FD01F to 0.42)
    )

    private fun molecule(atoms: List<A>, bonds: List<Pair<Int, Int>>, doubleBonds: Boolean = false): Model3 {
        val g = Model3()
        for ((a, b) in bonds) {
            val pa = atoms[a].p; val pb = atoms[b].p
            if (doubleBonds) {
                val off = ((pb - pa) cross V(0.0, 0.0, 1.0)).norm() * 0.09
                g.add(part(rod(pa + off, pb + off, 0.06), 0xB0B8C4)); g.add(part(rod(pa - off, pb - off, 0.06), 0xB0B8C4))
            } else g.add(part(rod(pa, pb, 0.08), 0xB0B8C4))
        }
        for (at in atoms) { val (c, r) = elements[at.el]!!; g.add(part(sphere(at.p, r, 28, 18), c)) }
        return g
    }

    private fun naCl(): Model3 {
        val g = Model3(); val s = 0.8
        for (i in -1..1) for (j in -1..1) for (k in -1..1) {
            val p = V(i * s, j * s, k * s); val isNa = ((i + j + k) and 1) == 0
            g.add(part(sphere(p, if (isNa) 0.18 else 0.27, 20, 14), if (isNa) 0xAB5CF2 else 0x1FD01F))
            if (i < 1) g.add(part(rod(p, V((i + 1) * s, j * s, k * s), 0.03, 8), 0x9098A4))
            if (j < 1) g.add(part(rod(p, V(i * s, (j + 1) * s, k * s), 0.03, 8), 0x9098A4))
            if (k < 1) g.add(part(rod(p, V(i * s, j * s, (k + 1) * s), 0.03, 8), 0x9098A4))
        }
        return g
    }

    private fun benzene(): Model3 {
        val atoms = ArrayList<A>(); val bonds = ArrayList<Pair<Int, Int>>()
        for (i in 0 until 6) { val a = PI / 3 * i; atoms.add(A("C", cos(a), sin(a), 0.0)) }
        for (i in 0 until 6) {
            val a = PI / 3 * i; atoms.add(A("H", 1.8 * cos(a), 1.8 * sin(a), 0.0))
            bonds.add(i to (i + 1) % 6); bonds.add(i to i + 6)
        }
        val g = molecule(atoms, bonds)
        g.add(part(torus(0.55, 0.03, 64, 8), 0xFFD54F))
        return g
    }

    private fun diamond(): Model3 {
        val g = Model3()
        val dirs = listOf(V(1.0, 1.0, 1.0), V(1.0, -1.0, -1.0), V(-1.0, 1.0, -1.0), V(-1.0, -1.0, 1.0))
        val atoms = arrayListOf(V.O to true); var frontier = listOf(0)
        repeat(3) {
            val next = ArrayList<Int>()
            for (idx in frontier) {
                val (p, isA) = atoms[idx]
                for (d in dirs) {
                    val q = p + d * (if (isA) 0.45 else -0.45)
                    var found = atoms.indexOfFirst { (it.first - q).len < 1e-3 }
                    if (found < 0) { atoms.add(q to !isA); found = atoms.size - 1; next.add(found) }
                    if (found > idx) g.add(part(rod(p, q, 0.05, 10), 0xB0BEC5))
                }
            }
            frontier = next
        }
        for ((p, _) in atoms) g.add(part(sphere(p, 0.13, 18, 12), 0x546E7A))
        return g
    }

    private fun graphite(): Model3 {
        val g = Model3(); val a = 0.35
        for (layer in 0 until 3) {
            val y = (layer - 1) * 0.75; val shift = if (layer % 2 == 0) 0.0 else a
            val pts = ArrayList<V>()
            for (i in -3..3) for (j in -3..3) {
                val cx = i * a * sqrt(3.0) + (if (j % 2 != 0) a * sqrt(3.0) / 2 else 0.0) + shift; val cz = j * a * 1.5
                pts.add(V(cx, y, cz)); pts.add(V(cx, y, cz + a))
            }
            pts.removeAll { it.x * it.x + it.z * it.z > 1.6 * 1.6 }
            for (p in pts) g.add(part(sphere(p, 0.07, 12, 8), 0x424242))
            for (i in pts.indices) for (j in i + 1 until pts.size)
                if (abs((pts[i] - pts[j]).len - a) < 1e-3) g.add(part(rod(pts[i], pts[j], 0.025, 6), 0x9E9E9E))
            if (layer < 2) for (p in pts.filter { abs(it.x) < 0.5 && abs(it.z) < 0.5 })
                g.add(part(rod(p, p + V(0.0, 0.75, 0.0), 0.008, 4), 0x90CAF9))
        }
        return g
    }

    // ---------------- физика и астрономия ----------------

    private fun atom(): Model3 {
        val g = Model3(); val rnd = Random(7)
        for (i in 0 until 12) {
            val v = V(rnd.nextDouble() - 0.5, rnd.nextDouble() - 0.5, rnd.nextDouble() - 0.5).norm()
            g.add(part(sphere(v * 0.14, 0.11, 16, 12), if (i % 2 == 0) 0xE53935 else 0x90A4AE))
        }
        for (k in 0 until 3) {
            val rs = Xf.rotate(V(1.0, 0.0, 0.0), 60.0 * k + 20).then(Xf.rotate(V(0.0, 1.0, 0.0), 120.0 * k))
            g.add(part(torus(1.0, 0.012, 96, 8), 0x4FC3F7).xf(rs))
            g.add(part(sphere(V(1.0, 0.0, 0.0), 0.07, 16, 12), 0xFFEB3B).xf(Xf.rotate(V(0.0, 1.0, 0.0), 40.0 * k).then(rs)))
        }
        return g
    }

    private fun solarSystem(): Model3 {
        val g = Model3()
        g.add(Part(sphere(V.O, 0.35, 40, 28), rgb(0xFFB300), rgb(0xFFB300), emissive = true))
        val planets = listOf(
            Triple(0.55, 0.04, 0x9E9E9E), Triple(0.75, 0.07, 0xE6C27A), Triple(0.97, 0.075, 0x1E88E5), Triple(1.18, 0.05, 0xD84B2B),
            Triple(1.55, 0.17, 0xD9A066), Triple(1.95, 0.14, 0xE8D39A), Triple(2.3, 0.1, 0x80DEEA), Triple(2.6, 0.1, 0x3F51B5))
        for ((i, pl) in planets.withIndex()) {
            val (d, r, c) = pl; val a = i * 0.9
            val pos = V(d * cos(a), 0.0, d * sin(a))
            g.add(part(torus(d, 0.004, 120, 4), 0x556070))
            g.add(part(sphere(pos, r, 24, 16), c))
            if (i == 5) g.add(part(torus(0.24, 0.02, 48, 6), 0xC8B080).xf(Xf.move(pos)))
        }
        return g
    }

    // ---------------- биология ----------------

    private fun dna(): Model3 {
        val g = Model3(); val r = 0.55; val h = 3.2; val turns = 2.2; val offset = PI * 0.8
        fun strand(t: Double, phase: Double) = V(r * cos(2 * PI * turns * t + phase), h * (t - 0.5), r * sin(2 * PI * turns * t + phase))
        g.add(part(tube(240, radius = { 0.07 }) { strand(it, 0.0) }, 0x1E88E5))
        g.add(part(tube(240, radius = { 0.07 }) { strand(it, offset) }, 0xFB8C00))
        val pairs = listOf(0xE53935 to 0xFDD835, 0x43A047 to 0x8E24AA)
        val rnd = Random(3); val n = 22
        for (i in 0 until n) {
            val t = (i + 0.5) / n; val a = strand(t, 0.0); val b = strand(t, offset); val mid = a + (b - a) / 2.0
            var (ca, cb) = pairs[rnd.nextInt(2)]
            if (rnd.nextInt(2) == 1) { val x = ca; ca = cb; cb = x }
            g.add(part(rod(a, mid, 0.045, 10), ca)); g.add(part(rod(mid, b, 0.045, 10), cb))
            g.add(part(sphere(a, 0.1, 14, 10), 0x90CAF9)); g.add(part(sphere(b, 0.1, 14, 10), 0xFFCC80))
        }
        return g
    }

    private fun animalCell(): Model3 {
        val g = Model3()
        g.add(part(ellipsoid(V.O, 1.2, 1.0, 1.2, 48, 32, 0.12, 0.88), 0xF48FB1, 0xFCE4EC))
        g.add(part(ellipsoid(V(0.0, 0.05, 0.0), 0.42, 0.4, 0.42, 36, 24, 0.15, 0.85), 0x7E57C2, 0xB39DDB))
        g.add(part(sphere(V(0.05, 0.05, 0.1), 0.15, 20, 14), 0x4527A0))
        for (k in 0 until 3) {
            val rr = 0.52 + k * 0.07; val y = -0.05 + k * 0.08
            g.add(part(tube(90, 8, { 0.03 }) { t ->
                val a = PI * (0.15 + 1.1 * t); val wave = 0.05 * sin(14 * PI * t)
                V((rr + wave) * sin(a), y + 0.08 * sin(6 * PI * t), (rr + wave) * cos(a))
            }, 0x4DB6AC))
        }
        val mito = listOf(doubleArrayOf(0.55, -0.45, 0.45, 30.0), doubleArrayOf(-0.6, 0.35, 0.5, -40.0), doubleArrayOf(0.2, 0.55, 0.7, 70.0), doubleArrayOf(-0.35, -0.55, 0.65, 10.0))
        for (m in mito) {
            val ax = V(0.3, 1.0, 0.2)
            g.add(part(ellipsoid(V.O, 0.22, 0.09, 0.09, 24, 14), 0xFF7043).xf(orient(V(m[0], m[1], m[2]), ax, m[3])))
            g.add(part(tube(40, 6, { 0.02 }) { t -> V(-0.17 + 0.34 * t, 0.05 * sin(8 * PI * t), 0.0) }, 0xFFCCBC).xf(orient(V(m[0], m[1], m[2] + 0.03), ax, m[3])))
        }
        for (k in 0 until 4)
            g.add(part(ellipsoid(V(0.0, k * 0.06, 0.0), 0.22 - k * 0.02, 0.022, 0.1), 0xFFD54F).xf(orient(V(0.6, 0.2, 0.55), V(0.0, 0.0, 1.0), 20.0)))
        val rnd = Random(11)
        for (i in 0 until 70) {
            val v0 = V(rnd.nextDouble() - 0.5, rnd.nextDouble() - 0.5, rnd.nextDouble() - 0.5)
            if (v0.len < 1e-3) continue
            val v = v0.norm(); val d = 0.55 + rnd.nextDouble() * 0.4; val lyso = i % 10 == 0
            g.add(part(sphere(V(v.x * d * 1.1, v.y * d * 0.9, v.z * d * 1.1), if (lyso) 0.07 else 0.025, if (lyso) 14 else 8, if (lyso) 10 else 6), if (lyso) 0x8D6E63 else 0x37474F))
        }
        return g
    }

    private fun plantCell(): Model3 {
        val g = Model3(); val w = 1.5; val h = 1.0; val d = 0.9
        val p = arrayOf(V(-w, -h, -d), V(w, -h, -d), V(w, h, -d), V(-w, h, -d), V(-w, -h, d), V(w, -h, d), V(w, h, d), V(-w, h, d))
        val wall = Mesh().apply {
            quad(p[1], p[0], p[3], p[2]); quad(p[0], p[4], p[7], p[3]); quad(p[5], p[1], p[2], p[6])
            quad(p[3], p[7], p[6], p[2]); quad(p[0], p[1], p[5], p[4])
        }
        g.add(part(wall, 0x7CB342, 0xC5E1A5))
        for ((a, b) in listOf(4 to 5, 5 to 6, 6 to 7, 7 to 4)) g.add(part(rod(p[a], p[b], 0.05, 8), 0x558B2F))
        g.add(part(ellipsoid(V(0.25, 0.0, -0.1), 0.85, 0.62, 0.55, 40, 24), 0x81D4FA))
        g.add(part(sphere(V(-1.0, 0.45, 0.1), 0.3, 28, 18), 0x7E57C2))
        g.add(part(sphere(V(-0.95, 0.5, 0.35), 0.1, 14, 10), 0x4527A0))
        val rnd = Random(5)
        val spots = listOf(V(-1.1, -0.6, 0.3), V(-0.6, -0.8, -0.4), V(1.2, 0.7, 0.2), V(1.25, -0.65, -0.3), V(-1.2, 0.2, -0.55), V(0.6, 0.8, 0.5), V(-0.3, 0.8, 0.45), V(0.9, -0.82, 0.45))
        for (s in spots) {
            val ang = rnd.nextInt(180).toDouble()
            g.add(part(ellipsoid(V.O, 0.2, 0.09, 0.11, 24, 14), 0x2E7D32).xf(orient(s, V(0.0, 0.0, 1.0), ang)))
            for (k in -1..1) {
                val at = V(s.x + k * 0.1 * cos(ang * PI / 180), s.y + k * 0.1 * sin(ang * PI / 180), s.z + 0.08)
                g.add(part(lathe(pr(0.04, -0.035, 0.04, 0.035), 14, true, true), 0x9CCC65).xf(orient(at, V(1.0, 0.0, 0.0), 90.0)))
            }
        }
        for (s in listOf(V(-0.5, -0.75, 0.55), V(1.1, 0.0, 0.55), V(-1.25, -0.2, 0.5)))
            g.add(part(ellipsoid(s, 0.14, 0.07, 0.07, 18, 12), 0xFF7043))
        return g
    }

    private fun virus(): Model3 {
        val g = Model3()
        g.add(part(sphere(V.O, 0.8, 40, 28), 0x26A69A))
        val n = 46; val golden = PI * (3 - sqrt(5.0))
        for (i in 0 until n) {
            val y = 1 - 2.0 * (i + 0.5) / n; val rr = sqrt(1 - y * y); val a = golden * i
            val dir = V(rr * cos(a), y, rr * sin(a))
            val end = dir * 1.12
            g.add(part(rod(dir * 0.75, end, 0.035, 8), 0xB0BEC5)); g.add(part(sphere(end, 0.09, 14, 10), 0xE53935))
        }
        return g
    }

    private fun redBloodCells(): Model3 {
        val g = Model3()
        fun disc() = surface(48, 32) { u, v ->
            val a = 2 * PI * u; val s = 2 * v - 1; val rho = 1 - abs(s)
            var z = 0.5 * sqrt(max(0.0, 1 - rho * rho)) * (0.207 + 2.003 * rho * rho - 1.123 * rho.pow(4))
            z = max(z, 0.02)
            V(rho * cos(a), sign(s) * z, rho * sin(a))
        }
        for (c in listOf(doubleArrayOf(0.0, 0.0, 0.0, 15.0), doubleArrayOf(1.3, 0.6, -0.4, 70.0), doubleArrayOf(-1.2, -0.5, 0.3, -50.0), doubleArrayOf(0.4, -1.0, 0.8, 100.0)))
            g.add(part(disc(), 0xC62828, 0x8E0000).xf(orient(V(c[0], c[1], c[2]), V(1.0, 0.3, 0.0), c[3])))
        return g
    }

    private fun neuron(): Model3 {
        val g = Model3(); val body = 0xAB47BC
        g.add(part(sphere(V(-1.4, 0.0, 0.0), 0.3, 28, 18), body))
        g.add(part(sphere(V(-1.38, 0.02, 0.18), 0.12, 16, 10), 0x4A148C))
        val rnd = Random(9)
        for (i in 0 until 7) {
            val a = PI * 0.55 + i * PI * 0.9 / 6
            val dir = V(cos(a), sin(a), (rnd.nextDouble() - 0.5) * 0.8).norm()
            val start = V(-1.4, 0.0, 0.0) + dir * 0.25
            val bend = V((rnd.nextDouble() - 0.5) * 0.3, (rnd.nextDouble() - 0.5) * 0.3, (rnd.nextDouble() - 0.5) * 0.3)
            fun den(t: Double) = start + dir * (0.8 * t) + bend * sin(PI * t)
            g.add(part(tube(20, 8, { t -> 0.07 * (1 - t) + 0.015 }) { den(it) }, body))
            for (k in 0 until 2) {
                val from = den(0.5 + k * 0.25)
                val side = (dir cross V(0.0, 0.0, 1.0)).norm() * (if (k == 0) 1.0 else -1.0)
                val bdir = (dir + side * 0.8).norm()
                g.add(part(tube(8, 6, { t -> 0.03 * (1 - t) + 0.01 }) { t -> from + bdir * (0.35 * t) }, body))
            }
        }
        fun axon(t: Double) = V(-1.1 + 2.6 * t, 0.12 * sin(2 * PI * t), 0.0)
        g.add(part(tube(80, 10, { 0.045 }) { axon(it) }, body))
        for (i in 0 until 6) {
            val t0 = 0.08 + i * 0.14; val t1 = t0 + 0.11
            g.add(part(tube(16, 12, { t -> 0.1 * sqrt(sin(PI * t.coerceIn(0.03, 0.97))) }) { t -> axon(t0 + (t1 - t0) * t) }, 0xFFF59D))
        }
        val end = axon(1.0)
        for (i in 0 until 4) {
            val a = -0.6 + i * 0.4
            val dir = V(cos(a), sin(a), (i - 1.5) * 0.2).norm(); val tip = end + dir * 0.35
            g.add(part(rod(end, tip, 0.025, 8), body)); g.add(part(sphere(tip, 0.06, 12, 8), 0xEC407A))
        }
        return g
    }

    // ---------------- анатомия ----------------

    private fun eye(): Model3 {
        val g = Model3()
        g.add(part(ellipsoid(V.O, 1.0, 1.0, 1.0, 48, 32, 0.4, 1.1), 0xF5F5F5, 0xE57373))
        g.add(part(ellipsoid(V.O, 0.95, 0.95, 0.95, 48, 32, 0.4, 1.1), 0x6D4C41, 0xEF9A9A))
        g.add(part(surface(32, 10) { u, v -> val a = 2 * PI * u; val b = 0.55 * v; V(0.62 * sin(b) * cos(a), 0.62 * sin(b) * sin(a), 0.52 + 0.62 * cos(b)) }, 0xB3E5FC))
        g.add(part(surface(40, 4) { u, v -> val a = 2 * PI * u; val r = 0.16 + 0.32 * v; V(r * cos(a), r * sin(a), 0.86) }, 0x5D8AA8, 0x3E2723))
        g.add(part(surface(24, 2) { u, v -> val a = 2 * PI * u; val r = 0.16 * v; V(r * cos(a), r * sin(a), 0.859) }, 0x111111))
        g.add(part(ellipsoid(V(0.0, 0.0, 0.7), 0.36, 0.36, 0.14, 32, 18), 0xFFF9C4))
        g.add(part(tube(16, 16, { 0.17 }) { t -> V(0.1 * t, 0.0, -0.9 - 0.8 * t) }, 0xFFE082))
        return g.xf(Xf.rotate(V(0.0, 1.0, 0.0), -50.0))
    }

    private fun tooth(): Model3 {
        val g = Model3()
        g.add(part(lathe(pr(0.45, 0.0, 0.58, 0.35, 0.6, 0.7, 0.52, 0.95, 0.3, 1.05, 0.0, 1.0), 48, false, false), 0xFFFDE7))
        g.add(part(lathe(pr(0.47, 0.02, 0.42, -0.25), 40, false, false), 0xF3E5AB))
        for (x in listOf(-0.2, 0.2))
            g.add(part(lathe(pr(0.22, 0.0, 0.18, -0.6, 0.07, -1.1, 0.0, -1.15), 24, true, false), 0xF3E5AB)
                .xf(orient(V(x, -0.2, 0.0), V(0.0, 0.0, 1.0), if (x > 0) 8.0 else -8.0)))
        g.add(part(torus(0.5, 0.12, 48, 16), 0xF48FB1))
        return g
    }

    // ---------------- география ----------------

    private fun earthLayers(): Model3 {
        val g = Model3()
        val layers = listOf(Triple(1.0, 0x2E7D32, 0x8D6E63), Triple(0.97, 0xE65100, 0xEF6C00), Triple(0.55, 0xFFA000, 0xFFB300), Triple(0.2, 0xFFF176, 0xFFF59D))
        for (i in layers.indices) {
            val (r, outer, cut) = layers[i]
            if (i == layers.size - 1) { g.add(part(sphere(V.O, r, 32, 20), outer)); continue }
            g.add(part(ellipsoid(V.O, r, r, r, 56, 36, 0.25, 1.0), outer, cut))
            val inner = layers[i + 1].first
            for (ang in listOf(0.0, PI / 2)) {
                val sa = sin(ang); val ca = cos(ang)
                g.add(part(surface(36, 2) { u, v -> val b = PI * u; val rr = inner + (r - inner) * v; V(rr * sin(b) * sa, rr * cos(b), rr * sin(b) * ca) }, cut))
            }
        }
        g.add(part(ellipsoid(V.O, 1.005, 1.005, 1.005, 56, 36, 0.55, 0.95), 0x1E88E5))
        return g.xf(Xf.rotate(V(0.0, 1.0, 0.0), -70.0))
    }
}
