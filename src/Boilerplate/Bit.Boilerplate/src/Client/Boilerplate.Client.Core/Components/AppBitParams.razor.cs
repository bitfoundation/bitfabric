//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components;

public partial class AppBitParams
{
    private IBitComponentParams[] parameters = [];
    private IBitComponentParams[] providedParameters = [];
    private AppDesignSystem? appliedDesignSystem;

    // The search box and the rows of the pickers' lists: a hairline between the two, one height for Latin and Persian text, and
    // names cut at their own end in either direction.
    private static readonly string pickerSearchBoxStyle = $"border-block-end-color:var({BitCss.Var.Color.Border.Tertiary.Main})";
    private const string PickerTextStyle = "line-height:1.5";
    private const string PickerNameStyle = "unicode-bidi:plaintext";

    [AutoInject] private IStringLocalizer<AppStrings> bitBlazorUILocalizer = default!;


    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The design system whose defaults the components get under the app's own; the app's own design system when not set.</summary>
    [Parameter] public AppDesignSystem? DesignSystem { get; set; }


    protected override async Task OnInitAsync()
    {
        parameters =
        [
            new BitDeferredParams(BitOtpInputParams.ParamName, () => new BitOtpInputParams
            {
                Length = 6,
                NormalizeDigits = true,
                Size = BitSize.Large,
                Type = BitInputType.Number,
                InputMode = BitInputMode.Tel
            }),
            new BitDeferredParams(BitNumberFieldParams.ParamName, () => new BitNumberFieldParams
            {
                NormalizeDigits = true,
                ClearButtonAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.Clear)],
                ParsingErrorMessage = bitBlazorUILocalizer[nameof(AppStrings.NumberFieldParsingErrorMessage)]
            }),
            // What is searched for, such as an email or a user name, keeps the digits it was typed with in Persian too; a search
            // box with a Class of its own adds app-latin-digits to it
            new BitDeferredParams(BitSearchBoxParams.ParamName, () => new BitSearchBoxParams
            {
                Class = "app-latin-digits",
                ClearButtonAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.SearchBoxClearButtonAriaLabel)],
                LoadingAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.SearchBoxLoadingAriaLabel)],
                SearchButtonAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.SearchBoxSearchButtonAriaLabel)],
                SuggestItemsAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.SearchBoxSuggestItemsAriaLabel)]
            }),
            new BitDeferredParams(BitPhoneInputParams.ParamName, () => new BitPhoneInputParams
            {
                FullWidth = true,
                Class = "app-latin-digits",
                DefaultCountry = BitCountries.Current,
                DropdownAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.PhoneInputDropdownAriaLabel)],
                NoResultsText = bitBlazorUILocalizer[nameof(AppStrings.NavPanelNoResultsText)],
                SearchBoxPlaceholder = bitBlazorUILocalizer[nameof(AppStrings.SearchBoxSearchButtonAriaLabel)],
                Styles = new() { SearchBox = pickerSearchBoxStyle, Item = PickerTextStyle, ItemName = PickerNameStyle }
            }),
            new BitDeferredParams(BitTagParams.ParamName, () => new BitTagParams { DismissLabel = bitBlazorUILocalizer[nameof(AppStrings.Remove)] }),
            new BitDeferredParams(BitTextFieldParams.ParamName, () => new BitTextFieldParams { RevealPasswordAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.TextFieldRevealPasswordAriaLabel)] }),
            new BitDeferredParams(BitCountryPickerParams.ParamName, () => new BitCountryPickerParams
            {
                SearchBoxPlaceholder = bitBlazorUILocalizer[nameof(AppStrings.SearchBoxSearchButtonAriaLabel)],
                Styles = new() { SearchBox = pickerSearchBoxStyle, Item = PickerTextStyle, ItemName = PickerNameStyle }
            }),
            new BitDeferredParams(BitTimeZonePickerParams.ParamName, () => new BitTimeZonePickerParams
            {
                Styles = new() { Text = PickerTextStyle, SearchBox = pickerSearchBoxStyle, Item = PickerTextStyle, ItemName = "flex-shrink:0.01" }
            }),
            new BitDeferredParams(BitMarkdownViewerParams.ParamName, () => new BitMarkdownViewerParams
            {
                StripBidiControlCharacters = true,
                Pipeline = BitMarkdownPipelines.Advanced
            }),
            new BitDeferredParams(BitNavBarParams.ParamName, () => new BitNavBarParams { Justified = true }),
            // Left to wrap, a long title pushes its description under it while a short one keeps it beside
            new BitDeferredParams(BitAccordionListParams.ParamName, () => new BitAccordionListParams
            {
                Background = BitColorKind.Secondary,
                Styles = new() { ItemHeaderContent = "gap:0.125rem;flex-direction:column;align-items:flex-start" }
            }),
            new BitDeferredParams(BitNavParams.ParamName, () => new BitNavParams { Accent = BitColor.SecondaryBackground }),
            new BitDeferredParams(BitNavPanelParams.ParamName, () => new BitNavPanelParams
            {
                Accent = BitColor.SecondaryBackground,
                AriaLabel = bitBlazorUILocalizer[nameof(AppStrings.NavMenuMain)],
                CloseAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.Close)],
                IconAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.Home)],
                NoResultsText = bitBlazorUILocalizer[nameof(AppStrings.NavPanelNoResultsText)],
                SearchAnnouncementProvider = count => bitBlazorUILocalizer[nameof(AppStrings.NavPanelSearchAnnouncement), count],
                SearchBoxPlaceholder = bitBlazorUILocalizer[nameof(AppStrings.NavMenuSearch)],
                ToggleAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.NavMenuToggle)]
            }),
            // What a screen reader says after a link that opens a new tab, in the user's language
            new BitDeferredParams(BitLinkParams.ParamName, () => new BitLinkParams { NewTabHint = bitBlazorUILocalizer[nameof(AppStrings.LinkNewTabHint)] }),
            new BitDeferredParams(BitLoadingParams.ParamName, () => new BitLoadingParams { AriaLabel = bitBlazorUILocalizer[nameof(AppStrings.Loading)] }),
            new BitDeferredParams(BitMessageParams.ParamName, () => new BitMessageParams
            {
                CollapseAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.MessageCollapseAriaLabel)],
                DismissAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.MessageDismissAriaLabel)],
                ExpandAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.MessageExpandAriaLabel)]
            }),
            new BitDeferredParams(BitPullToRefreshParams.ParamName, () => new BitPullToRefreshParams
            {
                CompleteLabel = bitBlazorUILocalizer[nameof(AppStrings.PullToRefreshCompleteLabel)],
                RefreshingLabel = bitBlazorUILocalizer[nameof(AppStrings.PullToRefreshRefreshingLabel)],
                ReleaseLabel = bitBlazorUILocalizer[nameof(AppStrings.PullToRefreshReleaseLabel)]
            }),
            new BitDeferredParams(BitPersonaParams.ParamName, () => new BitPersonaParams
            {
                ActionButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.PersonaActionButtonTitle)],
                ImageOverlayText = bitBlazorUILocalizer[nameof(AppStrings.PersonaImageOverlayText)]
            }),
            new BitDeferredParams(BitBasicListParams.ParamName, () => new BitBasicListParams
            {
                LoadingLabel = bitBlazorUILocalizer[nameof(AppStrings.BasicListLoadingLabel)],
                LoadMoreText = bitBlazorUILocalizer[nameof(AppStrings.BasicListLoadMoreText)]
            }),
            new BitDeferredParams(BitFileUploadParams.ParamName, () => new BitFileUploadParams
            {
                Label = bitBlazorUILocalizer[nameof(AppStrings.FileUploadLabel)],
                UploadAllText = bitBlazorUILocalizer[nameof(AppStrings.FileUploadUploadAllText)],
                CancelAllText = bitBlazorUILocalizer[nameof(AppStrings.FileUploadCancelAllText)],
                ClearText = bitBlazorUILocalizer[nameof(AppStrings.FileUploadClearText)],
                FileListAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.FileUploadFileListAriaLabel)],
                QueuedUploadMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadQueuedUploadMessage)],
                PreloadedFileMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadPreloadedFileMessage)],
                SuccessfulUploadMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadSuccessfulUploadMessage)],
                FailedUploadMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadFailedUploadMessage)],
                CanceledUploadMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadCanceledUploadMessage)],
                FailedRemoveMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadFailedRemoveMessage)],
                DuplicateErrorMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadDuplicateErrorMessage)],
                MaxCountErrorMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadMaxCountErrorMessage)],
                MaxSizeErrorMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadMaxSizeErrorMessage)],
                MaxTotalSizeErrorMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadMaxTotalSizeErrorMessage)],
                MinSizeErrorMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadMinSizeErrorMessage)],
                NotAllowedExtensionErrorMessage = bitBlazorUILocalizer[nameof(AppStrings.FileUploadNotAllowedExtensionErrorMessage)]
            }),
            //#if (offlineDb == true || module == "Sales")
            new BitDeferredParams(BitImageViewerParams.ParamName, () => new BitImageViewerParams
            {
                Strings = new()
                {
                    RoleDescription = bitBlazorUILocalizer[nameof(AppStrings.ImageViewerRoleDescription)],
                    Instructions = bitBlazorUILocalizer[nameof(AppStrings.ImageViewerInstructions)],
                    ToolbarAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.ImageViewerToolbarAriaLabel)],
                    ZoomIn = bitBlazorUILocalizer[nameof(AppStrings.ImageViewerZoomIn)],
                    ZoomOut = bitBlazorUILocalizer[nameof(AppStrings.ImageViewerZoomOut)],
                    Reset = bitBlazorUILocalizer[nameof(AppStrings.ImageViewerReset)],
                    EnterFullScreen = bitBlazorUILocalizer[nameof(AppStrings.ImageViewerEnterFullScreen)],
                    ExitFullScreen = bitBlazorUILocalizer[nameof(AppStrings.ImageViewerExitFullScreen)]
                }
            }),
            //#endif
            new BitDeferredParams(BitChartParams.ParamName, () => new BitChartParams
            {
                LoadingLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridLoadingText)],
                NavigationHint = bitBlazorUILocalizer[nameof(AppStrings.ChartNavigationHint)],
                Strings = new()
                {
                    LegendAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.ChartLegendAriaLabel)],
                    PositionFormat = bitBlazorUILocalizer[nameof(AppStrings.ChartPositionFormat)],
                    RoleDescription = bitBlazorUILocalizer[nameof(AppStrings.ChartRoleDescription)],
                    Series = bitBlazorUILocalizer[nameof(AppStrings.ChartSeries)],
                    SeriesPositionFormat = bitBlazorUILocalizer[nameof(AppStrings.ChartSeriesPositionFormat)]
                }
            }),
            new BitDeferredParams(BitCarouselParams.ParamName, () => new BitCarouselParams
            {
                DotAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.CarouselDotAriaLabel)],
                DotsAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.CarouselDotsAriaLabel)],
                PauseButtonAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.CarouselPauseButtonAriaLabel)],
                PlayButtonAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.CarouselPlayButtonAriaLabel)]
            }),
            // Its technical labels, like HEX, RGB, R, G and B, read the same in every language
            new BitDeferredParams(BitColorPickerParams.ParamName, () => new BitColorPickerParams
            {
                Strings = new()
                {
                    SaturationAreaLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerSaturationAreaLabel)],
                    SaturationAreaRoleDescription = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerSaturationAreaRoleDescription)],
                    SaturationValueFormat = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerSaturationValueFormat)],
                    HueLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerHueLabel)],
                    HueValueFormat = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerHueValueFormat)],
                    AlphaLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerAlphaLabel)],
                    AlphaValueFormat = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerAlphaValueFormat)],
                    RedLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerRedLabel)],
                    GreenLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerGreenLabel)],
                    BlueLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerBlueLabel)],
                    SaturationLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerSaturationLabel)],
                    LightnessLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerLightnessLabel)],
                    BrightnessLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerBrightnessLabel)],
                    PickerLabelFormat = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerPickerLabelFormat)],
                    PickerLabelWithAlphaFormat = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerPickerLabelWithAlphaFormat)],
                    EyeDropperLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerEyeDropperLabel)],
                    InputsModeFormat = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerInputsModeFormat)],
                    InputsModeSwitchFormat = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerInputsModeSwitchFormat)],
                    PresetsLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerPresetsLabel)],
                    ContrastRatioFormat = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerContrastRatioFormat)],
                    ContrastAaFormat = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerContrastAaFormat)],
                    ContrastAaLargeBadge = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerContrastAaLargeBadge)],
                    ContrastAaLargeFormat = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerContrastAaLargeFormat)],
                    ContrastPassLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerContrastPassLabel)],
                    ContrastFailLabel = bitBlazorUILocalizer[nameof(AppStrings.ColorPickerContrastFailLabel)]
                }
            }),
            // The back button of a phone or the browser closes what is open over the page before it leaves the page
            new BitDeferredParams(BitDialogParams.ParamName, () => new BitDialogParams
            {
                CloseOnBack = true,
                ShowCloseButton = false,
                AutoFocusButton = BitDialogButton.Cancel,
                OkText = bitBlazorUILocalizer[nameof(AppStrings.DialogOkText)],
                CancelText = bitBlazorUILocalizer[nameof(AppStrings.DialogCancelText)],
                CloseButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.Close)]
            }),
            new BitDeferredParams(BitMessageBoxParams.ParamName, () => new BitMessageBoxParams
            {
                ShowCloseButton = false,
                OkText = bitBlazorUILocalizer[nameof(AppStrings.Ok)],
                CancelText = bitBlazorUILocalizer[nameof(AppStrings.Cancel)],
                YesText = bitBlazorUILocalizer[nameof(AppStrings.DialogOkText)],
                NoText = bitBlazorUILocalizer[nameof(AppStrings.DialogCancelText)],
                CloseButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.Close)]
            }),
            new BitDeferredParams(BitModalParams.ParamName, () => new BitModalParams { CloseOnBack = true, ModeFull = true, NoBorder = true, CloseButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.Close)] }),
            new BitDeferredParams(BitPanelParams.ParamName, () => new BitPanelParams { CloseOnBack = true, CloseButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.Close)] }),
            new BitDeferredParams(BitSnackBarParams.ParamName, () => new BitSnackBarParams
            {
                ShowIcon = true,
                DismissAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.Close)],
                // The text starts under the title, past the icon and its gap, and the close button's glyph ends where the text does
                Styles = new()
                {
                    Body = $"margin-inline-start:calc(var(--bit-SnackBar-icon-size, var({BitCss.Var.Size.Icon.Md})) + 0.625rem)",
                    DismissButton = "margin-inline-end:-0.5rem"
                }
            }),
            new BitDeferredParams(BitDataGridParams.ParamName, () => new BitDataGridParams
            {
                Bordered = false,
                Pageable = true,
                Filterable = true,
                Resizable = true,
                Reorderable = true,
                ShowToolbar = true,
                ShowColumnChooser = true,
                ShowCsvExport = true,
                ShowExcelExport = true,
                PageSize = 10,
                Strings = new()
                {
                    EmptyText = bitBlazorUILocalizer[nameof(AppStrings.DataGridEmptyText)],
                    LoadingText = bitBlazorUILocalizer[nameof(AppStrings.DataGridLoadingText)],
                    ActionsText = bitBlazorUILocalizer[nameof(AppStrings.DataGridActionsText)],
                    AddRowText = bitBlazorUILocalizer[nameof(AppStrings.DataGridAddRowText)],
                    ClearFiltersText = bitBlazorUILocalizer[nameof(AppStrings.DataGridClearFiltersText)],
                    ExportCsvText = bitBlazorUILocalizer[nameof(AppStrings.DataGridExportCsvText)],
                    ExportExcelText = bitBlazorUILocalizer[nameof(AppStrings.DataGridExportExcelText)],
                    ColumnsText = bitBlazorUILocalizer[nameof(AppStrings.DataGridColumnsText)],
                    EditText = bitBlazorUILocalizer[nameof(AppStrings.DataGridEditText)],
                    DeleteText = bitBlazorUILocalizer[nameof(AppStrings.DataGridDeleteText)],
                    SaveText = bitBlazorUILocalizer[nameof(AppStrings.DataGridSaveText)],
                    CancelText = bitBlazorUILocalizer[nameof(AppStrings.DataGridCancelText)],
                    SelectAllLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridSelectAllLabel)],
                    SelectRowLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridSelectRowLabel)],
                    SelectRowFormat = bitBlazorUILocalizer[nameof(AppStrings.DataGridSelectRowFormat)],
                    FilterPlaceholder = bitBlazorUILocalizer[nameof(AppStrings.DataGridFilterPlaceholder)],
                    FilterByFormat = bitBlazorUILocalizer[nameof(AppStrings.DataGridFilterByFormat)],
                    FilterAllText = bitBlazorUILocalizer[nameof(AppStrings.DataGridFilterAllText)],
                    FilterOperatorLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridFilterOperatorLabel)],
                    FilterOpContains = bitBlazorUILocalizer[nameof(AppStrings.DataGridFilterOpContains)],
                    FilterOpDoesNotContain = bitBlazorUILocalizer[nameof(AppStrings.DataGridFilterOpDoesNotContain)],
                    FilterOpStartsWith = bitBlazorUILocalizer[nameof(AppStrings.DataGridFilterOpStartsWith)],
                    FilterOpEndsWith = bitBlazorUILocalizer[nameof(AppStrings.DataGridFilterOpEndsWith)],
                    BooleanTrueText = bitBlazorUILocalizer[nameof(AppStrings.DataGridBooleanTrueText)],
                    BooleanFalseText = bitBlazorUILocalizer[nameof(AppStrings.DataGridBooleanFalseText)],
                    GroupByFormat = bitBlazorUILocalizer[nameof(AppStrings.DataGridGroupByFormat)],
                    UngroupByFormat = bitBlazorUILocalizer[nameof(AppStrings.DataGridUngroupByFormat)],
                    ExpandGroupFormat = bitBlazorUILocalizer[nameof(AppStrings.DataGridExpandGroupFormat)],
                    CollapseGroupFormat = bitBlazorUILocalizer[nameof(AppStrings.DataGridCollapseGroupFormat)],
                    PagerRangeFormat = bitBlazorUILocalizer[nameof(AppStrings.DataGridPagerRangeFormat)],
                    PagerPageFormat = bitBlazorUILocalizer[nameof(AppStrings.DataGridPagerPageFormat)],
                    PerPageFormat = bitBlazorUILocalizer[nameof(AppStrings.DataGridPerPageFormat)],
                    RowsPerPageLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridRowsPerPageLabel)],
                    FirstPageLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridFirstPageLabel)],
                    PreviousPageLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridPreviousPageLabel)],
                    NextPageLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridNextPageLabel)],
                    LastPageLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridLastPageLabel)],
                    EndOfResultsText = bitBlazorUILocalizer[nameof(AppStrings.DataGridEndOfResultsText)],
                    ToggleDetailsLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridToggleDetailsLabel)],
                    ToggleChildrenLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridToggleChildrenLabel)],
                    ReorderRowTitle = bitBlazorUILocalizer[nameof(AppStrings.DataGridReorderRowTitle)],
                    ReorderRowLabel = bitBlazorUILocalizer[nameof(AppStrings.DataGridReorderRowLabel)],
                    InvalidValueError = bitBlazorUILocalizer[nameof(AppStrings.DataGridInvalidValueError)],
                    AnnouncementSortedAscending = bitBlazorUILocalizer[nameof(AppStrings.DataGridAnnouncementSortedAscending)],
                    AnnouncementSortedDescending = bitBlazorUILocalizer[nameof(AppStrings.DataGridAnnouncementSortedDescending)],
                    AnnouncementSortCleared = bitBlazorUILocalizer[nameof(AppStrings.DataGridAnnouncementSortCleared)],
                    AnnouncementFiltered = bitBlazorUILocalizer[nameof(AppStrings.DataGridAnnouncementFiltered)],
                    AnnouncementFilterCleared = bitBlazorUILocalizer[nameof(AppStrings.DataGridAnnouncementFilterCleared)],
                    AnnouncementPage = bitBlazorUILocalizer[nameof(AppStrings.DataGridAnnouncementPage)],
                    AnnouncementRowDeleted = bitBlazorUILocalizer[nameof(AppStrings.DataGridAnnouncementRowDeleted)],
                    AnnouncementSearched = bitBlazorUILocalizer[nameof(AppStrings.DataGridAnnouncementSearched)],
                    AnnouncementSearchCleared = bitBlazorUILocalizer[nameof(AppStrings.DataGridAnnouncementSearchCleared)]
                }
            }),
            // The pickers' own texts: their buttons, their tooltips and what a screen reader announces. The two date pickers
            // share the calendar's texts, and the time buttons of BitDatePicker share BitTimePicker's.
            new BitDeferredParams(BitDatePickerParams.ParamName, () => new BitDatePickerParams
            {
                CalloutAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.CalendarAriaLabel)],
                GoToNextMonthTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToNextMonthTitle)],
                GoToPrevMonthTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToPrevMonthTitle)],
                GoToNextYearTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToNextYearTitle)],
                GoToPrevYearTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToPrevYearTitle)],
                GoToNextYearRangeTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToNextYearRangeTitle)],
                GoToPrevYearRangeTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToPrevYearRangeTitle)],
                GoToTodayTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToTodayTitle)],
                MonthPickerToggleTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarMonthPickerToggleTitle)],
                YearPickerToggleTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarYearPickerToggleTitle)],
                YearRangePickerToggleTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarYearRangePickerToggleTitle)],
                WeekNumbersHeaderTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarWeekNumbersHeaderTitle)],
                WeekNumberTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarWeekNumberTitle)],
                ShowTimePickerTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarShowTimePickerTitle)],
                HideTimePickerTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarHideTimePickerTitle)],
                ClearButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.DatePickerClearButtonTitle)],
                CloseButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.DatePickerCloseButtonTitle)],
                DateFormatAriaDescription = bitBlazorUILocalizer[nameof(AppStrings.DatePickerDateFormatAriaDescription)],
                HighlightedDateAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.DatePickerHighlightedDateAriaLabel)],
                NowButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.DatePickerNowButtonTitle)],
                SelectedDateAriaAtomic = bitBlazorUILocalizer[nameof(AppStrings.DatePickerSelectedDateAriaAtomic)],
                TimePickerIncreaseHourTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeIncreaseHourTitle)],
                TimePickerDecreaseHourTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeDecreaseHourTitle)],
                TimePickerIncreaseMinuteTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeIncreaseMinuteTitle)],
                TimePickerDecreaseMinuteTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeDecreaseMinuteTitle)],
                TimePickerIncreaseSecondTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeIncreaseSecondTitle)],
                TimePickerDecreaseSecondTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeDecreaseSecondTitle)],
                TimePickerHourTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeHourLabel)],
                TimePickerMinuteTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeMinuteLabel)],
                TimePickerSecondTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeSecondLabel)]
            }),
            new BitDeferredParams(BitDateRangePickerParams.ParamName, () => new BitDateRangePickerParams
            {
                CalloutAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.CalendarAriaLabel)],
                GoToNextMonthTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToNextMonthTitle)],
                GoToPrevMonthTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToPrevMonthTitle)],
                GoToNextYearTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToNextYearTitle)],
                GoToPrevYearTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToPrevYearTitle)],
                GoToNextYearRangeTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToNextYearRangeTitle)],
                GoToPrevYearRangeTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToPrevYearRangeTitle)],
                GoToTodayTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarGoToTodayTitle)],
                MonthPickerToggleTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarMonthPickerToggleTitle)],
                YearPickerToggleTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarYearPickerToggleTitle)],
                YearRangePickerToggleTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarYearRangePickerToggleTitle)],
                WeekNumbersHeaderTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarWeekNumbersHeaderTitle)],
                WeekNumberTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarWeekNumberTitle)],
                ShowTimePickerTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarShowTimePickerTitle)],
                HideTimePickerTitle = bitBlazorUILocalizer[nameof(AppStrings.CalendarHideTimePickerTitle)],
                ApplyButtonText = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerApplyButtonText)],
                CancelButtonText = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerCancelButtonText)],
                ClearButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerClearButtonTitle)],
                CloseButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerCloseButtonTitle)],
                PresetsAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerPresetsAriaLabel)],
                SelectedDateAriaAtomic = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerSelectedDateAriaAtomic)],
                StartTimeIncreaseHourTitle = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerStartTimeIncreaseHourTitle)],
                StartTimeDecreaseHourTitle = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerStartTimeDecreaseHourTitle)],
                StartTimeIncreaseMinuteTitle = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerStartTimeIncreaseMinuteTitle)],
                StartTimeDecreaseMinuteTitle = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerStartTimeDecreaseMinuteTitle)],
                EndTimeIncreaseHourTitle = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerEndTimeIncreaseHourTitle)],
                EndTimeDecreaseHourTitle = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerEndTimeDecreaseHourTitle)],
                EndTimeIncreaseMinuteTitle = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerEndTimeIncreaseMinuteTitle)],
                EndTimeDecreaseMinuteTitle = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerEndTimeDecreaseMinuteTitle)],
                StartTimeHourInputAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerStartHourLabel)],
                StartTimeMinuteInputAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerStartMinuteLabel)],
                EndTimeHourInputAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerEndHourLabel)],
                EndTimeMinuteInputAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerEndMinuteLabel)],
                ValueFormat = bitBlazorUILocalizer[nameof(AppStrings.DateRangePickerValueFormat)]
            }),
            new BitDeferredParams(BitTimePickerParams.ParamName, () => new BitTimePickerParams
            {
                CalloutAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.TimePickerCalloutAriaLabel)],
                ClearButtonText = bitBlazorUILocalizer[nameof(AppStrings.TimePickerClearButtonText)],
                ClearButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.TimePickerClearButtonTitle)],
                CloseButtonTitle = bitBlazorUILocalizer[nameof(AppStrings.TimePickerCloseButtonTitle)],
                NowButtonText = bitBlazorUILocalizer[nameof(AppStrings.TimePickerNowButtonText)],
                IncreaseHourTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeIncreaseHourTitle)],
                DecreaseHourTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeDecreaseHourTitle)],
                IncreaseMinuteTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeIncreaseMinuteTitle)],
                DecreaseMinuteTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeDecreaseMinuteTitle)],
                IncreaseSecondTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeIncreaseSecondTitle)],
                DecreaseSecondTitle = bitBlazorUILocalizer[nameof(AppStrings.TimeDecreaseSecondTitle)],
                HourInputAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.TimeHourLabel)],
                MinuteInputAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.TimeMinuteLabel)],
                SecondInputAriaLabel = bitBlazorUILocalizer[nameof(AppStrings.TimeSecondLabel)]
            })
        ];

        await base.OnInitAsync();
    }

    protected override async Task OnParamsSetAsync()
    {
        var designSystem = DesignSystem ?? AppDesignSystems.Current;

        if (designSystem != appliedDesignSystem)
        {
            appliedDesignSystem = designSystem;
            // A later params object of the same type replaces only the parameters it sets, so the app's own win over the design system's.
            providedParameters = [.. designSystem.CreateParameters(), .. parameters];
        }

        await base.OnParamsSetAsync();
    }
}
