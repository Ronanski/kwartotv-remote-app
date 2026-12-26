using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KwartoTV.App.Ui;

namespace KwartoTV.App.Views;

public abstract class PageBase : UserControl
{
    protected readonly MainWindow Shell;
    protected readonly ScrollViewer Scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    // The page margins are on the content, not the scroller's padding: a scroller cuts at its padding, which cut the
    // outline of a selected card or button at the page's edge.
    protected readonly StackPanel Body = new() { Margin = new Thickness(UiKit.PageX, 0, UiKit.PageX, 64) };

    protected PageBase(MainWindow shell)
    {
        Shell = shell;
        Scroll.Content = Body;
        SmoothScroll.Attach(Body);
        Content = Scroll;
        Loaded += (_, _) => Refresh();
    }

    /// <summary>Rebuild the page from current data. Called when channels or settings change.</summary>
    public abstract void Refresh();

    public void FocusFirst() => MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

    /// <summary>Back on this page from something it opened: the page may put the selection back where it was.</summary>
    public virtual void FocusFirstOrLast() => FocusFirst();

    /// <summary>Rebuild but keep the user roughly where they were.</summary>
    protected void Rebuild(Action build)
    {
        var offset = Scroll.VerticalOffset;
        var focusedIndex = FocusIndex();
        var focusedKey = Keyboard.FocusedElement is Button { Tag: string k } fb && IsAncestorOf(fb) ? k : null;
        Body.Children.Clear();
        build();
        UpdateLayout();
        Scroll.ScrollToVerticalOffset(offset);
        RestoreFocus(focusedIndex, focusedKey);
    }

    private int FocusIndex() => Keyboard.FocusedElement is Button b ? AllButtons().ToList().IndexOf(b) : -1;

    private void RestoreFocus(int index, string? key)
    {
        // Only when this page is what the user is looking at: a refresh in the background (new channel checks, downloads)
        // must never take the keyboard away from the player, a web app or a dialog.
        if (Window.GetWindow(this) is not { IsActive: true } || Shell.DialogOpen) return;
        var all = AllButtons().ToList();
        if (all.Count == 0 || index < 0) return;
        // The same card again (cards move when channels are added or hidden), the one nearest to where the selection was;
        // otherwise whatever is now at that place.
        var same = key is null ? null : all.Select((b, i) => (b, i)).Where(x => Equals(x.b.Tag, key)).OrderBy(x => Math.Abs(x.i - index)).Select(x => x.b).FirstOrDefault();
        (same ?? all[Math.Min(index, all.Count - 1)]).Focus();
    }

    protected IEnumerable<Button> AllButtons()
    {
        var stack = new Stack<DependencyObject>(); stack.Push(Body);
        var list = new List<Button>();
        while (stack.Count > 0)
        {
            var o = stack.Pop();
            if (o is Button b) list.Add(b);
            var n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(o);
            for (int i = n - 1; i >= 0; i--) stack.Push(System.Windows.Media.VisualTreeHelper.GetChild(o, i));
        }
        return list;
    }
}
