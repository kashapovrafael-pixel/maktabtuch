package uz.maktabtuch.app

import com.google.mlkit.common.model.DownloadConditions
import com.google.mlkit.common.model.RemoteModelManager
import com.google.mlkit.vision.digitalink.DigitalInkRecognition
import com.google.mlkit.vision.digitalink.DigitalInkRecognitionModel
import com.google.mlkit.vision.digitalink.DigitalInkRecognitionModelIdentifier
import com.google.mlkit.vision.digitalink.DigitalInkRecognizer
import com.google.mlkit.vision.digitalink.DigitalInkRecognizerOptions
import com.google.mlkit.vision.digitalink.Ink
import com.google.mlkit.vision.digitalink.RecognitionContext
import com.google.mlkit.vision.digitalink.WritingArea
import uz.maktabtuch.app.board.Stroke
import kotlin.math.max
import kotlin.math.min

/**
 * Распознавание рукописного текста (аналог ручки распознавания в Windows).
 * Используется Google ML Kit: языковая модель (~20 МБ) скачивается один раз, дальше работает без интернета.
 */
object InkRec {
    private var recognizer: DigitalInkRecognizer? = null
    private var recognizerTag = ""
    private val readyTags = HashSet<String>()

    private fun tag() = when (L.lang) { "uz" -> "uz-Latn"; "en" -> "en"; else -> "ru" }

    /** Группирует штрихи в строки по вертикали. */
    fun lines(strokes: List<Stroke>): List<List<Stroke>> {
        val sorted = strokes.sortedBy { it.bounds().centerY() }
        val out = ArrayList<MutableList<Stroke>>()
        var top = 0f; var bottom = 0f
        for (s in sorted) {
            val b = s.bounds()
            val cur = out.lastOrNull()
            // В ту же строку, если штрих заметно перекрывает её по высоте
            val overlap = min(bottom, b.bottom) - max(top, b.top)
            if (cur != null && overlap > 0.3f * min(bottom - top, max(1f, b.height()))) {
                cur.add(s); top = min(top, b.top); bottom = max(bottom, b.bottom)
            } else { out.add(mutableListOf(s)); top = b.top; bottom = b.bottom }
        }
        out.forEach { l -> l.sortBy { it.bounds().left } }
        return out
    }

    /** done(строки | null, ошибка | null) — в главном потоке. */
    fun recognize(strokes: List<Stroke>, done: (List<String>?, String?) -> Unit) {
        val tag = tag()
        val model = try {
            DigitalInkRecognitionModel.builder(DigitalInkRecognitionModelIdentifier.fromLanguageTag(tag)!!).build()
        } catch (e: Exception) { done(null, e.message); return }
        fun run() {
            val rec = recognizer.takeIf { recognizerTag == tag } ?: DigitalInkRecognition.getClient(DigitalInkRecognizerOptions.builder(model).build()).also {
                recognizer?.close(); recognizer = it; recognizerTag = tag
            }
            val groups = lines(strokes)
            val result = arrayOfNulls<String>(groups.size)
            var left = groups.size
            var failed: String? = null
            for ((i, g) in groups.withIndex()) {
                val ink = Ink.builder()
                var minX = Float.MAX_VALUE; var minY = Float.MAX_VALUE; var maxX = 0f; var maxY = 0f
                for (s in g) {
                    val sb = Ink.Stroke.builder()
                    var j = 0
                    while (j + 1 < s.pts.size) {
                        sb.addPoint(Ink.Point.create(s.pts[j], s.pts[j + 1]))
                        minX = min(minX, s.pts[j]); maxX = max(maxX, s.pts[j]); minY = min(minY, s.pts[j + 1]); maxY = max(maxY, s.pts[j + 1])
                        j += 2
                    }
                    ink.addStroke(sb.build())
                }
                val ctx = RecognitionContext.builder().setPreContext("").setWritingArea(WritingArea(max(1f, maxX - minX), max(1f, maxY - minY))).build()
                rec.recognize(ink.build(), ctx)
                    .addOnSuccessListener { r: com.google.mlkit.vision.digitalink.RecognitionResult -> result[i] = r.getCandidates().firstOrNull()?.getText() ?: "" }
                    .addOnFailureListener { e -> failed = e.message ?: "error" }
                    .addOnCompleteListener {
                        left--
                        if (left == 0) {
                            if (result.all { it == null }) done(null, failed) else done(result.map { it ?: "" }, null)
                        }
                    }
            }
        }
        if (tag in readyTags) { run(); return }
        val mgr = RemoteModelManager.getInstance()
        mgr.isModelDownloaded(model).addOnSuccessListener { ok ->
            if (ok == true) { readyTags.add(tag); run() }
            else mgr.download(model, DownloadConditions.Builder().build())
                .addOnSuccessListener { readyTags.add(tag); run() }
                .addOnFailureListener { e -> done(null, "download: " + (e.message ?: "")) }
        }.addOnFailureListener { e -> done(null, e.message) }
    }
}
