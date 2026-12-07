package uz.maktabtuch.app.quiz

import android.content.Context
import android.os.Handler
import android.os.Looper
import java.io.File

/**
 * Доступ из дома (как ThreeD/RemoteTunnel.cs в Windows): бесплатный туннель Cloudflare без аккаунта
 * открывает страницу панели в интернете по адресу https://слова.trycloudflare.com.
 * cloudflared собирается в CI под Android и лежит среди нативных библиотек (libcloudflared.so).
 */
object RemoteTunnel {
    private var proc: Process? = null
    var url: String? = null; private set
    var port = 0; private set
    private val ui = Handler(Looper.getMainLooper())

    fun exe(ctx: Context) = File(ctx.applicationInfo.nativeLibraryDir, "libcloudflared.so")
    fun available(ctx: Context) = exe(ctx).exists()

    /** Запуск туннеля к локальному порту; done(url, error) вызывается в главном потоке. */
    fun start(ctx: Context, localPort: Int, done: (String?, String?) -> Unit) {
        if (url != null && port == localPort) { done(url, null); return }
        stop()
        val exe = exe(ctx)
        if (!exe.exists()) { done(null, "cloudflared"); return }
        Thread {
            var last = ""
            var found: String? = null
            // Сервис иногда отвечает «слишком много запросов» (429) — пробуем ещё раз
            for (attempt in 0..2) {
            if (attempt > 0) { if (!last.contains("429")) break; Thread.sleep(5000L * attempt); synchronized(this) { proc?.destroy(); proc = null } }
            try {
                val home = File(ctx.filesDir, "cloudflared").apply { mkdirs() }
                val pb = ProcessBuilder(exe.absolutePath, "tunnel", "--no-autoupdate", "--protocol", "http2", "--url", "http://127.0.0.1:$localPort")
                    .redirectErrorStream(true)
                pb.environment()["HOME"] = home.absolutePath
                pb.environment()["TMPDIR"] = ctx.cacheDir.absolutePath
                val p = pb.start()
                synchronized(this) { proc = p }
                val rx = Regex("https://[a-z0-9-]+\\.trycloudflare\\.com", RegexOption.IGNORE_CASE)
                val reader = p.inputStream.bufferedReader()
                val deadline = System.currentTimeMillis() + 40000
                while (System.currentTimeMillis() < deadline) {
                    val line = reader.readLine() ?: break
                    if (line.isNotBlank()) last = line
                    rx.find(line)?.let { found = it.value }
                    if (found != null) break
                }
                if (found != null) {
                    // Дочитываем вывод в фоне, чтобы процесс не блокировался на записи
                    Thread { try { while (reader.readLine() != null) { } } catch (_: Exception) { } }.apply { isDaemon = true }.start()
                    Thread.sleep(2500) // адрес появляется чуть раньше, чем туннель начинает принимать запросы
                }
            } catch (e: Exception) { last = e.message ?: e.toString() }
            if (found != null) break
            }
            ui.post {
                if (found != null && proc != null) { url = found; port = localPort; done(found, null) }
                else { stop(); done(null, last.takeLast(160).ifEmpty { "timeout" }) }
            }
        }.start()
    }

    @Synchronized
    fun stop() {
        try { proc?.destroy() } catch (_: Exception) { }
        proc = null; url = null; port = 0
    }
}
