using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Identity;

[TestClass, TestCategory(TestCategories.Android), DoNotParallelize, Retry(2)]
public partial class AndroidAppWebOtpTests : WebOtpTestsBase
{
    protected override IAppOpener AppOpener => new AndroidAppOpener();
}
