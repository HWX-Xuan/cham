using System.ComponentModel;
using System.Globalization;
using System.Windows;

namespace Cham.App.Infrastructure;

/// <summary>
/// UI strings resolved from <c>Strings/{language}.xaml</c> at runtime, so the language
/// can be switched without restarting the app.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    private static readonly Dictionary<string, ResourceDictionary> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Loc Inst { get; } = new();

    private Loc()
    {
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised after the language changed so views can rebuild localized strings.</summary>
    public static event EventHandler? LanguageChanged;

    public string Language { get; private set; } = "zh-Hans";

    /// <summary>Indexer consumed by XAML: <c>Path=[app.name]</c>.</summary>
    public string this[string key] => Get(key);

    public static string Get(string key)
    {
        foreach (var language in new[] { Inst.Language, "zh-Hans" })
        {
            var dictionary = Load(language);
            if (dictionary.Contains(key) && dictionary[key] is string text)
            {
                return text;
            }
        }

        return $"[{key}]";
    }

    public static string Format(string key, params object?[] args)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, Get(key), args);
        }
        catch (FormatException)
        {
            return Get(key);
        }
    }

    /// <summary>Applies <c>auto</c>, <c>zh-Hans</c> or <c>en</c>.</summary>
    public static void Apply(string language)
    {
        var effective = Resolve(language);
        if (string.Equals(Inst.Language, effective, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Inst.Language = effective;
        Inst.PropertyChanged?.Invoke(Inst, new PropertyChangedEventArgs("Item[]"));
        LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    public static string Resolve(string language)
    {
        if (string.Equals(language, "zh-Hans", StringComparison.OrdinalIgnoreCase)
            || string.Equals(language, "zh", StringComparison.OrdinalIgnoreCase)
            || string.Equals(language, "zh-CN", StringComparison.OrdinalIgnoreCase))
        {
            return "zh-Hans";
        }

        if (string.Equals(language, "en", StringComparison.OrdinalIgnoreCase))
        {
            return "en";
        }

        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? "zh-Hans" : "en";
    }

    private static ResourceDictionary Load(string language)
    {
        if (Cache.TryGetValue(language, out var cached))
        {
            return cached;
        }

        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/Cham;component/Strings/{language}.xaml", UriKind.Absolute),
        };
        Cache[language] = dictionary;
        return dictionary;
    }
}
