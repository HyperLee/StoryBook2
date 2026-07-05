using System.Text.Json;
using StoryBook.Models;
using StoryBook.Services;
using StoryBook.Tests.Support;

namespace StoryBook.Tests.Unit;

public sealed class AquariumContentValidationTests
{
    private static readonly string[] ExpectedSlugs =
    [
        "clownfish",
        "seahorse",
        "sea-turtle",
        "jellyfish",
        "octopus",
        "shark",
        "stingray",
        "penguin",
        "seal",
        "dolphin",
        "starfish",
        "crab",
        "coral",
        "goldfish",
        "axolotl"
    ];

    [Fact]
    public void Catalog_json_matches_required_shape_and_fixed_animal_set()
    {
        AquariumCatalog catalog = LoadCatalog();

        Assert.False(string.IsNullOrWhiteSpace(catalog.Version));
        Assert.Equal(ExpectedSlugs, catalog.Animals.OrderBy(profile => profile.SortOrder).Select(profile => profile.Slug));
        Assert.Equal(15, catalog.Animals.Count);
        Assert.True(catalog.HabitatCategories.Count >= 5);
        Assert.All(catalog.HabitatCategories, category =>
        {
            Assert.Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$", category.Code);
            Assert.False(string.IsNullOrWhiteSpace(category.DisplayName.ZhTW));
            Assert.False(string.IsNullOrWhiteSpace(category.DisplayName.En));
        });
    }

