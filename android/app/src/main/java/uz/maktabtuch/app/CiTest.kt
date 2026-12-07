package uz.maktabtuch.app

import android.app.Dialog
import android.content.pm.ApplicationInfo
import android.graphics.Color
import android.os.Handler
import android.os.Looper
import android.util.Log
import uz.maktabtuch.app.board.Stroke
import uz.maktabtuch.app.board.TextItem
import uz.maktabtuch.app.board.ModelItem
import uz.maktabtuch.app.board.BOARD_W
import uz.maktabtuch.app.games.GamesScreen
import uz.maktabtuch.app.quiz.MiniHttp
import uz.maktabtuch.app.quiz.Question
import uz.maktabtuch.app.quiz.QuizData
import uz.maktabtuch.app.quiz.QuizRunScreen
import uz.maktabtuch.app.quiz.RemoteTunnel
import uz.maktabtuch.app.quiz.Resp
import uz.maktabtuch.app.quiz.TestsScreen
import uz.maktabtuch.app.threed.ModelsScreen
import uz.maktabtuch.app.widgets.Widgets
import kotlin.math.cos
import kotlin.math.sin

/**
 * Самопроверка в эмуляторе (только отладочная сборка, флаг ci_test): открывает экраны по очереди
 * и пишет в журнал «MKTCI shot ИМЯ» — CI в этот момент снимает экран. Также проверяет туннель и распознавание.
 */
object CiTest {
    private const val TAG = "MKTCI"
    fun log(s: String) = Log.i(TAG, s)

    fun enabled(a: MainActivity) = (a.applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE) != 0 && a.intent?.getBooleanExtra("ci_test", false) == true

    fun run(a: MainActivity) {
        val h = Handler(Looper.getMainLooper())
        val steps = ArrayList<Pair<String, () -> Unit>>()
        var dialog: Dialog? = null
        fun close() { try { dialog?.dismiss() } catch (_: Exception) { }; dialog = null; closeAll(a) }
        fun step(name: String, act: () -> Unit) = steps.add(name to act)

        step("license") { dialog = LicenseScreen(a, null).also { it.show() } }
        step("board") {
            close()
            val b = a.board
            // Немного содержимого: волна, круг, текст, 3D
            val wave = FloatArray(200) { i -> if (i % 2 == 0) 200f + i * 4f else 300f + 60f * sin(i / 10f) }
            val circ = FloatArray(162) { i -> val t = (i / 2) / 80.0 * 2 * Math.PI; if (i % 2 == 0) (1300 + 120 * cos(t)).toFloat() else (300 + 120 * sin(t)).toFloat() }
            b.addStrokes(listOf(Stroke(wave, Color.rgb(0x15, 0x65, 0xC0), 6f), Stroke(circ, Color.rgb(0xE5, 0x39, 0x35), 8f)))
            b.addItem(TextItem("Maktabtuch Android", Color.BLACK, 56f, 0f).apply { x = 200f; y = 480f })
            b.addItem(ModelItem("mDNA", "DNA", 500f, 420f).apply { x = BOARD_W - 700f; y = 420f })
        }
        step("main-menu") { a.showMainMenu(a.bar.getChildAt(1)) }
        step("tools-menu") { closeAll(a); a.showToolsMenu(a.bar.getChildAt(1)) }
        step("widgets") {
            closeAll(a)
            Widgets.ruler(a); Widgets.protractor(a); Widgets.compass(a); Widgets.calculator(a); Widgets.timer(a)
        }
        step("pages") { a.showPagesPanel() }
        step("tests") { closeAll(a); dialog = TestsScreen(a).also { it.show() } }
        step("quiz-run") {
            close()
            val q = QuizData().apply {
                title = "CI test"
                questions.add(Question("2 + 2 = ?").apply { options.addAll(listOf("3", "4", "5")); correct.add(1) })
            }
            dialog = QuizRunScreen(a, q).also { it.show() }
        }
        step("games") { close(); dialog = GamesScreen(a).also { it.show() } }
        step("models3d") { close(); dialog = ModelsScreen(a, null).also { it.show() } }
        step("books") { close(); Books.show(a) }
        step("done") { closeAll(a) }

        var i = 0
        fun next() {
            if (i >= steps.size) { tunnelAndRecognize(a); return }
            val (name, act) = steps[i++]
            try { act() } catch (e: Throwable) { log("error $name ${e}") }
            h.postDelayed({ log("shot $name"); h.postDelayed({ next() }, 2500) }, 2500)
        }
        h.postDelayed({ next() }, 3000)
    }

    private fun closeAll(a: MainActivity) {
        // Закрываем всплывающее меню, оставшееся от прошлого шага
        try { a.lastMenu?.dismiss() } catch (_: Exception) { }
        Screen.closeAll()
    }

    private fun tunnelAndRecognize(a: MainActivity) {
        val srv = MiniHttp(intArrayOf(8099, 8199)) { _, _, _ -> Resp.html("maktabtuch-ci-ok".toByteArray()) }
        try { srv.start() } catch (e: Exception) { log("tunnel error server $e") }
        log("tunnel starting available=${RemoteTunnel.available(a)}")
        RemoteTunnel.start(a, srv.port) { url, err -> log(if (url != null) "tunnel url=$url" else "tunnel error $err") }
        // Распознавание: штрих буквы «L» — главное, что модель скачалась и движок ответил
        val s = Stroke(floatArrayOf(100f, 100f, 100f, 300f, 220f, 300f), Color.BLACK, 6f)
        uz.maktabtuch.app.InkRec.recognize(listOf(s)) { lines, err -> log(if (lines != null) "rec ok ${lines.joinToString("|")}" else "rec error $err") }
    }
}
