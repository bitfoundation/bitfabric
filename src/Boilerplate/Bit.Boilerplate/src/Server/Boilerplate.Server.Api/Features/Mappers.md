Mapperly writes the code that copies an entity to a DTO and back. Each feature has one static partial mapper, whose methods the controllers call:

- `Project` turns a query of entities into a query of DTOs, so the database reads only the columns the DTO has. Lists use it.
- `Map` copies one object the server already holds: an entity to the DTO it answers with, or a new DTO to the entity it saves.
- `Patch` copies a DTO onto an entity the server has just read, for an update. The ones in the Shared project, from a DTO to a DTO, put the server's answer into the object a form is bound to.

Members are matched by name. RMG012 and RMG020, the warnings about a member without a match, are off, so a renamed one stays empty silently: name the pair with `[MapProperty]`. `[MapperIgnoreTarget]` says that a member is left out on purpose, and what fills it instead.

A list answers in one of two ways:

- **A list with a pager**: the action takes `ODataQueryOptions<TDto>` and returns `ToPagedResponse`, which applies `$filter` and `$orderby`, counts the rows that are left and reads the page `$skip` and `$top` ask for.
- **Any other list**: `[EnableQuery]` on an action that returns `IQueryable<TDto>`. Without `$top` it answers every row, so a list anyone may call also has a largest page: `[EnableQuery(PageSize = 100)]`.

`$filter` and `$orderby` run in the database. A DTO's member that no column fills carries `[NotMapped]`, and a query that names it is refused.

Mapperly's documentation: https://mapperly.riok.app/docs/intro/
