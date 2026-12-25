package com.kwartotv.remote.ui

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.LiveTv
import androidx.compose.material.icons.rounded.VideoLibrary
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/** The quick apps on the remote, each with its logo (drawn here, for personal use). */
enum class QuickApp(val title: String) { LiveTv("Live TV"), YouTube("YouTube"), Netflix("Netflix"), Library("Library") }

/** A logo tile: the app's logo on its own colour, its name under it. */
@Composable
fun AppTile(app: QuickApp, modifier: Modifier = Modifier, height: Dp = 92.dp, logo: Dp = 40.dp, onOpen: () -> Unit) {
    RemoteKey("", "Open ${app.title}", modifier, height = height, content = {
        Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(4.dp)) {
            AppLogo(app, logo)
            Text(app.title, fontSize = 12.sp, fontWeight = FontWeight.Medium, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }, onFire = onOpen)
}

@Composable
fun AppLogo(app: QuickApp, size: Dp) {
    val shape = RoundedCornerShape(size * 0.24f)
    when (app) {
        QuickApp.LiveTv -> Box(Modifier.size(size).clip(shape).background(AccentBrush), contentAlignment = Alignment.Center) {
            Icon(Icons.Rounded.LiveTv, null, tint = Color.White, modifier = Modifier.size(size * 0.6f))
        }
        QuickApp.YouTube -> Canvas(Modifier.size(size)) {
            // red rounded play button with a white triangle
            val w = this.size.width; val h = this.size.height
            val bh = h * 0.7f
            drawRoundRect(Color(0xFFFF0033), Offset(0f, (h - bh) / 2), Size(w, bh), CornerRadius(bh * 0.28f))
            val p = Path().apply { moveTo(w * 0.41f, h * 0.35f); lineTo(w * 0.66f, h * 0.5f); lineTo(w * 0.41f, h * 0.65f); close() }
            drawPath(p, Color.White)
        }
        QuickApp.Netflix -> Box(Modifier.size(size).clip(shape).background(Color.Black), contentAlignment = Alignment.Center) {
            Canvas(Modifier.size(size * 0.62f)) {
                // the red N: two posts and a ribbon from top left to bottom right
                val w = this.size.width; val h = this.size.height; val t = w * 0.27f
                drawRect(Color(0xFFB1060F), Offset(0f, 0f), Size(t, h))
                drawRect(Color(0xFFB1060F), Offset(w - t, 0f), Size(t, h))
                val ribbon = Path().apply { moveTo(0f, 0f); lineTo(t, 0f); lineTo(w, h); lineTo(w - t, h); close() }
                drawPath(ribbon, Color(0xFFE50914))
            }
        }
        QuickApp.Library -> Box(Modifier.size(size).clip(shape).background(Color(0xFF2B3A55)), contentAlignment = Alignment.Center) {
            Icon(Icons.Rounded.VideoLibrary, null, tint = Color.White, modifier = Modifier.size(size * 0.56f))
        }
    }
}
