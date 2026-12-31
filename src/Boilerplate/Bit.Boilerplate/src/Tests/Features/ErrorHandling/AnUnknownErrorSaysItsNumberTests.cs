using Bit.BlazorUI;
using Boilerplate.Tests.Features.Diagnostics;
using Bunit;
using Microsoft.Extensions.Hosting;

namespace Boilerplate.Tests.Features.ErrorHandling;

// DoNotParallelize: what an error shows depends on the environment, which is one for the whole process.
[TestClass, DoNotParallelize]
public class AnUnknownErrorSaysItsNumberTests
{
    /// <summary>Support finds the server's log entry with the number the user reads in the box.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task AnUnknownError_Should_SayItsNumber()
    {
        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { });
        var environment = AppEnvironment.Current;

        try
        {
            AppEnvironment.Set(Environments.Production);

            var boxes = ctx.Render<BitModalContainer>();
            var exceptionHandler = ctx.Services.GetRequiredService<ClientExceptionHandlerBase>();

            exceptionHandler.Handle(new UnknownException().WithData("RequestId", "0HN7ABCDEF:00000001"));
            await boxes.WaitForAssertionAsync(() => Assert.Contains("0HN7ABCDEF:00000001", boxes.Markup));

            var localizer = ctx.Services.GetRequiredService<IStringLocalizer<AppStrings>>();
            Assert.Contains(localizer[nameof(AppStrings.UnknownException)].Value, boxes.Markup);
        }
        finally
        {
            AppEnvironment.Set(environment);
        }
    }
}
