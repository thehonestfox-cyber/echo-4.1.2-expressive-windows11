namespace Echo.Core.Helpers;

/// <summary>Mirror of common/helpers/PagedData.kt (Single/Continuous/Suspend/Concat).</summary>
public sealed record Page<T>(IReadOnlyList<T> Data, string? Continuation = null);

public abstract class PagedData<T>
{
    public abstract Task<Page<T>> LoadPage(string? continuation);
    public abstract Task<IReadOnlyList<T>> LoadAll();

    public sealed class Single(Func<Task<IReadOnlyList<T>>> loader) : PagedData<T>
    {
        public override async Task<Page<T>> LoadPage(string? continuation) =>
            new(await loader());
        public override Task<IReadOnlyList<T>> LoadAll() => loader();
    }

    public sealed class Continuous(Func<string?, Task<Page<T>>> loader) : PagedData<T>
    {
        public override Task<Page<T>> LoadPage(string? continuation) => loader(continuation);
        public override async Task<IReadOnlyList<T>> LoadAll()
        {
            var all = new List<T>();
            string? cont = null;
            do
            {
                var page = await loader(cont);
                all.AddRange(page.Data);
                cont = page.Continuation;
            } while (cont is not null);
            return all;
        }
    }

    public sealed class SuspendWith<TItem>(Func<Task<IReadOnlyList<TItem>>> loader) : PagedData<TItem>
    {
        public override async Task<Page<TItem>> LoadPage(string? continuation) =>
            new(await loader());
        public override Task<IReadOnlyList<TItem>> LoadAll() => loader();
    }

    public static PagedData<T> Concat(params PagedData<T>[] parts) => new ConcatData(parts);

    private sealed class ConcatData(IReadOnlyList<PagedData<T>> parts) : PagedData<T>
    {
        public override async Task<Page<T>> LoadPage(string? continuation)
        {
            var all = new List<T>();
            foreach (var p in parts) all.AddRange((await p.LoadAll()).ToList());
            return new Page<T>(all);
        }
        public override async Task<IReadOnlyList<T>> LoadAll()
        {
            var all = new List<T>();
            foreach (var p in parts) all.AddRange(await p.LoadAll());
            return all;
        }
    }

    public static PagedData<T> Empty() => new Single(() => Task.FromResult<IReadOnlyList<T>>(Array.Empty<T>()));
}
