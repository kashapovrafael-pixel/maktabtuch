package uz.maktabtuch.app.quiz

import android.annotation.SuppressLint
import android.app.Activity
import android.content.Context
import android.content.pm.PackageManager
import android.graphics.Bitmap
import android.graphics.Color
import android.net.wifi.WifiManager
import android.os.Build
import android.os.Handler
import android.os.Looper
import com.google.zxing.BarcodeFormat
import com.google.zxing.EncodeHintType
import com.google.zxing.qrcode.QRCodeWriter
import com.google.zxing.qrcode.decoder.ErrorCorrectionLevel
import java.io.InputStream
import java.net.Inet4Address
import java.net.NetworkInterface
import java.net.ServerSocket
import java.net.Socket
import java.net.URLDecoder
import java.util.concurrent.Executors

/** Ответ маленького веб-сервера. */
class Resp(val status: String, val type: String, val body: ByteArray) {
    companion object {
        fun json(s: String) = Resp("200 OK", "application/json; charset=utf-8", s.toByteArray())
        fun html(b: ByteArray) = Resp("200 OK", "text/html; charset=utf-8", b)
        fun bad() = Resp("400 Bad Request", "application/json", "{}".toByteArray())
        fun notFound() = Resp("404 Not Found", "text/plain", "not found".toByteArray())
    }
}

/**
 * Маленький веб-сервер прямо на панели: ученики подключаются к Wi-Fi класса и открывают страницу по QR-коду.
 * Интернет не нужен. Тот же протокол, что в Windows-версии.
 */
class MiniHttp(private val ports: IntArray, private val route: (method: String, path: String, body: String) -> Resp) {
    private var server: ServerSocket? = null
    private val pool = Executors.newFixedThreadPool(16)
    @Volatile private var running = false
    var port = 0; private set

    fun start() {
        for (p in ports) {
            try { server = ServerSocket(p); port = p; break } catch (e: Exception) { server = null }
        }
        val s = server ?: throw java.io.IOException("No free port")
        running = true
        Thread {
            while (running) {
                val c = try { s.accept() } catch (e: Exception) { break }
                pool.execute { handle(c) }
            }
        }.apply { isDaemon = true; start() }
    }

    private fun handle(c: Socket) {
        c.use {
            try {
                c.soTimeout = 10000
                val ins = c.getInputStream()
                val (method, path, body) = read(ins) ?: return
                val r = try { route(method, path, body) } catch (e: Exception) { Resp.bad() }
                val head = "HTTP/1.1 ${r.status}\r\nContent-Type: ${r.type}\r\nContent-Length: ${r.body.size}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"
                val out = c.getOutputStream()
                out.write(head.toByteArray(Charsets.US_ASCII)); out.write(r.body); out.flush()
            } catch (e: Exception) { }
        }
    }

    private fun read(ins: InputStream): Triple<String, String, String>? {
        val buf = ByteArray(65536)
        var len = 0; var headerEnd = -1
        while (headerEnd < 0) {
            if (len >= buf.size) return null
            val n = ins.read(buf, len, buf.size - len)
            if (n <= 0) return null
            len += n
            for (i in 3 until len) if (buf[i - 3] == '\r'.code.toByte() && buf[i - 2] == '\n'.code.toByte() && buf[i - 1] == '\r'.code.toByte() && buf[i] == '\n'.code.toByte()) { headerEnd = i + 1; break }
        }
        val header = String(buf, 0, headerEnd, Charsets.US_ASCII)
        val lines = header.split("\r\n")
        val first = lines[0].split(' ')
        if (first.size < 2) return null
        var cl = 0
        for (l in lines) if (l.startsWith("Content-Length:", true)) cl = l.substring(15).trim().toIntOrNull() ?: 0
        cl = minOf(cl, buf.size - headerEnd)
        while (len - headerEnd < cl) { val n = ins.read(buf, len, buf.size - len); if (n <= 0) break; len += n }
        val body = String(buf, headerEnd, maxOf(0, minOf(cl, len - headerEnd)), Charsets.UTF_8)
        return Triple(first[0], first[1], body)
    }

    fun stop() {
        running = false
        try { server?.close() } catch (e: Exception) { }
        pool.shutdownNow()
    }

    companion object {
        fun query(path: String): Map<String, String> {
            val q = path.indexOf('?')
            if (q < 0) return emptyMap()
            return path.substring(q + 1).split('&').mapNotNull { p ->
                val kv = p.split('=', limit = 2)
                if (kv.size == 2) kv[0] to URLDecoder.decode(kv[1], "UTF-8") else null
            }.toMap()
        }
    }
}

