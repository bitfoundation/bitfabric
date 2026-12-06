using System.Runtime.CompilerServices;
using Microsoft.JSInterop;
using Boilerplate.Server.Web.Infrastructure.Services;

namespace Boilerplate.Tests.Features.ErrorHandling;

/// <summary>
/// A Blazor Server circuit whose browser tab was closed or reloaded can no longer reach its JavaScript, and every call
/// still under way fails with JSDisconnectedException. That is the page going away, not an error: it is neither logged
/// nor shown.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class IgnoredExceptionTests
{
    /// <summary>IgnoreException reads nothing the handler is given, so it runs on one built without its services.</summary>
    private static readonly ClientExceptionHandlerBase handler = (ClientExceptionHandlerBase)RuntimeHelpers.GetUninitializedObject(typeof(WebServerExceptionHandler));

    [TestMethod]
    public void ACircuitWhoseTabIsGone_Should_NotReportItsJavaScriptCalls()
    {
        Assert.IsTrue(handler.IgnoreException(new JSDisconnectedException("JavaScript interop calls cannot be issued at this time.")));
        Assert.IsTrue(handler.IgnoreException(new InvalidOperationException("The page could not be rendered.", new JSDisconnectedException("JavaScript interop calls cannot be issued at this time."))),
            "Wrapped in another exception, it is still the page going away.");
    }

    [TestMethod]
    public void AnUnexpectedError_Should_StillBeReported()
    {
        Assert.IsFalse(handler.IgnoreException(new JSException("A script failed.")), "A script that fails in a page still open is an error.");
    }
}
