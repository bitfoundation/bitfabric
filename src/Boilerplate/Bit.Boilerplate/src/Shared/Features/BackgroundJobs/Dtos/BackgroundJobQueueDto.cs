namespace Boilerplate.Shared.Features.BackgroundJobs.Dtos;

public partial class BackgroundJobQueueDto
{
    public string Name { get; set; } = default!;

    /// <summary>The jobs waiting in it.</summary>
    public long Length { get; set; }

    /// <summary>The jobs a worker took from it and hasn't finished.</summary>
    public long Fetched { get; set; }
}
