using System.Collections.ObjectModel;
using Burrow.Startup.Models;

namespace Burrow.Startup.Helpers;

public static class MappingExtensions
{
    public static ObservableCollection<string> ConvertToObservableCollection(this IEnumerable<string> items)
    {
        return new ObservableCollection<string>(items);
    }
    
    public static string ConvertListToString(IList<string> items)
    {
        return string.Join(", ", items);
    }
    
}