using System.Globalization;
using System.Windows.Media;
using Cham.App.Infrastructure;
using Cham.Core.Data;
using Cham.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cham.App.ViewModels;

/// <summary>One row in the country list.</summary>
public sealed partial class CountryItemViewModel : ObservableObject
{
    public CountryItemViewModel(Country country, TimeZoneCatalog zones, bool isFavorite)
    {
        Country = country;
        IsFavorite = isFavorite;
        FlagCircle = FlagImage.Load(country.Flag.Circle, 96);
        FlagRect = FlagImage.Load(country.Flag.Rect, 320);
        ZoneOffset = FormatOffset(zones, country.DefaultWindowsTimeZone);
        PrimaryLanguage = country.Languages
            .FirstOrDefault(l => string.Equals(l.Tag, country.DefaultLanguage, StringComparison.OrdinalIgnoreCase));
    }

    public Country Country { get; }

    public string Code => Country.Code;

    public string DisplayName => Country.DisplayName(Loc.Inst.Language);

    public string Subtitle
    {
        get
        {
            var native = Country.Subtitle(Loc.Inst.Language);
            return string.IsNullOrWhiteSpace(native) ? $"{Country.Code} · {Country.Alpha3}" : $"{native} · {Country.Code}";
        }
    }

    public ImageSource? FlagCircle { get; }

    public ImageSource? FlagRect { get; }

    public string ZoneOffset { get; }

    public LanguageOption? PrimaryLanguage { get; }

    public string PrimaryLanguageText => PrimaryLanguage is null
        ? Country.DefaultLanguage
        : PrimaryLanguage.Name.Display(Loc.Inst.Language);

    [ObservableProperty]
    private bool isFavorite;

    /// <summary>Position inside the favourites list; used to sort the favourites view.</summary>
    [ObservableProperty]
    private int favoriteRank = int.MaxValue;

    /// <summary>Shows the up/down buttons; only in the favourites view while reordering makes sense.</summary>
    [ObservableProperty]
    private bool showReorder;

    /// <summary>UTC+8 style offset, minutes omitted when zero.</summary>
    public static string FormatOffset(TimeZoneCatalog zones, string windowsId)
    {
        var offset = TimeZoneCatalog.OffsetOf(windowsId);
        if (offset is null)
        {
            return "";
        }

        var value = offset.Value;
        var sign = value < TimeSpan.Zero ? "-" : "+";
        var total = Math.Abs((int)value.TotalMinutes);
        var hours = total / 60;
        var minutes = total % 60;
        return minutes == 0
            ? $"UTC{sign}{hours}"
            : string.Create(CultureInfo.InvariantCulture, $"UTC{sign}{hours}:{minutes:00}");
    }
}

/// <summary>A time zone choice inside a country.</summary>
public sealed class ZoneItem(TimeZoneOption option)
{
    public TimeZoneOption Option { get; } = option;

    public string Iana => Option.Id;

    public string WindowsId => Option.WindowsId;

    public bool IsDefault => Option.IsDefault;

    public string Offset => CountryItemViewModel.FormatOffset(CurrentHost.Zones, Option.WindowsId);

    public string Detail => string.IsNullOrEmpty(Offset) ? WindowsId : $"{Offset} · {WindowsId}";
}

/// <summary>A language choice inside a country.</summary>
public sealed class LanguageItem(LanguageOption option)
{
    public LanguageOption Option { get; } = option;

    public string Tag => Option.Tag;

    public string Display => Option.Name.Display(Loc.Inst.Language);

    public bool IsOfficial => Option.IsOfficial;

    public string Detail
    {
        get
        {
            var parts = new List<string> { Tag };
            if (IsOfficial)
            {
                parts.Add(Loc.Get("label.official"));
            }

            return string.Join(" · ", parts);
        }
    }
}

/// <summary>Tiny accessor so item view models can format offsets without a ctor dependency.</summary>
internal static class CurrentHost
{
    public static TimeZoneCatalog Zones => AppHost.Current.Zones;
}
