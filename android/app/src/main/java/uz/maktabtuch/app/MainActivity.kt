package uz.maktabtuch.app

import android.app.Activity
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.Typeface
import android.graphics.drawable.ColorDrawable
import android.net.Uri
import android.os.Bundle
import android.provider.OpenableColumns
import android.view.Gravity
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup
import android.widget.FrameLayout
import android.widget.HorizontalScrollView
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.PopupWindow
import android.widget.ScrollView
import android.widget.TextView
import uz.maktabtuch.app.board.Bg
import uz.maktabtuch.app.board.BoardView
import uz.maktabtuch.app.board.ImageItem
import uz.maktabtuch.app.board.MktFile
import uz.maktabtuch.app.board.ModelItem
import uz.maktabtuch.app.board.Page
import uz.maktabtuch.app.board.ShapeKind
import uz.maktabtuch.app.board.ShapeOutline
import uz.maktabtuch.app.board.TextItem
import uz.maktabtuch.app.board.Tool
import uz.maktabtuch.app.collab.Collab
import uz.maktabtuch.app.games.GamesScreen
import uz.maktabtuch.app.quiz.QuizStore
import uz.maktabtuch.app.quiz.TestsScreen
import uz.maktabtuch.app.threed.ModelsScreen
import uz.maktabtuch.app.threed.Render3D
import uz.maktabtuch.app.widgets.Widgets
import java.io.File
import java.io.FileOutputStream

class MainActivity : Activity() {
    lateinit var board: BoardView
    lateinit var widgetLayer: FrameLayout
    private lateinit var root: FrameLayout
    private lateinit var shell: LinearLayout
    private lateinit var barFrame: FrameLayout
    internal lateinit var bar: LinearLayout
    private lateinit var dockHint: View
    private lateinit var toastView: TextView
    val overlay: FrameLayout get() = root

    val pages = ArrayList<Page>().apply { add(Page()) }
    var current = 0; private set
    private var fileUri: Uri? = null
    private var fileName: String? = null
    private var dirty = false
    internal var lastMenu: PopupWindow? = null

    private val toolButtons = HashMap<Tool, View>()
    private lateinit var colorDot: View
    private lateinit var pageLabel: TextView
    private lateinit var undoBtn: View
    private lateinit var redoBtn: View
    private lateinit var deleteBtn: View
    private lateinit var dupBtn: View
    private var toolsBtn: View? = null
    private val favButtons = ArrayList<View>()
    private var lastInkTool = Tool.Pen

