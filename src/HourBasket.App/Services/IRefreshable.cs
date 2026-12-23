using System.Collections.ObjectModel;

namespace HourBasket.App.Services;

/// <summary>A page that can load its data again while it is open.</summary>
public interface IRefreshable
{
    Task RefreshAsync();
}

public static class CollectionExtensions
{
    /// <summary>Replaces only the rows that changed, so a list keeps its scroll position.</summary>
    public static void UpdateTo<T>(this ObservableCollection<T> collection, IReadOnlyList<T> items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (i >= collection.Count)
            {
                collection.Add(items[i]);
            }
            else if (!Equals(collection[i], items[i]))
            {
                collection[i] = items[i];
            }
        }

        while (collection.Count > items.Count)
        {
            collection.RemoveAt(collection.Count - 1);
        }
    }
}
