using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StoryBook.Models;
using StoryBook.Services;
using StoryBook.Tests.Support;

namespace StoryBook.Tests.Unit;

public sealed class DinosaurCatalogServiceTests
{
    [Fact]
    public void GetProfiles_loads_json_once_and_returns_sort_ordered_profiles()
    {
        DinosaurCatalogService service = CreateService();

        IReadOnlyList<DinosaurProfile> profiles = service.GetProfiles();
        IReadOnlyList<DinosaurProfile> secondRead = service.GetProfiles();

        Assert.Equal(8, profiles.Count);
        Assert.Same(profiles, secondRead);
        Assert.Equal(profiles.OrderBy(profile => profile.SortOrder).Select(profile => profile.Slug), profiles.Select(profile => profile.Slug));
    }

    [Fact]
    public void Load_failure_logs_path_and_throws_io_exception()
    {
        RecordingLogger<DinosaurCatalogService> logger = new();
        DinosaurCatalogService service = CreateService(logger, "Data/missing-dinosaurs.json");

        IOException exception = Assert.ThrowsAny<IOException>(() => service.GetProfiles());

        Assert.NotNull(exception);
        Assert.True(logger.Contains(LogLevel.Error, "missing-dinosaurs.json"));
    }

    [Fact]
    public void Invalid_catalog_logs_validation_errors_and_throws_clear_exception()
    {
        using TempContentFile file = TempContentFile.Write("{ \"version\": \"\", \"profiles\": [] }");
        RecordingLogger<DinosaurCatalogService> logger = new();
        DinosaurCatalogService service = CreateService(logger, file.Path);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => service.GetProfiles());

        Assert.Contains("failed validation", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(logger.Contains(LogLevel.Error, "Catalog version is required"));
        Assert.True(logger.Contains(LogLevel.Error, "exactly 8 profiles"));
    }

    [Fact]
    public void Absolute_content_path_loads_without_using_content_root()
    {
        string json = File.ReadAllText(Path.Combine(TestPaths.StoryBookRoot, "Data", "dinosaurs.json"));
        using TempContentFile file = TempContentFile.Write(json);
        DinosaurCatalogService service = CreateService(contentPath: file.Path);

        IReadOnlyList<DinosaurProfile> profiles = service.GetProfiles();

        Assert.Equal(8, profiles.Count);
        Assert.Equal("tyrannosaurus-rex", profiles[0].Slug);
    }

    [Fact]
    public void Unexpected_load_exception_is_logged_and_rethrown()
    {
        RecordingLogger<DinosaurCatalogService> logger = new();
        DinosaurCatalogService service = CreateService(logger, "bad\0path.json");

        ArgumentException exception = Assert.Throws<ArgumentException>(() => service.GetProfiles());

        Assert.NotNull(exception);
        Assert.True(logger.Contains(LogLevel.Error, "Unexpected error"));
    }

    [Fact]
    public void TryGetBySlug_resolves_known_slug_and_logs_unknown_slug()
    {
        RecordingLogger<DinosaurCatalogService> logger = new();
        DinosaurCatalogService service = CreateService(logger);

        bool foundKnown = service.TryGetBySlug("tyrannosaurus-rex", out DinosaurProfile? known);
        bool foundKnownWithWhitespace = service.TryGetBySlug(" TRICERATOPS ", out DinosaurProfile? knownWithWhitespace);
        bool foundUnknown = service.TryGetBySlug("not-a-real-slug", out DinosaurProfile? unknown);
        bool foundNull = service.TryGetBySlug(null, out DinosaurProfile? nullSlug);

        Assert.True(foundKnown);
        Assert.Equal("暴龍", known?.Names.Get(LanguageCode.ZhTW));
        Assert.True(foundKnownWithWhitespace);
        Assert.Equal("triceratops", knownWithWhitespace?.Slug);
        Assert.False(foundUnknown);
        Assert.Null(unknown);
        Assert.False(foundNull);
        Assert.Null(nullSlug);
        Assert.True(logger.Contains(LogLevel.Warning, "not-a-real-slug"));
    }

    [Fact]
    public void Localized_text_falls_back_to_chinese_when_requested_field_is_missing()
    {
        DinosaurText text = new()
        {
            ZhTW = "中文內容",
            En = ""
        };

        Assert.Equal("中文內容", text.Get(LanguageCode.En));
        Assert.Equal("中文內容", text.Get("bad-value"));
    }

