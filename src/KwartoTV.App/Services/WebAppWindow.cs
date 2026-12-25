using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using KwartoTV.App.Ui;
using KwartoTV.Core;

namespace KwartoTV.App.Services;

/// <summary>
/// A website shown fullscreen inside KwartoTV (Edge WebView2), with its own saved login.
/// YouTube uses a TV browser identity, so it shows the TV layout and the "sign in with your phone" code
/// and appears as a cast target in the YouTube phone app.
/// </summary>
public sealed class WebAppWindow : Window
{
    public const string TvUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64; Xbox; Xbox One) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36 Edge/120.0.0.0";

    private readonly WebView2 _web = new() { DefaultBackgroundColor = System.Drawing.Color.Black };
    private readonly string _url, _profile;
    private readonly string? _userAgent;

    public ForegroundKind Kind { get; }

    /// <summary>The saved-login profile this window uses ("netflix", "youtube", "web-...").</summary>
    public string ProfileName => _profile;

    /// <summary>Settings → YouTube picture (see AppSettings.YouTubeRenderMode), set by the shell.</summary>
    public static int YouTubeRenderMode { get; set; } = 1;

    /// <summary>Settings → YouTube video: VP9 (see AppSettings.YouTubeNoAv1), set by the shell.</summary>
    public static bool YouTubeNoAv1 { get; set; } = true;

    /// <summary>
    /// Hides AV1 from the page: MediaSource, MediaCapabilities and canPlayType answer no for av01, so YouTube picks VP9.
    /// Without it, AV1 live streams on a graphics card with no AV1 decoder are capped at 480p30.
    /// </summary>
    public const string NoAv1Script = @"
