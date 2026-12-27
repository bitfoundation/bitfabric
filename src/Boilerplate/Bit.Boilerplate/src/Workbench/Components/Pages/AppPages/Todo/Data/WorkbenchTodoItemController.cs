using Boilerplate.Shared.Features.Todo;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Todo.Data;

/// <summary>
/// The stand-in for the app's <see cref="ITodoItemController"/>: a sample list, some of it done. What a view adds,
/// checks, renames or deletes stays there.
/// </summary>
public sealed class WorkbenchTodoItemController(WorkbenchScenarioState scenarioState)
    : WorkbenchQueryStandIn(scenarioState, "todo"), ITodoItemController
{
    private readonly List<TodoItemDto> items = WorkbenchSampleRows.Of(scenarioState.Scenario,
        few:
        [
            Item(1, "Order the new brochures", isDone: false, hoursAgo: 2),
            Item(2, "Call the Model Y buyer back", isDone: false, hoursAgo: 5),
            Item(3, "Send the March invoices", isDone: true, hoursAgo: 26),
            Item(4, "Book the showroom photos", isDone: false, hoursAgo: 49),
            Item(5, "Renew the domain", isDone: true, hoursAgo: 120)
        ],
        more: number => Item(number,
            $"Call customer {number:0000}" + (number % 10 is 0 ? " about the delivery date, the color, the winter tires and the papers that are still missing for the registration" : null),
            isDone: number % 3 is 0,
            hoursAgo: number));

    public Task<List<TodoItemDto>> Get(CancellationToken cancellationToken)
        => Load("list", () => Paged(items).Items.ToList(), () => Paged(items).Items.ToList(), cancellationToken);

    public Task<TodoItemDto> Get(string id, CancellationToken cancellationToken)
        => Load("one", () => items.Single(item => item.Id == id), () => items.Single(item => item.Id == id), cancellationToken);

    public Task<TodoItemDto> Create(TodoItemDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var created = Copy(dto);
            created.UpdatedAt = DateTimeOffset.Now;
            items.Insert(0, created);
            return created;
        }, cancellationToken);

    public Task<TodoItemDto> Update(TodoItemDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var updated = Copy(dto);
            updated.UpdatedAt = DateTimeOffset.Now;
            items[items.FindIndex(item => item.Id == dto.Id)] = updated;
            return updated;
        }, cancellationToken);

    public Task Delete(string id, CancellationToken cancellationToken)
        => Save(() => items.RemoveAll(item => item.Id == id), cancellationToken);

    private static TodoItemDto Item(int number, string title, bool isDone, int hoursAgo) => new()
    {
        Id = new Guid(number, 0, 0, [0, 0, 0, 0, 0, 0, 0, 5]).ToString(),
        Title = title,
        IsDone = isDone,
        UpdatedAt = DateTimeOffset.Now.AddHours(-hoursAgo)
    };
}
