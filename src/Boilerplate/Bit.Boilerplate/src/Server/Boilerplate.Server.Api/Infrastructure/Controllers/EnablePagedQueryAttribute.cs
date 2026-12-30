namespace Boilerplate.Server.Api.Infrastructure.Controllers;

/// <summary>
/// [EnableQuery] for a public list: a request without $top gets the first <see cref="EnableQueryAttribute.PageSize"/> rows.
/// EnableQuery would page every expanded list too, so the database would number all rows of that list's table, and the list
/// would lose its order.
/// </summary>
public class EnablePagedQueryAttribute : EnableQueryAttribute
{
    public EnablePagedQueryAttribute() => PageSize = 100;

    public override IQueryable ApplyQuery(IQueryable queryable, ODataQueryOptions queryOptions)
    {
        ODataQuerySettings settings = new() { EnsureStableOrdering = EnsureStableOrdering };

        if (queryOptions.Top is not null)
            return queryOptions.ApplyTo(queryable, settings);

        if (EnsureStableOrdering && queryOptions.OrderBy is null)
            queryable = queryOptions.GenerateStableOrder().ApplyTo(queryable, settings);

        return Queryable.Take((dynamic)queryOptions.ApplyTo(queryable, settings), PageSize);
    }
}