(function () {
  if (window.__kwNoAv1) return; window.__kwNoAv1 = true;
  function av1(t) { return typeof t === 'string' && /av01/i.test(t); }
  try {
    var ms = window.MediaSource;
    if (ms && ms.isTypeSupported) { var its = ms.isTypeSupported.bind(ms); ms.isTypeSupported = function (t) { return av1(t) ? false : its(t); }; }
  } catch (e) { }
  try {
    var mc = navigator.mediaCapabilities;
    if (mc && mc.decodingInfo) {
      var di = mc.decodingInfo.bind(mc);
      mc.decodingInfo = function (c) {
        if (c && c.video && av1(c.video.contentType)) return Promise.resolve({ supported: false, smooth: false, powerEfficient: false });
        return di(c);
      };
    }
  } catch (e) { }
  try {
    var cpt = HTMLMediaElement.prototype.canPlayType;
    HTMLMediaElement.prototype.canPlayType = function (t) { return av1(t) ? '' : cpt.call(this, t); };
  } catch (e) { }
})();";

    /// <summary>The service whose sign-in can be done on the phone (PhoneSignIn), or null.</summary>
    public string? SignInService { get; init; }

    /// <summary>Raised when the service opens without a sign-in: the shell asks the phones to sign in.</summary>
    public event Action<string>? SignedOut;

    /// <summary>Sign-ins made on the phone, waiting for the window of that profile to open.</summary>
    public static readonly Dictionary<string, (string Domain, IReadOnlyList<(string Name, string Value)> Cookies, string Home)> PendingSignIns = new();

    private static void PutCookies(CoreWebView2 core, string domain, IReadOnlyList<(string Name, string Value)> cookies)
    {
        foreach (var (name, value) in cookies)
        {
            var c = core.CookieManager.CreateCookie(name, value, "." + domain, "/");
            c.IsSecure = true;
            c.Expires = DateTime.Now.AddYears(1);
            core.CookieManager.AddOrUpdateCookie(c);
        }
    }

    /// <summary>Puts a sign-in made on the phone into this window's browser and opens the service's home page.</summary>
    public void ApplySignIn(string domain, IReadOnlyList<(string Name, string Value)> cookies, string home)
    {
        if (_web.CoreWebView2 is not { } core) { PendingSignIns[_profile] = (domain, cookies, home); return; }
        PutCookies(core, domain, cookies);
        core.Navigate(home);
    }
    private OskWindow? _osk;
    private WebTextTarget? _text;   // the field the keyboard types into; the page reports its text here
    private int _focusLogs;

    /// <summary>The embedded browser could not start (runtime missing). The caller falls back to an external browser.</summary>
    public event Action<string>? Failed;
    /// <summary>Runs a Netflix player command (NetflixControl) in the page; its answer ("player", "clicked", "none"...).</summary>
    public async Task<string> NetflixAsync(string call)
    {
        if (Kind != ForegroundKind.Netflix) return "none";
        try
        {
            // The window may have closed meanwhile (Back, Home): its browser is gone then.
            if (_web.CoreWebView2 is not { } core) return "none";
            var r = await core.ExecuteScriptAsync("window.__kwNetflix ? window.__kwNetflix." + call + " : 'none'");
            return r.Trim('"');
        }
        catch { return "none"; }
    }

    /// <summary>A Netflix call that answers with a JSON text (NetflixControl tracks()); null when there is none.</summary>
    public async Task<string?> NetflixTextAsync(string call)
    {
        if (Kind != ForegroundKind.Netflix) return null;
        try
        {
            if (_web.CoreWebView2 is not { } core) return null;
            var r = await core.ExecuteScriptAsync("window.__kwNetflix ? window.__kwNetflix." + call + " : null");
            return System.Text.Json.JsonSerializer.Deserialize<string?>(r);
        }
        catch { return null; }
    }

    /// <summary>A page finished loading (its address).</summary>
    public event Action<string>? Navigated;
    /// <summary>Netflix's report of what plays (NetflixControl, every second while a video is open), JSON.</summary>
    public event Action<string>? NetflixNow;
    /// <summary>Netflix's episodes for the phone's picker (NetflixControl episodes()), JSON.</summary>
    public event Action<string>? NetflixEpisodes;

    /// <summary>YouTube's own screen changed (its address after the #, such as "/search"): the shell offers the phone's keyboard there.</summary>
    public event Action<string>? RouteChanged;

    /// <summary>
    /// Text from the phone when no TV keyboard is open: it goes into the page's focused text field (or the first text
    /// field on screen), and Go presses Enter there.
    /// </summary>
    public void TypeIntoPage(string text, bool submit)
    {
        var js = "(function(t,go){var k=window.__kw;if(!k)return;var a=document.activeElement,tg=a&&(a.tagName||'').toLowerCase();" +
            "if(!(tg==='input'||tg==='textarea'||(a&&a.isContentEditable))){var f=Array.prototype.filter.call(document.querySelectorAll(" +
            "'input[type=search],input[type=text],input[type=email],input:not([type]),textarea'),function(e){var r=e.getBoundingClientRect();return r.width>0&&r.height>0;})[0];" +
            "if(!f)return;f.focus();}k.clear();if(t)k.insert(t);if(go)k.submit();})(" + System.Text.Json.JsonSerializer.Serialize(text) + "," + (submit ? "true" : "false") + ")";
        try { _ = _web.CoreWebView2?.ExecuteScriptAsync(js); } catch (Exception ex) { AppPaths.LogLine("web: " + ex.Message); }
    }

    /// <summary>Opens another address in this window (a search from the phone).</summary>
    public void Go(string url) { try { _web.CoreWebView2?.Navigate(url); } catch (Exception ex) { AppPaths.LogLine("web: " + ex.Message); } }

    /// <summary>User pressed F1 inside the page.</summary>
    public event Action? HomeRequested;
    /// <summary>Back from the phone: leaves the page as Back on the page would (also while it still loads).</summary>
    public void RequestHome() => HomeRequested?.Invoke();
    /// <summary>▲ / ▼ while a YouTube channel from the lineup is showing (video-only mode).</summary>
    public event Action? ChannelUp, ChannelDown;
    private readonly bool _videoOnly;

    /// <summary>Shows only the video of a YouTube watch/live page, fullscreen, and turns ▲▼ into channel up/down.</summary>
    private const string VideoOnlyScript = @"
