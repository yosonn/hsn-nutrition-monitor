using System.Linq.Expressions;

namespace WEB_HSN.Extensions;

public static class QueryableExtension
{
    public static IQueryable<TSource> WhereIf<TSource>(this IQueryable<TSource> queryable, bool condition, Expression<Func<TSource, bool>> predicate)
        => condition ? queryable.Where(predicate) : queryable;

    public static IEnumerable<TSource> WhereIf<TSource>(this IEnumerable<TSource> enumerable, bool condition, Func<TSource, bool> predicate)
        => condition ? enumerable.Where(predicate) : enumerable;
}
