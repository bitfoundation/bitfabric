# How the app calls the api

An interface in this project describes a controller, and Bit.SourceGenerators writes the client that calls it. A component injects the interface and calls its methods:

```csharp
[AutoInject] private IUserController userController = default!;
```

While a page is prerendered, the answers are kept for the browser, so a page needs no `PersistentComponentState` or `[PersistentState]` of its own.

## Adding an endpoint

1. **The interface**, next to its DTOs: `[Route("api/v1/[controller]/[action]/")] public interface IUserController : IAppController`. A method takes a `CancellationToken` and has the verb and the parameters of its address: `[HttpGet("{id}")]` for a part of the path, `[HttpGet("{?from,to}")]` for the query string.
2. **`[AuthorizedApi]`** on the interface, or on the methods that need a signed-in user. Without it, a call with an expired token first goes to the server, gets a 401 and is sent again.
3. **The controller**, in Server.Api: `public partial class UserController : AppControllerBase, IUserController`. Implementing the interface makes the build fail when a method is missing, but not when the verb or the address differs: that answers 404 or 405.
4. **Who may call it**: `[Authorize(Policy = AppFeatures...)]` or `[AllowAnonymous]` on the controller or the action, and `[ApiVersion(1)]` on the controller.
5. **JSON**: a `[JsonSerializable]` line for every type a method takes or returns, `List<T>` and `PagedResponse<T>` included, in `AppJsonContext`, or in `IdentityJsonContext` for identity's. `EveryCallFindsItsJsonTypesTests` fails without it.
6. **A refusal** is a `BadRequestException`, a `ResourceNotFoundException` or another `RestException`: the client throws the same exception again, with its message translated.

A method the server can't write the same way, such as `Refresh`, which returns an `ActionResult`, or a list that takes `ODataQueryOptions`, ends with `=> default!` in the interface, so the controller builds without it:

```csharp
[HttpPost]
Task<TokenResponseDto> Refresh(RefreshTokenRequestDto request, CancellationToken cancellationToken) => default!;
```

## Asking for a page, a filter or an order

`WithQuery` adds to a call's query string, and `ODataQuery` writes OData's options:

```csharp
await userManagementController.WithQuery(new ODataQuery { Top = 10, Skip = 20, OrderBy = nameof(UserDto.FullName) }).GetUsers(CurrentCancellationToken);
```

`src/Server/Boilerplate.Server.Api/Features/Mappers.md` says how the server answers it.

## Calling something else

`IMinimalApiSampleController` calls a minimal API, which has no controller to implement the interface, and reads the answer as a `JsonElement`. `IStatisticsController.GetGitHubStats` calls GitHub from the client: an absolute `[Route]`, and `[ExternalApi]`, so it carries no access token and none of the app's headers. A failure still arrives as one of the app's exceptions.
