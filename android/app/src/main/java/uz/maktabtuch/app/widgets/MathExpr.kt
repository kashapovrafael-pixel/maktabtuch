package uz.maktabtuch.app.widgets

import uz.maktabtuch.app.L
import kotlin.math.abs
import kotlin.math.max
import kotlin.math.pow
import kotlin.math.round
import kotlin.math.sqrt
import kotlin.random.Random

/** Разбор и вычисление школьных примеров (как MathExpr в Windows-версии). */
object MathExpr {
    fun normalize(s: String) = s.replace('*', '×').replace('x', '×').replace('х', '×').replace('·', '×')
        .replace('/', '÷').replace(':', '÷').replace('-', '−').replace('.', ',').trim().trimEnd('=', '?', ' ')

    fun evaluate(text: String): Double? = try {
        val s = normalize(text).replace(" ", "")
        val p = Parser(s)
        val v = p.sum()
        if (p.i == s.length && !v.isNaN() && !v.isInfinite()) v else null
    } catch (e: Exception) { null }

    private class Parser(val s: String) {
        var i = 0
        fun sum(): Double {
            var v = product()
            while (i < s.length && (s[i] == '+' || s[i] == '−')) { val op = s[i++]; val r = product(); v = if (op == '+') v + r else v - r }
            return v
        }
        fun product(): Double {
            var v = power()
            while (i < s.length && (s[i] == '×' || s[i] == '÷' || s[i] == '⁄')) { val op = s[i++]; val r = power(); v = if (op == '×') v * r else v / r }
            return v
        }
        fun power(): Double {
            var v = atom()
            while (i < s.length) {
                when (s[i]) {
                    '²' -> { i++; v *= v }
                    '³' -> { i++; v = v * v * v }
                    '^' -> { i++; v = v.pow(atom()) }
                    else -> return v
                }
            }
            return v
        }
        fun atom(): Double {
            if (i < s.length && s[i] == '−') { i++; return -power() }
            if (i < s.length && s[i] == '√') { i++; return sqrt(power()) }
            if (i < s.length && s[i] == '(') {
                i++
                val v = sum()
                if (i >= s.length || s[i] != ')') throw IllegalArgumentException()
                i++
                return v
            }
            val start = i
            while (i < s.length && (s[i].isDigit() || s[i] == ',')) i++
            if (start == i) throw IllegalArgumentException()
            return s.substring(start, i).replace(',', '.').toDouble()
        }
    }

    fun parseAnswer(text: String): Double? {
        val map = mapOf('O' to '0', 'o' to '0', 'О' to '0', 'о' to '0', 'l' to '1', 'I' to '1', '|' to '1', 'i' to '1', 'З' to '3', 'з' to '3',
            'S' to '5', 's' to '5', 'B' to '8', 'g' to '9', 'б' to '6', 'Б' to '6', '-' to '−', '—' to '−', '.' to ',')
        val s = text.filter { !it.isWhitespace() }.map { map[it] ?: it }.joinToString("")
        return evaluate(s)
    }

    fun format(v: Double): String {
        val r = round(v * 1e6) / 1e6
        var s = if (r == round(r)) round(r).toLong().toString() else r.toBigDecimal().stripTrailingZeros().toPlainString()
        s = s.replace('.', ',')
        return s
    }

    fun formatAnswer(v: Double): String {
        if (abs(v - round(v)) < 1e-9) return format(v)
        for (d in 2..100) {
            val n = v * d
            if (abs(n - round(n)) < 1e-7) return (if (v < 0) "−" else "") + "${abs(round(n)).toLong()}/$d"
        }
        return format(v)
    }

    private fun num(v: Int) = if (v < 0) "(−${-v})" else v.toString()
    private fun sub(n: Int) = n.toString().map { ('₀' + (it - '0')) }.joinToString("")