    var collab: Collab? = null

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        L.init(this); Settings.init(this); Icons.init(this); License.init(this); QuizStore.init(this)
        Thread.setDefaultUncaughtExceptionHandler(CrashLog(this, Thread.getDefaultUncaughtExceptionHandler()))
        buildUi()
        hideSystemBars(window)
        if (CiTest.enabled(this)) { CiTest.run(this); return }
        if (LicenseScreen.needed()) LicenseScreen(this, { afterLicense() }).show()
        else afterLicense()
    }

    private fun afterLicense() {
        CrashLog.showLast(this)
        if (!handleIntent(intent)) recoverAutosave()
        startAutosave()
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handleIntent(intent)
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) hideSystemBars(window)
    }

    override fun onPause() {
        super.onPause()
        autosave()
    }

    override fun onDestroy() {
        collab?.stop()
        super.onDestroy()
    }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        // На панели кнопка «назад» не должна случайно закрывать урок
        if (board.hasSelection) { board.clearSelection(); return }
        Dlg.confirm(this, L.t("exitConfirm")) { autosave(); finish() }
    }

    // =====================================================================
    //  Разметка
    // =====================================================================

    private fun buildUi() {
        root = FrameLayout(this)
        shell = LinearLayout(this)
        board = BoardView(this)
        board.setPage(pages[0])
        widgetLayer = FrameLayout(this)
        val boardHost = FrameLayout(this).apply {
            addView(board, FrameLayout.LayoutParams(MATCH, MATCH))
            addView(widgetLayer, FrameLayout.LayoutParams(MATCH, MATCH))
        }
        barFrame = FrameLayout(this)
        bar = LinearLayout(this)
        shell.addView(boardHost, lp(0, 0, 1f))
        root.addView(shell, FrameLayout.LayoutParams(MATCH, MATCH))
        dockHint = View(this).apply { setBackgroundColor(Color.argb(0x60, 0x15, 0x65, 0xC0)); visibility = View.GONE }
        root.addView(dockHint)
        toastView = TextView(this).apply {
            setTextColor(Color.WHITE); textSize = 20f; visibility = View.GONE
            background = round(Color.argb(0xE6, 0x23, 0x28, 0x30), dp(24).toFloat())
            setPadding(dp(24), dp(14), dp(24), dp(14))
        }
        root.addView(toastView, FrameLayout.LayoutParams(WRAP, WRAP, Gravity.CENTER_HORIZONTAL or Gravity.TOP).apply { topMargin = dp(40) })
        setContentView(root)

        board.onChanged = { markDirty(); updateButtons() }
        board.onSelection = { updateButtons() }
        board.onTextRequest = { x, y, t -> askText(x, y, t) }
        board.onStrokeAdded = { s -> collab?.strokeAdded(s) }
        board.onStrokeRemoved = { s -> collab?.strokeRemoved(s) }
        board.onPageReset = { collab?.resetPage() }
        board.modelRenderer = { m, w, h -> Render3D.renderItem(m, w, h) }
        board.onModelOpen = { m -> ModelsScreen(this, m).show() }
        board.pdfRenderer = { p -> PdfDocs.bitmapFor(p) }
        board.snapper = { s -> Widgets.snap(this, s) }
        board.onRecognizeStroke = { s -> recPending.add(s); ui.removeCallbacks(recRun); ui.postDelayed(recRun, 1300) }
        board.onInkDown = { ui.removeCallbacks(recRun) }

        buildToolbar()
        applyDock(Settings.dock)
        setTool(Tool.Pen)
        updatePageLabel()
    }

    /** Уменьшение панели, если все кнопки не помещаются на экран (как на узких панелях). */
    private var fitScale = 1f
    private fun iconScale() = fitScale * when (Settings.iconSize) { "S" -> 0.8f; "L" -> 1.25f; else -> 1f }

    /** Кнопка панели: значок и подпись под ним. */
    private fun barButton(iconName: String?, key: String, custom: View? = null, act: () -> Unit): LinearLayout {
        val s = iconScale()
        val b = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL; gravity = Gravity.CENTER
            setPadding(dp(4 * s), dp(4 * s), dp(4 * s), dp(4 * s))
            minimumWidth = dp(70 * s)
            background = pressable(round(Color.TRANSPARENT, dp(18).toFloat()), round(Th.panelBtn, dp(18).toFloat()))
            isClickable = true
            setOnClickListener { act() }
            contentDescription = L.t(key)
        }
        val ic = custom ?: icon(iconName ?: "help", 30f * s, Th.panelFg)
        b.addView(ic, lp(dp(44 * s), dp(40 * s)))
        if (Settings.showLabels && key.isNotEmpty()) b.addView(TextView(this).apply {
            text = L.t(key); textSize = 11f * s; setTextColor(Th.panelMuted); gravity = Gravity.CENTER; maxLines = 1
            ellipsize = android.text.TextUtils.TruncateAt.END; maxWidth = dp(86 * s)
        })
        b.tag = key
        return b
    }

    private fun separator(): View = View(this).apply { setBackgroundColor(Th.panelBorder); tag = "sep" }

    private fun buildToolbar() {
        bar.removeAllViews(); toolButtons.clear(); favButtons.clear()
        bar.gravity = Gravity.CENTER
        bar.addView(grip())
        bar.addView(barButton("menu", "menu") { showMainMenu(it()) })
        for ((tool, ic, key) in listOf(
            Triple(Tool.Select, "near_me", "select"), Triple(Tool.Pen, "edit", "pen"), Triple(Tool.Pencil, "create", "pencil"),
            Triple(Tool.Highlighter, "border_color", "highlighter"), Triple(Tool.Eraser, "auto_fix_normal", "eraser"),
            Triple(Tool.Shape, "category", "shapes"), Triple(Tool.Text, "title", "text"), Triple(Tool.Recognize, "gesture", "recognize")
        )) {
            val b = barButton(ic, key) { onToolClicked(tool) }
            toolButtons[tool] = b; bar.addView(b)
        }
        bar.addView(separator())
        colorDot = View(this)
        val colorBtn = barButton(null, "color", FrameLayout(this).apply {
            addView(colorDot, FrameLayout.LayoutParams(dp(30 * iconScale()), dp(30 * iconScale()), Gravity.CENTER))
        }) { showColorPopup(it()) }
        colorBtn.tag = "colorBtn"
        bar.addView(colorBtn)
        deleteBtn = barButton("delete", "delete") { board.deleteSelection() }; bar.addView(deleteBtn)
        dupBtn = barButton("content_copy", "duplicate") { board.duplicateSelection() }; bar.addView(dupBtn)
        bar.addView(separator())
        undoBtn = barButton("undo", "undo") { board.undo() }; bar.addView(undoBtn)
        redoBtn = barButton("redo", "redo") { board.redo() }; bar.addView(redoBtn)
        bar.addView(barButton("delete_sweep", "clear") { clearPage() })
        bar.addView(separator())
        toolsBtn = barButton("handyman", "tools") { showToolsMenu(it()) }.also { bar.addView(it) }
        rebuildFavorites()
        bar.addView(barButton("menu_book", "books") { Books.show(this) })
        bar.addView(barButton("quiz", "tests") { TestsScreen(this).show() })
        bar.addView(barButton("sports_esports", "games") { GamesScreen(this).show() })
        bar.addView(barButton(null, "models3d", TextView(this).apply { text = "3D"; textSize = 22f * iconScale(); typeface = Typeface.DEFAULT_BOLD; setTextColor(Th.panelFg); gravity = Gravity.CENTER }) { ModelsScreen(this, null).show() })
        bar.addView(separator())
        bar.addView(barButton("chevron_left", "") { goToPage(current - 1) })
        pageLabel = TextView(this).apply {
            setTextColor(Color.WHITE); textSize = 20f * iconScale(); typeface = Typeface.DEFAULT_BOLD; gravity = Gravity.CENTER
            background = pressable(round(Th.accent, dp(26).toFloat()), round(lighter(Th.accent), dp(26).toFloat()))
            setPadding(dp(16), dp(8), dp(16), dp(8)); minWidth = dp(96)
            setOnClickListener { showPagesPanel() }
        }
        bar.addView(pageLabel)
        bar.addView(barButton("chevron_right", "") { goToPage(current + 1) })
        bar.addView(barButton("note_add", "addPage") { addPage() })
        updateButtons()
        updatePageLabel()
    }

    /** Кнопка, нажатая последней (для привязки всплывающих меню). */
    private var lastClicked: View? = null
    private fun it(): View = lastClicked ?: bar

    override fun dispatchTouchEvent(ev: MotionEvent): Boolean {
        if (ev.actionMasked == MotionEvent.ACTION_DOWN) lastClicked = findBarChild(ev.rawX, ev.rawY)
        return super.dispatchTouchEvent(ev)
    }

    private fun findBarChild(x: Float, y: Float): View? {
        val loc = IntArray(2)
        for (i in 0 until bar.childCount) {
            val c = bar.getChildAt(i)
            c.getLocationOnScreen(loc)
            if (x >= loc[0] && x <= loc[0] + c.width && y >= loc[1] && y <= loc[1] + c.height) return c
        }
        return null
    }

    // ----- Перемещаемая панель -----

    private fun grip(): View {
        val g = TextView(this).apply {
            typeface = Icons.font; text = Icons.ch("drag_indicator"); textSize = 30f; setTextColor(Color.rgb(0x8A, 0x97, 0xAA)); gravity = Gravity.CENTER
            setPadding(dp(6), dp(6), dp(6), dp(6))
            contentDescription = L.t("moveBar")
        }
        g.setOnTouchListener { v, e ->
            when (e.actionMasked) {
                MotionEvent.ACTION_DOWN -> { v.setBackgroundColor(Th.panelBtn); true }
                MotionEvent.ACTION_MOVE -> { showDockHint(nearestEdge(e.rawX, e.rawY)); true }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                    v.background = null; dockHint.visibility = View.GONE
                    if (e.actionMasked == MotionEvent.ACTION_UP) {
                        val edge = nearestEdge(e.rawX, e.rawY)
                        if (edge != Settings.dock) { Settings.dock = edge; fitScale = 1f; buildToolbar(); applyDock(edge); setTool(board.tool) }
                    }
                    true
                }
                else -> true
            }
        }
        return g
    }

    private fun nearestEdge(x: Float, y: Float): String {
        val w = root.width.toFloat(); val h = root.height.toFloat()
        return listOf("left" to x, "right" to w - x, "top" to y, "bottom" to h - y).minByOrNull { it.second }!!.first
    }

    private fun showDockHint(edge: String) {
        val t = dp(96)
        dockHint.visibility = View.VISIBLE
        dockHint.layoutParams = when (edge) {
            "left" -> FrameLayout.LayoutParams(t, MATCH, Gravity.START)
            "right" -> FrameLayout.LayoutParams(t, MATCH, Gravity.END)
            "top" -> FrameLayout.LayoutParams(MATCH, t, Gravity.TOP)
            else -> FrameLayout.LayoutParams(MATCH, t, Gravity.BOTTOM)
        }
    }

    private fun applyDock(edge0: String) {
        val edge = if (edge0 in listOf("left", "right", "top", "bottom")) edge0 else "bottom"
        val vertical = edge == "left" || edge == "right"
        (barFrame.parent as? ViewGroup)?.removeView(barFrame)
        (bar.parent as? ViewGroup)?.removeView(bar)
        barFrame.removeAllViews()
        bar.orientation = if (vertical) LinearLayout.VERTICAL else LinearLayout.HORIZONTAL
        val scroller: ViewGroup = if (vertical) ScrollView(this).apply { isVerticalScrollBarEnabled = false; isFillViewport = true }
            else HorizontalScrollView(this).apply { isHorizontalScrollBarEnabled = false; isFillViewport = true }
        scroller.addView(bar, if (vertical) FrameLayout.LayoutParams(MATCH, WRAP) else FrameLayout.LayoutParams(WRAP, MATCH))
        barFrame.addView(scroller, FrameLayout.LayoutParams(MATCH, MATCH))
        // Не помещается — уменьшаем кнопки (до 60%), чтобы учитель видел всю панель без прокрутки
        scroller.post {
            val avail = if (vertical) scroller.height else scroller.width
            val need = if (vertical) bar.height else bar.width
            if (avail > 0 && need > avail + dp(2) && fitScale > 0.61f) {
                fitScale = maxOf(0.6f, fitScale * avail / need * 0.97f)
                buildToolbar(); applyDock(edge); setTool(board.tool)
            }
        }
        barFrame.setBackgroundColor(Th.panel)
        barFrame.setPadding(dp(4), dp(4), dp(4), dp(4))
        for (i in 0 until bar.childCount) {
            val c = bar.getChildAt(i)
            if (c.tag == "sep") c.layoutParams = if (vertical) LinearLayout.LayoutParams(dp(56), dp(1)).apply { setMargins(0, dp(6), 0, dp(6)) }
                else LinearLayout.LayoutParams(dp(1), dp(48)).apply { setMargins(dp(6), 0, dp(6), 0) }
            else c.layoutParams = LinearLayout.LayoutParams(WRAP, WRAP).apply { setMargins(dp(2), dp(2), dp(2), dp(2)) }
        }
        shell.orientation = if (vertical) LinearLayout.HORIZONTAL else LinearLayout.VERTICAL
        val boardHost = shell.getChildAt(0)
        shell.removeAllViews()
        val barLp = if (vertical) LinearLayout.LayoutParams(WRAP, MATCH) else LinearLayout.LayoutParams(MATCH, WRAP)
        val boardLp = LinearLayout.LayoutParams(if (vertical) 0 else MATCH, if (vertical) MATCH else 0, 1f)
        if (edge == "left" || edge == "top") { shell.addView(barFrame, barLp); shell.addView(boardHost, boardLp) }
        else { shell.addView(boardHost, boardLp); shell.addView(barFrame, barLp) }
    }

    /** Полная перестройка панели (язык, тема, размер значков). */
    fun rebuildUi() {
        fitScale = 1f
        buildToolbar()
        applyDock(Settings.dock)
        setTool(board.tool)
    }

    private fun popupGravityAbove(anchor: View, content: View): PopupWindow {
        lastMenu?.dismiss()
        val frame = FrameLayout(this).apply {
            background = round(Th.panel, dp(26).toFloat(), dp(1), Th.panelBorder)
            setPadding(dp(14), dp(14), dp(14), dp(14))
        }
        val sv = ScrollView(this).apply { addView(content) }
        frame.addView(sv)
        val pw = PopupWindow(frame, WRAP, WRAP, true)
        pw.setBackgroundDrawable(ColorDrawable(Color.TRANSPARENT))
        pw.isOutsideTouchable = true
        pw.elevation = dp(12).toFloat()
        frame.measure(View.MeasureSpec.makeMeasureSpec(root.width, View.MeasureSpec.AT_MOST), View.MeasureSpec.makeMeasureSpec(root.height - dp(40), View.MeasureSpec.AT_MOST))
        val maxH = root.height - dp(140)
        if (frame.measuredHeight > maxH) pw.height = maxH
        val h = minOf(frame.measuredHeight, maxH); val w = frame.measuredWidth
        val loc = IntArray(2); anchor.getLocationOnScreen(loc)
        val (x, y) = when (Settings.dock) {
            "top" -> Pair(loc[0], loc[1] + anchor.height + dp(8))
            "left" -> Pair(loc[0] + anchor.width + dp(8), loc[1])
            "right" -> Pair(loc[0] - w - dp(8), loc[1])
            else -> Pair(loc[0], loc[1] - h - dp(8))
        }
        val cx = x.coerceIn(dp(4), maxOf(dp(4), root.width - w - dp(4)))
        val cy = y.coerceIn(dp(4), maxOf(dp(4), root.height - h - dp(4)))
        pw.setOnDismissListener { hideSystemBars(window) }
        pw.showAtLocation(root, Gravity.TOP or Gravity.START, cx, cy)
        lastMenu = pw
        return pw
    }

    private fun header(s: String) = text(s, 15f, Th.panelMuted).apply { setPadding(dp(4), dp(8), 0, dp(6)) }

    private fun menuItem(ic: String, label: String, onClick: () -> Unit): View = LinearLayout(this).apply {
        orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL
        setPadding(dp(10), dp(10), dp(16), dp(10))
        background = pressable(round(Color.TRANSPARENT, dp(16).toFloat()), round(Th.panelBtn, dp(16).toFloat()))
        addView(icon(ic, 26f, Th.panelFg), lp(dp(44), WRAP))
        addView(text(label, 19f, Th.panelFg))
        isClickable = true
        setOnClickListener { lastMenu?.dismiss(); onClick() }
    }

    private fun roundChoice(content: View, selected: Boolean, size: Int = 64, onClick: () -> Unit): View = FrameLayout(this).apply {
        val r = dp(size / 2).toFloat()
        background = pressable(round(if (selected) Th.accent else Th.panelBtn, r), round(lighter(if (selected) Th.accent else Th.panelBtn), r))
        addView(content, FrameLayout.LayoutParams(WRAP, WRAP, Gravity.CENTER))
        layoutParams = ViewGroup.MarginLayoutParams(dp(size), dp(size))
        isClickable = true
        setOnClickListener { onClick() }
    }

    // =====================================================================
    //  Инструменты
    // =====================================================================

    private fun onToolClicked(t: Tool) {
        if (t == Tool.Shape) { setTool(Tool.Shape); showShapePopup(toolButtons[Tool.Shape]!!); return }
        if (board.tool == t && t in listOf(Tool.Pen, Tool.Pencil, Tool.Highlighter, Tool.Eraser)) { showColorPopup(toolButtons[t]!!); return }
        setTool(t)
    }

    // ----- Ручка распознавания: через секунду после последнего штриха текст становится печатным -----
    private val ui = android.os.Handler(android.os.Looper.getMainLooper())
    private val recPending = ArrayList<uz.maktabtuch.app.board.Stroke>()
    private var recBusy = false
    private val recRun = Runnable { recognizePending() }

    private fun recognizePending() {
        ui.removeCallbacks(recRun)
        if (recBusy) { ui.postDelayed(recRun, 500); return }
        val p = board.page
        val strokes = recPending.filter { it in p.strokes }
        recPending.clear()
        if (strokes.isEmpty()) return
        recBusy = true
        toast(L.t("recWorking"))
        InkRec.recognize(strokes) { lines, err ->
            recBusy = false
            if (lines == null) { toast(L.t("recFailed") + (if (err.isNullOrBlank()) "" else " ($err)")); return@recognize }
            val text = lines.joinToString("\n").trim()
            if (text.isEmpty() || board.page !== p) return@recognize
            var l = Float.MAX_VALUE; var t = Float.MAX_VALUE; var r = 0f; var b = 0f
            strokes.forEach { val bb = it.bounds(); l = minOf(l, bb.left); t = minOf(t, bb.top); r = maxOf(r, bb.right); b = maxOf(b, bb.bottom) }
            val size = ((b - t) / maxOf(1, lines.size) * 0.8f).coerceIn(18f, 140f)
            val item = TextItem(text, strokes[0].color, size, 0f).apply { x = l; y = t }
            board.replaceStrokesWithText(strokes, item)
        }
    }

    fun setTool(t: Tool) {
        if (board.tool == Tool.Recognize && t != Tool.Recognize) recognizePending()
        if (t == Tool.Recognize && board.tool != t) toast(L.t("recHint"))
        board.tool = t
        if (t in listOf(Tool.Pen, Tool.Pencil, Tool.Highlighter)) lastInkTool = t
        updateButtons()
    }

    private fun updateButtons() {
        for ((t, b) in toolButtons) {
            val on = board.tool == t || (t == Tool.Eraser && board.tool == Tool.AreaErase)
            b.background = pressable(round(if (on) Th.accent else Color.TRANSPARENT, dp(18).toFloat()), round(if (on) lighter(Th.accent) else Th.panelBtn, dp(18).toFloat()))
            val lb = b as LinearLayout
            (lb.getChildAt(0) as? TextView)?.setTextColor(if (on) Color.WHITE else Th.panelFg)
            (lb.getChildAt(1) as? TextView)?.setTextColor(if (on) Color.WHITE else Th.panelMuted)
        }
        val c = when (board.tool) { Tool.Highlighter -> board.hlColor; Tool.Pencil -> board.pencilColor; Tool.Eraser, Tool.AreaErase -> Color.WHITE; else -> board.penColor }
        colorDot.background = round(c, dp(15).toFloat(), dp(2), Th.panelBorder).apply { shape = android.graphics.drawable.GradientDrawable.OVAL }
        val sel = board.hasSelection
        deleteBtn.alpha = if (sel) 1f else 0.4f
        dupBtn.alpha = if (sel) 1f else 0.4f
        undoBtn.alpha = if (board.page.undo.isNotEmpty()) 1f else 0.4f
        redoBtn.alpha = if (board.page.redo.isNotEmpty()) 1f else 0.4f
    }

    private val penColors = intArrayOf(Color.BLACK, Color.WHITE, Color.rgb(0xE5, 0x39, 0x35), Color.rgb(0xFB, 0x8C, 0x00),
        Color.rgb(0xFD, 0xD8, 0x35), Color.rgb(0x43, 0xA0, 0x47), Color.rgb(0x03, 0x9B, 0xE5),
        Color.rgb(0x1E, 0x3A, 0xA8), Color.rgb(0x8E, 0x24, 0xAA), Color.rgb(0x6D, 0x4C, 0x41))
    private val hlColors = intArrayOf(Color.rgb(0xFF, 0xEB, 0x3B), Color.rgb(0x76, 0xFF, 0x03), Color.rgb(0xFF, 0x40, 0x81),
        Color.rgb(0x40, 0xC4, 0xFF), Color.rgb(0xFF, 0x91, 0x00))

    internal fun showColorPopup(anchor: View) {
        val root = column()
        lateinit var pw: PopupWindow
        val t = board.tool
        if (t == Tool.Eraser || t == Tool.AreaErase) {
            root.addView(header(L.t("eraserSize")))
            val sizes = FlowLayout(this)
            for (s in floatArrayOf(20f, 40f, 80f)) {
                val dot = View(this).apply { background = round(Color.TRANSPARENT, 100f, dp(2), Th.panelFg) }
                val d = dp(10 + s / 3)
                sizes.addView(roundChoice(FrameLayout(this).apply { addView(dot, FrameLayout.LayoutParams(d, d)) }, board.eraserSize == s && !board.eraseWholeStroke && t == Tool.Eraser) {
                    board.eraserSize = s; board.eraseWholeStroke = false; setTool(Tool.Eraser); pw.dismiss()
                })
            }
            root.addView(sizes)
            root.addView(menuItem(if (board.eraseWholeStroke) "check_box" else "check_box_outline_blank", L.t("eraseStroke")) { board.eraseWholeStroke = !board.eraseWholeStroke; setTool(Tool.Eraser) })
            root.addView(menuItem("highlight_alt", L.t("areaErase")) { setTool(Tool.AreaErase); toast(L.t("areaEraseHint")) })
            pw = popupGravityAbove(anchor, root)
            return
        }
        val hl = t == Tool.Highlighter
        val pencil = t == Tool.Pencil
        root.addView(header(L.t("color")))
        val grid = FlowLayout(this)
        for (c in if (hl) hlColors else penColors) {
            val cur = if (hl) board.hlColor else if (pencil) board.pencilColor else board.penColor
            val dot = View(this).apply { background = round(c, 100f, dp(2), Color.rgb(0x80, 0x88, 0x96)) }
            grid.addView(roundChoice(FrameLayout(this).apply { addView(dot, FrameLayout.LayoutParams(dp(40), dp(40))) }, cur == c) {
                when { hl -> board.hlColor = c; pencil -> board.pencilColor = c; else -> board.penColor = c }
                if (t !in listOf(Tool.Pen, Tool.Pencil, Tool.Highlighter)) setTool(lastInkTool) else setTool(t)
                applyColorToSelectedText(c)
                pw.dismiss()
            })
        }
        root.addView(grid, lp(dp(5 * 72), WRAP))
        root.addView(header(L.t("thickness")))
        val widths = FlowLayout(this)
        val list = if (hl) floatArrayOf(16f, 24f, 36f) else if (pencil) floatArrayOf(1f, 1.5f, 2.5f, 4f) else floatArrayOf(2f, 4f, 8f, 14f)
        val cur = if (hl) board.hlWidth else if (pencil) board.pencilWidth else board.penWidth
        for (w in list) {
            val sel = cur == w
            val line = View(this).apply { background = round(if (sel) Color.WHITE else Th.panelFg, 4f) }
            val box = column(FrameLayout(this).apply { addView(line, FrameLayout.LayoutParams(dp(40), maxOf(dp(2), dp(w * (if (hl) 0.8f else if (pencil) 2f else 1.4f))), Gravity.CENTER)) },
                text(if (w % 1f == 0f) w.toInt().toString() else w.toString(), 12f, if (sel) Color.WHITE else Th.panelFg).apply { gravity = Gravity.CENTER })
            box.gravity = Gravity.CENTER
            widths.addView(roundChoice(box, sel) {
                when { hl -> board.hlWidth = w; pencil -> board.pencilWidth = w; else -> board.penWidth = w }
                pw.dismiss()
            })
        }
        root.addView(widths)
        if (!hl) {
            root.addView(header(L.t("lineStyle")))
            val styles = FlowLayout(this)
            for (st in listOf("solid", "dash", "dot")) {
                val sel = board.lineStyle == st
                val sample = object : View(this) {
                    val p = Paint(Paint.ANTI_ALIAS_FLAG).apply {
                        color = if (sel) Color.WHITE else Th.panelFg; strokeWidth = dp(4).toFloat(); strokeCap = Paint.Cap.ROUND
                        if (st != "solid") pathEffect = android.graphics.DashPathEffect(if (st == "dash") floatArrayOf(dp(10f).toFloat(), dp(7f).toFloat()) else floatArrayOf(0.1f, dp(9f).toFloat()), 0f)
                    }
                    override fun onDraw(c: Canvas) { c.drawLine(dp(4).toFloat(), height / 2f, width - dp(4).toFloat(), height / 2f, p) }
                }
                styles.addView(roundChoice(FrameLayout(this).apply { addView(sample, FrameLayout.LayoutParams(dp(48), dp(20))) }, sel) {
                    board.lineStyle = st; pw.dismiss()
                })
            }
            root.addView(styles)
        }
        pw = popupGravityAbove(anchor, root)
    }

    private fun applyColorToSelectedText(c: Int) {
        val texts = board.selItems.filterIsInstance<TextItem>()
        if (texts.isEmpty()) return
        texts.forEach { it.color = c }
        board.refresh(); markDirty()
    }

    private fun showShapePopup(anchor: View) {
        val root = column(header(L.t("shapes")))
        lateinit var pw: PopupWindow
        val row = FlowLayout(this)
        for (k in ShapeKind.values()) {
            val sel = board.shape == k
            val iconV = object : View(this) {
                val p = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.STROKE; strokeWidth = dp(2.5f).toFloat(); color = if (sel) Color.WHITE else Th.panelFg; strokeJoin = Paint.Join.ROUND }
                override fun onDraw(c: Canvas) {
                    for (poly in ShapeOutline.build(k, dp(2).toFloat(), dp(2).toFloat(), width - dp(2).toFloat(), height - dp(2).toFloat())) {
                        val path = android.graphics.Path(); path.moveTo(poly[0], poly[1])
                        var i = 2; while (i < poly.size) { path.lineTo(poly[i], poly[i + 1]); i += 2 }
                        c.drawPath(path, p)
                    }
                }
            }
            val name = L.t(when (k) { ShapeKind.Line -> "line"; ShapeKind.Arrow -> "arrow"; ShapeKind.Rectangle -> "rect"; ShapeKind.Ellipse -> "ellipse"; else -> "triangle" })
            val content = column(FrameLayout(this).apply { addView(iconV, FrameLayout.LayoutParams(dp(36), dp(32), Gravity.CENTER)) },
                text(name, 13f, if (sel) Color.WHITE else Th.panelFg).apply { gravity = Gravity.CENTER; maxLines = 1 })
            content.gravity = Gravity.CENTER
            val b = FrameLayout(this).apply {
                background = pressable(round(if (sel) Th.accent else Th.panelBtn, dp(18).toFloat()), round(lighter(Th.panelBtn), dp(18).toFloat()))
                addView(content, FrameLayout.LayoutParams(WRAP, WRAP, Gravity.CENTER))
                layoutParams = ViewGroup.MarginLayoutParams(dp(88), dp(80))
                setOnClickListener { board.shape = k; setTool(Tool.Shape); pw.dismiss() }
            }
            row.addView(b)
        }
        root.addView(row, lp(dp(5 * 96), WRAP))
        pw = popupGravityAbove(anchor, root)
    }

    // =====================================================================
    //  Меню
    // =====================================================================

    internal fun showMainMenu(anchor: View) {
        val root = column()
        lateinit var pw: PopupWindow
        root.addView(menuItem("insert_drive_file", L.t("new")) { newLesson() })
        root.addView(menuItem("dashboard", L.t("templates")) { Templates.show(this) })
        root.addView(menuItem("folder_open", L.t("open")) { openWithPicker() })
        root.addView(menuItem("picture_as_pdf", L.t("openPdf")) { pickPdf() })
        root.addView(menuItem("save", L.t("save")) { save(false) })
        root.addView(menuItem("save_as", L.t("saveAs")) { save(true) })
        root.addView(menuItem("image", L.t("export")) { exportPng() })
        root.addView(menuItem("picture_as_pdf", L.t("exportPdf")) { exportPdf() })
        root.addView(menuItem("vpn_key", L.t("license")) { LicenseScreen(this, null).show() })

        root.addView(header(L.t("background")))
        val bgRow = FlowLayout(this)
        for (bg in Bg.values()) {
            val iv = ImageView(this).apply { setImageBitmap(uz.maktabtuch.app.board.Backgrounds.preview(bg, dp(44), dp(34))) }
            val box = FrameLayout(this).apply {
                setPadding(dp(4), dp(4), dp(4), dp(4))
                background = round(if (board.page.bg == bg) Th.accent else Color.TRANSPARENT, dp(10).toFloat())
                addView(iv, FrameLayout.LayoutParams(dp(44), dp(34)))
                setOnClickListener { setBackground(bg); pw.dismiss() }
            }
            bgRow.addView(box)
        }
        root.addView(bgRow, lp(dp(360), WRAP))

        root.addView(header(L.t("language")))
        val langRow = FlowLayout(this)
        for ((code, name) in L.languages) langRow.addView(btn(null, name, selected = Settings.lang == code, size = 16f) { pw.dismiss(); Settings.lang = code; rebuildUi() })
        root.addView(langRow, lp(dp(360), WRAP))

        root.addView(header(L.t("theme")))
        val themeRow = FlowLayout(this)
        for ((code, key) in listOf("dark" to "themeDark", "light" to "themeLight"))
            themeRow.addView(btn(null, L.t(key), selected = Settings.theme == code, size = 16f) { pw.dismiss(); Settings.theme = code; rebuildUi() })
        root.addView(themeRow, lp(dp(360), WRAP))

        root.addView(header(L.t("iconSize")))
        val sizeRow = FlowLayout(this)
        for ((code, key) in listOf("S" to "sizeS", "M" to "sizeM", "L" to "sizeL"))
            sizeRow.addView(btn(null, L.t(key), selected = Settings.iconSize == code, size = 16f) { pw.dismiss(); Settings.iconSize = code; rebuildUi() })
        root.addView(sizeRow, lp(dp(360), WRAP))

        root.addView(menuItem("delete_outline", L.t("delPage")) { deletePage() })
        root.addView(menuItem("info", L.t("about")) { showAbout() })
        root.addView(menuItem("exit_to_app", L.t("exit")) { Dlg.confirm(this, L.t("exitConfirm")) { autosave(); finish() } })
        pw = popupGravityAbove(anchor, root)
    }

    /** Все инструменты из меню «Инструменты» (ключ, значок, действие). */
    fun toolEntries(): List<Triple<String, String, () -> Unit>> = listOf(
        Triple("curtain", "vertical_align_bottom") { Widgets.curtain(this) },
        Triple("timer", "timer") { Widgets.timer(this) },
        Triple("image", "add_photo_alternate") { pickImage() },
        Triple("openPdf", "picture_as_pdf") { pickPdf() },
        Triple("ruler", "straighten") { Widgets.ruler(this) },
        Triple("protractor", "architecture") { Widgets.protractor(this) },
        Triple("stopwatch", "av_timer") { Widgets.stopwatch(this) },
        Triple("randomStudent", "person_search") { Widgets.randomStudent(this) },
        Triple("mathExample", "calculate") { Widgets.mathExample(this) },
        Triple("dice", "casino") { Widgets.dice(this) },
        Triple("collab", "groups") { Collab.show(this) },
        Triple("compass", "explore") { Widgets.compass(this) },
        Triple("calculator", "dialpad") { Widgets.calculator(this) },
    )

    internal fun showToolsMenu(anchor: View) {
        val root = column(text(L.t("favHint"), 14f, Th.panelMuted).apply { setPadding(dp(8), 0, dp(8), dp(6)); maxWidth = dp(380) })
        for ((key, ic, act) in toolEntries()) {
            val fav = key in Settings.favorites
            val star = icon(if (fav) "star" else "star_border", 28f, if (fav) Color.rgb(0xFF, 0xB3, 0x00) else Color.rgb(0x90, 0x9A, 0xA8)).apply {
                setPadding(dp(10), dp(10), dp(10), dp(10))
                setOnClickListener { v ->
                    val list = Settings.favorites.toMutableList()
                    val now = key !in list
                    if (now) list.add(key) else list.remove(key)
                    Settings.favorites = list
                    (v as TextView).text = Icons.ch(if (now) "star" else "star_border")
                    v.setTextColor(if (now) Color.rgb(0xFF, 0xB3, 0x00) else Color.rgb(0x90, 0x9A, 0xA8))
                    rebuildFavorites(); applyDock(Settings.dock)
                }
            }
            root.addView(row(menuItem(ic, L.t(key), act).apply { layoutParams = lp(0, WRAP, 1f) }, star), lp(dp(400), WRAP))
        }
        popupGravityAbove(anchor, root)
    }

    private fun rebuildFavorites() {
        favButtons.forEach { bar.removeView(it) }
        favButtons.clear()
        val at0 = bar.indexOfChild(toolsBtn ?: return)
        var at = at0 + 1
        val entries = toolEntries()
        for (key in Settings.favorites) {
            val e = entries.firstOrNull { it.first == key } ?: continue
            val b = barButton(e.second, key) { e.third() }
            bar.addView(b, at++)
            favButtons.add(b)
        }
    }

    private fun showAbout() {
        val v = try { packageManager.getPackageInfo(packageName, 0).versionName } catch (e: Exception) { "" }
        Dlg.info(this, "Maktabtuch $v\n" + L.t("aboutText"))
    }

    fun toast(s: String) {
        toastView.text = s
        toastView.visibility = View.VISIBLE
        toastView.removeCallbacks(hideToast)
        toastView.postDelayed(hideToast, 2200)
    }

    private val hideToast = Runnable { toastView.visibility = View.GONE }

    fun showError(e: Throwable) = toast("⚠ " + L.t("errorShort") + ": " + (e.message ?: e.javaClass.simpleName))

    // =====================================================================
    //  Страницы
    // =====================================================================

    private fun updatePageLabel() {
        if (::pageLabel.isInitialized) pageLabel.text = "${current + 1} / ${pages.size}"
    }

    fun goToPage(i: Int) {
        if (i < 0 || i >= pages.size || i == current) return
        board.clearSelection()
        current = i
        board.setPage(pages[i])
        collab?.resetPage()
        updatePageLabel(); updateButtons()
        PdfDocs.trim(pages, current)
    }

    fun addPage(p: Page = Page()) {
        p.bg = if (p.bg == Bg.White && p.pdf == null) board.page.bg.takeIf { it != Bg.White && p.isEmpty() } ?: p.bg else p.bg
        pages.add(current + 1, p)
        markDirty()
        goToPage(current + 1)
    }

    private fun deletePage() {
        if (pages.size <= 1) { board.clearPage(); return }
        Dlg.confirm(this, L.t("delPageConfirm")) {
            pages.removeAt(current)
            if (current >= pages.size) current = pages.size - 1
            board.setPage(pages[current]); collab?.resetPage()
            markDirty(); updatePageLabel(); updateButtons()
        }
    }

    private fun clearPage() {
        if (board.page.isEmpty()) return
        board.clearPage()
    }

    private fun setBackground(bg: Bg) {
        val wasDark = board.page.bg.dark
        board.setBackground(bg)
        if (bg.dark && !wasDark && board.penColor == Color.BLACK) board.penColor = Color.WHITE
        if (!bg.dark && wasDark && board.penColor == Color.WHITE) board.penColor = Color.BLACK
        updateButtons()
    }

    fun resetDocument(newPages: List<Page>, uri: Uri?, name: String?) {
        pages.clear(); pages.addAll(newPages)
        if (pages.isEmpty()) pages.add(Page())
        current = 0
        fileUri = uri; fileName = name
        dirty = false
        board.setPage(pages[0])
        collab?.resetPage()
        updatePageLabel(); updateButtons()
    }

    internal fun showPagesPanel() {
        val scr = Screen(this, L.t("pages"))
        val grid = FlowLayout(this, dp(14))
        val tw = dp(260); val th = (tw * board.boardH / uz.maktabtuch.app.board.BOARD_W).toInt().coerceAtLeast(dp(100))
        pages.forEachIndexed { i, p ->
            val bmp = board.renderPage(p, tw, th)
            val img = ImageView(this).apply { setImageBitmap(bmp); scaleType = ImageView.ScaleType.FIT_XY }
            val cell = column(
                FrameLayout(this).apply {
                    setPadding(dp(4), dp(4), dp(4), dp(4))
                    background = round(if (i == current) Th.accent else Th.card, dp(12).toFloat())
                    addView(img, FrameLayout.LayoutParams(tw, th))
                },
                text("${i + 1}", 18f, Th.fg, true).apply { gravity = Gravity.CENTER }
            )
            cell.setOnClickListener { scr.dismiss(); goToPage(i) }
            grid.addView(cell)
        }
        val acts = FlowLayout(this)
        acts.addView(btn("note_add", L.t("addPage"), primary = true) { scr.dismiss(); addPage() })
        acts.addView(btn("delete", L.t("delPage")) { scr.dismiss(); deletePage() })
        if (pages.size > 1) acts.addView(btn("low_priority", L.t("goToPage").replace("{0}", pages.size.toString()).trimEnd(':', ' ')) {
            Dlg.prompt(this, L.t("goToPage").replace("{0}", pages.size.toString()), "", number = true) { v ->
                v.trim().toIntOrNull()?.let { n -> if (n in 1..pages.size) { scr.dismiss(); goToPage(n - 1) } }
            }
        })
        acts.addView(btn("save", L.t("save")) { scr.dismiss(); save(false) })
        acts.addView(btn("image", L.t("export")) { scr.dismiss(); exportPng() })
        scr.scrollBody(column(text(L.t("pagesHint"), 15f, Th.muted).apply { setPadding(0, 0, 0, dp(10)) }, acts, grid.apply { setPadding(0, dp(16), 0, 0) }))
        scr.show()
    }

    // =====================================================================
    //  Текст
    // =====================================================================

    private fun askText(x: Float, y: Float, existing: TextItem?) {
        Dlg.prompt(this, L.t("enterText"), existing?.text ?: "", multiline = true) { s ->
            if (existing != null) board.editText(existing, s)
            else if (s.isNotBlank()) {
                val color = if (board.page.bg.dark && board.penColor == Color.BLACK) Color.WHITE else board.penColor
                board.addItem(TextItem(s, color, textSize()).apply { this.x = x; this.y = y - textSize() * 0.6f })
            }
        }
    }

    var textSizeChoice = 36f
    private fun textSize() = textSizeChoice

    // =====================================================================
    //  Файлы
    // =====================================================================

    fun markDirty() {
        dirty = true
    }

    private fun newLesson() {
        val go = { resetDocument(listOf(Page()), null, null); Autosave.clear(this) }
        if (dirty && pages.any { !it.isEmpty() }) Dlg.confirm(this, L.t("discardConfirm"), onYes = go) else go()
    }

    fun confirmDiscard(go: () -> Unit) {
        if (dirty && pages.any { !it.isEmpty() }) Dlg.confirm(this, L.t("discardConfirm"), onYes = go) else go()
    }

    private val reqOpen = 11
    private val reqSave = 12
    private val reqPdf = 13
    private val reqImage = 14
    private val reqExportPng = 15
    private val reqExportPdf = 16
    private val reqGeneric = 20
    private var genericCallback: ((Uri) -> Unit)? = null

    /** Выбор любого файла системным окном; результат — в callback. */
    fun pickFile(mime: String = "*/*", callback: (Uri) -> Unit) {
        genericCallback = callback
        startSafe(Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType(mime), reqGeneric)
    }

    private var createCallback: ((Uri) -> Unit)? = null
    /** Создание файла системным окном «Сохранить как». */
    fun createFile(name: String, mime: String, callback: (Uri) -> Unit) {
        createCallback = callback
        startSafe(Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType(mime).putExtra(Intent.EXTRA_TITLE, name), reqGeneric + 1)
    }

    private fun startSafe(i: Intent, code: Int) {
        try { startActivityForResult(i, code) }
        catch (e: Exception) { Dlg.info(this, L.t("noFilePicker")) }
    }

    private fun openWithPicker() = confirmDiscard {
        startSafe(Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("*/*"), reqOpen)
    }

    fun pickPdf() = startSafe(Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("application/pdf"), reqPdf)
    fun pickImage() = startSafe(Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("image/*"), reqImage)

    fun save(asNew: Boolean) {
        val uri = fileUri
        if (uri != null && !asNew) { writeLesson(uri); return }
        startSafe(Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("application/octet-stream")
            .putExtra(Intent.EXTRA_TITLE, (fileName ?: L.t("lessonDefaultName")).removeSuffix(".mkt") + ".mkt"), reqSave)
    }

    private fun writeLesson(uri: Uri) {
        try {
            contentResolver.openOutputStream(uri, "wt")!!.use { it.write(MktFile.toJson(pages).toString().toByteArray()) }
            dirty = false
            Autosave.clear(this)
            toast(L.t("saved"))
        } catch (e: Exception) {
            Dlg.info(this, L.t("saveError") + "\n" + e.message)
        }
    }

    fun displayName(uri: Uri): String {
        try {
            contentResolver.query(uri, arrayOf(OpenableColumns.DISPLAY_NAME), null, null, null)?.use { c ->
                if (c.moveToFirst()) return c.getString(0) ?: ""
            }
        } catch (e: Exception) { }
        return uri.lastPathSegment?.substringAfterLast('/') ?: ""
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        hideSystemBars(window)
        val uri = data?.data ?: return
        if (resultCode != RESULT_OK) return
        try {
            when (requestCode) {
                reqOpen -> openUri(uri)
                reqSave -> {
                    try { contentResolver.takePersistableUriPermission(uri, Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_GRANT_WRITE_URI_PERMISSION) } catch (e: Exception) { }
                    fileUri = uri; fileName = displayName(uri); writeLesson(uri)
                }
                reqPdf -> openPdf(uri)
                reqImage -> contentResolver.openInputStream(uri)!!.use { insertImageBytes(it.readBytes()) }
                reqExportPng -> writePng(uri)
                reqExportPdf -> writePdf(uri)
                reqGeneric -> genericCallback?.invoke(uri)
                reqGeneric + 1 -> createCallback?.invoke(uri)
            }
        } catch (e: Exception) { Dlg.info(this, L.t("openError") + "\n" + e.message) }
    }

    private fun handleIntent(i: Intent?): Boolean {
        val uri = i?.data ?: return false
        if (i.action != Intent.ACTION_VIEW) return false
        try { openUri(uri) } catch (e: Exception) { Dlg.info(this, L.t("openError") + "\n" + e.message) }
        return true
    }

    /** Открывает урок, PDF, тест или игру — по содержимому файла. */
    fun openUri(uri: Uri) {
        val name = displayName(uri)
        val lower = name.lowercase()
        val bytes = contentResolver.openInputStream(uri)!!.use { it.readBytes() }
        if (lower.endsWith(".pdf") || (bytes.size > 4 && String(bytes, 0, 4) == "%PDF")) { openPdfBytes(bytes, name); return }
        if (lower.endsWith(".mktkey")) { LicenseScreen(this, null, String(bytes, Charsets.UTF_8)).show(); return }
        val text = String(bytes, Charsets.UTF_8)
        if (lower.endsWith(".mkttest") || (text.contains("\"questions\"") && !text.contains("\"maktabtuch\""))) {
            val q = QuizStore.import(text); toast(L.t("testImported") + ": " + q.title); TestsScreen(this).show(); return
        }
        if (lower.endsWith(".mktgame") || text.contains("\"template\"") && !text.contains("\"maktabtuch\"")) {
            GamesScreen(this).also { it.importText(text) }.show(); return
        }
        val loaded = MktFile.load(text)
        try { contentResolver.takePersistableUriPermission(uri, Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_GRANT_WRITE_URI_PERMISSION) } catch (e: Exception) { }
        resetDocument(loaded, uri, name)
        if (loaded.any { it.isfInk.isNotEmpty() }) toast(L.t("isfNotice"))
        if (loaded.any { p -> p.pdf != null && !File(p.pdf!!).exists() }) toast(L.t("pdfMissing"))
    }

    private fun openPdf(uri: Uri) {
        val bytes = contentResolver.openInputStream(uri)!!.use { it.readBytes() }
        openPdfBytes(bytes, displayName(uri))
    }

    /** Каждая страница PDF становится страницей доски. */
    fun openPdfBytes(bytes: ByteArray, name: String) {
        val file = PdfDocs.store(this, bytes, name)
        val count = PdfDocs.pageCount(file)
        if (count <= 0) { Dlg.info(this, L.t("pdfError")); return }
        val newPages = (0 until count).map { Page().apply { pdf = file.absolutePath; pdfPage = it } }
        if (pages.all { it.isEmpty() }) resetDocument(newPages, null, name.removeSuffix(".pdf"))
        else {
            pages.addAll(current + 1, newPages)
            markDirty()
            goToPage(current + 1)
        }
        toast("PDF: $count")
    }

    fun insertImageBytes(bytes: ByteArray) {
        val bmp = ImageItem.decodeScaled(bytes, 2048) ?: run { toast(L.t("openError")); return }
        // Большие фото уменьшаем, чтобы урок не весил десятки мегабайт
        val data = if (bytes.size > 1_500_000) java.io.ByteArrayOutputStream().also { bmp.compress(Bitmap.CompressFormat.JPEG, 88, it) }.toByteArray() else bytes
        val maxW = uz.maktabtuch.app.board.BOARD_W * 0.6f; val maxH = board.boardH * 0.6f
        val s = minOf(1f, maxW / bmp.width, maxH / bmp.height)
        val w = bmp.width * s; val h = bmp.height * s
        val item = ImageItem(data, w, h).apply { x = (uz.maktabtuch.app.board.BOARD_W - w) / 2; y = (board.boardH - h) / 2; bitmap = bmp }
        board.addItem(item)
        setTool(Tool.Select)
        board.selItems.add(item); board.invalidate(); updateButtons()
    }

    fun insertModel(m: ModelItem) {
        board.addItem(m)
        setTool(Tool.Select)
    }

    private fun exportPng() = startSafe(Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("image/png")
        .putExtra(Intent.EXTRA_TITLE, (fileName?.removeSuffix(".mkt") ?: L.t("lessonDefaultName")) + "-${current + 1}.png"), reqExportPng)

    private fun exportPdf() = startSafe(Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("application/pdf")
        .putExtra(Intent.EXTRA_TITLE, (fileName?.removeSuffix(".mkt") ?: L.t("lessonDefaultName")) + ".pdf"), reqExportPdf)

    private fun writePng(uri: Uri) {
        val w = 1920; val h = (w * board.boardH / uz.maktabtuch.app.board.BOARD_W).toInt()
        val bmp = board.renderPage(board.page, w, h)
        contentResolver.openOutputStream(uri, "wt")!!.use { bmp.compress(Bitmap.CompressFormat.PNG, 100, it) }
        toast(L.t("saved"))
    }

    private fun writePdf(uri: Uri) {
        val doc = android.graphics.pdf.PdfDocument()
        val w = 1920; val h = (w * board.boardH / uz.maktabtuch.app.board.BOARD_W).toInt()
        // Страница PDF в пунктах: ширина 842 (A4 альбомная), высота по пропорции доски
        val pw = 842; val ph = (pw * h / w)
        pages.forEachIndexed { i, p ->
            val page = doc.startPage(android.graphics.pdf.PdfDocument.PageInfo.Builder(pw, ph, i + 1).create())
            val bmp = board.renderPage(p, w, h)
            page.canvas.drawBitmap(bmp, null, RectF(0f, 0f, pw.toFloat(), ph.toFloat()), Paint(Paint.FILTER_BITMAP_FLAG))
            doc.finishPage(page)
            bmp.recycle()
            PdfDocs.trim(pages, current)
        }
        contentResolver.openOutputStream(uri, "wt")!!.use { doc.writeTo(it) }
        doc.close()
        toast(L.t("saved"))
    }

    // ----- Автосохранение -----

    private val autosaveTick = object : Runnable {
        override fun run() {
            autosave()
            main.postDelayed(this, 30_000)
        }
    }

    private fun startAutosave() { main.removeCallbacks(autosaveTick); main.postDelayed(autosaveTick, 30_000) }

    private fun autosave() {
        if (!dirty || !::board.isInitialized) return
        try { Autosave.save(this, pages, fileUri, fileName) } catch (e: Exception) { }
    }

    private fun recoverAutosave() {
        val r = Autosave.load(this) ?: return
        resetDocument(r.first, r.second, r.third)
        dirty = true
        toast(L.t("recovered"))
    }

    override fun onKeyDown(keyCode: Int, event: KeyEvent): Boolean {
        if (event.isCtrlPressed) when (keyCode) {
            KeyEvent.KEYCODE_Z -> { board.undo(); return true }
            KeyEvent.KEYCODE_Y -> { board.redo(); return true }
            KeyEvent.KEYCODE_S -> { save(false); return true }
        }
        when (keyCode) {
            KeyEvent.KEYCODE_PAGE_DOWN -> { goToPage(current + 1); return true }
            KeyEvent.KEYCODE_PAGE_UP -> { goToPage(current - 1); return true }
            KeyEvent.KEYCODE_FORWARD_DEL -> { board.deleteSelection(); return true }
        }
        return super.onKeyDown(keyCode, event)
    }
}

