package uz.maktabtuch.app.threed

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Rect
import android.os.Handler
import android.os.Looper
import android.util.Base64
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.ScrollView
import uz.maktabtuch.app.Dlg
import uz.maktabtuch.app.FlowLayout
import uz.maktabtuch.app.L
import uz.maktabtuch.app.MATCH
import uz.maktabtuch.app.MainActivity
import uz.maktabtuch.app.Screen
import uz.maktabtuch.app.Th
import uz.maktabtuch.app.WRAP
import uz.maktabtuch.app.board.BOARD_W
import uz.maktabtuch.app.board.ModelItem
import uz.maktabtuch.app.btn
import uz.maktabtuch.app.dp
import uz.maktabtuch.app.lp
import uz.maktabtuch.app.round
import uz.maktabtuch.app.text
import java.io.ByteArrayOutputStream
import java.io.File
import java.util.concurrent.Executors
import kotlin.math.hypot

/** Просмотр 3D-модели: вращение пальцем, приближение двумя пальцами. Рисует в фоне. */
class ModelView(ctx: Context) : View(ctx) {
    var model: Model3? = null; set(v) { field = v; request() }
    var yaw = 25.0; var pitch = 15.0; var distance = 5.5
    private var frame: Bitmap? = null
    private val paint = Paint(Paint.FILTER_BITMAP_FLAG)
    private val exec = Executors.newSingleThreadExecutor()
    private val ui = Handler(Looper.getMainLooper())
    @Volatile private var busy = false
    @Volatile private var pending = false
    private var dragging = false

    fun reset() { yaw = 25.0; pitch = 15.0; distance = 5.5; request() }

    fun request() {
        if (busy) { pending = true; return }
        val m = model ?: run { frame = null; invalidate(); return }
        if (width <= 0 || height <= 0) return
        busy = true; pending = false
        // Во время движения рисуем в половинном разрешении, в покое — полностью
        val k = if (dragging || spinning) 0.5f else 1f
        val w = (width * k).toInt().coerceAtLeast(1); val h = (height * k).toInt().coerceAtLeast(1)
        val y = yaw; val p = pitch; val d = distance
        exec.execute {
            val b = try { Render3D.render(m, w, h, y, p, d, 0, 1, 0.8) } catch (e: Throwable) { null }
            ui.post {
                busy = false
                if (b != null) { frame = b; invalidate() }
                if (pending) request()
            }
        }
    }

    var spinning = false
        set(v) { field = v; if (v) ui.post(spin) else { ui.removeCallbacks(spin); request() } }
    private val spin = object : Runnable {
        override fun run() { if (!spinning) return; yaw += 1.2; request(); ui.postDelayed(this, 40) }
    }

    override fun onSizeChanged(w: Int, h: Int, ow: Int, oh: Int) { request() }

    override fun onDraw(c: Canvas) {
        val b = frame ?: return
        c.drawBitmap(b, null, Rect(0, 0, width, height), paint)
    }

    private var lx = 0f; private var ly = 0f; private var pinch = 0f
    @SuppressLint("ClickableViewAccessibility")
    override fun onTouchEvent(e: MotionEvent): Boolean {
        val deg = 0.35 * 160 / resources.displayMetrics.densityDpi.coerceAtLeast(120)
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> { lx = e.x; ly = e.y; dragging = true; parent?.requestDisallowInterceptTouchEvent(true) }
            MotionEvent.ACTION_POINTER_DOWN -> if (e.pointerCount == 2) pinch = hypot(e.getX(0) - e.getX(1), e.getY(0) - e.getY(1))
            MotionEvent.ACTION_MOVE -> {
                if (e.pointerCount >= 2) {
                    val d = hypot(e.getX(0) - e.getX(1), e.getY(0) - e.getY(1))
                    if (pinch > 10 && d > 10) distance = (distance * pinch / d).coerceIn(1.8, 12.0)
                    pinch = d
                } else {
                    yaw += (e.x - lx) * deg * 3; pitch = (pitch + (e.y - ly) * deg * 3).coerceIn(-89.0, 89.0)
                    lx = e.x; ly = e.y
                }
                request()
            }
            MotionEvent.ACTION_POINTER_UP -> {
                val keep = if (e.actionIndex == 0) 1 else 0
                lx = e.getX(keep); ly = e.getY(keep); pinch = 0f
            }
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> { dragging = false; request() }
        }
        return true
    }

    override fun onGenericMotionEvent(e: MotionEvent): Boolean {
        if (e.action == MotionEvent.ACTION_SCROLL) {
            val v = e.getAxisValue(MotionEvent.AXIS_VSCROLL)
            distance = (distance * if (v > 0) 0.9 else 1.1).coerceIn(1.8, 12.0); request(); return true
        }
        return super.onGenericMotionEvent(e)
    }

    fun shutdown() { spinning = false; exec.shutdown() }
}

