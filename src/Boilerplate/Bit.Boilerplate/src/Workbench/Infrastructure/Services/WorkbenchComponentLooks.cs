//+:cnd:noEmit
using Boilerplate.Client.Core.Components;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// The defaults of the components no page of the app draws, which would add them to the app's download if the app named them.
/// When a page starts using one, move its lines: a look to its design system's <c>CreateParameters</c>, a text to <c>AppBitParams</c>.
/// </summary>
public static class WorkbenchComponentLooks
{
    /// <summary>The design system with the looks and texts of every component, as the previews draw it.</summary>
    public static AppDesignSystem WithEveryComponent(this AppDesignSystem designSystem, IStringLocalizer<AppStrings> localizer) => designSystem with
    {
        CreateParameters = () => [.. designSystem.CreateParameters(), .. Of(designSystem), .. TextsOf(localizer)]
    };

    public static IEnumerable<IBitComponentParams> Of(AppDesignSystem designSystem) => designSystem.Key switch
    {
        //#if (theme == "Fluent2")
        "fluent2" => Fluent2,
        //#endif
        //#if (theme == "Material")
        "material" => Material,
        //#endif
        //#if (theme == "Glass")
        "glass" => Glass,
        //#endif
        _ => []
    };

    //#if (theme == "Fluent2")
    private static IBitComponentParams[] Fluent2 =>
    [
        //#if (module != "Sales")
        new BitCarouselParams { Classes = new() { Buttons = "fluent2-carousel-button", ButtonIcons = "fluent2-carousel-button-icon" } },
        //#endif
        new BitDateRangePickerParams { Classes = new() { InputContainer = "fluent2-field fluent2-date-field", Icon = "fluent2-date-icon", ClearButton = "fluent2-date-clear" } },
        new BitTimePickerParams { Classes = new() { InputContainer = "fluent2-field fluent2-date-field", Icon = "fluent2-date-icon", InputClearButton = "fluent2-date-clear" } },
        new BitCircularTimePickerParams { Classes = new() { InputContainer = "fluent2-field fluent2-date-field", Icon = "fluent2-date-icon" } },
        new BitTagsInputParams { Classes = new() { InputContainer = "fluent2-field" } },
        new BitMenuButtonParams { Classes = new() { Text = "fluent2-control-text", OperatorButtonText = "fluent2-control-text", Callout = "fluent2-menu-popup", ItemButton = "fluent2-list-item" } },
        new BitSliderParams { Classes = new() { Root = "fluent2-slider" } },
        new BitCountryPickerParams { Classes = new() { Field = "fluent2-field", List = "fluent2-list", Item = "fluent2-list-item" } }
    ];

    //#endif
    //#if (theme == "Material")
    private static IBitComponentParams[] Material =>
    [
        //#if (module != "Sales")
        new BitCarouselParams { Classes = new() { Buttons = "m3-carousel-button", ButtonIcons = "m3-carousel-button-icon" } },
        //#endif
        new BitDateRangePickerParams { Classes = new() { Root = "m3-float", Label = "m3-float-label", InputContainer = "m3-field-box m3-date-field", ErrorMessageContainer = "m3-field-support", TodayDayButton = "m3-today", StartDayButton = "m3-day-selected", EndDayButton = "m3-day-selected" } },
        new BitCalendarParams { Classes = new() { TodayDayButton = "m3-today", SelectedDayButton = "m3-day-selected" } },
        new BitTimePickerParams { Classes = new() { Root = "m3-float", Label = "m3-float-label", InputContainer = "m3-field-box m3-date-field", ErrorMessageContainer = "m3-field-support", DescriptionContainer = "m3-field-support" } },
        new BitCircularTimePickerParams { Classes = new() { Root = "m3-float", Label = "m3-float-label", InputContainer = "m3-field-box m3-date-field" } },
        new BitTagsInputParams { Classes = new() { Root = "m3-float m3-float-up", Label = "m3-float-label", InputContainer = "m3-field-box m3-tags", InvalidMessage = "m3-field-support", Description = "m3-field-support" } },
        new BitCountryPickerParams { Classes = new() { Root = "m3-float m3-float-up", Label = "m3-float-label", Field = "m3-field-box", ErrorMessageContainer = "m3-field-support", DescriptionContainer = "m3-field-support", ResponsiveLabel = "m3-menu-inset", SearchBox = "m3-menu-inset", List = "m3-menu", Item = "m3-menu-item" } },
        new BitMenuButtonParams { Classes = new() { Text = "m3-control-text", OperatorButtonText = "m3-control-text", Callout = "m3-menu-popup", ItemButton = "m3-menu-item" } },
        new BitSliderParams { Classes = new() { Root = "m3-slider", SliderBox = "m3-slider-box", Thumb = "m3-slider-thumb" } }
    ];