/** Автосохранение урока каждые 30 секунд и при сворачивании. */
object Autosave {
    private fun file(a: Activity) = File(a.filesDir, "autosave.mkt")
    private fun meta(a: Activity) = File(a.filesDir, "autosave.meta")

    fun save(a: Activity, pages: List<Page>, uri: Uri?, name: String?) {
        MktFile.save(file(a), pages)
        meta(a).writeText((uri?.toString() ?: "") + "\n" + (name ?: ""))
    }

    fun load(a: Activity): Triple<List<Page>, Uri?, String?>? {
        val f = file(a)
        if (!f.exists()) return null
        return try {
            val pages = MktFile.load(f.readText())
            val m = if (meta(a).exists()) meta(a).readText().split('\n') else listOf("", "")
            Triple(pages, m.getOrNull(0)?.takeIf { it.isNotEmpty() }?.let { Uri.parse(it) }, m.getOrNull(1)?.takeIf { it.isNotEmpty() })
        } catch (e: Exception) { null }
    }

    fun clear(a: Activity) { file(a).delete(); meta(a).delete() }
}

/** Ошибки пишем в файл и показываем при следующем запуске, чтобы учитель мог прислать текст. */
class CrashLog(private val a: Activity, private val prev: Thread.UncaughtExceptionHandler?) : Thread.UncaughtExceptionHandler {
    override fun uncaughtException(t: Thread, e: Throwable) {
        try {
            val sw = java.io.StringWriter(); e.printStackTrace(java.io.PrintWriter(sw))
            FileOutputStream(File(a.filesDir, "error.log"), true).use { it.write(("\n" + java.util.Date() + "\n" + sw).toByteArray()) }
            File(a.filesDir, "error.new").writeText(sw.toString().take(1500))
        } catch (x: Exception) { }
        prev?.uncaughtException(t, e)
    }

    companion object {
        fun showLast(a: Activity) {
            val f = File(a.filesDir, "error.new")
            if (!f.exists()) return
            val text = f.readText(); f.delete()
            Dlg.info(a, L.t("crashLast") + "\n\n" + text.take(600))
        }
    }
}
