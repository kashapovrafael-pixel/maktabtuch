package uz.maktabtuch.app

import android.app.Activity
import android.app.Dialog
import android.content.Context
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.ColorDrawable
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.StateListDrawable
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.text.InputType
import android.util.TypedValue
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup
import android.view.Window
import android.view.WindowManager
import android.view.inputmethod.InputMethodManager
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.HorizontalScrollView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast

val main = Handler(Looper.getMainLooper())
fun ui(block: () -> Unit) = main.post(block)
fun after(ms: Long, block: () -> Unit) = main.postDelayed(block, ms)

/** Размеры в dp → пиксели. На больших панелях плотность обычно низкая, поэтому всё крупное. */
fun Context.dp(v: Float): Int = TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, v, resources.displayMetrics).toInt()
fun Context.dp(v: Int): Int = dp(v.toFloat())
fun View.dp(v: Int) = context.dp(v)
fun View.dp(v: Float) = context.dp(v)

fun round(color: Int, radius: Float, stroke: Int = 0, strokeColor: Int = 0) = GradientDrawable().apply {
    setColor(color); cornerRadius = radius
    if (stroke > 0) setStroke(stroke, strokeColor)
}

fun pressable(normal: GradientDrawable, pressed: GradientDrawable) = StateListDrawable().apply {
    addState(intArrayOf(android.R.attr.state_pressed), pressed)
    addState(intArrayOf(), normal)
}

fun lighter(c: Int, k: Float = 0.18f): Int {
    val r = Color.red(c); val g = Color.green(c); val b = Color.blue(c)
    return Color.argb(Color.alpha(c), (r + (255 - r) * k).toInt(), (g + (255 - g) * k).toInt(), (b + (255 - b) * k).toInt())
}

fun Context.text(s: String, size: Float = 18f, color: Int = Th.fg, bold: Boolean = false): TextView = TextView(this).apply {
    text = s; textSize = size * Settings.dialogScale; setTextColor(color)
    if (bold) typeface = Typeface.DEFAULT_BOLD
}

fun Context.icon(name: String, size: Float = 26f, color: Int = Th.fg): TextView = TextView(this).apply {
    typeface = Icons.font; text = Icons.ch(name); textSize = size; setTextColor(color); gravity = Gravity.CENTER
    includeFontPadding = false
}

/** Кнопка в стиле программы: скруглённая, со значком и подписью. */
fun Context.btn(
    iconName: String?, label: String?, primary: Boolean = false, danger: Boolean = false, selected: Boolean = false,
    size: Float = 18f, onClick: () -> Unit
): LinearLayout {
    val bg = when { danger -> Th.danger; primary || selected -> Th.accent; else -> Th.card }
    val r = dp(22).toFloat()
    return LinearLayout(this).apply {
        orientation = LinearLayout.HORIZONTAL
        gravity = Gravity.CENTER
        val pad = dp(14)
        setPadding(pad, dp(10), pad, dp(10))
        minimumHeight = dp(54)
        minimumWidth = dp(54)
        background = pressable(round(bg, r), round(lighter(bg), r))
        if (iconName != null) addView(icon(iconName, size + 6, Color.WHITE))
        if (!label.isNullOrEmpty()) addView(text(label, size, Color.WHITE).apply {
            if (iconName != null) setPadding(dp(8), 0, 0, 0)
            maxLines = 2
        })
        isClickable = true
        setOnClickListener { onClick() }
        contentDescription = label
    }
}

fun lp(w: Int = ViewGroup.LayoutParams.WRAP_CONTENT, h: Int = ViewGroup.LayoutParams.WRAP_CONTENT, weight: Float = 0f) =
    LinearLayout.LayoutParams(w, h, weight)

const val MATCH = ViewGroup.LayoutParams.MATCH_PARENT
const val WRAP = ViewGroup.LayoutParams.WRAP_CONTENT

fun View.margins(l: Int, t: Int, r: Int, b: Int): View {
    val p = layoutParams as? ViewGroup.MarginLayoutParams ?: LinearLayout.LayoutParams(WRAP, WRAP)
    p.setMargins(dp(l), dp(t), dp(r), dp(b)); layoutParams = p; return this
}

fun Context.row(vararg views: View, gravity: Int = Gravity.CENTER_VERTICAL) = LinearLayout(this).apply {
    orientation = LinearLayout.HORIZONTAL; this.gravity = gravity
    views.forEach { addView(it) }
}

fun Context.column(vararg views: View) = LinearLayout(this).apply {
    orientation = LinearLayout.VERTICAL
    views.forEach { addView(it) }
}

