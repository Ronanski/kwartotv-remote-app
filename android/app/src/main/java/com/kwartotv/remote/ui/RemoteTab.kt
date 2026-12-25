package com.kwartotv.remote.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.gestures.detectDragGestures
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.List
import androidx.compose.material.icons.automirrored.rounded.Undo
import androidx.compose.material.icons.rounded.Forward10
import androidx.compose.material.icons.rounded.Home
import androidx.compose.material.icons.rounded.Keyboard
import androidx.compose.material.icons.rounded.KeyboardArrowDown
import androidx.compose.material.icons.rounded.KeyboardArrowUp
import androidx.compose.material.icons.rounded.LockOpen
import androidx.compose.material.icons.rounded.Mic
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.Replay
import androidx.compose.material.icons.rounded.Replay10
import androidx.compose.material.icons.rounded.SkipNext
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.kwartotv.remote.AppViewModel
import com.kwartotv.remote.Cmd
import com.kwartotv.remote.Haptics
import kotlin.math.abs
import kotlin.math.roundToInt

/** What the TV shows, as the Remote tab sees it (from the TV's "fg" message). */
internal enum class OnTv { Locked, Netflix, YouTube, Live, Home, OtherApp }

internal fun onTv(tvApp: String): OnTv = when (tvApp) {
    "locked" -> OnTv.Locked
    "netflix" -> OnTv.Netflix
    "youtube" -> OnTv.YouTube
    "live" -> OnTv.Live
    "", "Home", "Settings", "Library", "Live TV", "Channels" -> OnTv.Home
    else -> OnTv.OtherApp
}

/** How the middle of the remote moves things on the TV. */
internal enum class PadMode(val label: String) { DPad("D-pad"), Swipe("Swipe"), Mouse("Mouse") }

/**
 * The remote, on one screen with no scrolling. From top to bottom: the apps, a strip for what plays now, the pad
 * (D-pad, swipe or mouse, which grows to fill the room there is), then the keys the thumb uses most (Back, Home,
 * Play/Pause, Type, Voice) and the volume, both in the bottom third where the thumb rests.
 */
@Composable
internal fun RemoteTab(
    vm: AppViewModel, send: (String, String?) -> Unit, onSignIn: (String) -> Unit, voice: () -> Unit, openType: () -> Unit,
    openLock: () -> Unit, pad: PadMode, setPad: (PadMode) -> Unit, openNetflix: () -> Unit,
) {
    val tvApp by vm.client.tvApp.collectAsState()
    val signedIn by vm.signedIn.collectAsState()
    val what = onTv(tvApp)
    Column(Modifier.fillMaxSize()) {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(GAP)) {
            AppButton(QuickApp.LiveTv, Modifier.weight(1f)) { send(Cmd.APP_LIVE, null) }
            AppButton(QuickApp.YouTube, Modifier.weight(1f)) { send(Cmd.APP_YOUTUBE, null) }
            AppButton(QuickApp.Netflix, Modifier.weight(1f)) { openNetflix() }
            AppButton(QuickApp.Library, Modifier.weight(1f)) { send(Cmd.APP_LIBRARY, null) }
        }
        Spacer(Modifier.height(GAP))
        NowStrip(vm, what, tvApp, send, needNetflix = "netflix" !in signedIn, onSignIn = onSignIn, openLock = openLock, openNetflix = openNetflix)
        Spacer(Modifier.height(GAP))
        PadSwitch(pad, setPad)
        Spacer(Modifier.height(GAP))
        Box(Modifier.weight(1f).fillMaxWidth(), contentAlignment = Alignment.Center) {
            when (pad) {
                PadMode.DPad -> BoxWithConstraints(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                    DPad(send, size = minOf(maxWidth * 0.82f, maxHeight, 300.dp))
                }
                PadMode.Swipe -> SwipePad(send, Modifier.fillMaxSize())
                PadMode.Mouse -> MousePad(send, Modifier.fillMaxSize())
            }
        }
        Spacer(Modifier.height(GAP + 4.dp))
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            RoundKey("Back", "Back", Icons.AutoMirrored.Rounded.Undo) { send(Cmd.BACK, null) }
            RoundKey("Home", "Home", Icons.Rounded.Home) { send(Cmd.HOME, null) }
            RoundKey("Play or pause", "Play", Icons.Rounded.PlayArrow, fill = Ink, tint = Screen) { send(Cmd.PLAY_PAUSE, null) }
            RoundKey("Type on the TV", "Type", Icons.Rounded.Keyboard) { openType() }
            RoundKey("Voice search", "Voice", Icons.Rounded.Mic) { voice() }
        }
        Spacer(Modifier.height(GAP + 4.dp))
        VolumeBar(send)
        Spacer(Modifier.height(GAP))
    }
}

