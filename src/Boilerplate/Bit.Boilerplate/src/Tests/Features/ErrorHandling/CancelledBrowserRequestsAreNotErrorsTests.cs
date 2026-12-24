using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.JavaScript;
using Boilerplate.Client.Web.Infrastructure.Services;

namespace Boilerplate.Tests.Features.ErrorHandling;

[TestClass]
public class CancelledBrowserRequestsAreNotErrorsTests
{
    /// <summary>
    /// A request the .NET runtime cancels in the browser can fail a task nothing awaits, under either of the names the
    /// runtime rejects its promise with. Reported, it was a critical log entry, and in development an error message, for a
    /// user who only moved on. A request that really failed is still reported.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow("Error: OperationCanceledException", true)]
    [DataRow("AbortError", true)]
    [DataRow("AbortError: The user aborted a request.", true)]
    [DataRow("TypeError: Failed to fetch", false)]
    public void ARequestCancelledInTheBrowser_Should_NotBeReported(string message, bool isIgnored)
    {
        var handler = A.Fake<WebClientExceptionHandler>(options => options.CallsBaseMethods());

        Assert.AreEqual(isIgnored, handler.IgnoreException(new AggregateException(BrowserException(message))));
    }

    /// <summary>JSException's constructor throws outside a browser.</summary>
    private static JSException BrowserException(string message)
    {
        var exception = (JSException)RuntimeHelpers.GetUninitializedObject(typeof(JSException));
        typeof(Exception).GetField("_message", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(exception, message);
        return exception;
    }
}
