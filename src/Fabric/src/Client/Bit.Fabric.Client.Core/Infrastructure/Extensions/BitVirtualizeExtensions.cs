namespace Bit.BlazorUI;

public static class BitVirtualizeExtensions
{
    extension<TItem>(BitVirtualize<TItem> list)
    {
        /// <summary>Reloads the list, a second time when <paramref name="itemCount"/> grew, as BitVirtualize reloads only as many rows as it had.</summary>
        public async Task RefreshDataAsync(Func<long?> itemCount)
        {
            var countBefore = itemCount();

            await list.RefreshDataAsync();

            if (itemCount() > countBefore)
            {
                await list.RefreshDataAsync();
            }
        }
    }
}
