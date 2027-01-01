namespace Bit.BlazorUI;

public static class BitCountriesExtensions
{
    extension(BitCountries source)
    {
        /// <summary>The country of the app's language, or the United States for one that names none.</summary>
        public static BitCountry Current
        {
            get
            {
                var iso2 = CultureInfoManager.InvariantGlobalization ? null : CultureInfoManager.FindRegionIso2(CultureInfo.CurrentUICulture.Name);

                return BitCountries.All.FirstOrDefault(country => country.Iso2 == iso2) ?? BitCountries.UnitedStates;
            }
        }
    }
}