    [Fact]
    public void Cached_slug_lookup_and_search_have_p95_under_200ms()
    {
        DinosaurCatalogService service = CreateService();
        _ = service.GetProfiles();
        List<long> durations = [];

        for (int i = 0; i < 100; i++)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            Assert.True(service.TryGetBySlug("pteranodon", out _));
            Assert.NotEmpty(service.Search("翼龍", LanguageCode.ZhTW));
            stopwatch.Stop();
            durations.Add(stopwatch.ElapsedMilliseconds);
        }

        long p95 = durations.Order().ElementAt(94);
        Assert.True(p95 < 200, $"p95 was {p95}ms");
    }

    [Fact]
    public void GetFirstProfile_returns_lowest_sort_order_and_summaries_stay_readable()
    {
        DinosaurCatalogService service = CreateService();

        DinosaurProfile first = service.GetFirstProfile();

        Assert.Equal("tyrannosaurus-rex", first.Slug);
        Assert.Equal(1, first.SortOrder);
        Assert.InRange(DinosaurContentValidator.CountReadableUnits(first.Summary.ZhTW, LanguageCode.ZhTW), 1, 200);
        Assert.InRange(DinosaurContentValidator.CountReadableUnits(first.Summary.En, LanguageCode.En), 1, 200);
    }

    [Fact]
    public void Previous_and_next_navigation_handles_first_middle_last_and_unknown_slugs()
    {
        DinosaurCatalogService service = CreateService();

        Assert.Null(service.GetPreviousProfile("tyrannosaurus-rex"));
        Assert.Equal("triceratops", service.GetNextProfile("tyrannosaurus-rex")?.Slug);

        Assert.Equal("tyrannosaurus-rex", service.GetPreviousProfile("triceratops")?.Slug);
        Assert.Equal("stegosaurus", service.GetNextProfile("triceratops")?.Slug);

        Assert.Equal("ankylosaurus", service.GetPreviousProfile("parasaurolophus")?.Slug);
        Assert.Null(service.GetNextProfile("parasaurolophus"));

        Assert.Null(service.GetPreviousProfile("not-a-real-slug"));
        Assert.Null(service.GetNextProfile("not-a-real-slug"));
        Assert.Null(service.GetPreviousProfile(null));
        Assert.Null(service.GetNextProfile(null));
    }

    [Fact]
    public void Search_matches_localized_fields_keywords_whitespace_punctuation_and_no_results()
    {
        DinosaurCatalogService service = CreateService();

        Assert.Equal("tyrannosaurus-rex", Assert.Single(service.Search(" 暴，龍! ", LanguageCode.ZhTW)).Slug);
        Assert.Contains(service.Search("Late Cretaceous", LanguageCode.En), profile => profile.Slug == "triceratops");
        Assert.Contains(service.Search("North America", LanguageCode.En), profile => profile.Slug == "ankylosaurus");
        Assert.Equal("ankylosaurus", Assert.Single(service.Search("club tail", LanguageCode.En)).Slug);
        Assert.Equal("pteranodon", Assert.Single(service.Search("不是恐龍", LanguageCode.ZhTW)).Slug);
        Assert.Empty(service.Search("沒有這種恐龍", LanguageCode.ZhTW));
        Assert.Equal(8, service.Search("   ", LanguageCode.En).Count);
    }

    private static DinosaurCatalogService CreateService(
        RecordingLogger<DinosaurCatalogService>? logger = null,
        string contentPath = "Data/dinosaurs.json")
    {
        return new DinosaurCatalogService(
            Options.Create(new DinosaurCatalogOptions { ContentPath = contentPath }),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new DinosaurContentValidator(),
            logger ?? new RecordingLogger<DinosaurCatalogService>());
    }

    private sealed class TempContentFile : IDisposable
    {
        private TempContentFile(string path)
        {
            Path = path;
        }

        public string Path { get; }

        public static TempContentFile Write(string contents)
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"storybook-dinosaurs-{Guid.NewGuid():N}.json");
            File.WriteAllText(path, contents);
            return new TempContentFile(path);
        }

        public void Dispose()
        {
            if (File.Exists(Path))
            {
                File.Delete(Path);
            }
        }
    }
}