/** The space between the blocks of the remote: one value, so everything lines up. */
internal val GAP = 12.dp

/** An app: its logo and its name in one compact tile (all four the same size). */
@Composable
private fun AppButton(app: QuickApp, modifier: Modifier, onOpen: () -> Unit) {
    RemoteKey("", "Open ${app.title}", modifier, height = 68.dp, shape = RoundedCornerShape(18.dp), fill = Card, content = {
        Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(6.dp), modifier = Modifier.padding(vertical = 8.dp)) {
            AppLogo(app, 26.dp)
            Text(app.title, style = T.mini, color = Soft, maxLines = 1)
        }
    }, onFire = onOpen)
}

/**
 * What the TV shows now, in one strip of the same height whatever it is: its name and a line on the left, its few
 * buttons on the right (channel up/down on Live TV, ±10 s on a video, Unlock when locked).
 */
@Composable
private fun NowStrip(
    vm: AppViewModel, what: OnTv, tvApp: String, send: (String, String?) -> Unit, needNetflix: Boolean,
    onSignIn: (String) -> Unit, openLock: () -> Unit, openNetflix: () -> Unit,
) {
    val now by vm.client.now.collectAsState()
    val lineup by vm.client.lineup.collectAsState()
    val (title, line) = when (what) {
        OnTv.Live -> (if (now.number > 0) "${now.number}  ${now.name.orEmpty()}".trim() else "Live TV") to
            (lineup?.channels?.firstOrNull { it.number == now.number }?.now ?: "Live TV")
        OnTv.YouTube -> "YouTube" to "Playing on the TV"
        OnTv.Netflix -> "Netflix" to "On the TV"
        OnTv.Locked -> "Locked" to "The clock is showing"
        OnTv.OtherApp -> tvApp.removePrefix("web-").replaceFirstChar { it.uppercase() } to "On the TV"
        OnTv.Home -> "Home" to if (needNetflix) "Netflix is not signed in yet" else "Pick an app, or say what to watch"
    }
    Row(
        Modifier.fillMaxWidth().height(STRIP).clip(RoundedCornerShape(20.dp)).background(Card).border(1.dp, Hairline, RoundedCornerShape(20.dp))
            .padding(start = 16.dp, end = 8.dp),
        verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp),
    ) {
        Column(Modifier.weight(1f).semantics(mergeDescendants = true) { contentDescription = "On the TV: $title" }) {
            Text(title, style = T.label, color = Ink, maxLines = 1, overflow = TextOverflow.Ellipsis)
            Text(line, style = T.mini, color = Muted, maxLines = 1, overflow = TextOverflow.Ellipsis)
        }
        when (what) {
            OnTv.Live -> {
                StripKey("Channel down", Icons.Rounded.KeyboardArrowDown, repeat = true) { send(Cmd.CH_PREV, null) }
                StripKey("Channel up", Icons.Rounded.KeyboardArrowUp, repeat = true) { send(Cmd.CH_NEXT, null) }
                StripKey("Channel list on the TV", Icons.AutoMirrored.Rounded.List) { send(Cmd.CH_LIST, null) }
                StripKey("Last channel", Icons.Rounded.Replay) { send(Cmd.CH_LAST, null) }
            }
            OnTv.YouTube, OnTv.OtherApp -> {
                StripKey("Back 10 seconds", Icons.Rounded.Replay10, repeat = true) { send(Cmd.SEEK, "-10") }
                StripKey("Forward 10 seconds", Icons.Rounded.Forward10, repeat = true) { send(Cmd.SEEK, "10") }
                StripKey("Next video", Icons.Rounded.SkipNext) { send(Cmd.NEXT, null) }
            }
            OnTv.Locked -> {
                StripText("Options", "Open the Lock tab") { openLock() }
                StripText("Unlock", "Unlock the TV", primary = true, icon = Icons.Rounded.LockOpen) { send(Cmd.SCREEN_ON, null) }
            }
            OnTv.Netflix -> StripText("Netflix remote", "Open the Netflix remote", primary = true) { openNetflix() }
            OnTv.Home -> if (needNetflix) StripText("Sign in", "Sign in to Netflix on this phone for the TV") { onSignIn("netflix") }
        }
    }
}

