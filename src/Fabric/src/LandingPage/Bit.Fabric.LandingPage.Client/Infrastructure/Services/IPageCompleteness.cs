namespace Bit.Fabric.LandingPage.Client.Infrastructure.Services;

/// <summary>
/// How a page being prerendered says that something it should show is missing, such as release notes the api didn't answer
/// with, so that no cache keeps it (See <see cref="LandingResponseCacheAttribute"/>). Only the landing server keeps pages.
/// </summary>
public interface IPageCompleteness
{
    void MarkIncomplete();
}

/// <summary>The browser's <see cref="IPageCompleteness"/>, where nothing is kept.</summary>
public class NoPageCompleteness : IPageCompleteness
{
    public void MarkIncomplete() { }
}