object Net {
    /** Адрес панели в локальной сети (Wi-Fi, Ethernet или своя точка доступа). */
    fun localIp(): String {
        try {
            val list = NetworkInterface.getNetworkInterfaces()?.toList() ?: emptyList()
            val cands = ArrayList<Pair<String, Int>>()
            for (ni in list) {
                if (!ni.isUp || ni.isLoopback) continue
                val name = ni.name.lowercase()
                if (name.startsWith("rmnet") || name.startsWith("tun") || name.startsWith("dummy") || name.startsWith("p2p")) continue
                for (a in ni.inetAddresses) {
                    if (a !is Inet4Address || a.isLoopbackAddress || a.isLinkLocalAddress) continue
                    val prio = when {
                        Hotspot.active && (name.startsWith("ap") || name.startsWith("swlan") || name.startsWith("wlan1") || a.hostAddress!!.endsWith(".1")) -> 0
                        name.startsWith("wlan") -> 1
                        name.startsWith("eth") -> 2
                        else -> 3
                    }
                    cands.add(a.hostAddress!! to prio)
                }
            }
            cands.minByOrNull { it.second }?.let { return it.first }
        } catch (e: Exception) { }
        return "127.0.0.1"
    }

    fun hasLocalNetwork() = localIp() != "127.0.0.1"

    fun qr(text: String, size: Int): Bitmap {
        val m = QRCodeWriter().encode(text, BarcodeFormat.QR_CODE, size, size, mapOf(EncodeHintType.ERROR_CORRECTION to ErrorCorrectionLevel.M, EncodeHintType.MARGIN to 1))
        val px = IntArray(size * size)
        for (y in 0 until size) for (x in 0 until size) px[y * size + x] = if (m[x, y]) Color.BLACK else Color.WHITE
        return Bitmap.createBitmap(px, size, size, Bitmap.Config.ARGB_8888)
    }
}

/** Своя точка доступа Wi-Fi (Android 8+): ученики подключаются к панели напрямую, если в классе нет Wi-Fi. */
@SuppressLint("StaticFieldLeak")
object Hotspot {
    private var reservation: Any? = null
    var active = false; private set
    var ssid = ""; private set
    var password = ""; private set
    val wifiQr get() = "WIFI:T:WPA;S:${esc(ssid)};P:${esc(password)};;"

    private fun esc(s: String) = s.replace("\\", "\\\\").replace(";", "\\;").replace(",", "\\,").replace(":", "\\:").replace("\"", "\\\"")

    val supported get() = Build.VERSION.SDK_INT >= 26

    fun needsPermission(a: Activity): Array<String> {
        if (Build.VERSION.SDK_INT < 26) return emptyArray()
        val perm = if (Build.VERSION.SDK_INT >= 33) "android.permission.NEARBY_WIFI_DEVICES" else android.Manifest.permission.ACCESS_FINE_LOCATION
        return if (a.checkSelfPermission(perm) != PackageManager.PERMISSION_GRANTED) arrayOf(perm) else emptyArray()
    }

    @SuppressLint("MissingPermission", "NewApi")
    fun start(c: Context, done: (String?) -> Unit) {
        if (Build.VERSION.SDK_INT < 26) { done("Android 8+"); return }
        val wm = c.applicationContext.getSystemService(Context.WIFI_SERVICE) as WifiManager
        try {
            wm.startLocalOnlyHotspot(object : WifiManager.LocalOnlyHotspotCallback() {
                override fun onStarted(r: WifiManager.LocalOnlyHotspotReservation) {
                    reservation = r
                    if (Build.VERSION.SDK_INT >= 30) {
                        val cfg = r.softApConfiguration
                        ssid = cfg.ssid ?: ""; password = cfg.passphrase ?: ""
                    } else {
                        @Suppress("DEPRECATION") val cfg = r.wifiConfiguration
                        @Suppress("DEPRECATION")
                        ssid = cfg?.SSID ?: ""; @Suppress("DEPRECATION") password = cfg?.preSharedKey ?: ""
                    }
                    active = true
                    done(null)
                }
                override fun onStopped() { active = false; reservation = null }
                override fun onFailed(reason: Int) { active = false; done("code $reason") }
            }, Handler(Looper.getMainLooper()))
        } catch (e: Exception) { done(e.message ?: e.javaClass.simpleName) }
    }

    @SuppressLint("NewApi")
    fun stop() {
        try { (reservation as? WifiManager.LocalOnlyHotspotReservation)?.close() } catch (e: Exception) { }
        reservation = null; active = false
    }
}