    [Fact]
    public void Catalog_validation_enforces_bilingual_content_and_schema_aligned_paths()
    {
        AquariumCatalog catalog = LoadCatalog();
        AquariumContentValidator validator = new();

        AquariumContentValidationResult result = validator.ValidateCatalog(catalog);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(15, catalog.Animals.Select(profile => profile.Slug).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(Enumerable.Range(1, 15), catalog.Animals.Select(profile => profile.SortOrder).Order());
        Assert.All(catalog.Animals, profile =>
        {
            Assert.Contains(profile.HabitatCategory, catalog.HabitatCategories.Select(category => category.Code));
            Assert.StartsWith("/images/aquarium/", profile.MainImage.Path, StringComparison.Ordinal);
            Assert.StartsWith("/images/aquarium/", profile.Story.Illustration.Path, StringComparison.Ordinal);
            Assert.Equal("storybook-cute", profile.MainImage.StyleTag);
            Assert.Equal("storybook-cute", profile.Story.Illustration.StyleTag);
        });
    }

    [Fact]
    public void Summaries_stories_and_alt_text_fit_bilingual_readability_rules()
    {
        AquariumCatalog catalog = LoadCatalog();

        foreach (AquariumAnimalProfile profile in catalog.Animals)
        {
            Assert.InRange(AquariumContentValidator.CountReadableUnits(profile.Summary.ZhTW, LanguageCode.ZhTW), 1, 200);
            Assert.InRange(AquariumContentValidator.CountReadableUnits(profile.Summary.En, LanguageCode.En), 1, 200);
            Assert.InRange(AquariumContentValidator.CountReadableUnits(profile.Story.Body.ZhTW, LanguageCode.ZhTW), 100, 150);
            Assert.InRange(AquariumContentValidator.CountReadableUnits(profile.Story.Body.En, LanguageCode.En), 100, 150);
            Assert.NotEqual(Path.GetFileName(profile.MainImage.Path), profile.MainImage.AltText.ZhTW);
            Assert.NotEqual(Path.GetFileName(profile.MainImage.Path), profile.MainImage.AltText.En);
            Assert.NotEqual(Path.GetFileName(profile.Story.Illustration.Path), profile.Story.Illustration.AltText.ZhTW);
            Assert.NotEqual(Path.GetFileName(profile.Story.Illustration.Path), profile.Story.Illustration.AltText.En);
            Assert.False(string.IsNullOrWhiteSpace(profile.MainImage.AltText.ZhTW));
            Assert.False(string.IsNullOrWhiteSpace(profile.MainImage.AltText.En));
            Assert.False(string.IsNullOrWhiteSpace(profile.Story.Illustration.AltText.ZhTW));
            Assert.False(string.IsNullOrWhiteSpace(profile.Story.Illustration.AltText.En));
        }
    }

    [Fact]
    public void ValidateCatalog_reports_root_count_required_slug_and_duplicate_errors()
    {
        AquariumContentValidator validator = new();
        AquariumCatalog missingVersion = CreateCatalog(version: "");
        AquariumCatalog tooFewCategoriesAndAnimals = CreateCatalog(
            categories: [CreateCategory("freshwater", 1)],
            animals: [CreateAnimal("clownfish", 1)],
            version: "1.0");
        AquariumCatalog missingExpectedSlug = CreateCatalog(
            animals: ExpectedSlugs.Select((slug, index) => CreateAnimal(
                slug == "axolotl" ? "extra-fish" : slug,
                index + 1)).ToList(),
            version: "1.0");
        AquariumCatalog duplicateValues = CreateCatalog(
            categories:
            [
                CreateCategory("freshwater", 1),
                CreateCategory("freshwater", 1),
                CreateCategory("saltwater", 2),
                CreateCategory("deep-sea", 3),
                CreateCategory("coral-reef", 4)
            ],
            animals:
            [
                CreateAnimal("clownfish", 1),
                CreateAnimal("clownfish", 1)
            ],
            version: "1.0");

        AquariumContentValidationResult nullResult = validator.ValidateCatalog(null);
        AquariumContentValidationResult missingVersionResult = validator.ValidateCatalog(missingVersion);
        AquariumContentValidationResult tooFewResult = validator.ValidateCatalog(tooFewCategoriesAndAnimals);
        AquariumContentValidationResult missingSlugResult = validator.ValidateCatalog(missingExpectedSlug);
        AquariumContentValidationResult duplicateResult = validator.ValidateCatalog(duplicateValues);

        Assert.Contains(nullResult.Errors, error => error.Contains("missing", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(missingVersionResult.Errors, error => error.Contains("version", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(tooFewResult.Errors, error => error.Contains("at least 5 habitat categories", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(tooFewResult.Errors, error => error.Contains("exactly 15 aquarium animals", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(missingSlugResult.Errors, error => error.Contains("axolotl", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(duplicateResult.Errors, error => error.Contains("Duplicate habitat category code", StringComparison.Ordinal));
        Assert.Contains(duplicateResult.Errors, error => error.Contains("Duplicate habitat category sortOrder", StringComparison.Ordinal));
        Assert.Contains(duplicateResult.Errors, error => error.Contains("Duplicate slug", StringComparison.Ordinal));
        Assert.Contains(duplicateResult.Errors, error => error.Contains("Duplicate sortOrder", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateCatalog_reports_category_profile_text_image_keyword_and_readability_errors()
    {
        AquariumContentValidator validator = new();
        AquariumHabitatCategory invalidCategory = CreateCategory(
            "Bad Category",
            0,
            Text("", ""),
            Text("", ""));
        AquariumAnimalProfile invalidAnimal = CreateAnimal(
            "Bad Fish",
            sortOrder: 0,
            habitatCategory: "missing-category",
            names: Text("", ""),
            summary: Text("", string.Join(' ', Enumerable.Repeat("word", 201))),
            mainImage: Image("/images/dinosaurs/wrong.png", "bad-style", Text("wrong.png", "")),
            story: new AquariumStory
            {
                Title = Text("", ""),
                Body = Text("短", "short"),
                Illustration = Image(
                    "/images/aquarium/story.gif",
                    "flat",
                    Text("story.gif", ""),
                    Text("", ""))
            },
            searchKeywords: []);
        AquariumCatalog catalog = CreateCatalog(
            categories:
            [
                invalidCategory,
                CreateCategory("freshwater", 1),
                CreateCategory("saltwater", 2),
                CreateCategory("deep-sea", 3),
                CreateCategory("coral-reef", 4)
            ],
            animals: [invalidAnimal],
            version: "1.0");

        AquariumContentValidationResult result = validator.ValidateCatalog(catalog);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("habitat category code must be lowercase", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, error => error.Contains("habitat category is not allowed", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, error => error.Contains("habitat category sortOrder", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("displayName.zhTW", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("description.zhTW", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("slug is not in the fixed aquarium animal set", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("habitatCategory must match", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("sortOrder must be 1-15", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("names.zhTW", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("summary.en", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("mainImage.path", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("mainImage.styleTag", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("altText must not be the file name", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("story.title.zhTW", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("story.body.zhTW", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("story.illustration.caption.zhTW", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("searchKeywords must not be empty", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateCatalog_accepts_optional_valid_category_and_image_captions()
    {
        AquariumContentValidator validator = new();
        AquariumCatalog catalog = CreateCatalog(
            categories: CreateDefaultCategories(includeDescription: true),
            animals: ExpectedSlugs.Select((slug, index) => CreateAnimal(
                slug,
                index + 1,
                mainImage: Image(
                    $"/images/aquarium/{slug}-main.png",
                    "storybook-cute",
                    Text($"{slug} alt", $"{slug} alt en"),
                    Text("圖片說明", "Caption")))).ToList(),
            version: "1.0");

        AquariumContentValidationResult result = validator.ValidateCatalog(catalog);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void CountReadableUnits_handles_null_blank_english_words_and_chinese_letters_or_digits()
    {
        Assert.Equal(0, AquariumContentValidator.CountReadableUnits(null, LanguageCode.ZhTW));
        Assert.Equal(0, AquariumContentValidator.CountReadableUnits("   ", LanguageCode.En));
        Assert.Equal(3, AquariumContentValidator.CountReadableUnits("small reef friend", LanguageCode.En));
        Assert.Equal(4, AquariumContentValidator.CountReadableUnits(" 海星朋友! ", LanguageCode.ZhTW));
    }

    private static AquariumCatalog LoadCatalog()
    {
        string path = Path.Combine(TestPaths.StoryBookRoot, "Data", "aquarium.json");
        string json = File.ReadAllText(path);
        AquariumCatalog? catalog = JsonSerializer.Deserialize<AquariumCatalog>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return Assert.IsType<AquariumCatalog>(catalog);
    }

    private static AquariumCatalog CreateCatalog(
        List<AquariumHabitatCategory>? categories = null,
        List<AquariumAnimalProfile>? animals = null,
        string version = "1.0")
    {
        return new AquariumCatalog
        {
            Version = version,
            HabitatCategories = categories ?? CreateDefaultCategories(),
            Animals = animals ?? ExpectedSlugs.Select((slug, index) => CreateAnimal(slug, index + 1)).ToList()
        };
    }

    private static List<AquariumHabitatCategory> CreateDefaultCategories(bool includeDescription = false)
    {
        return
        [
            CreateCategory("freshwater", 1, description: includeDescription ? Text("淡水", "Freshwater") : null),
            CreateCategory("saltwater", 2, description: includeDescription ? Text("海水", "Saltwater") : null),
            CreateCategory("deep-sea", 3, description: includeDescription ? Text("深海", "Deep sea") : null),
            CreateCategory("coral-reef", 4, description: includeDescription ? Text("珊瑚礁", "Coral reef") : null),
            CreateCategory("polar", 5, description: includeDescription ? Text("極地", "Polar") : null)
        ];
    }

    private static AquariumHabitatCategory CreateCategory(
        string code,
        int sortOrder,
        AquariumText? displayName = null,
        AquariumText? description = null)
    {
        return new AquariumHabitatCategory
        {
            Code = code,
            SortOrder = sortOrder,
            DisplayName = displayName ?? Text("分類", "Category"),
            Description = description
        };
    }

    private static AquariumAnimalProfile CreateAnimal(
        string slug,
        int sortOrder,
        string habitatCategory = "freshwater",
        AquariumText? names = null,
        AquariumText? summary = null,
        AquariumImage? mainImage = null,
        AquariumStory? story = null,
        List<AquariumText>? searchKeywords = null)
    {
        return new AquariumAnimalProfile
        {
            Slug = slug,
            HabitatCategory = habitatCategory,
            SortOrder = sortOrder,
            Names = names ?? Text("名字", "Name"),
            Habitat = Text("清澈水域", "Clear water"),
            Diet = Text("小小食物", "Small food"),
            DiscoveryLocations = Text("水邊", "Waterside"),
            Summary = summary ?? Text("溫柔的海洋朋友喜歡分享新發現。", "A gentle aquarium friend likes sharing discoveries."),
            MainImage = mainImage ?? Image($"/images/aquarium/{slug}-main.png", "storybook-cute", Text("主要圖片", "Main image")),
            Story = story ?? new AquariumStory
            {
                Title = Text("故事標題", "Story title"),
                Body = Text(new string('海', 100), string.Join(' ', Enumerable.Repeat("friend", 100))),
                Illustration = Image($"/images/aquarium/{slug}-story.png", "storybook-cute", Text("故事圖片", "Story image"))
            },
            SearchKeywords = searchKeywords ?? [Text("朋友", "friend")]
        };
    }

    private static AquariumImage Image(
        string path,
        string styleTag,
        AquariumText altText,
        AquariumText? caption = null)
    {
        return new AquariumImage
        {
            Path = path,
            StyleTag = styleTag,
            AltText = altText,
            Caption = caption
        };
    }

    private static AquariumText Text(string zhTW, string en)
    {
        return new AquariumText
        {
            ZhTW = zhTW,
            En = en
        };
    }
}
