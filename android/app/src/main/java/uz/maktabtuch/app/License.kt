package uz.maktabtuch.app

import android.annotation.SuppressLint
import android.content.Context
import android.os.Build
import android.provider.Settings.Secure
import android.util.Base64
import java.io.ByteArrayOutputStream
import java.io.File
import java.math.BigInteger
import java.security.KeyFactory
import java.security.MessageDigest
import java.security.Signature
import java.security.spec.X509EncodedKeySpec
import java.util.Calendar
import java.util.TimeZone

enum class LicenseState { Disabled, Licensed, Trial, TrialOver, Expired }

/** Данные лицензии из ключа. expires — дни от 1970-01-01 (UTC), null — бессрочно. */
class LicenseInfo(val device: ByteArray, val expiresDay: Long?)

/**
 * Формат кода устройства и ключа — тот же, что в Windows-версии (LicenseFormat.cs),
 * поэтому ключи выдаёт тот же генератор Maktabtuch-KeyGen.
 */
object LicenseFormat {
    private const val ALPHABET = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"
    const val DEVICE_BYTES = 9
    /** 2026-01-01 в днях от 1970-01-01. */
    val EPOCH_DAY: Long = run {
        val c = Calendar.getInstance(TimeZone.getTimeZone("UTC")); c.clear(); c.set(2026, 0, 1)
        c.timeInMillis / 86_400_000L
    }

    fun base32(data: ByteArray): String {
        val sb = StringBuilder()
        var buffer = 0; var bits = 0
        for (b in data) {
            buffer = (buffer shl 8) or (b.toInt() and 0xFF); bits += 8
            while (bits >= 5) { sb.append(ALPHABET[(buffer shr (bits - 5)) and 31]); bits -= 5 }
            buffer = buffer and ((1 shl bits) - 1)
        }
        if (bits > 0) sb.append(ALPHABET[(buffer shl (5 - bits)) and 31])
        return sb.toString()
    }

    fun fromBase32(text: String): ByteArray? {
        val out = ByteArrayOutputStream()
        var buffer = 0; var bits = 0
        for (c0 in text.uppercase()) {
            val c = when (c0) { 'O' -> '0'; 'I', 'L' -> '1'; else -> c0 }
            if (!c.isLetterOrDigit()) continue
            val v = ALPHABET.indexOf(c)
            if (v < 0) return null
            buffer = (buffer shl 5) or v; bits += 5
            if (bits >= 8) { out.write((buffer shr (bits - 8)) and 0xFF); bits -= 8; buffer = buffer and ((1 shl bits) - 1) }
        }
        return out.toByteArray()
    }

    fun group(s: String, n: Int) = s.chunked(n).joinToString("-")

    private fun check(device: ByteArray) = MessageDigest.getInstance("SHA-256").digest(device)[0]

    fun deviceCode(device: ByteArray): String {
        val d = device.copyOf(DEVICE_BYTES)
        return group(base32(d + check(d)), 4)
    }

    /** Ключ v2 (одно устройство) или v3 (несколько). Подпись ECDSA P-256 в формате r||s (64 байта). */
    fun verify(publicSpki: String, key: String, device: ByteArray): LicenseInfo? = try {
        val b = fromBase32(key)
        if (b == null || b.size < 2) null else {
            val count: Int; val devStart: Int
            when (b[0].toInt()) {
                2 -> { count = 1; devStart = 1 }
                3 -> { count = b[1].toInt() and 0xFF; devStart = 2 }
                else -> { count = -1; devStart = 0 }
            }
            if (count < 1 || count > 10) null else {
                val payloadLen = devStart + count * DEVICE_BYTES + 2
                if (b.size < payloadLen + 64) null else {
                    val payload = b.copyOfRange(0, payloadLen)
                    val sig = b.copyOfRange(payloadLen, payloadLen + 64)
                    val pub = KeyFactory.getInstance("EC").generatePublic(X509EncodedKeySpec(Base64.decode(publicSpki, Base64.DEFAULT)))
                    val v = Signature.getInstance("SHA256withECDSA")
                    v.initVerify(pub); v.update(payload)
                    if (!v.verify(toDer(sig))) null else {
                        val mine = device.copyOf(DEVICE_BYTES)
                        val match = (0 until count).any { i -> payload.copyOfRange(devStart + i * DEVICE_BYTES, devStart + (i + 1) * DEVICE_BYTES).contentEquals(mine) }
                        if (!match) null else {
                            val days = ((payload[payloadLen - 2].toInt() and 0xFF) shl 8) or (payload[payloadLen - 1].toInt() and 0xFF)
                            LicenseInfo(mine, if (days == 0) null else EPOCH_DAY + days)
                        }
                    }
                }
            }
        }
    } catch (e: Exception) { null }

    /** r||s → DER SEQUENCE { INTEGER r, INTEGER s }. */
    private fun toDer(sig: ByteArray): ByteArray {
        fun int(b: ByteArray): ByteArray {
            val v = BigInteger(1, b).toByteArray()
            return byteArrayOf(0x02, v.size.toByte()) + v
        }
        val body = int(sig.copyOfRange(0, 32)) + int(sig.copyOfRange(32, 64))
        return byteArrayOf(0x30, body.size.toByte()) + body
    }
}

