using System.Globalization;

namespace ACBookSync.Client.Desktop.Config;

/// <summary>
/// Risolve la cultura UI da usare: una scelta esplicita salvata dall'utente vince sempre;
/// altrimenti si ricade sulla regione di Windows (Italia -> italiano, tutto il resto -> inglese).
/// </summary>
public static class LanguageResolver
{
    public static CultureInfo ResolveCulture(string? savedLanguage)
    {
        if (savedLanguage is "en" or "it")
        {
            return new CultureInfo(savedLanguage);
        }

        var isItaly = RegionInfo.CurrentRegion.TwoLetterISORegionName == "IT";
        return new CultureInfo(isItaly ? "it" : "en");
    }
}