(function () {
  if (window.__kwVideo) return; window.__kwVideo = true;
  var css = 'html,body{overflow:hidden!important;background:#000!important}' +
    '#masthead-container,#secondary,#below,#related,#comments,ytd-watch-metadata,#chat,#chat-container,tp-yt-app-drawer,ytd-mini-guide-renderer{display:none!important}' +
    '#player-full-bleed-container,#player-container-outer,#player-container-inner,#player-container,#player,ytd-player,#ytd-player,#movie_player{position:fixed!important;left:0!important;top:0!important;width:100vw!important;height:100vh!important;max-width:none!important;max-height:none!important;z-index:99999!important;background:#000!important}' +
    'video.html5-main-video{width:100vw!important;height:100vh!important;left:0!important;top:0!important;object-fit:contain!important}';
  // YouTube's security policy blocks added <style> tags, so use a constructed style sheet (not covered by that policy).
  var sheet = null;
  function add() {
    try {
      if (!sheet) { sheet = new CSSStyleSheet(); sheet.replaceSync(css); }
      if (document.adoptedStyleSheets.indexOf(sheet) < 0) document.adoptedStyleSheets = document.adoptedStyleSheets.concat([sheet]);
    } catch (x) {
      if (document.getElementById('kw-video')) return; var s = document.createElement('style'); s.id = 'kw-video'; s.textContent = css; (document.head || document.documentElement).appendChild(s);
    }
  }
  add(); document.addEventListener('DOMContentLoaded', add); window.addEventListener('yt-navigate-finish', add);
  setInterval(function () { add(); var v = document.querySelector('video'); if (v && v.paused && !v.ended && !window.__kwPausedByUser) { v.play().catch(function(){}); } }, 2000);
  window.addEventListener('keydown', function (e) {
    if (e.key === 'ArrowUp' || e.key === 'PageUp') { e.preventDefault(); e.stopPropagation(); window.chrome.webview.postMessage('chup'); }
    else if (e.key === 'ArrowDown' || e.key === 'PageDown') { e.preventDefault(); e.stopPropagation(); window.chrome.webview.postMessage('chdown'); }
    else if (e.key === 'Escape' || e.key === 'BrowserBack') { e.preventDefault(); window.chrome.webview.postMessage('home'); }
    else if (e.key === ' ' || e.key === 'Enter' || e.key === 'MediaPlayPause') { var v = document.querySelector('video'); if (v) { e.preventDefault(); if (v.paused) { window.__kwPausedByUser = false; v.play(); } else { window.__kwPausedByUser = true; v.pause(); } } }
  }, true);
})();";

    /// <summary>
    /// Windows contrast themes (and some display settings) make the browser draw a black box behind every text and icon
    /// over pictures ("backplate") and change the site's colors. A TV app must look like the site: turn that off.
    /// YouTube's security policy blocks added style tags, so a constructed style sheet is used, with a tag as fallback.
    /// </summary>
    /// <summary>
    /// The mouse pointer hides on every page after 2.5 s without moving (and at once when a remote key is pressed), and
    /// comes back when the mouse or the phone's mouse pad moves it. A TV shows no pointer over the picture.
    /// </summary>
    public const string IdleCursorScript = @"
(function () {
  if (window.__kwIdle) return; window.__kwIdle = true;
  var css = 'html.kw-idle, html.kw-idle *{cursor:none!important}', t = 0, sheet = null;
  function add() {
    try { if (!sheet) { sheet = new CSSStyleSheet(); sheet.replaceSync(css); } if (document.adoptedStyleSheets.indexOf(sheet) < 0) document.adoptedStyleSheets = document.adoptedStyleSheets.concat([sheet]); }
    catch (x) { if (!document.getElementById('kw-idle-css') && document.head) { var s = document.createElement('style'); s.id = 'kw-idle-css'; s.textContent = css; document.head.appendChild(s); } }
  }
  function hide() { add(); document.documentElement.classList.add('kw-idle'); }
  function wake() { document.documentElement.classList.remove('kw-idle'); clearTimeout(t); t = setTimeout(hide, 2500); }
  document.addEventListener('mousemove', wake, true);
  window.addEventListener('keydown', function () { hide(); }, true);
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', hide); else hide();
})();";

    public const string NoForcedColorsScript = @"
