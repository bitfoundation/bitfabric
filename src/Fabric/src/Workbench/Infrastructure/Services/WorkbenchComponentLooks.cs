namespace Bit.Fabric.Workbench.Infrastructure.Services;

/// <summary>
/// The texts of the components no page of the app draws, which would add them to the app's download if <c>AppBitParams</c> named
/// them. When a page starts using one, move its lines there.
/// </summary>
public static class WorkbenchComponentLooks
{
    public static IBitComponentParams[] TextsOf(IStringLocalizer<AppStrings> localizer) =>
    [
        new BitDeferredParams(BitTimePickerParams.ParamName, () => new BitTimePickerParams
        {
            CalloutAriaLabel = localizer[nameof(AppStrings.TimePickerCalloutAriaLabel)],
            ClearButtonText = localizer[nameof(AppStrings.TimePickerClearButtonText)],
            ClearButtonTitle = localizer[nameof(AppStrings.TimePickerClearButtonTitle)],
            CloseButtonTitle = localizer[nameof(AppStrings.TimePickerCloseButtonTitle)],
            NowButtonText = localizer[nameof(AppStrings.TimePickerNowButtonText)],
            IncreaseHourTitle = localizer[nameof(AppStrings.TimeIncreaseHourTitle)],
            DecreaseHourTitle = localizer[nameof(AppStrings.TimeDecreaseHourTitle)],
            IncreaseMinuteTitle = localizer[nameof(AppStrings.TimeIncreaseMinuteTitle)],
            DecreaseMinuteTitle = localizer[nameof(AppStrings.TimeDecreaseMinuteTitle)],
            IncreaseSecondTitle = localizer[nameof(AppStrings.TimeIncreaseSecondTitle)],
            DecreaseSecondTitle = localizer[nameof(AppStrings.TimeDecreaseSecondTitle)],
            HourInputAriaLabel = localizer[nameof(AppStrings.TimeHourLabel)],
            MinuteInputAriaLabel = localizer[nameof(AppStrings.TimeMinuteLabel)],
            SecondInputAriaLabel = localizer[nameof(AppStrings.TimeSecondLabel)]
        })
    ];
}
