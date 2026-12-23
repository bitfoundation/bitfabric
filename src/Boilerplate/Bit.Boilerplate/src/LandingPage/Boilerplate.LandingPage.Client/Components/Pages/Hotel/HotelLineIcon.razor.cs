namespace Boilerplate.LandingPage.Client.Components.Pages.Hotel;

public partial class HotelLineIcon
{
    [Parameter] public string Kind { get; set; } = "compass";

    // Cropped to each drawing, so they all start at the same edge as the text under them
    private string ViewBox => Kind switch
    {
        "ferry" => "3 0 62 48",
        "key" => "19 0 26 48",
        "bell" => "9 0 50 48",
        _ => "13 0 38 48"
    };
}
