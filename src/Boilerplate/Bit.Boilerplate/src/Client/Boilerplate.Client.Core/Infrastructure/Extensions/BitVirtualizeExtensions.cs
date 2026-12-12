namespace Bit.BlazorUI;

public static class BitVirtualizeExtensions
{
    extension<TItem>(BitVirtualize<TItem> list)
    {
        /// <summary>Reloads the list from its first row, as a new search does.</summary>
        public async Task RefreshFromStartAsync()
        {
            await list.ScrollToStartAsync();
            await list.RefreshDataAsync();
        }
    }
}
