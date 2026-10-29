namespace WebAppBuilder.Designer.Core.Extensions
{
    internal static class EnumerableExtensions
    {
        internal static IEnumerable<T> WhereNotNull<T>(this IEnumerable<T?> source) where T : class => source.OfType<T>();
    }
}
