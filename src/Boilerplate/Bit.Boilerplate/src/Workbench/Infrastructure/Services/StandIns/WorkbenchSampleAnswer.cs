using System.Runtime.CompilerServices;

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>A sample answer of a chat, written out the way a model writes.</summary>
public static class WorkbenchSampleAnswer
{
    public static async IAsyncEnumerable<BitAiTextDeltaEvent> Stream(string answer, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Delay(700, cancellationToken);

        for (var index = 0; index < answer.Length;)
        {
            var length = Math.Min(answer.Length - index, Random.Shared.Next(2, 7));
            yield return new(answer.Substring(index, length));
            index += length;
            await Task.Delay(Random.Shared.Next(10, 28), cancellationToken);
        }
    }
}
