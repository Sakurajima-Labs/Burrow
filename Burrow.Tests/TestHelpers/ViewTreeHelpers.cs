using Terminal.Gui.ViewBase;

namespace Burrow.Tests.TestHelpers;

internal static class ViewTreeHelpers
{
    public static IEnumerable<View> Descendants(View root)
    {
        foreach (var child in root.SubViews)
        {
            yield return child;

            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    public static T FindFirst<T>(View root, Func<T, bool>? predicate = null) where T : View
    {
        foreach (var view in Descendants(root))
        {
            if (view is T typed && (predicate == null || predicate(typed)))
            {
                return typed;
            }
        }

        throw new AssertionException($"No descendant of type {typeof(T).Name} matched the predicate.");
    }

    public static List<T> FindAll<T>(View root, Func<T, bool>? predicate = null) where T : View
    {
        return Descendants(root)
            .OfType<T>()
            .Where(v => predicate == null || predicate(v))
            .ToList();
    }
}
