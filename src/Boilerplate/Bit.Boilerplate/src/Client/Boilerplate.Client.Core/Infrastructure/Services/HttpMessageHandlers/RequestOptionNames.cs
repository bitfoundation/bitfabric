namespace Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

/// <summary>
/// What the message handlers know of a request. The client Bit.SourceGenerators writes sets the controller, the action and
/// the types, <see cref="LoggingDelegatingHandler"/> sets <see cref="LogLevel"/> and <see cref="LogScopeData"/>, and a caller
/// that expects other status codes than a success sets <see cref="AllowedStatusCodes"/>.
/// </summary>
public partial class RequestOptionNames
{
    public const string LogLevel = nameof(LogLevel);
    public const string ActionName = nameof(ActionName);
    public const string RequestType = nameof(RequestType);
    public const string ResponseType = nameof(ResponseType);
    public const string LogScopeData = nameof(LogScopeData);
    public const string IControllerType = nameof(IControllerType);
    public const string ActionParametersInfo = nameof(ActionParametersInfo);
    public const string AllowedStatusCodes = nameof(AllowedStatusCodes);
}