private val STRIP = 64.dp
private val STRIP_KEY = 44.dp

@Composable
private fun StripKey(description: String, icon: ImageVector, repeat: Boolean = false, onFire: () -> Unit) {
    RemoteKey("", description, Modifier.size(STRIP_KEY), repeat = repeat, shape = CircleShape, height = STRIP_KEY, icon = icon, iconSize = 22.dp,
        fill = CardHigh, outline = false, onFire = onFire)
}

@Composable
private fun StripText(text: String, description: String, primary: Boolean = false, icon: ImageVector? = null, onFire: () -> Unit) {
    RemoteKey("", description, Modifier.height(STRIP_KEY), shape = RoundedCornerShape(STRIP_KEY / 2), height = STRIP_KEY,
        fill = if (primary) Ink else CardHigh, outline = false, content = {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp), modifier = Modifier.padding(horizontal = 16.dp)) {
                if (icon != null) androidx.compose.material3.Icon(icon, null, tint = if (primary) Screen else Ink, modifier = Modifier.size(18.dp))
                Text(text, style = T.label, color = if (primary) Screen else Ink, maxLines = 1)
            }
        }, onFire = onFire)
}

/** D-pad · Swipe · Mouse: one row, the chosen one white. */
@Composable
private fun PadSwitch(pad: PadMode, setPad: (PadMode) -> Unit) {
    val ctx = LocalContext.current
    Row(
        Modifier.fillMaxWidth().height(40.dp).clip(RoundedCornerShape(20.dp)).background(Card).border(1.dp, Hairline, RoundedCornerShape(20.dp)).padding(4.dp),
        horizontalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        PadMode.entries.forEach { m -> PadChoice(m, m == pad) { Haptics.click(ctx); setPad(m) } }
    }
}

@Composable
private fun RowScope.PadChoice(m: PadMode, on: Boolean, pick: () -> Unit) {
    Box(
        Modifier.weight(1f).fillMaxHeight().tap("Use the ${m.label.lowercase().let { if (it == "d-pad") "D-pad" else it + " pad" }}", RoundedCornerShape(16.dp), if (on) Ink else Card, false, pick),
        contentAlignment = Alignment.Center,
    ) {
        Text(m.label, style = T.label, color = if (on) Screen else Muted, textAlign = TextAlign.Center)
    }
}

/** Swipe to move the highlight one step per [step]; tap = OK, long press = Back. Fills the room it gets. */
@Composable
internal fun SwipePad(send: (String, String?) -> Unit, modifier: Modifier = Modifier) {
    val context = LocalContext.current
    val step = with(LocalDensity.current) { 44.dp.toPx() }
    Box(
        modifier.clip(RoundedCornerShape(28.dp)).background(Card).border(1.dp, Hairline, RoundedCornerShape(28.dp))
            .pointerInput(Unit) { detectTapGestures(onTap = { Haptics.heavy(context); send(Cmd.OK, null) }, onLongPress = { Haptics.heavy(context); send(Cmd.BACK, null) }) }
            .pointerInput(step) {
                var acc = Offset.Zero
                detectDragGestures(onDragStart = { acc = Offset.Zero }) { change, drag ->
                    change.consume()
                    acc += drag
                    while (abs(acc.x) >= step || abs(acc.y) >= step) {
                        Haptics.tick(context)
                        if (abs(acc.x) >= abs(acc.y)) {
                            send(if (acc.x > 0) Cmd.RIGHT else Cmd.LEFT, null); acc = Offset(acc.x - step * (if (acc.x > 0) 1 else -1), 0f)
                        } else {
                            send(if (acc.y > 0) Cmd.DOWN else Cmd.UP, null); acc = Offset(0f, acc.y - step * (if (acc.y > 0) 1 else -1))
                        }
                    }
                }
            },
        contentAlignment = Alignment.Center,
    ) {
        PadHint("Swipe to move", "Tap for OK  ·  Hold for Back")
    }
}

