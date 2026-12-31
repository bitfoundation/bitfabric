using Microsoft.AspNetCore.OData.Query.Validator;
using Microsoft.OData;

namespace System.Linq;

public static class IQueryableExtensions
{
    extension<T>(IQueryable<T> source)
    {
        /// <summary>
        /// One page of <paramref name="source"/> and the count of every row that matches, for an action that takes
        /// <see cref="ODataQueryOptions{T}"/> instead of [EnableQuery]: <c>$filter</c> and <c>$orderby</c> apply first, the
        /// rows they leave are counted, then <c>$skip</c> and <c>$top</c> take the page.
        /// <para>
        /// The options are checked the way [EnableQuery] checks them, so a <c>$top</c> over the <c>maxTopValue</c> that
        /// <c>EnableQueryFeatures</c> sets in Program.Services.cs is refused with 400 Bad Request, and so is an option that isn't
        /// applied here, such as <c>$select</c>. A request without <c>$top</c> gets every matching row, the way a data grid's CSV
        /// and Excel export reads them.
        /// </para>
        /// </summary>
        /// <param name="ignoreQueryOptions">Options the action leaves out besides <c>$top</c> and <c>$skip</c>, such as <c>$orderby</c>.</param>
        public async Task<PagedResponse<T>> ToPagedResponse(ODataQueryOptions<T> odataQuery,
            CancellationToken cancellationToken,
            AllowedQueryOptions ignoreQueryOptions = AllowedQueryOptions.None)
        {
            try
            {
                odataQuery.Validate(new ODataValidationSettings
                {
                    AllowedQueryOptions = AllowedQueryOptions.Filter | AllowedQueryOptions.OrderBy | AllowedQueryOptions.Top | AllowedQueryOptions.Skip | AllowedQueryOptions.Count
                });
            }
            catch (ODataException exp)
            {
                throw new BadRequestException(exp.Message, exp);
            }

            var query = (IQueryable<T>)odataQuery.ApplyTo(source, ignoreQueryOptions | AllowedQueryOptions.Top | AllowedQueryOptions.Skip);

            var totalCount = await query.LongCountAsync(cancellationToken);

            query = query.SkipIf(odataQuery.Skip is not null, odataQuery.Skip?.Value)
                         .TakeIf(odataQuery.Top is not null, odataQuery.Top?.Value);

            return new PagedResponse<T>(await query.ToArrayAsync(cancellationToken), totalCount);
        }
    }
}
