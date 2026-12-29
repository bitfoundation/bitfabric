//+:cnd:noEmit
using System.Text.Json;
using System.Text.Json.Nodes;
using Boilerplate.Server.Api.Features.PersonalData;

namespace Boilerplate.Server.Api.Features.Chatbot;

//#if (multitenant == true)
/// <summary>What the user asked the team for from the AI chat, in every tenant, and the answers.</summary>
//#else
/// <summary>What the user asked the team for from the AI chat, and the answers.</summary>
//#endif
public partial class SupportRequestsPersonalDataSource : IPersonalDataSource
{
    [AutoInject] private AppDbContext dbContext = default!;

    public string Key => "supportRequests";

    public int Order => 65;

    public string Purpose => "Answering what you asked a person of our team for when the assistant couldn't help.";

    public string Retention => "For as long as the account exists, or until our team deletes the request.";

    public string? Notes => "Requests you sent without being signed in are not listed here: nothing records that they are yours.";

    public PersonalDataErasure Erasure => PersonalDataErasure.CascadeFromUser;

    public async Task<JsonNode?> Export(Guid userId, CancellationToken cancellationToken)
    {
        var requests = await dbContext.SupportRequests
            //#if (multitenant == true)
            .IgnoreQueryFilters()
            //#endif
            .Where(request => request.UserId == userId)
            .OrderBy(request => request.CreatedOn)
            .Select(request => new { request.Code, request.Summary, request.CreatedOn, request.Answer, request.AnsweredOn })
            .ToArrayAsync(cancellationToken);

        return JsonSerializer.SerializeToNode(requests, IPersonalDataSource.SerializerOptions);
    }
}