    //#endif
    //#if (theme == "Glass")
    private static IBitComponentParams[] Glass =>
    [
        //#if (module != "Sales")
        new BitCarouselParams { Classes = new() { Buttons = "glass-carousel-button", ButtonIcons = "glass-sm glass-carousel-arrow" } },
        //#endif
        new BitCountryPickerParams { Classes = new() { Field = "glass-field", Callout = "glass-md glass-pick glass-menu", ResponsiveLabel = "glass-list-inset", SearchBox = "glass-list-inset", List = "glass-list", Item = "glass-menu-item" } },
        new BitDateRangePickerParams { Classes = new() { InputContainer = "glass-field", ClearButton = "glass-field-clear", Callout = "glass-md glass-pick glass-popover" } },
        new BitTimePickerParams { Classes = new() { InputContainer = "glass-field", InputClearButton = "glass-field-clear", Callout = "glass-md glass-pick glass-popover" } },
        new BitCircularTimePickerParams { Classes = new() { InputContainer = "glass-field", Callout = "glass-md glass-pick glass-popover" } },
        new BitTagsInputParams { Classes = new() { InputContainer = "glass-field" } },
        new BitMenuButtonParams { Classes = new() { Text = "glass-control-text glass-menu-button-text", OperatorButtonText = "glass-control-text glass-menu-button-text", Callout = "glass-md glass-menu", ItemButton = "glass-menu-item" } },
        new BitCalloutParams { Classes = new() { Content = "glass-md glass-popover" } },
        new BitSliderParams { Classes = new() { Root = "glass-slider", Thumb = "glass-slider-knob" } },
        new BitScrollToTopParams { Classes = new() { Root = "glass-sm glass-round-button" } },
        new BitStepperParams { Classes = new() { Text = "glass-step-text", CompactText = "glass-step-text" } }
    ];

