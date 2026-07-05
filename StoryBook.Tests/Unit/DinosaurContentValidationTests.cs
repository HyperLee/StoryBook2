using System.Text.Json;
using StoryBook.Models;
using StoryBook.Services;
using StoryBook.Tests.Support;

namespace StoryBook.Tests.Unit;

public sealed class DinosaurContentValidationTests
{
    private static readonly string[] ExpectedSlugs =
    [
        "tyrannosaurus-rex",
        "triceratops",
        "stegosaurus",
        "brachiosaurus",
        "velociraptor",
        "pteranodon",
        "ankylosaurus",
        "parasaurolophus"
    ];

    [Fact]
    public void Catalog_json_matches_required_shape_and_contains_eight_profiles()
    {
        DinosaurCatalog catalog = LoadCatalog();

        Assert.Equal("1.0", catalog.Version);
        Assert.Equal(8, catalog.Profiles.Count);
        Assert.All(catalog.Profiles, profile =>
        {
            Assert.False(string.IsNullOrWhiteSpace(profile.Slug));
            Assert.Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$", profile.Slug);
            Assert.False(string.IsNullOrWhiteSpace(profile.Names.ZhTW));
            Assert.False(string.IsNullOrWhiteSpace(profile.Names.En));
            Assert.StartsWith("/images/dinosaurs/", profile.MainImage.Path, StringComparison.Ordinal);
            Assert.Equal("storybook-cute", profile.MainImage.StyleTag);
        });
    }

