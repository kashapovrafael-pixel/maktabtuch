package uz.maktabtuch.app

import android.app.Activity
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.pdf.PdfRenderer
import android.net.Uri
import android.os.ParcelFileDescriptor
import uz.maktabtuch.app.board.Page
import java.io.File
import java.security.MessageDigest

/** PDF: страницы рисует встроенный PdfRenderer (Android 5+). Картинки страниц держим только для ближайших страниц. */
object PdfDocs {
    private val open = HashMap<String, Pair<ParcelFileDescriptor, PdfRenderer>>()

    /** Копия PDF в папке программы, чтобы урок открывался и после удаления исходного файла. */
    fun store(a: Activity, bytes: ByteArray, name: String): File {
        val dir = File(Settings.docs, "PDF").apply { mkdirs() }
        val hash = MessageDigest.getInstance("SHA-1").digest(bytes).take(4).joinToString("") { "%02x".format(it) }
        val safe = name.removeSuffix(".pdf").replace(Regex("[^\\p{L}\\p{N} ._-]"), "_").take(60).ifBlank { "book" }
        val f = File(dir, "$safe-$hash.pdf")
        if (!f.exists() || f.length() != bytes.size.toLong()) f.writeBytes(bytes)
        return f
    }

    private fun renderer(path: String): PdfRenderer? {
        open[path]?.let { return it.second }
        return try {
            val fd = ParcelFileDescriptor.open(File(path), ParcelFileDescriptor.MODE_READ_ONLY)
            val r = PdfRenderer(fd)
            open[path] = fd to r
            r
        } catch (e: Exception) { null }
    }

    fun pageCount(f: File): Int = synchronized(open) { renderer(f.absolutePath)?.pageCount ?: 0 }

    fun bitmapFor(p: Page): Bitmap? = synchronized(open) {
        p.pdfBitmap?.let { return it }
        val path = p.pdf ?: return null
        val r = renderer(path) ?: return null
        if (p.pdfPage < 0 || p.pdfPage >= r.pageCount) return null
        try {
            val page = r.openPage(p.pdfPage)
            // Ширина ~2000 точек: чётко на панели и не слишком тяжело для памяти
            val s = 2000f / maxOf(page.width, page.height)
            val bmp = Bitmap.createBitmap((page.width * s).toInt().coerceAtLeast(1), (page.height * s).toInt().coerceAtLeast(1), Bitmap.Config.ARGB_8888)
            Canvas(bmp).drawColor(Color.WHITE)
            page.render(bmp, null, null, PdfRenderer.Page.RENDER_MODE_FOR_DISPLAY)
            page.close()
            p.pdfBitmap = bmp
            bmp
        } catch (e: Exception) { null }
    }

    /** Освобождает картинки далёких страниц (память на старых панелях ограничена). */
    fun trim(pages: List<Page>, current: Int) {
        pages.forEachIndexed { i, p -> if (kotlin.math.abs(i - current) > 2 && p.pdfBitmap != null) { p.pdfBitmap = null } }
    }
}

/** Учебники: кнопка на сайт Национальной библиотеки и открытие своего PDF. */
object Books {
    const val NATLIB = "https://qr.natlib.uz/book/get/46?lang=ru"

    fun show(a: MainActivity) {
        val scr = Screen(a, L.t("catalogTitle"), full = false)
        val c = a.column(
            a.text(L.t("booksAndroidHint"), 19f, Th.muted).apply { setPadding(0, 0, 0, a.dp(20)) },
            a.btn("public", L.t("natlib"), primary = true) {
                try { a.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(NATLIB))) } catch (e: Exception) { Dlg.info(a, NATLIB) }
            },
            a.btn("picture_as_pdf", L.t("openPdf")) { scr.dismiss(); a.pickPdf() }.apply { margins(0, 14, 0, 0) },
            a.btn("link", L.t("addByLink")) { addByLink(a) { scr.dismiss(); show(a) } }.apply { margins(0, 14, 0, 0) },
        )
        val dir = File(Settings.docs, "PDF")
        val files = dir.listFiles { f -> f.name.endsWith(".pdf") }?.sortedByDescending { it.lastModified() } ?: emptyList()
        if (files.isNotEmpty()) {
            c.addView(a.text(L.t("recentBooks"), 20f, Th.fg, true).apply { setPadding(0, a.dp(24), 0, a.dp(8)) })
            for (f in files.take(30)) {
                val title = f.name.removeSuffix(".pdf").substringBeforeLast('-')
                c.addView(a.row(
                    a.btn("menu_book", title) { scr.dismiss(); a.openPdfBytes(f.readBytes(), f.name.substringBeforeLast('-') + ".pdf") }.apply { layoutParams = lp(0, WRAP, 1f); gravity = android.view.Gravity.START or android.view.Gravity.CENTER_VERTICAL },
                    a.btn("delete", null) { Dlg.confirm(a, L.t("deleteBook") + "?") { f.delete(); scr.dismiss(); show(a) } }.apply { margins(8, 0, 0, 0) }
                ).apply { setPadding(0, 0, 0, a.dp(8)) }, lp(MATCH, WRAP))
            }
        }
        scr.scrollBody(c)
        scr.show()
    }

    /** Учебник по ссылке на PDF: скачиваем и кладём в «Недавние» (как «Добавить по ссылке» в Windows). */
    private fun addByLink(a: MainActivity, refresh: () -> Unit) {
        Dlg.prompt(a, L.t("linkPrompt")) { link0 ->
            val link = link0.trim()
            if (!link.startsWith("http")) return@prompt
            val guess = Uri.parse(link).lastPathSegment?.removeSuffix(".pdf")?.takeIf { it.isNotBlank() } ?: L.t("catalogTitle")
            Dlg.prompt(a, L.t("titlePrompt"), guess) { title0 ->
                val title = title0.trim().ifEmpty { guess }
                a.toast(L.t("downloading"))
                Thread {
                    val result: Any = try {
                        var url = java.net.URL(link)
                        var conn: java.net.HttpURLConnection
                        var hops = 0
                        while (true) {
                            conn = url.openConnection() as java.net.HttpURLConnection
                            conn.instanceFollowRedirects = true
                            conn.connectTimeout = 20000; conn.readTimeout = 60000
                            conn.setRequestProperty("User-Agent", "Maktabtuch-Android")
                            val code = conn.responseCode
                            if (code in 300..399 && hops++ < 5) { url = java.net.URL(url, conn.getHeaderField("Location")); conn.disconnect(); continue }
                            if (code != 200) throw java.io.IOException("HTTP $code")
                            break
                        }
                        val bytes = conn.inputStream.use { it.readBytes() }
                        if (bytes.size < 5 || String(bytes, 0, 5, Charsets.US_ASCII) != "%PDF-") throw java.io.IOException(L.t("notPdf"))
                        bytes
                    } catch (e: Exception) { e.message ?: "error" }
                    a.runOnUiThread {
                        if (result is ByteArray) { PdfDocs.store(a, result, "$title.pdf"); a.toast(L.t("downloaded")); refresh() }
                        else Dlg.info(a, L.t("downloadError") + "\n" + result)
                    }
                }.start()
            }
        }
    }
}