/** Лицензия на этом устройстве: пробный период 30 дней, затем нужен ключ. Работает без интернета. */
@SuppressLint("StaticFieldLeak")
object License {
    const val TRIAL_DAYS = 30
    private lateinit var ctx: Context
    private var publicKey = ""
    var current: LicenseInfo? = null; private set
    val device: ByteArray by lazy { computeDevice() }
    val deviceCode get() = LicenseFormat.deviceCode(device)

    fun init(c: Context) {
        ctx = c.applicationContext
        publicKey = try { c.assets.open("license-public.txt").bufferedReader().readText().filter { !it.isWhitespace() } } catch (e: Exception) { "" }
    }

    private val keyFile get() = File(ctx.filesDir, "license.mktkey")
    private val prefs get() = ctx.getSharedPreferences("lic", Context.MODE_PRIVATE)

    fun check(): LicenseState {
        if (publicKey.isEmpty()) return LicenseState.Disabled
        current = null
        val key = try { if (keyFile.exists()) keyFile.readText() else prefs.getString("key", "") ?: "" } catch (e: Exception) { "" }
        if (key.isNotBlank()) {
            val info = LicenseFormat.verify(publicKey, key, device)
            if (info != null) {
                current = info
                return if (info.expiresDay != null && today() > info.expiresDay) LicenseState.Expired else LicenseState.Licensed
            }
        }
        return if (trialDaysLeft() > 0) LicenseState.Trial else LicenseState.TrialOver
    }

    fun activate(key: String): LicenseInfo? {
        val info = LicenseFormat.verify(publicKey, key, device) ?: return null
        val t = key.trim()
        try { keyFile.writeText(t) } catch (e: Exception) { }
        prefs.edit().putString("key", t).apply()
        current = info
        return info
    }

    var ownerName: String
        get() = prefs.getString("owner", "") ?: ""
        set(v) = prefs.edit().putString("owner", v.trim()).apply()

    fun daysLeft(): Int {
        val exp = current?.expiresDay ?: return Int.MAX_VALUE
        return maxOf(0, (exp - today()).toInt())
    }

    // ---------- Пробный период ----------

    private fun nowDay() = System.currentTimeMillis() / 86_400_000L

    /** Сегодня, но не раньше последнего запуска (защита от перевода часов назад). */
    private fun today(): Long {
        val now = nowDay()
        val last = readDate("l")
        return if (last != null && now < last) last else { writeDate("l", now); now }
    }

    fun trialDaysLeft(): Int {
        val t = today()
        var start = readDate("s")
        if (start == null || start > t) { start = t; writeDate("s", t) }
        return maxOf(0, TRIAL_DAYS - (t - start).toInt())
    }

    // Дата хранится в двух местах; берём самую раннюю (для «s») или самую позднюю (для «l»)
    private fun readDate(name: String): Long? {
        val a = decode(prefs.getString(name, null))
        val b = try { File(ctx.filesDir, ".$name").takeIf { it.exists() }?.readText()?.let { decode(it) } } catch (e: Exception) { null }
        if (a == null) return b
        if (b == null) return a
        return if (name == "s") minOf(a, b) else maxOf(a, b)
    }

    private fun writeDate(name: String, d: Long) {
        val s = encode(d)
        prefs.edit().putString(name, s).apply()
        try { File(ctx.filesDir, ".$name").writeText(s) } catch (e: Exception) { }
    }

    private fun encode(d: Long): String {
        val raw = java.nio.ByteBuffer.allocate(8).order(java.nio.ByteOrder.LITTLE_ENDIAN).putLong(d xor 0x5A17C3L).array()
        val mac = MessageDigest.getInstance("SHA-256").digest(raw + device).copyOf(4)
        return Base64.encodeToString(raw + mac, Base64.NO_WRAP)
    }

    private fun decode(s: String?): Long? = try {
        val b = Base64.decode(s!!.trim(), Base64.DEFAULT)
        if (b.size != 12) null else {
            val raw = b.copyOf(8)
            val mac = MessageDigest.getInstance("SHA-256").digest(raw + device).copyOf(4)
            if (!mac.contentEquals(b.copyOfRange(8, 12))) null
            else java.nio.ByteBuffer.wrap(raw).order(java.nio.ByteOrder.LITTLE_ENDIAN).long xor 0x5A17C3L
        }
    } catch (e: Exception) { null }

    // ---------- Отпечаток устройства ----------

    @SuppressLint("HardwareIds")
    private fun computeDevice(): ByteArray {
        val id = try { Secure.getString(ctx.contentResolver, Secure.ANDROID_ID) ?: "" } catch (e: Exception) { "" }
        val input = "MKTA|" + id.uppercase() + "|" + Build.MANUFACTURER.uppercase() + "|" + Build.MODEL.uppercase() + "|" + Build.BOARD.uppercase()
        return MessageDigest.getInstance("SHA-256").digest(input.toByteArray()).copyOf(LicenseFormat.DEVICE_BYTES)
    }

    fun formatDay(day: Long): String {
        val c = Calendar.getInstance(TimeZone.getTimeZone("UTC")); c.timeInMillis = day * 86_400_000L
        return String.format("%02d.%02d.%04d", c.get(Calendar.DAY_OF_MONTH), c.get(Calendar.MONTH) + 1, c.get(Calendar.YEAR))
    }
}