/** Ряд кнопок с переносом на новую строку (как WrapPanel). */
class FlowLayout(ctx: Context, private val gap: Int = ctx.dp(8)) : ViewGroup(ctx) {
    override fun onMeasure(wSpec: Int, hSpec: Int) {
        val maxW = MeasureSpec.getSize(wSpec).let { if (MeasureSpec.getMode(wSpec) == MeasureSpec.UNSPECIFIED) Int.MAX_VALUE else it }
        var x = paddingLeft; var y = paddingTop; var rowH = 0; var used = 0
        for (i in 0 until childCount) {
            val c = getChildAt(i)
            if (c.visibility == GONE) continue
            measureChild(c, MeasureSpec.makeMeasureSpec(maxW - paddingLeft - paddingRight, MeasureSpec.AT_MOST), hSpec)
            if (x + c.measuredWidth > maxW - paddingRight && x > paddingLeft) { x = paddingLeft; y += rowH + gap; rowH = 0 }
            x += c.measuredWidth + gap
            used = maxOf(used, x)
            rowH = maxOf(rowH, c.measuredHeight)
        }
        val w = if (MeasureSpec.getMode(wSpec) == MeasureSpec.EXACTLY) MeasureSpec.getSize(wSpec) else minOf(used + paddingRight, maxW)
        setMeasuredDimension(w, y + rowH + paddingBottom)
    }

    override fun onLayout(changed: Boolean, l: Int, t: Int, r: Int, b: Int) {
        val maxW = r - l
        var x = paddingLeft; var y = paddingTop; var rowH = 0
        for (i in 0 until childCount) {
            val c = getChildAt(i)
            if (c.visibility == GONE) continue
            if (x + c.measuredWidth > maxW - paddingRight && x > paddingLeft) { x = paddingLeft; y += rowH + gap; rowH = 0 }
            c.layout(x, y, x + c.measuredWidth, y + c.measuredHeight)
            x += c.measuredWidth + gap
            rowH = maxOf(rowH, c.measuredHeight)
        }
    }
}

fun hideSystemBars(w: Window?) {
    w ?: return
    @Suppress("DEPRECATION")
    w.decorView.systemUiVisibility = (View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY or View.SYSTEM_UI_FLAG_FULLSCREEN or
        View.SYSTEM_UI_FLAG_HIDE_NAVIGATION or View.SYSTEM_UI_FLAG_LAYOUT_STABLE or
        View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN or View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION)
    if (Build.VERSION.SDK_INT >= 28)
        w.attributes = w.attributes.apply { layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES }
}

/** Окно поверх доски на весь экран (аналог отдельных окон Windows-версии). */
open class Screen(val act: Activity, val title: String, full: Boolean = true) : Dialog(act, R_STYLE_FULL) {
    val body = FrameLayout(act)
    val header: LinearLayout
    val titleView: TextView
    var onClose: (() -> Unit)? = null

    init {
        requestWindowFeature(Window.FEATURE_NO_TITLE)
        val root = LinearLayout(act).apply {
            orientation = LinearLayout.VERTICAL
            background = if (full) ColorDrawable(Th.dlgBg) else round(Th.dlgBg, act.dp(26).toFloat(), act.dp(1), Th.dlgBorder)
            val p = act.dp(18); setPadding(p, p, p, p)
        }
        titleView = act.text(title, 28f, Th.fg, true)
        header = LinearLayout(act).apply {
            orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL
            addView(titleView, lp(0, WRAP, 1f))
            addView(act.btn("close", null, danger = true) { dismiss() })
        }
        root.addView(header, lp(MATCH, WRAP))
        root.addView(body, lp(MATCH, 0, 1f).apply { topMargin = act.dp(12) })
        setContentView(root)
        window?.let { w ->
            w.setBackgroundDrawable(ColorDrawable(if (full) Th.dlgBg else Color.TRANSPARENT))
            if (full) w.setLayout(MATCH, MATCH)
            else {
                val dm = act.resources.displayMetrics
                w.setLayout((dm.widthPixels * 0.86f).toInt(), (dm.heightPixels * 0.88f).toInt())
            }
            w.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE)
        }
        setOnDismissListener { open.remove(this); onClose?.invoke(); hideSystemBars(act.window) }
        setOnShowListener { open.add(this); hideSystemBars(window) }
    }

    fun setBody(v: View) { body.removeAllViews(); body.addView(v, FrameLayout.LayoutParams(MATCH, MATCH)) }

    fun scrollBody(v: View) {
        val sv = ScrollView(act); sv.isFillViewport = false
        sv.addView(v, FrameLayout.LayoutParams(MATCH, WRAP))
        setBody(sv)
    }

    companion object {
        val R_STYLE_FULL = android.R.style.Theme_Material_NoActionBar_Fullscreen
        /** Открытые окна (для самопроверки в CI). */
        val open = ArrayList<Screen>()
        fun closeAll() { open.toList().forEach { try { it.dismiss() } catch (_: Exception) { } } }
    }
}