/**
 * Moves the TV's mouse pointer (for websites made for a mouse): drag to move, tap to click, hold to right-click. The
 * strip on the right scrolls the page.
 */
@Composable
internal fun MousePad(send: (String, String?) -> Unit, modifier: Modifier = Modifier) {
    val context = LocalContext.current
    Row(modifier, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        Box(
            Modifier.weight(1f).fillMaxHeight().clip(RoundedCornerShape(28.dp)).background(Card).border(1.dp, Hairline, RoundedCornerShape(28.dp))
                .semantics { contentDescription = "Mouse pad" }
                .pointerInput(Unit) { detectTapGestures(onTap = { Haptics.click(context); send(Cmd.MOUSE_CLICK, null) }, onLongPress = { Haptics.heavy(context); send(Cmd.MOUSE_RIGHT, null) }) }
                .pointerInput(Unit) {
                    var ax = 0f
                    var ay = 0f
                    var last = 0L
                    detectDragGestures(onDragStart = { ax = 0f; ay = 0f; last = 0L }) { change, drag ->
                        change.consume()
                        ax += drag.x * 2.2f; ay += drag.y * 2.2f
                        val now = System.currentTimeMillis()
                        if (now - last >= 25) {
                            val dx = ax.roundToInt().coerceIn(-300, 300); val dy = ay.roundToInt().coerceIn(-300, 300)
                            if (dx != 0 || dy != 0) { send(Cmd.MOUSE_MOVE, "$dx,$dy"); ax = 0f; ay = 0f; last = now }
                        }
                    }
                },
            contentAlignment = Alignment.Center,
        ) {
            PadHint("Drag to move the pointer", "Tap to click  ·  Hold to right-click")
        }
        Column(Modifier.width(STRIP_KEY + 8.dp).fillMaxHeight().clip(RoundedCornerShape(28.dp)).background(Card).border(1.dp, Hairline, RoundedCornerShape(28.dp)).padding(4.dp),
            verticalArrangement = Arrangement.SpaceBetween, horizontalAlignment = Alignment.CenterHorizontally) {
            RemoteKey("", "Scroll up", Modifier.size(STRIP_KEY), repeat = true, shape = CircleShape, height = STRIP_KEY, icon = Icons.Rounded.KeyboardArrowUp, iconSize = 22.dp, fill = CardHigh, outline = false) { send(Cmd.MOUSE_SCROLL, "-2") }
            RemoteKey("", "Mouse click", Modifier.size(STRIP_KEY), shape = CircleShape, height = STRIP_KEY, fill = CardHigh, outline = false, content = { Text("Click", style = T.mini, color = Ink) }) { send(Cmd.MOUSE_CLICK, null) }
            RemoteKey("", "Scroll down", Modifier.size(STRIP_KEY), repeat = true, shape = CircleShape, height = STRIP_KEY, icon = Icons.Rounded.KeyboardArrowDown, iconSize = 22.dp, fill = CardHigh, outline = false) { send(Cmd.MOUSE_SCROLL, "2") }
        }
    }
}

@Composable
private fun PadHint(title: String, line: String) {
    Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(4.dp), modifier = Modifier.padding(16.dp)) {
        Text(title, style = T.label, color = Soft, textAlign = TextAlign.Center)
        Text(line, style = T.mini, color = Muted, textAlign = TextAlign.Center)
    }
}

/** A card for what the TV shows now: a title, a line under it, and its buttons (used by other workspaces). */
@Composable
internal fun NowCard(title: String, line: String?, buttons: @Composable () -> Unit) {
    KCard {
        Text(title, style = T.head, color = Ink, textAlign = TextAlign.Center, modifier = Modifier.fillMaxWidth())
        if (!line.isNullOrBlank()) Text(line, style = T.cap, color = Muted, textAlign = TextAlign.Center, modifier = Modifier.fillMaxWidth().padding(top = 4.dp))
        Spacer(Modifier.height(12.dp))
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) { buttons() }
    }
}
