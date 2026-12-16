using Hangfire;
using PhoneNumbers;
using Microsoft.Extensions.Logging;
using Boilerplate.Server.Api;
using Boilerplate.Server.Api.Infrastructure.Services;

namespace Boilerplate.Tests.Infrastructure.Services;

/// <summary>
/// Replaces <see cref="PhoneService"/> in every test server (See AddTestApiProjectServices): a text message is captured into
/// the server's <see cref="SmsCaptureStore"/> instead of being handed to a Hangfire job and the SMS provider. Only the
/// delivery is replaced; <see cref="PhoneService.NormalizePhoneNumber"/> stays the app's, so the number captured is the one
/// the app would have texted.
/// </summary>
public partial class TestPhoneService : PhoneService
{
    private readonly SmsCaptureStore captureStore;

    // PhoneService's constructor is AutoInject-generated, and the generator does not chain a base constructor that lives in
    // another assembly, so its dependencies are forwarded here by hand. If they change, the compiler points here.
    public TestPhoneService(
        SmsCaptureStore captureStore,
        ServerApiSettings appSettings,
        IBackgroundJobClient backgroundJobClient,
        IHostEnvironment hostEnvironment,
        IHttpContextAccessor httpContextAccessor,
        IStringLocalizer<AppStrings> localizer,
        PhoneCodeChannelsService phoneCodeChannels,
        ILogger<PhoneService> phoneLogger,
        PhoneNumberUtil phoneNumberUtil)
        : base(appSettings, backgroundJobClient, hostEnvironment, httpContextAccessor, localizer, phoneCodeChannels, phoneLogger, phoneNumberUtil)
    {
        this.captureStore = captureStore;
    }

    public override Task SendSms(string messageText, string phoneNumber)
    {
        captureStore.Add(new(phoneNumber, messageText));
        return Task.CompletedTask;
    }
}
