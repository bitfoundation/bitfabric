using Boilerplate.Shared.Features.Todo;

namespace Boilerplate.Server.Api.Features.Todo;

[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]"),
    Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),
    Authorize(Policy = AppFeatures.Todo.Todo_Manage_Self)]
public partial class TodoItemController : AppControllerBase, ITodoItemController
{
    [HttpGet, EnableQuery]
    public IQueryable<TodoItemDto> Get()
    {
        var userId = User.GetUserId();

        return DbContext.TodoItems
            .Where(t => t.UserId == userId)
            .Project();
    }

    [HttpGet]
    public async Task<PagedResponse<TodoItemDto>> GetTodoItems(ODataQueryOptions<TodoItemDto> odataQuery, CancellationToken cancellationToken)
    {
        return await Get().ToPagedResponse(odataQuery, cancellationToken);
    }

    [HttpGet("{id}")]
    public async Task<TodoItemDto> Get(string id, CancellationToken cancellationToken)
    {
        var dto = await Get().FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ToDoItemCouldNotBeFound)]);

        return dto;
    }

    [HttpPost]
    public async Task<TodoItemDto> Create(TodoItemDto dto, CancellationToken cancellationToken)
    {
        var entityToAdd = dto.Map();

        entityToAdd.UserId = User.GetUserId();

        entityToAdd.UpdatedAt = TimeProvider.GetUtcNow();

        await DbContext.TodoItems.AddAsync(entityToAdd, cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        return entityToAdd.Map();
    }

    [HttpPut]
    public async Task<TodoItemDto> Update(TodoItemDto dto, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var entityToUpdate = await DbContext.TodoItems.FirstOrDefaultAsync(t => t.Id == dto.Id && t.UserId == userId, cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ToDoItemCouldNotBeFound)]);

        dto.Patch(entityToUpdate);

        await DbContext.SaveChangesAsync(cancellationToken);

        return entityToUpdate.Map();
    }

    [HttpDelete("{id}")]
    public async Task Delete(string id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        // The UserId term is what scopes the delete to the caller. One statement straight in the database is enough, as a to-do
        // is its owner's alone and isn't recorded. An entity that is recorded, or whose delete is refused on an old copy, is
        // deleted as CategoryController.Delete does.
        if (await DbContext.TodoItems
            .Where(t => t.Id == id && t.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken) == 0)
        {
            throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ToDoItemCouldNotBeFound)]);
        }
    }
}

