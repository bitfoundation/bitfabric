using Boilerplate.Shared.Features.Chatbot;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Chatbot.Data;

/// <summary>The Support requests page's sample rows: a signed-in user's and a visitor's who left only a phone number, both waiting, and an answered one.</summary>
public static class SupportRequestSamples
{
    public static List<SupportRequestDto> All(IStringLocalizer<WorkbenchStrings> localizer) =>
    [
        new()
        {
            Id = new(1, 0, 0, [0, 0, 0, 0, 0, 0, 0, 5]),
            Code = "AFC-23B",
            Name = "Mina",
            Email = "mina@example.com",
            Summary = localizer[nameof(WorkbenchStrings.SupportRequestSampleInvoice)],
            CreatedOn = DateTimeOffset.UtcNow.AddMinutes(-25)
        },
        new()
        {
            Id = new(2, 0, 0, [0, 0, 0, 0, 0, 0, 0, 5]),
            Code = "KT7-9WQ",
            PhoneNumber = "+31612345678",
            Summary = localizer[nameof(WorkbenchStrings.SupportRequestSampleAccount)],
            CreatedOn = DateTimeOffset.UtcNow.AddHours(-20)
        },
        new()
        {
            Id = new(3, 0, 0, [0, 0, 0, 0, 0, 0, 0, 5]),
            Code = "R4M-XP6",
            Email = "daan@example.com",
            Summary = localizer[nameof(WorkbenchStrings.SupportRequestSampleDelivery)],
            CreatedOn = DateTimeOffset.UtcNow.AddDays(-2),
            Answer = localizer[nameof(WorkbenchStrings.SupportRequestSampleAnswer)],
            AnsweredOn = DateTimeOffset.UtcNow.AddDays(-1),
            IsAnswered = true
        }
    ];
}
