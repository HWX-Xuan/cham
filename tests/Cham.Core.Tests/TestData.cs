using System.IO;
using Cham.Core.Data;

namespace Cham.Core.Tests;

/// <summary>Shared access to the generated data set (found by walking up from the test binaries).</summary>
public static class TestData
{
    private static readonly Lazy<string> Directory = new(Find);

    public static string Path => Directory.Value;

    public static CountryCatalog Countries { get; } = CountryCatalog.Load(Directory.Value);

    public static TimeZoneCatalog Zones { get; } = TimeZoneCatalog.Load(Directory.Value);

    private static string Find()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = System.IO.Path.Combine(dir.FullName, "data");
            if (File.Exists(System.IO.Path.Combine(candidate, "countries.json")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("data/countries.json was not found above the test directory.");
    }
}