/**
 * Окно «3D-модели» (порт Model3DWindow.cs): библиотека слева, модель справа,
 * вставка на доску живой моделью или картинкой, свои модели .glb.
 * Если открыто для модели с доски (item), кнопка «Готово» сохраняет её вид.
 */
class ModelsScreen(private val a: MainActivity, private val item: ModelItem?) : Screen(a, L.t("models3d")) {
    private val view = ModelView(a)
    private val list = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL }
    private var selectedKey: String? = null
    private var mtitle = ""
    private var glbBytes: ByteArray? = null
    private lateinit var addBtn: View
    private lateinit var spinBtn: LinearLayout

    init {
        val left = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL }
        left.addView(ScrollView(a).apply { addView(list) }, lp(MATCH, 0, 1f))
        left.addView(a.btn("folder_open", L.t("openGlb")) { openGlb() }, lp(MATCH, WRAP).apply { topMargin = a.dp(10) })
        addBtn = a.btn("add", L.t("addToLibrary")) { addToLibrary() }
        addBtn.visibility = View.GONE
        left.addView(addBtn, lp(MATCH, WRAP).apply { topMargin = a.dp(8) })

        val stage = FrameLayout(a).apply { background = round(0xFF1B2330.toInt(), a.dp(18).toFloat()) }
        stage.addView(view, FrameLayout.LayoutParams(MATCH, MATCH))
        stage.addView(a.text(L.t("model3dHint"), 15f, Th.muted).apply { setPadding(a.dp(14), a.dp(10), a.dp(14), a.dp(10)) },
            FrameLayout.LayoutParams(WRAP, WRAP, Gravity.BOTTOM or Gravity.START))

        val actions = FlowLayout(a)
        if (item != null) actions.addView(a.btn("check", L.t("ok"), primary = true) { applyToItem() })
        actions.addView(a.btn("view_in_ar", L.t("insertSnapshot"), primary = item == null) { insertLive() })
        actions.addView(a.btn("image", L.t("insertPicture")) { insertPicture() })
        spinBtn = a.btn("360", L.t("autoRotate")) { toggleSpin() }
        actions.addView(spinBtn)
        actions.addView(a.btn("restart_alt", L.t("resetView")) { view.reset() })

        val right = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL }
        right.addView(stage, lp(MATCH, 0, 1f))
        right.addView(actions, lp(MATCH, WRAP).apply { topMargin = a.dp(10) })

        val rootRow = LinearLayout(a).apply { orientation = LinearLayout.HORIZONTAL }
        rootRow.addView(left, lp(a.dp(300), MATCH))
        rootRow.addView(right, lp(0, MATCH, 1f).apply { leftMargin = a.dp(14) })
        setBody(rootRow)
        onClose = { view.shutdown() }

        if (item != null) {
            mtitle = item.title
            selectedKey = item.key.ifEmpty { null }
            if (item.glb.isNotEmpty()) glbBytes = try { Base64.decode(item.glb, Base64.DEFAULT) } catch (e: Exception) { null }
            view.yaw = item.yaw.toDouble(); view.pitch = item.pitch.toDouble(); view.distance = item.distance.toDouble()
            view.model = Render3D.model(item.key, item.glb)
            titleView.text = "${L.t("models3d")} — ${item.title}"
        } else {
            val first = Shapes3D.library.first()
            show(first)
        }
        buildList()
    }

    private fun buildList() {
        list.removeAllViews()
        val all = Shapes3D.library + Render3D.userModels()
        var cat = ""
        for (m in all) {
            if (m.category != cat) {
                cat = m.category
                val name = if (cat.startsWith("cat")) L.t(cat) else cat
                list.addView(a.text(name, 17f, Th.muted, true).apply { setPadding(a.dp(6), a.dp(14), 0, a.dp(6)) })
            }
            val label = if (m.file != null) m.key else L.t(m.key)
            list.addView(a.btn(null, label, selected = m.key == selectedKey && glbBytes == null || (m.file != null && m.key == selectedKey)) { show(m) },
                lp(MATCH, WRAP).apply { bottomMargin = a.dp(6) })
        }
    }

    private fun show(m: ModelInfo) {
        try {
            if (m.file != null) {
                val bytes = m.file.readBytes()
                glbBytes = bytes
                view.model = Glb.load(bytes)
                mtitle = m.key
            } else {
                glbBytes = null
                view.model = Render3D.model(m.key)
                mtitle = L.t(m.key)
            }
            selectedKey = m.key
            titleView.text = "${L.t("models3d")} — $mtitle"
            addBtn.visibility = View.GONE
            view.reset()
            buildList()
        } catch (e: Throwable) { Dlg.info(a, L.t("openError") + " " + (e.message ?: "")) }
    }

    private fun openGlb() {
        a.pickFile("*/*") { uri ->
            try {
                val bytes = a.contentResolver.openInputStream(uri)!!.use { it.readBytes() }
                if (!Glb.isGlb(bytes)) throw IllegalArgumentException(".glb")
                val model = Glb.load(bytes)
                glbBytes = bytes
                selectedKey = null
                mtitle = (uri.lastPathSegment ?: "model").substringAfterLast('/').substringBeforeLast('.')
                view.model = model
                view.reset()
                titleView.text = "${L.t("models3d")} — $mtitle"
                addBtn.visibility = View.VISIBLE
                buildList()
            } catch (e: Throwable) { Dlg.info(a, L.t("openError") + " " + (e.message ?: "")) }
        }
    }

    private fun addToLibrary() {
        val bytes = glbBytes ?: return
        try {
            val dir = Render3D.userDir.apply { mkdirs() }
            var f = File(dir, mtitle.replace(Regex("[\\\\/:*?\"<>|]"), "_") + ".glb")
            var i = 2
            while (f.exists()) f = File(dir, "${mtitle}_${i++}.glb")
            f.writeBytes(bytes)
            selectedKey = f.nameWithoutExtension
            addBtn.visibility = View.GONE
            buildList()
            Dlg.toast(a, L.t("addedToLibrary"))
        } catch (e: Throwable) { Dlg.info(a, L.t("saveError") + " " + (e.message ?: "")) }
    }

    private fun toggleSpin() {
        view.spinning = !view.spinning
        spinBtn.background = round(if (view.spinning) Th.accent else Th.card, a.dp(22).toFloat())
    }

    private fun newItem(): ModelItem? {
        val glb = glbBytes
        val key = if (glb != null) "" else selectedKey ?: return null
        val w = 800f; val h = 600f
        return ModelItem(key, mtitle, w, h).apply {
            x = (BOARD_W - w) / 2; y = (a.board.boardH - h) / 2
            yaw = view.yaw.toFloat(); pitch = view.pitch.toFloat(); distance = view.distance.toFloat()
            if (glb != null) this.glb = Base64.encodeToString(glb, Base64.NO_WRAP)
        }
    }

    private fun insertLive() {
        val m = newItem() ?: return
        if (view.model != null && m.glb.isNotEmpty()) Render3D.put("glb:${m.glb.length}:${m.glb.hashCode()}", view.model!!)
        a.insertModel(m)
        dismiss()
    }

    private fun insertPicture() {
        val model = view.model ?: return
        val bmp = Render3D.render(model, 1200, 900, view.yaw, view.pitch, view.distance, 0, 2)
        val out = ByteArrayOutputStream()
        bmp.compress(Bitmap.CompressFormat.PNG, 100, out)
        a.insertImageBytes(out.toByteArray())
        dismiss()
    }

    private fun applyToItem() {
        val it = item ?: return
        it.yaw = view.yaw.toFloat(); it.pitch = view.pitch.toFloat(); it.distance = view.distance.toFloat()
        val glb = glbBytes
        if (selectedKey != null && glb == null) it.key = selectedKey!!
        if (glb != null) { it.key = ""; it.glb = Base64.encodeToString(glb, Base64.NO_WRAP) } else it.glb = ""
        it.title = mtitle
        it.cache = null
        a.board.changed(); a.board.invalidate()
        dismiss()
    }
}