    //#endif
    private static IBitComponentParams[] TextsOf(IStringLocalizer<AppStrings> localizer) =>
    [
        //#if (module != "Sales")
        new BitDeferredParams(BitCarouselParams.ParamName, () => new BitCarouselParams
        {
            DotAriaLabel = localizer[nameof(AppStrings.CarouselDotAriaLabel)],
            DotsAriaLabel = localizer[nameof(AppStrings.CarouselDotsAriaLabel)],
            PauseButtonAriaLabel = localizer[nameof(AppStrings.CarouselPauseButtonAriaLabel)],
            PlayButtonAriaLabel = localizer[nameof(AppStrings.CarouselPlayButtonAriaLabel)]
        }),
        //#endif
        new BitDeferredParams(BitCountryPickerParams.ParamName, () => new BitCountryPickerParams
        {
            SearchBoxPlaceholder = localizer[nameof(AppStrings.SearchBoxSearchButtonAriaLabel)],
            Styles = new() { SearchBox = AppBitParams.PickerSearchBoxStyle, Item = AppBitParams.PickerTextStyle, ItemName = AppBitParams.PickerNameStyle }
        }),
        new BitDeferredParams(BitDateRangePickerParams.ParamName, () => new BitDateRangePickerParams
        {
            CalloutAriaLabel = localizer[nameof(AppStrings.CalendarAriaLabel)],
            GoToNextMonthTitle = localizer[nameof(AppStrings.CalendarGoToNextMonthTitle)],
            GoToPrevMonthTitle = localizer[nameof(AppStrings.CalendarGoToPrevMonthTitle)],
            GoToNextYearTitle = localizer[nameof(AppStrings.CalendarGoToNextYearTitle)],
            GoToPrevYearTitle = localizer[nameof(AppStrings.CalendarGoToPrevYearTitle)],
            GoToNextYearRangeTitle = localizer[nameof(AppStrings.CalendarGoToNextYearRangeTitle)],
            GoToPrevYearRangeTitle = localizer[nameof(AppStrings.CalendarGoToPrevYearRangeTitle)],
            GoToTodayTitle = localizer[nameof(AppStrings.CalendarGoToTodayTitle)],
            MonthPickerToggleTitle = localizer[nameof(AppStrings.CalendarMonthPickerToggleTitle)],
            YearPickerToggleTitle = localizer[nameof(AppStrings.CalendarYearPickerToggleTitle)],
            YearRangePickerToggleTitle = localizer[nameof(AppStrings.CalendarYearRangePickerToggleTitle)],
            WeekNumbersHeaderTitle = localizer[nameof(AppStrings.CalendarWeekNumbersHeaderTitle)],
            WeekNumberTitle = localizer[nameof(AppStrings.CalendarWeekNumberTitle)],
            ShowTimePickerTitle = localizer[nameof(AppStrings.CalendarShowTimePickerTitle)],
            HideTimePickerTitle = localizer[nameof(AppStrings.CalendarHideTimePickerTitle)],
            ApplyButtonText = localizer[nameof(AppStrings.DateRangePickerApplyButtonText)],
            CancelButtonText = localizer[nameof(AppStrings.DateRangePickerCancelButtonText)],
            ClearButtonTitle = localizer[nameof(AppStrings.DateRangePickerClearButtonTitle)],
            CloseButtonTitle = localizer[nameof(AppStrings.DateRangePickerCloseButtonTitle)],
            PresetsAriaLabel = localizer[nameof(AppStrings.DateRangePickerPresetsAriaLabel)],
            SelectedDateAriaAtomic = localizer[nameof(AppStrings.DateRangePickerSelectedDateAriaAtomic)],
            StartTimeIncreaseHourTitle = localizer[nameof(AppStrings.DateRangePickerStartTimeIncreaseHourTitle)],
            StartTimeDecreaseHourTitle = localizer[nameof(AppStrings.DateRangePickerStartTimeDecreaseHourTitle)],
            StartTimeIncreaseMinuteTitle = localizer[nameof(AppStrings.DateRangePickerStartTimeIncreaseMinuteTitle)],
            StartTimeDecreaseMinuteTitle = localizer[nameof(AppStrings.DateRangePickerStartTimeDecreaseMinuteTitle)],
            EndTimeIncreaseHourTitle = localizer[nameof(AppStrings.DateRangePickerEndTimeIncreaseHourTitle)],
            EndTimeDecreaseHourTitle = localizer[nameof(AppStrings.DateRangePickerEndTimeDecreaseHourTitle)],
            EndTimeIncreaseMinuteTitle = localizer[nameof(AppStrings.DateRangePickerEndTimeIncreaseMinuteTitle)],
            EndTimeDecreaseMinuteTitle = localizer[nameof(AppStrings.DateRangePickerEndTimeDecreaseMinuteTitle)],
            StartTimeHourInputAriaLabel = localizer[nameof(AppStrings.DateRangePickerStartHourLabel)],
            StartTimeMinuteInputAriaLabel = localizer[nameof(AppStrings.DateRangePickerStartMinuteLabel)],
            EndTimeHourInputAriaLabel = localizer[nameof(AppStrings.DateRangePickerEndHourLabel)],
            EndTimeMinuteInputAriaLabel = localizer[nameof(AppStrings.DateRangePickerEndMinuteLabel)],
            ValueFormat = localizer[nameof(AppStrings.DateRangePickerValueFormat)]
        }),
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