(function () {
  if (window.__kwColors) return; window.__kwColors = true;
  var css = '*,*::before,*::after{forced-color-adjust:none!important}';
  var sheet = null;
  function add() {
    try {
      if (!sheet) { sheet = new CSSStyleSheet(); sheet.replaceSync(css); }
      if (document.adoptedStyleSheets.indexOf(sheet) < 0) document.adoptedStyleSheets = document.adoptedStyleSheets.concat([sheet]);
    } catch (x) {
      if (document.getElementById('kw-colors') || !document.documentElement) return;
      var s = document.createElement('style'); s.id = 'kw-colors'; s.textContent = css; (document.head || document.documentElement).appendChild(s);
    }
  }
  add(); document.addEventListener('DOMContentLoaded', add); setInterval(add, 3000);
})();";

    /// <summary>
    /// Player mode (a single video page): only the site's video player, fullscreen.
    /// OK = play/pause, ←/→ = 10 seconds, Back = back to the list. The player box is the video's closest container of the
    /// same size, so the site's own subtitles stay on the picture.
    /// </summary>
    private const string PlayerOnlyScript = @"
(function () {
  if (window.__kwPlayer) return; window.__kwPlayer = true;
  var css = 'html,body{overflow:hidden!important;background:#000!important}' +
    '[data-kw-player]{position:fixed!important;left:0!important;top:0!important;width:100vw!important;height:100vh!important;max-width:none!important;max-height:none!important;z-index:2147483646!important;background:#000!important;margin:0!important;transform:none!important}' +
    '[data-kw-player] video{width:100%!important;height:100%!important;object-fit:contain!important}';
  var sheet = null;
  function style() {
    try { if (!sheet) { sheet = new CSSStyleSheet(); sheet.replaceSync(css); } if (document.adoptedStyleSheets.indexOf(sheet) < 0) document.adoptedStyleSheets = document.adoptedStyleSheets.concat([sheet]); }
    catch (x) { if (!document.getElementById('kw-player')) { var s = document.createElement('style'); s.id = 'kw-player'; s.textContent = css; (document.head || document.documentElement).appendChild(s); } }
  }
  function box(v) {
    var r = v.getBoundingClientRect(), best = v, p = v.parentElement;
    while (p && p !== document.body) { var q = p.getBoundingClientRect(); if (q.width <= r.width * 1.25 + 40 && q.height <= r.height * 1.6 + 80) best = p; else break; p = p.parentElement; }
    return best;
  }
  var marked = null;
  function apply() {
    var v = document.querySelector('video'); if (!v) return;
    if (!marked || !marked.isConnected || !marked.contains(v)) {
      if (v.getBoundingClientRect().width < 50) return;
      if (marked) marked.removeAttribute('data-kw-player');
      marked = box(v); marked.setAttribute('data-kw-player', '1');
      try { window.chrome.webview.postMessage('player:' + marked.tagName + '.' + (marked.className || '').toString().slice(0, 60)); } catch (e) {}
    }
    style();
  }
  setInterval(function () { apply(); var v = document.querySelector('video'); if (v && v.paused && !v.ended && !window.__kwPausedByUser) v.play().catch(function () {}); }, 1500);
  window.addEventListener('keydown', function (e) {
    var v = document.querySelector('video');
    if (e.key === 'Escape' || e.key === 'BrowserBack' || e.key === 'Backspace') { e.preventDefault(); e.stopPropagation(); window.chrome.webview.postMessage('home'); return; }
    if (!v) return;
    if (e.key === ' ' || e.key === 'Enter' || e.key === 'MediaPlayPause') { e.preventDefault(); e.stopPropagation(); if (v.paused) { window.__kwPausedByUser = false; v.play(); } else { window.__kwPausedByUser = true; v.pause(); } }
    else if (e.key === 'ArrowRight') { e.preventDefault(); e.stopPropagation(); v.currentTime = Math.min(v.duration || 1e9, v.currentTime + 10); }
    else if (e.key === 'ArrowLeft') { e.preventDefault(); e.stopPropagation(); v.currentTime = Math.max(0, v.currentTime - 10); }
  }, true);
})();";

    /// <summary>Show only the site's video player (see PlayerOnlyScript).</summary>
    public bool PlayerOnly { get; init; }

    public WebAppWindow(string url, string profileName, ForegroundKind kind, string? userAgent = null, bool videoOnly = false)
    {
        _url = url; _profile = profileName; Kind = kind; _userAgent = userAgent; _videoOnly = videoOnly;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized;
        Background = Brushes.Black; ShowInTaskbar = false; Title = "KwartoTV Web";
        Content = _web;
        Loaded += async (_, _) => await StartAsync();
        Closed += (_, _) => { try { _web.Dispose(); } catch { } };
    }

    private async Task StartAsync()
    {
        try
        {
            // YouTube may get extra switches (Settings → YouTube picture); its profile has its own browser, so they apply only there.
            var extra = Kind == ForegroundKind.YouTube ? " " + KwartoTV.Core.AppSettings.YouTubeBrowserArgs(YouTubeRenderMode) : "";
            var options = new CoreWebView2EnvironmentOptions(
                ("--autoplay-policy=no-user-gesture-required" + extra).Trim());
            var env = await CoreWebView2Environment.CreateAsync(null, AppPaths.Profile("webview-" + _profile), options);
            await _web.EnsureCoreWebView2Async(env);
            var core = _web.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            if (_userAgent is not null) core.Settings.UserAgent = _userAgent;
            // Pop-ups open in the same window, and only over https.
            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps) core.Navigate(e.Uri);
            };
            // Pages get the TV scripts and can talk to the app, so links stay on https too.
            core.NavigationStarting += (_, e) =>
            {
                if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && u.Scheme != Uri.UriSchemeHttps && u.Scheme != "about") e.Cancel = true;
            };
            // F1 inside the page returns to the KwartoTV home screen.
            await core.AddScriptToExecuteOnDocumentCreatedAsync(
                "window.addEventListener('keydown', e => { if (e.key === 'F1') { e.preventDefault(); window.chrome.webview.postMessage('home'); } }, true);");
            // The on-screen keyboard for text fields. YouTube TV has its own keyboard, so skip it there.
            if (Kind != ForegroundKind.YouTube) await core.AddScriptToExecuteOnDocumentCreatedAsync(WebTextTarget.PageScript);
            await core.AddScriptToExecuteOnDocumentCreatedAsync(NoForcedColorsScript);
            await core.AddScriptToExecuteOnDocumentCreatedAsync(IdleCursorScript);
            if (Kind == ForegroundKind.YouTube && YouTubeNoAv1) await core.AddScriptToExecuteOnDocumentCreatedAsync(NoAv1Script);
            // What the video does (play, pause, a jump, the speed), for the log: shows that each remote button worked.
            await core.AddScriptToExecuteOnDocumentCreatedAsync(@"(function () { if (window.__kwVid) return; window.__kwVid = 1;
  ['play', 'pause', 'seeked', 'ratechange'].forEach(function (t) { document.addEventListener(t, function (e) {
    var v = e.target; if (!v || v.tagName !== 'VIDEO' || !(v.duration > 1)) return;
    try { window.chrome.webview.postMessage('player:' + t + ' at ' + Math.round(v.currentTime) + 's' + (t === 'ratechange' ? ' x' + v.playbackRate : '')); } catch (x) { }
  }, true); }); })();");
            if (_videoOnly) await core.AddScriptToExecuteOnDocumentCreatedAsync(VideoOnlyScript);
            // YouTube's TV screens are one page: report its screen (the part after #) whenever it changes.
            if (Kind == ForegroundKind.YouTube) await core.AddScriptToExecuteOnDocumentCreatedAsync(
                "(function(){if(window.__kwRoute)return;window.__kwRoute=1;var last=null;function tell(){var h=(location.hash||'').split('?')[0];" +
                "if(h!==last){last=h;try{window.chrome.webview.postMessage('route:'+h);}catch(x){}}}window.addEventListener('hashchange',tell);setInterval(tell,700);tell();})();");
            // Netflix and other websites are made for a mouse: add TV-style remote navigation and make them bigger for the couch.
            if (Kind == ForegroundKind.Netflix) await core.AddScriptToExecuteOnDocumentCreatedAsync(NetflixControl.Script);
            if (PlayerOnly) await core.AddScriptToExecuteOnDocumentCreatedAsync(PlayerOnlyScript);
            else if (Kind is ForegroundKind.Netflix or ForegroundKind.Web)
            {
                await core.AddScriptToExecuteOnDocumentCreatedAsync(TvWebScript.Script);
                _web.ZoomFactor = 1.25;
            }
            core.NavigationCompleted += (_, _) => { try { Navigated?.Invoke(core.Source); } catch { } };
            core.WebMessageReceived += (_, e) =>
            {
                var msg = e.TryGetWebMessageAsString();
                if (msg == "home") Dispatcher.BeginInvoke(() => HomeRequested?.Invoke());
                else if (msg?.StartsWith("route:") == true) { var r = msg[6..]; Dispatcher.BeginInvoke(() => RouteChanged?.Invoke(r)); }
                else if (msg == "chup") Dispatcher.BeginInvoke(() => ChannelUp?.Invoke());
                else if (msg == "chdown") Dispatcher.BeginInvoke(() => ChannelDown?.Invoke());
                else if (msg?.StartsWith("tvfocus:") == true && _focusLogs++ < 400) AppPaths.LogLine("web highlight: " + msg[8..]);
                else if (msg?.StartsWith("player:") == true && _focusLogs++ < 400) AppPaths.LogLine("web player: " + msg[7..]);
                else if (msg?.StartsWith("netflix:now:") == true) { var j = msg[12..]; Dispatcher.BeginInvoke(() => NetflixNow?.Invoke(j)); }
                else if (msg?.StartsWith("netflix:episodes:") == true) { var j = msg[17..]; Dispatcher.BeginInvoke(() => NetflixEpisodes?.Invoke(j)); }
                else if (msg?.StartsWith("netflix:") == true) AppPaths.LogLine("netflix: " + msg[8..]);
                else if (msg?.StartsWith("textfocus") == true && Kind != ForegroundKind.YouTube)
                {
                    var kind = msg.Length > 10 ? msg[10..] : "";
                    Dispatcher.BeginInvoke(() => ShowKeyboard(kind));
                }
                else if (msg?.StartsWith("textstate:") == true)
                {
                    var state = msg[10..];
                    Dispatcher.BeginInvoke(() => _text?.Update(state));
                }
            };
            var start = _url;
            if (PendingSignIns.Remove(_profile, out var signIn))
            {
                // Signed in on the phone just before this window opened: use it and go straight to the home page.
                PutCookies(core, signIn.Domain, signIn.Cookies);
                if (!PlayerOnly) start = signIn.Home;
            }
            else if (SignInService is { } service && KwartoTV.Core.PhoneSignIn.Find(service) is { } svc)
            {
                // Not signed in to this service yet: offer the sign-in on the phone (much easier than on the TV).
                var have = await core.CookieManager.GetCookiesAsync("https://www." + svc.Domain);
                if (!have.Any(c => c.Name == svc.SessionCookie)) SignedOut?.Invoke(service);
            }
            core.Navigate(start);
            _web.Focus();
        }
        catch (Exception ex)
        {
            AppPaths.LogLine("webview: " + ex.Message);
            Failed?.Invoke(ex.Message);
        }
    }

    /// <summary>Opens the on-screen keyboard for the page's focused field. [kind] is what the page says the field is.</summary>
    private void ShowKeyboard(string kind)
    {
        if (_osk is not null || !IsVisible) return;
        var text = new WebTextTarget(_web, kind);
        // Recent entries are kept per kind of field (web addresses share them with KwartoTV's own link boxes); never for passwords.
        string? purpose = kind switch { "password" => null, "search" => "web-search", "email" => "web-email", "url" => "link", _ => "web-text" };
        string? title = kind switch { "password" => "Password", "search" => "Search", "email" => "E-mail or username", "url" => "Web address", _ => null };
        var osk = new OskWindow(text, purpose, title) { Owner = this };
        _osk = osk; _text = text;
        osk.Closing_ += () => { _osk = null; _text = null; Dispatcher.BeginInvoke(() => { Activate(); _web.Focus(); }); };
        osk.Closed += (_, _) => { _osk = null; _text = null; };
        osk.Show();
        text.Refresh();
    }

    /// <summary>Give the page keyboard focus again after the window is activated.</summary>
    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (_osk is null && _web.CoreWebView2 is not null) _web.Focus();
    }
}