    /** Пример и ответ для заданного уровня. */
    fun generateEx(level: String, r: Random): Pair<String, Double> {
        when (level) {
            "frac" -> {
                val d1 = r.nextInt(2, 10); val d2 = r.nextInt(2, 10); val n1 = r.nextInt(1, d1); val n2 = r.nextInt(1, d2)
                return when (r.nextInt(3)) {
                    0 -> Pair("$n1⁄$d1 + $n2⁄$d2", n1.toDouble() / d1 + n2.toDouble() / d2)
                    1 -> Pair("$n1⁄$d1 × $n2⁄$d2", n1.toDouble() / d1 * n2 / d2)
                    else -> Pair("$n1⁄$d1 − $n2⁄$d2", n1.toDouble() / d1 - n2.toDouble() / d2)
                }
            }
            "neg" -> {
                val a = r.nextInt(-20, 21); val b = r.nextInt(-20, 21)
                return when (r.nextInt(3)) {
                    0 -> Pair("${num(a)} + ${num(b)}", (a + b).toDouble())
                    1 -> Pair("${num(a)} − ${num(b)}", (a - b).toDouble())
                    else -> Pair("${num(a % 10)} × ${num(b % 10)}", ((a % 10) * (b % 10)).toDouble())
                }
            }
            "pct" -> {
                val p = intArrayOf(5, 10, 15, 20, 25, 30, 40, 50, 75)[r.nextInt(9)]
                val base = r.nextInt(2, 40) * 20
                return Pair("$p% " + L.t("mathOf") + " $base", base * p / 100.0)
            }
            "pow" -> return when (r.nextInt(4)) {
                0 -> { val a = r.nextInt(2, 16); Pair("$a²", (a * a).toDouble()) }
                1 -> { val a = r.nextInt(2, 6); Pair("$a³", (a * a * a).toDouble()) }
                2 -> { val a = r.nextInt(2, 21); Pair("√${a * a}", a.toDouble()) }
                else -> { val a = r.nextInt(2, 4); val n = r.nextInt(2, 7); Pair("$a^$n", a.toDouble().pow(n)) }
            }
            "eq" -> {
                val x = r.nextInt(-9, 13); val a = r.nextInt(2, 10); val b = r.nextInt(-20, 21)
                val bs = if (b >= 0) "+ $b" else "− ${-b}"
                return Pair("${a}x $bs = ${a * x + b};   x =", x.toDouble())
            }
            "quad" -> {
                val x1 = r.nextInt(-9, 10); var x2 = r.nextInt(-9, 10)
                while (x2 == x1) x2 = r.nextInt(-9, 10)
                val p = -(x1 + x2); val q = x1 * x2
                val ps = if (p == 0) "" else if (p > 0) " + ${if (p == 1) "" else p.toString()}x" else " − ${if (p == -1) "" else (-p).toString()}x"
                val qs = if (q == 0) "" else if (q > 0) " + $q" else " − ${-q}"
                return Pair("x²$ps$qs = 0;   x " + L.t("mathBigRoot") + " =", max(x1, x2).toDouble())
            }
            "hs" -> return when (r.nextInt(4)) {
                0 -> { val b = r.nextInt(2, 6); val n = r.nextInt(1, 5); Pair("log${sub(b)} ${b.toDouble().pow(n).toLong()}", n.toDouble()) }
                1 -> {
                    val t = listOf("sin 30°" to 0.5, "cos 60°" to 0.5, "sin 90°" to 1.0, "cos 0°" to 1.0, "tg 45°" to 1.0, "sin 0°" to 0.0, "cos 90°" to 0.0, "cos 180°" to -1.0, "sin 150°" to 0.5)
                    t[r.nextInt(t.size)]
                }
                2 -> { val a = r.nextInt(1, 6); val b = r.nextInt(1, 6); Pair("2^$a × 2^$b ÷ 2^${a + b - 1}", 2.0) }
                else -> { val n = r.nextInt(2, 6); Pair("$n! ", (1..n).fold(1) { x, y -> x * y }.toDouble()) }
            }
            else -> {
                val t = normalize(generate(level, r))
                return Pair(t, evaluate(t) ?: 0.0)
            }
        }
    }

    fun generate(level: String, r: Random): String = when (level) {
        "add20" -> {
            val a = r.nextInt(1, 20); val b = r.nextInt(1, 21 - a)
            if (r.nextInt(2) == 0) "$a + $b" else "${a + b} − $b"
        }
        "add100" -> { val a = r.nextInt(10, 90); val b = r.nextInt(1, 100 - a); if (r.nextInt(2) == 0) "$a + $b" else "${a + b} − $a" }
        "mul" -> "${r.nextInt(2, 10)} × ${r.nextInt(2, 10)}"
        "div" -> { val b = r.nextInt(2, 10); val q = r.nextInt(2, 10); "${b * q} ÷ $b" }
        else -> {
            val a = r.nextInt(100, 900); val b = r.nextInt(10, 99)
            when (r.nextInt(3)) { 0 -> "$a + ${b * 3}"; 1 -> "$a − $b"; else -> "$b × ${r.nextInt(2, 10)}" }
        }
    }
}