    [Fact]
    public void Catalog_validation_enforces_foundation_content_rules()
    {
        DinosaurCatalog catalog = LoadCatalog();
        DinosaurContentValidator validator = new();

        DinosaurContentValidationResult result = validator.ValidateCatalog(catalog);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(8, catalog.Profiles.Select(profile => profile.Slug).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(Enumerable.Range(1, 8), catalog.Profiles.Select(profile => profile.SortOrder).Order());
        Assert.Contains(catalog.Profiles, profile =>
            profile.Slug == "pteranodon"
            && profile.Category == "prehistoric-flying-reptile"
            && !string.IsNullOrWhiteSpace(profile.NotDinosaurNote?.ZhTW)
            && !string.IsNullOrWhiteSpace(profile.NotDinosaurNote?.En));
    }

    [Fact]
    public void Summaries_stories_and_alt_text_fit_bilingual_readability_rules()
    {
        DinosaurCatalog catalog = LoadCatalog();

        foreach (DinosaurProfile profile in catalog.Profiles)
        {
            Assert.InRange(DinosaurContentValidator.CountReadableUnits(profile.Summary.ZhTW, LanguageCode.ZhTW), 1, 200);
            Assert.InRange(DinosaurContentValidator.CountReadableUnits(profile.Summary.En, LanguageCode.En), 1, 200);
            Assert.InRange(DinosaurContentValidator.CountReadableUnits(profile.Story.Body.ZhTW, LanguageCode.ZhTW), 100, 150);
            Assert.InRange(DinosaurContentValidator.CountReadableUnits(profile.Story.Body.En, LanguageCode.En), 100, 150);
            Assert.NotEqual(Path.GetFileName(profile.MainImage.Path), profile.MainImage.AltText.ZhTW);
            Assert.NotEqual(Path.GetFileName(profile.Story.Illustration.Path), profile.Story.Illustration.AltText.En);
            Assert.False(string.IsNullOrWhiteSpace(profile.MainImage.AltText.En));
            Assert.False(string.IsNullOrWhiteSpace(profile.Story.Illustration.AltText.ZhTW));
        }
    }

    [Fact]
    public void Stories_keep_warm_tone_and_storybook_illustration_style()
    {
        DinosaurCatalog catalog = LoadCatalog();
        string[] disallowedTone = ["血", "殺", "嚇", "scary", "kill", "blood"];
        string[] warmToneMarkers = ["朋友", "大家", "小恐龍", "溫柔", "分享", "友情", "幫"];

        foreach (DinosaurProfile profile in catalog.Profiles)
        {
            string zhStory = profile.Story.Body.ZhTW;
            string enStory = profile.Story.Body.En;

            Assert.Contains(warmToneMarkers, marker => zhStory.Contains(marker, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(disallowedTone, word => zhStory.Contains(word, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(disallowedTone, word => enStory.Contains(word, StringComparison.OrdinalIgnoreCase));
            Assert.Equal("storybook-cute", profile.Story.Illustration.StyleTag);
        }
    }

    [Fact]
    public void ValidateCatalog_reports_root_count_duplicate_and_pteranodon_errors()
    {
        DinosaurContentValidator validator = new();
        DinosaurCatalog missingVersion = CreateCatalog();
        DinosaurCatalog missingPteranodon = CreateCatalog(
            ExpectedSlugs.Select((slug, index) => CreateProfile(
                slug == "pteranodon" ? "pteranodon-copy" : slug,
                index + 1,
                "dinosaur")).ToList());
        DinosaurCatalog wrongPteranodonCategory = CreateCatalog(
            ExpectedSlugs.Select((slug, index) => CreateProfile(slug, index + 1, "dinosaur")).ToList(),
            version: "1.0");
        DinosaurCatalog duplicates = CreateCatalog(
            [
                CreateProfile("duplicate", 1),
                CreateProfile("duplicate", 1)
            ],
            version: "1.0");

        DinosaurContentValidationResult nullResult = validator.ValidateCatalog(null);
        DinosaurContentValidationResult missingVersionResult = validator.ValidateCatalog(missingVersion);
        DinosaurContentValidationResult missingPteranodonResult = validator.ValidateCatalog(missingPteranodon);
        DinosaurContentValidationResult wrongPteranodonResult = validator.ValidateCatalog(wrongPteranodonCategory);
        DinosaurContentValidationResult duplicateResult = validator.ValidateCatalog(duplicates);

        Assert.Contains(nullResult.Errors, error => error.Contains("missing", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(missingVersionResult.Errors, error => error.Contains("version", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(duplicateResult.Errors, error => error.Contains("exactly 8", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(duplicateResult.Errors, error => error.Contains("duplicate slug", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(duplicateResult.Errors, error => error.Contains("duplicate sortOrder", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(missingPteranodonResult.Errors, error => error.Contains("Pteranodon profile is required", StringComparison.Ordinal));
        Assert.Contains(wrongPteranodonResult.Errors, error => error.Contains("Pteranodon must be categorized", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateCatalog_reports_profile_text_image_story_keyword_and_readability_errors()
    {
        DinosaurContentValidator validator = new();
        DinosaurProfile invalidProfile = CreateProfile(
            "Bad Slug",
            sortOrder: 0,
            category: "robot",
            names: Text("", ""),
            summary: Text("", string.Join(' ', Enumerable.Repeat("word", 201))),
            mainImage: Image("/images/aquarium/wrong.png", "bad-style", Text("wrong.png", "")),
            story: new DinosaurStory
            {
                Title = Text("", ""),
                Body = Text("太短", "short"),
                Illustration = Image(
                    "/images/dinosaurs/story.gif",
                    "flat",
                    Text("story.gif", ""),
                    Text("", ""))
            },
            searchKeywords: []);
        DinosaurProfile flyingWithoutNote = CreateProfile(
            "pteranodon",
            sortOrder: 6,
            category: "prehistoric-flying-reptile",
            includeNotDinosaurNote: false);
        DinosaurCatalog catalog = CreateCatalog([invalidProfile, flyingWithoutNote], version: "1.0");

        DinosaurContentValidationResult result = validator.ValidateCatalog(catalog);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("slug must be lowercase", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, error => error.Contains("category is invalid", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, error => error.Contains("sortOrder must be 1-8", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, error => error.Contains("names.zhTW", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("summary.en", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("mainImage.path", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("mainImage.styleTag", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("altText must not be the file name", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("story.title.zhTW", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("story.body.zhTW", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("story.illustration.caption.zhTW", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("notDinosaurNote is required", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("searchKeywords must not be empty", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateCatalog_accepts_optional_valid_image_captions()
    {
        DinosaurContentValidator validator = new();
        DinosaurCatalog catalog = CreateCatalog(
            ExpectedSlugs.Select((slug, index) => CreateProfile(
                slug,
                index + 1,
                slug == "pteranodon" ? "prehistoric-flying-reptile" : "dinosaur",
                mainImage: Image(
                    $"/images/dinosaurs/{slug}-main.png",
                    "storybook-cute",
                    Text($"{slug} alt", $"{slug} alt en"),
                    Text("圖片說明", "Caption")))).ToList(),
            version: "1.0");

        DinosaurContentValidationResult result = validator.ValidateCatalog(catalog);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void CountReadableUnits_handles_null_blank_english_words_and_chinese_visible_characters()
    {
        Assert.Equal(0, DinosaurContentValidator.CountReadableUnits(null, LanguageCode.ZhTW));
        Assert.Equal(0, DinosaurContentValidator.CountReadableUnits("   ", LanguageCode.En));
        Assert.Equal(3, DinosaurContentValidator.CountReadableUnits("big kind friend", LanguageCode.En));
        Assert.Equal(4, DinosaurContentValidator.CountReadableUnits(" 溫柔朋友 ", LanguageCode.ZhTW));
    }

    private static DinosaurCatalog LoadCatalog()
    {
        string path = Path.Combine(TestPaths.StoryBookRoot, "Data", "dinosaurs.json");
        string json = File.ReadAllText(path);
        DinosaurCatalog? catalog = JsonSerializer.Deserialize<DinosaurCatalog>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return Assert.IsType<DinosaurCatalog>(catalog);
    }

    private static DinosaurCatalog CreateCatalog(List<DinosaurProfile>? profiles = null, string version = "")
    {
        return new DinosaurCatalog
        {
            Version = version,
            Profiles = profiles ?? ExpectedSlugs.Select((slug, index) => CreateProfile(
                slug,
                index + 1,
                slug == "pteranodon" ? "prehistoric-flying-reptile" : "dinosaur")).ToList()
        };
    }

    private static DinosaurProfile CreateProfile(
        string slug,
        int sortOrder,
        string category = "dinosaur",
        DinosaurText? names = null,
        DinosaurText? summary = null,
        DinosaurIllustration? mainImage = null,
        DinosaurStory? story = null,
        DinosaurText? notDinosaurNote = default,
        bool includeNotDinosaurNote = true,
        List<DinosaurText>? searchKeywords = null)
    {
        return new DinosaurProfile
        {
            Slug = slug,
            Category = category,
            SortOrder = sortOrder,
            Names = names ?? Text("名字", "Name"),
            Periods = Text("白堊紀", "Cretaceous"),
            Diet = Text("草食性", "Herbivore"),
            DiscoveryLocations = Text("森林", "Forest"),
            SizeDescription = Text("像公車一樣長", "As long as a bus"),
            Summary = summary ?? Text("溫柔的朋友喜歡分享新發現。", "A gentle friend likes sharing discoveries."),
            NotDinosaurNote = category == "prehistoric-flying-reptile" && includeNotDinosaurNote
                ? notDinosaurNote ?? Text("牠是會飛的史前爬行動物。", "It is a prehistoric flying reptile.")
                : notDinosaurNote,
            MainImage = mainImage ?? Image($"/images/dinosaurs/{slug}-main.png", "storybook-cute", Text("主要圖片", "Main image")),
            Story = story ?? new DinosaurStory
            {
                Title = Text("故事標題", "Story title"),
                Body = Text(new string('溫', 100), string.Join(' ', Enumerable.Repeat("friend", 100))),
                Illustration = Image($"/images/dinosaurs/{slug}-story.png", "storybook-cute", Text("故事圖片", "Story image"))
            },
            SearchKeywords = searchKeywords ?? [Text("朋友", "friend")]
        };
    }

    private static DinosaurIllustration Image(
        string path,
        string styleTag,
        DinosaurText altText,
        DinosaurText? caption = null)
    {
        return new DinosaurIllustration
        {
            Path = path,
            StyleTag = styleTag,
            AltText = altText,
            Caption = caption
        };
    }

    private static DinosaurText Text(string zhTW, string en)
    {
        return new DinosaurText
        {
            ZhTW = zhTW,
            En = en
        };
    }
}