object Dlg {
    private fun frame(act: Activity, content: View, onDismiss: () -> Unit = {}): Dialog {
        val d = Dialog(act, android.R.style.Theme_Material_Dialog_NoActionBar)
        val box = LinearLayout(act).apply {
            orientation = LinearLayout.VERTICAL
            background = round(Th.dlgBg, act.dp(26).toFloat(), act.dp(1), Th.dlgBorder)
            val p = act.dp(24); setPadding(p, p, p, p)
            addView(content)
        }
        d.setContentView(box)
        d.window?.setBackgroundDrawable(ColorDrawable(Color.TRANSPARENT))
        d.window?.setLayout(minOf(act.dp(720), (act.resources.displayMetrics.widthPixels * 0.92).toInt()), WRAP)
        d.setOnDismissListener { onDismiss(); hideSystemBars(act.window) }
        return d
    }

    fun info(act: Activity, msg: String, onOk: () -> Unit = {}) {
        lateinit var d: Dialog
        val c = act.column(
            act.text(msg, 20f),
            act.row(act.btn(null, L.t("ok"), primary = true) { d.dismiss() }, gravity = Gravity.END).apply { setPadding(0, act.dp(18), 0, 0) }
        )
        d = frame(act, c, onOk); d.show()
    }

    fun confirm(act: Activity, msg: String, yes: String = L.t("yes"), no: String = L.t("no"), onYes: () -> Unit) {
        lateinit var d: Dialog
        val c = act.column(
            act.text(msg, 20f),
            act.row(
                act.btn(null, no) { d.dismiss() },
                act.btn(null, yes, primary = true) { d.dismiss(); onYes() }.apply { margins(10, 0, 0, 0) },
                gravity = Gravity.END
            ).apply { setPadding(0, act.dp(18), 0, 0) }
        )
        d = frame(act, c); d.show()
    }

    /** Выбор из списка вариантов. */
    fun choose(act: Activity, title: String, items: List<String>, onPick: (Int) -> Unit) {
        lateinit var d: Dialog
        val list = act.column(act.text(title, 22f, bold = true).apply { setPadding(0, 0, 0, act.dp(10)) })
        items.forEachIndexed { i, s ->
            list.addView(act.btn(null, s) { d.dismiss(); onPick(i) }.apply { gravity = Gravity.START or Gravity.CENTER_VERTICAL }, lp(MATCH, WRAP).apply { bottomMargin = act.dp(6) })
        }
        val sv = ScrollView(act).apply { addView(list) }
        d = frame(act, sv); d.show()
    }

    fun prompt(act: Activity, msg: String, value: String = "", multiline: Boolean = false, number: Boolean = false, onOk: (String) -> Unit) {
        lateinit var d: Dialog
        val edit = EditText(act).apply {
            setText(value); textSize = 22f; setTextColor(Color.WHITE); setHintTextColor(Th.muted)
            background = round(Th.card, act.dp(14).toFloat())
            val p = act.dp(14); setPadding(p, p, p, p)
            inputType = when {
                number -> InputType.TYPE_CLASS_NUMBER or InputType.TYPE_NUMBER_FLAG_SIGNED
                multiline -> InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_MULTI_LINE
                else -> InputType.TYPE_CLASS_TEXT
            }
            if (multiline) { minLines = 6; maxLines = 14; gravity = Gravity.TOP or Gravity.START } else setSingleLine(true)
            setSelection(text.length)
        }
        val c = act.column(
            act.text(msg, 20f).apply { setPadding(0, 0, 0, act.dp(12)) },
            edit,
            act.row(
                act.btn(null, L.t("cancel")) { d.dismiss() },
                act.btn(null, L.t("ok"), primary = true) { d.dismiss(); onOk(edit.text.toString()) }.apply { margins(10, 0, 0, 0) },
                gravity = Gravity.END
            ).apply { setPadding(0, act.dp(18), 0, 0) }
        )
        d = frame(act, c)
        d.window?.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_STATE_VISIBLE)
        d.show()
        edit.requestFocus()
        after(150) { (act.getSystemService(Context.INPUT_METHOD_SERVICE) as InputMethodManager).showSoftInput(edit, 0) }
    }

    fun toast(ctx: Context, msg: String) = Toast.makeText(ctx, msg, Toast.LENGTH_SHORT).show()
}

/** Касание сразу при нажатии (для игр: несколько учеников нажимают одновременно). */
fun View.onTapDown(act: () -> Unit) {
    setOnTouchListener { _, e ->
        if (e.actionMasked == MotionEvent.ACTION_DOWN || e.actionMasked == MotionEvent.ACTION_POINTER_DOWN) act()
        true
    }
}

fun Context.hscroll(v: View) = HorizontalScrollView(this).apply { addView(v); isHorizontalScrollBarEnabled = false }
