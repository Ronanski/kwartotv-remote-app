using KwartoTV.Core;

namespace KwartoTV.App.Ui;

/// <summary>
/// YouTube's search screen as a text box for the phone: YouTube on the TV has its own on-screen keyboard, so the
/// phone's keyboard opens instead, and Search (Go) opens YouTube's results for the words typed there.
/// </summary>
public sealed class YouTubeSearchTarget : ITextTarget
{
    private readonly Action<string> _search;
    private string _text = "";

    /// <param name="search">Opens YouTube's results for the words.</param>
    public YouTubeSearchTarget(Action<string> search) => _search = search;

    public event Action? Changed;
    public string Text => _text;
    public int Caret => _text.Length;
    public bool Secret => false;
    public bool CanSubmit => true;

    public void Insert(string text) { _text = (_text + text).Length <= AppSearch.MaxQuery ? _text + text : (_text + text)[..AppSearch.MaxQuery]; Changed?.Invoke(); }
    public void Backspace() { if (_text.Length > 0) { _text = _text[..^1]; Changed?.Invoke(); } }
    public void Clear() { _text = ""; Changed?.Invoke(); }
    public void MoveCaret(int delta) { }
    public void Submit() { var q = _text.Trim(); if (AppSearch.IsQuery(q)) _search(q); }
}
