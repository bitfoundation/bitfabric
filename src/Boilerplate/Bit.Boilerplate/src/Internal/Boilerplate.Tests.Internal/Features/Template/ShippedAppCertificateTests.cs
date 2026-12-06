using System.Security.Cryptography.X509Certificates;
using Boilerplate.Server.Api.Infrastructure.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Boilerplate.Tests.Internal.Features.Template;

[TestClass, TestCategory(TestCategories.Template)]
public class ShippedAppCertificateTests
{
    /// <summary>
    /// The template's development AppCertificate must be renewed before generated projects report it (See AppCertificate.md).
    /// </summary>
    [TestMethod]
    public void ShippedAppCertificate_Should_NotBeCloseToExpiry()
    {
        var serverApi = Path.Combine(TemplateTree.Root, "src", "Server", "Boilerplate.Server.Api");

        using var certificate = X509Certificate2.CreateFromPemFile(Path.Combine(serverApi, "AppCertificate.crt"), Path.Combine(serverApi, "AppCertificate.key"));

        var result = AppCertificateHealthCheck.Check(certificate, DateTimeOffset.UtcNow);

        Assert.AreEqual(HealthStatus.Healthy, result.Status, $"{result.Description}. Renew the shipped AppCertificate.");
    }
}
