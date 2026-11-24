// Headless tests for the app's views — no real terminal, no Application.Init.
//
// Terminal.Gui v2 views can be constructed and exercised in-process: build the view,
// trigger a command (e.g. Command.Accept), and assert on the resulting state. This is the
// fast red-green loop for an AI agent — you do NOT need a PTY to test view *logic*.
// (To verify *visuals*, run the app under a PTY recorder; see AGENTS.md.)

using Terminal.Gui.App;
using Terminal.Gui.Input; // Command
using Terminal.Gui.ViewBase; // View
using Terminal.Gui.Views; // Label, Button
using Xunit;

// TODO Fix Tests
// Move to NUnit/NSubstitue
// TODO look at using: aws ssologout --profile <profile> to test the authentication flow
public class MainWindowTests
{
    //[Fact]
    // public void TestFocusBehavior()
    // {
    //     using var app = Application.Create();
    //     app.Init();
    //
    //     using MainWindow window = new();
    //
    //     var listView = Descendants(window).OfType<ListView>().Single();
    //
    //     View container = listView.SuperView;
    //     View content = container.SuperView;
    //
    //     content.CanFocus = true;
    //     container.CanFocus = true;
    //
    //     System.Console.WriteLine($"window.HasFocus = {window.HasFocus}");
    //     window.HasFocus = true;
    //
    //     System.Console.WriteLine($"window.Focused = {window.Focused?.GetType().Name}");
    //
    //     bool advanced = window.AdvanceFocus(NavigationDirection.Forward, null);
    //     System.Console.WriteLine($"AdvanceFocus returned {advanced}, window.Focused = {window.Focused?.GetType().Name}");
    //
    //     while (window.Focused != null)
    //     {
    //         var f = window.Focused;
    //         System.Console.WriteLine($"Currently Focused: {f.GetType().Name} (Id: '{f.Id}')");
    //         bool next = window.AdvanceFocus(NavigationDirection.Forward, null);
    //         if (!next || window.Focused == f) break;
    //     }
    // }
    //
    // private static void PrintTree(View view, int depth)
    // {
    //     string indent = new string(' ', depth * 2);
    //     System.Console.WriteLine($"{indent}- {view.GetType().Name} (Id: '{view.Id}', CanFocus: {view.CanFocus}, HasFocus: {view.HasFocus}, Focused: {view.Focused})");
    //     foreach (var sub in view.SubViews)
    //     {
    //         PrintTree(sub, depth + 1);
    //     }
    // }
    //
    // [Fact]
    // public void Increment_button_increments_the_count()
    // {
    //     using MainWindow window = new();
    //
    //     Label count = FindFirst<Label>(window, l => l.Text.StartsWith("Count:"));
    //     Button increment = FindFirst<Button>(window, b => b.Text.Contains("Increment"));
    //
    //     Assert.Equal("Count: 0", count.Text);
    //
    //     // Activate the button as if the user pressed it (Enter/click/hotkey all map to Accept).
    //     increment.InvokeCommand(Command.Accept);
    //
    //     Assert.Equal("Count: 1", count.Text);
    // }
    //
    // // Walk the view tree (SubView/SuperView) to find a view matching a predicate.
    // private static T FindFirst<T>(View root, System.Func<T, bool> match) where T : View
    // {
    //     foreach (View view in Descendants(root))
    //     {
    //         if (view is T typed && match(typed))
    //         {
    //             return typed;
    //         }
    //     }
    //
    //     throw new Xunit.Sdk.XunitException($"No {typeof(T).Name} matched the predicate.");
    // }
    //
    // private static System.Collections.Generic.IEnumerable<View> Descendants(View view)
    // {
    //     foreach (View child in view.SubViews)
    //     {
    //         yield return child;
    //
    //         foreach (View descendant in Descendants(child))
    //         {
    //             yield return descendant;
    //         }
    //     }
    // }
}
