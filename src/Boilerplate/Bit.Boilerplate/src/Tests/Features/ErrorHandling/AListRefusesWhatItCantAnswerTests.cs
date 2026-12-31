using System.Collections;
using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OData.Query;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Tests.Features.ErrorHandling;

[TestClass]
public class AListRefusesWhatItCantAnswerTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Every list either answers a query option or refuses it as the caller's mistake. A dto's member that no column fills
    /// carries [NotMapped], or a <c>$filter</c> or <c>$orderby</c> on it reaches the database, which can't compute it.
    /// </summary>
    [TestMethod]
    public async Task AList_Should_AnswerOrRefuseEveryQueryOption()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);
        await using var client = server.CreateAppClient();

        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(client, userId, cancellationToken);
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        List<string> problems = [];
        var lists = 0;

        foreach (var description in server.ApiApp.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>()
            .ApiDescriptionGroups.Items.SelectMany(group => group.Items).Where(description => description.HttpMethod == HttpMethod.Get.Method))
        {
            if (description.ActionDescriptor is not ControllerActionDescriptor { MethodInfo: var action }) continue;

            var (row, pagesItself) = RowOf(action);
            if (row is null) continue;

            lists++;
            var path = PathOf(description);

            // Not by a list, which has no order, nor by a row's version, which PostgreSQL has no order for.
            foreach (var member in row.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.PropertyType == typeof(string) || property.PropertyType.IsAssignableTo(typeof(IEnumerable)) is false)
                .Select(property => property.Name)
                .Where(name => name is not "Version"))
            {
                await Ask($"$orderby={member}");
                await Ask($"$filter={member} eq null");
            }

            foreach (var option in pagesItself ? ["$select=Version", "$apply=aggregate($count as Total)", "$skiptoken=a", "$search=a"] : Array.Empty<string>())
            {
                await Ask(option, refused: true);
            }

            async Task Ask(string query, bool refused = false)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"{path}?{query}");
                request.Options.Set(new HttpRequestOptionsKey<HttpStatusCode[]>(RequestOptionNames.AllowedStatusCodes), Enum.GetValues<HttpStatusCode>());
                using var response = await client.HttpClient.SendAsync(request, cancellationToken);

                if (response.StatusCode is not HttpStatusCode.BadRequest && (refused || response.StatusCode >= HttpStatusCode.InternalServerError))
                {
                    problems.Add($"{path}?{query} answers {(int)response.StatusCode}.");
                }
            }
        }

        Assert.IsGreaterThan(5, lists, "The api's lists weren't found.");
        Assert.IsEmpty(problems, string.Join(Environment.NewLine, problems));
    }

    private static (Type? Row, bool PagesItself) RowOf(MethodInfo action)
    {
        var options = action.GetParameters().Select(parameter => parameter.ParameterType)
            .FirstOrDefault(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ODataQueryOptions<>));

        if (options is not null)
            return (options.GetGenericArguments()[0], true);

        if (action.GetCustomAttribute<EnableQueryAttribute>() is null)
            return default;

        var answer = action.ReturnType;
        while (answer.IsGenericType && answer.GetGenericTypeDefinition() != typeof(IQueryable<>))
        {
            answer = answer.GetGenericArguments()[0];
        }

        return (answer.IsGenericType ? answer.GetGenericArguments()[0] : answer, false);
    }

    private static string PathOf(ApiDescription description)
    {
        var path = description.RelativePath!;

        foreach (var parameter in description.ParameterDescriptions)
        {
            var value = parameter.Type == typeof(Guid) ? Guid.NewGuid().ToString()
                : parameter.Type == typeof(int) ? "1"
                : parameter.Type?.IsEnum is true ? Enum.GetNames(parameter.Type)[0]
                : parameter.Name.Contains("version", StringComparison.OrdinalIgnoreCase) || parameter.Name is "v" ? "1"
                : "a";

            path = path.Replace($"{{{parameter.Name}}}", value, StringComparison.Ordinal);
        }

        return path;
    }
}
