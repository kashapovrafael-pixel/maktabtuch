package uz.maktabtuch.app

import android.content.Context
import android.content.SharedPreferences
import android.graphics.Color
import android.graphics.Typeface
import org.json.JSONObject
import java.io.File

/** Строки интерфейса на русском, узбекском и английском (общие с Windows-версией, assets/strings.json). */
object L {
    private var map: Map<String, Array<String>> = emptyMap()
    var lang = "ru"
    val languages = listOf("uz" to "O'zbekcha", "ru" to "Русский", "en" to "English")

    fun init(ctx: Context) {
        if (map.isNotEmpty()) return
        val m = HashMap<String, Array<String>>()
        for (file in listOf("strings.json", "strings-android.json")) {
            val text = try { ctx.assets.open(file).bufferedReader(Charsets.UTF_8).readText() } catch (e: Exception) { continue }
            val o = JSONObject(text)
            for (k in o.keys()) {
                val a = o.getJSONArray(k)
                m[k] = arrayOf(a.getString(0), a.getString(1), a.getString(2))
            }
        }
        map = m
    }

    fun t(key: String): String {
        val v = map[key] ?: return key
        return when (lang) { "uz" -> v[1]; "en" -> v[2]; else -> v[0] }
    }

    fun has(key: String) = map.containsKey(key)
}

/** Настройки программы (SharedPreferences). */
object Settings {
    private lateinit var p: SharedPreferences
    lateinit var dir: File            // личные файлы программы
    lateinit var docs: File           // уроки, тесты, игры учителя

    fun init(ctx: Context) {
        p = ctx.getSharedPreferences("settings", Context.MODE_PRIVATE)
        dir = ctx.filesDir
        docs = File(ctx.getExternalFilesDir(null) ?: ctx.filesDir, "Maktabtuch").apply { mkdirs() }
        L.lang = lang
    }

    private fun s(k: String, d: String) = p.getString(k, d) ?: d
    private fun put(k: String, v: String) = p.edit().putString(k, v).apply()

    var lang: String get() = s("lang", defaultLang()); set(v) { put("lang", v); L.lang = v }
    var theme: String get() = s("theme", "dark"); set(v) = put("theme", v)
    var dock: String get() = s("dock", "bottom"); set(v) = put("dock", v)
    var iconSize: String get() = s("iconSize", "M"); set(v) = put("iconSize", v)
    var dialogScale: Float get() = p.getFloat("dialogScale", 1f); set(v) = p.edit().putFloat("dialogScale", v).apply()
    var favorites: List<String>
        get() = s("favorites", "").split(',').filter { it.isNotBlank() }
        set(v) = put("favorites", v.joinToString(","))
    var students: String get() = s("students", ""); set(v) = put("students", v)
    var showLabels: Boolean get() = p.getBoolean("labels", true); set(v) = p.edit().putBoolean("labels", v).apply()

    fun get(k: String, d: String = "") = s(k, d)
    fun set(k: String, v: String) = put(k, v)

    private fun defaultLang(): String {
        val l = java.util.Locale.getDefault().language
        return when (l) { "uz" -> "uz"; "en" -> "en"; else -> "ru" }
    }
}

/** Значки из шрифта Material Icons (Apache 2.0). */
object Icons {
    lateinit var font: Typeface
    private var codes: Map<String, Int> = emptyMap()

    fun init(ctx: Context) {
        if (codes.isNotEmpty()) return
        font = Typeface.createFromAsset(ctx.assets, "icons.ttf")
        val o = JSONObject(ctx.assets.open("icons.json").bufferedReader().readText())
        val m = HashMap<String, Int>()
        for (k in o.keys()) m[k] = o.getInt(k)
        codes = m
    }

    fun ch(name: String): String = codes[name]?.let { String(Character.toChars(it)) } ?: "?"
}

/** Цвета оформления. Окна-диалоги всегда тёмные (как в Windows-версии), панель меняется по теме. */
object Th {
    val dark get() = Settings.theme != "light"
    val dlgBg = Color.rgb(0x23, 0x28, 0x30)
    val dlgBorder = Color.rgb(0x45, 0x4D, 0x5C)
    val card = Color.rgb(0x2F, 0x35, 0x40)
    val fg = Color.rgb(0xE8, 0xEC, 0xF2)
    val muted = Color.rgb(0x9A, 0xA4, 0xB2)
    val accent = Color.rgb(0x15, 0x65, 0xC0)
    val danger = Color.rgb(0xD3, 0x2F, 0x2F)
    val ok = Color.rgb(0x43, 0xA0, 0x47)
    val bad = Color.rgb(0xE5, 0x39, 0x35)
    val gold = Color.rgb(0xFF, 0xD5, 0x4F)

    val panel get() = if (dark) Color.rgb(0x23, 0x28, 0x30) else Color.rgb(0xF4, 0xF6, 0xF9)
    val panelBorder get() = if (dark) Color.rgb(0x45, 0x4D, 0x5C) else Color.rgb(0xC9, 0xD1, 0xDC)
    val panelFg get() = if (dark) fg else Color.rgb(0x1C, 0x24, 0x30)
    val panelMuted get() = if (dark) muted else Color.rgb(0x5C, 0x66, 0x73)
    val panelBtn get() = if (dark) Color.rgb(0x2F, 0x35, 0x40) else Color.rgb(0xE3, 0xE8, 0xEF)
}

fun argbHex(c: Int) = String.format("#%08X", c)

fun parseColor(s: String?, def: Int = Color.BLACK): Int = try {
    val t = (s ?: "").trim()
    if (t.isEmpty()) def else Color.parseColor(t)
} catch (e: Exception) { def }
