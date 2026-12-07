package uz.maktabtuch.app

import android.app.Activity
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.graphics.Color
import android.graphics.Typeface
import android.text.InputType
import android.view.Gravity
import android.widget.EditText
import android.widget.LinearLayout

/** Окно лицензии: код устройства, ввод ключа, статус пробного периода. */
class LicenseScreen(act: Activity, private val onContinue: (() -> Unit)?, private val keyText: String? = null) : Screen(act, "Maktabtuch — " + L.t("license"), full = onContinue != null) {
    private val status = act.text("", 20f)
    private val message = act.text("", 17f)
    private val key = EditText(act)
    private val owner = EditText(act)
    private val buttons = FlowLayout(act)
    private var state = LicenseState.Disabled
    var canContinue = false; private set

    init {
        if (onContinue != null) setCancelable(false)
        val root = act.column()
        root.setPadding(act.dp(8), 0, act.dp(8), act.dp(20))
        root.addView(status, lp(MATCH, WRAP).apply { bottomMargin = act.dp(14) })
        root.addView(muted(L.t("licOwner")))
        owner.style(act); owner.setText(License.ownerName); owner.setSingleLine(true)
        root.addView(owner, lp(MATCH, WRAP))
        root.addView(muted(L.t("licDeviceCode")).apply { setPadding(0, act.dp(16), 0, 0) })
        val code = act.text(License.deviceCode, 34f, Color.WHITE, true).apply { typeface = Typeface.MONOSPACE; setTextIsSelectable(true) }
        root.addView(act.row(code, act.btn("content_copy", L.t("licCopy")) {
            License.ownerName = owner.text.toString()
            val t = (if (owner.text.isNotBlank()) owner.text.toString().trim() + "\n" else "") + License.deviceCode
            (act.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager).setPrimaryClip(ClipData.newPlainText("Maktabtuch", t))
            info(L.t("licCopied"))
        }.apply { margins(20, 0, 0, 0) }))
        root.addView(muted(L.t("licSendCode")))
        root.addView(muted(L.t("licEnterKey")).apply { setPadding(0, act.dp(18), 0, 0) })
        key.style(act)
        key.inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_MULTI_LINE or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS
        key.minLines = 3; key.gravity = Gravity.TOP or Gravity.START; key.typeface = Typeface.MONOSPACE
        root.addView(key, lp(MATCH, WRAP))
        root.addView(message)
        buttons.setPadding(0, act.dp(16), 0, 0)
        root.addView(buttons, lp(MATCH, WRAP))
        scrollBody(root)
        refresh()
        keyText?.trim()?.takeIf { it.isNotEmpty() }?.let { key.setText(it); tryActivate(it) }
        if (onContinue == null) onClose = { License.ownerName = owner.text.toString() }
    }

    private fun EditText.style(act: Activity) {
        textSize = 22f; setTextColor(Color.WHITE)
        background = round(Th.card, act.dp(14).toFloat())
        val p = act.dp(12); setPadding(p, p, p, p)
    }

    private fun muted(s: String) = act.text(s, 16f, Th.muted)

    private fun info(s: String, ok: Boolean = true) { message.text = s; message.setTextColor(if (ok) Th.ok else Th.bad) }

    private fun refresh() {
        state = License.check()
        status.text = when (state) {
            LicenseState.Licensed -> L.t("licActive") + " " + (License.current?.expiresDay?.let { String.format(L.t("licUntil").replace("{0}", "%1\$s").replace("{1}", "%2\$d"), License.formatDay(it), License.daysLeft()) } ?: L.t("licForever"))
            LicenseState.Trial -> L.t("licTrial").replace("{0}", License.trialDaysLeft().toString())
            LicenseState.Expired -> L.t("licExpired")
            LicenseState.Disabled -> L.t("licActive")
            else -> L.t("licTrialOver")
        }
        buttons.removeAllViews()
        buttons.addView(act.btn("vpn_key", L.t("licActivate"), primary = true) { tryActivate(key.text.toString()) })
        (act as? MainActivity)?.let { m ->
            buttons.addView(act.btn("file_open", L.t("licFromFile")) {
                m.pickFile("*/*") { uri ->
                    try {
                        val t = m.contentResolver.openInputStream(uri)!!.use { it.readBytes() }.toString(Charsets.UTF_8).trim()
                        key.setText(t); tryActivate(t)
                    } catch (e: Exception) { info(L.t("licBadKey"), false) }
                }
            })
        }
        if (state == LicenseState.Licensed || state == LicenseState.Trial || state == LicenseState.Disabled) {
            buttons.addView(act.btn("arrow_forward", L.t(if (state == LicenseState.Trial) "licTrialContinue" else "licContinue")) {
                canContinue = true; dismiss(); onContinue?.invoke()
            })
        } else if (onContinue != null) {
            buttons.addView(act.btn("exit_to_app", L.t("exit"), danger = true) { act.finishAffinity() })
        }
        header.getChildAt(1).visibility = if (onContinue != null) android.view.View.GONE else android.view.View.VISIBLE
    }

    private fun tryActivate(k: String) {
        if (k.isBlank()) return
        License.ownerName = owner.text.toString()
        if (License.activate(k) == null) { info(L.t("licBadKey"), false); return }
        refresh()
        info(L.t("licDone"))
    }

    companion object {
        /** Нужно ли показать окно при запуске (нет ключа, срок кончился или кончается через 7 дней). */
        fun needed(): Boolean {
            val s = License.check()
            if (s == LicenseState.Disabled) return false
            return s != LicenseState.Licensed || License.daysLeft() <= 7
        }
    }
}

@Suppress("unused")
private fun LinearLayout.noop() = Unit
