using System.Text.Json;
using Microsoft.Extensions.Options;
using StoryBook.Models;
using StoryBook.Services;
using StoryBook.Tests.Support;

namespace StoryBook.Tests.Unit;

public sealed class QuizCatalogServiceTests
{
    [Fact]
    public void QuizScopeParser_supports_known_scopes_and_falls_back_to_all()
    {
        Assert.Equal(QuizScope.All, QuizScopeParser.ParseOrDefault("all"));
        Assert.Equal(QuizScope.Dinosaurs, QuizScopeParser.ParseOrDefault("dinosaurs"));
        Assert.Equal(QuizScope.Aquarium, QuizScopeParser.ParseOrDefault("aquarium"));
        Assert.Equal(QuizScope.All, QuizScopeParser.ParseOrDefault("space"));
        Assert.Equal(QuizScope.All, QuizScopeParser.ParseOrDefault(null));
    }

    [Fact]
    public void GetSnapshot_loads_default_relative_content_path()
    {
        QuizCatalogService service = new(
            Options.Create(new QuizCatalogOptions()),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new QuizContentValidator(),
            CreateDinosaurCatalog("Data/dinosaurs.json"),
            CreateAquariumCatalog("Data/aquarium.json"),
            new RecordingLogger<QuizCatalogService>());

        QuizCatalogSnapshot snapshot = service.GetSnapshot();

        Assert.True(snapshot.HasAnyQuestion);
        Assert.Equal(2, snapshot.SourceStatuses.Count);
    }

    [Fact]
    public void GetQuestionViews_uses_stable_source_sort_order_sort_order_and_id()
    {
        using QuizCatalogServiceTestContext context = CreateContext(
            CreateQuestion("aquarium-first", "aquarium", 1),
            CreateQuestion("dinosaurs-second-id", "dinosaurs", 2),
            CreateQuestion("dinosaurs-first-b", "dinosaurs", 1),
            CreateQuestion("dinosaurs-first-a", "dinosaurs", 1));

        IReadOnlyList<QuizQuestionView> questions = context.Service.GetQuestionViews(QuizScope.All, LanguageCode.ZhTW);

        Assert.Equal(
            ["dinosaurs-first-a", "dinosaurs-first-b", "dinosaurs-second-id", "aquarium-first"],
            questions.Select(question => question.Id));
    }

    [Fact]
    public void GetQuestionViews_filters_by_scope_and_invalid_scope_falls_back_to_all()
    {
        using QuizCatalogServiceTestContext context = CreateContext(
            CreateQuestion("aquarium-question", "aquarium", 1),
            CreateQuestion("dinosaurs-question", "dinosaurs", 1));

        IReadOnlyList<QuizQuestionView> dinosaurQuestions = context.Service.GetQuestionViews(QuizScope.Dinosaurs, LanguageCode.ZhTW);
        IReadOnlyList<QuizQuestionView> aquariumQuestions = context.Service.GetQuestionViews(QuizScope.Aquarium, LanguageCode.ZhTW);
        QuizScope fallbackScope = QuizScopeParser.ParseOrDefault("invalid");
        IReadOnlyList<QuizQuestionView> fallbackQuestions = context.Service.GetQuestionViews(fallbackScope, LanguageCode.ZhTW);

        Assert.All(dinosaurQuestions, question => Assert.Equal("dinosaurs", question.SourceCode));
        Assert.All(aquariumQuestions, question => Assert.Equal("aquarium", question.SourceCode));
        Assert.Equal(2, fallbackQuestions.Count);
    }

    [Fact]
    public void GetNextQuestionId_cycles_within_selected_scope_and_uses_first_for_unknown_question()
    {
        using QuizCatalogServiceTestContext context = CreateContext(
            CreateQuestion("a-dino", "dinosaurs", 1),
            CreateQuestion("b-dino", "dinosaurs", 2),
            CreateQuestion("a-aquarium", "aquarium", 1));

        Assert.Equal("b-dino", context.Service.GetNextQuestionId(QuizScope.Dinosaurs, "a-dino"));
        Assert.Equal("a-dino", context.Service.GetNextQuestionId(QuizScope.Dinosaurs, "b-dino"));
        Assert.Equal("a-dino", context.Service.GetNextQuestionId(QuizScope.Dinosaurs, "unknown"));
        Assert.Equal("a-aquarium", context.Service.GetNextQuestionId(QuizScope.Aquarium, "a-aquarium"));
    }

    [Fact]
    public void Empty_scope_returns_no_question_no_next_id_and_needs_selection_result()
    {
        using QuizCatalogServiceTestContext context = CreateContext(CreateQuestion("a-aquarium", "aquarium", 1));

        QuizQuestionView? view = context.Service.GetQuestionView(QuizScope.Dinosaurs, "missing", LanguageCode.ZhTW);
        string? nextId = context.Service.GetNextQuestionId(QuizScope.Dinosaurs, "missing");
        QuizAnswerResult result = context.Service.EvaluateAnswer(QuizScope.Dinosaurs, " Missing ", "one", LanguageCode.En);

        Assert.Null(view);
        Assert.Null(nextId);
        Assert.False(result.IsAnswered);
        Assert.Equal("missing", result.QuestionId);
        Assert.Equal("one", result.SelectedOptionId);
        Assert.Contains("choose one answer", result.GetFeedback(LanguageCode.En), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EvaluateAnswer_returns_correct_feedback_and_explanation_without_persisting_state()
    {
        using QuizCatalogServiceTestContext context = CreateContext(CreateQuestion("a-dino", "dinosaurs", 1));

        QuizAnswerResult result = context.Service.EvaluateAnswer(QuizScope.Dinosaurs, "a-dino", "one", LanguageCode.ZhTW);
        QuizQuestionView viewAfterAnswer = Assert.Single(context.Service.GetQuestionViews(QuizScope.Dinosaurs, LanguageCode.ZhTW));

        Assert.True(result.IsAnswered);
        Assert.True(result.IsCorrect);
        Assert.Equal("one", result.SelectedOptionId);
        Assert.Equal("答對了", result.GetFeedback(LanguageCode.ZhTW));
        Assert.Equal("因為故事這樣說。", result.GetExplanation(LanguageCode.ZhTW));
        Assert.DoesNotContain("CorrectOptionId", JsonSerializer.Serialize(viewAfterAnswer));
        Assert.DoesNotContain("one", viewAfterAnswer.NextQuestionHref, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EvaluateAnswer_returns_kind_wrong_feedback_for_wrong_answer()
    {
        using QuizCatalogServiceTestContext context = CreateContext(CreateQuestion("a-dino", "dinosaurs", 1));

        QuizAnswerResult result = context.Service.EvaluateAnswer(QuizScope.Dinosaurs, "a-dino", "two", LanguageCode.En);

        Assert.True(result.IsAnswered);
        Assert.False(result.IsCorrect);
        Assert.Equal("two", result.SelectedOptionId);
        Assert.Equal("Try again", result.GetFeedback(LanguageCode.En));
        Assert.Equal("The story says so.", result.GetExplanation(LanguageCode.En));
    }

    [Fact]
    public void EvaluateAnswer_treats_unknown_or_missing_option_as_not_answered()
    {
        using QuizCatalogServiceTestContext context = CreateContext(CreateQuestion("a-dino", "dinosaurs", 1));

        QuizAnswerResult missing = context.Service.EvaluateAnswer(QuizScope.Dinosaurs, "a-dino", null, LanguageCode.ZhTW);
        QuizAnswerResult unknown = context.Service.EvaluateAnswer(QuizScope.Dinosaurs, "a-dino", "missing-option", LanguageCode.En);

        Assert.False(missing.IsAnswered);
        Assert.Null(missing.IsCorrect);
        Assert.Null(missing.SelectedOptionId);
        Assert.Contains("請先選一個答案", missing.GetFeedback(LanguageCode.ZhTW));
        Assert.Null(missing.GetExplanation(LanguageCode.ZhTW));
        Assert.False(unknown.IsAnswered);
        Assert.Null(unknown.IsCorrect);
        Assert.Equal("missing-option", unknown.SelectedOptionId);
        Assert.Contains("choose one answer", unknown.GetFeedback(LanguageCode.En), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GetQuestionViews_resolves_related_stories_to_canonical_hrefs_labels_and_source_metadata()
    {
        using QuizCatalogServiceTestContext context = CreateContext(
            CreateQuestion("triceratops-review", "dinosaurs", 1, "triceratops"));

        QuizQuestionView question = Assert.Single(context.Service.GetQuestionViews(QuizScope.Dinosaurs, LanguageCode.ZhTW));
        QuizRelatedStoryView relatedStory = Assert.Single(question.RelatedStories);

        Assert.Equal(ExplorationSourceType.Dinosaurs, relatedStory.Source);
        Assert.Equal("dinosaurs", relatedStory.SourceCode);
        Assert.Equal("triceratops", relatedStory.Slug);
        Assert.Equal("/dinosaurs/triceratops", relatedStory.Href);
        Assert.Equal("恐龍", relatedStory.GetSourceLabel(LanguageCode.ZhTW));
        Assert.Equal("Dinosaurs", relatedStory.GetSourceLabel(LanguageCode.En));
        Assert.Equal("去讀三角龍故事", relatedStory.GetLabel(LanguageCode.ZhTW));
        Assert.Equal("Read the Triceratops story", relatedStory.GetLabel(LanguageCode.En));
    }

    [Fact]
    public void GetSnapshot_rejects_duplicate_and_missing_related_story_references()
    {
        QuizQuestion valid = CreateQuestion("valid-reference", "dinosaurs", 1, "triceratops");
        QuizQuestion duplicate = CreateQuestion(
            "duplicate-reference",
            "dinosaurs",
            2,
            "triceratops",
            additionalRelatedStories: [new QuizStoryReference { Source = "dinosaurs", Slug = "triceratops", SortOrder = 2 }]);
        QuizQuestion missing = CreateQuestion("missing-reference", "dinosaurs", 3, "missing-story");
        using QuizCatalogServiceTestContext context = CreateContext(valid, duplicate, missing);

        QuizCatalogSnapshot snapshot = context.Service.GetSnapshot();

        QuizQuestion remaining = Assert.Single(snapshot.Questions);
        Assert.Equal("valid-reference", remaining.Id);
        Assert.Equal(2, snapshot.InvalidQuestionCount);
    }

    [Fact]
    public void GetSnapshot_filters_partially_invalid_questions_and_counts_invalid_question_diagnostics()
    {
        QuizQuestion valid = CreateQuestion("valid-reference", "dinosaurs", 1, "triceratops");
        QuizQuestion invalid = CreateQuestion("invalid-difficulty", "dinosaurs", 2, "triceratops", difficulty: "hard");
        using QuizCatalogServiceTestContext context = CreateContext(valid, invalid);

        QuizCatalogSnapshot snapshot = context.Service.GetSnapshot();

        QuizQuestion remaining = Assert.Single(snapshot.Questions);
        Assert.Equal("valid-reference", remaining.Id);
        Assert.Equal(1, snapshot.InvalidQuestionCount);
    }

    [Fact]
    public void GetSnapshot_reports_invalid_or_unreadable_root_catalog_as_unavailable_without_throwing()
    {
        RecordingLogger<QuizCatalogService> invalidLogger = new();
        using QuizCatalogServiceTestContext invalidContext = CreateContextFromJson(
            "{ \"version\": 2, \"questions\": [] }",
            invalidLogger);
        RecordingLogger<QuizCatalogService> unreadableLogger = new();
        using QuizCatalogServiceTestContext unreadableContext = CreateContextFromJson(
            "{ not valid json",
            unreadableLogger);

        QuizCatalogSnapshot invalidSnapshot = invalidContext.Service.GetSnapshot();
        QuizCatalogSnapshot unreadableSnapshot = unreadableContext.Service.GetSnapshot();

        Assert.Empty(invalidSnapshot.Questions);
        Assert.True(invalidSnapshot.HasAllSourcesFailed);
        Assert.All(invalidSnapshot.SourceStatuses, status => Assert.Equal("catalog-invalid", status.ReasonCode));
        Assert.True(invalidLogger.Contains(Microsoft.Extensions.Logging.LogLevel.Warning, "root validation failed"));

        Assert.Empty(unreadableSnapshot.Questions);
        Assert.True(unreadableSnapshot.HasAllSourcesFailed);
        Assert.All(unreadableSnapshot.SourceStatuses, status => Assert.Equal("catalog-load-failed", status.ReasonCode));
        Assert.True(unreadableLogger.Contains(Microsoft.Extensions.Logging.LogLevel.Warning, "catalog-load-failed"));
    }

    [Fact]
    public void GetSnapshot_reports_available_source_with_zero_questions_as_source_empty()
    {
        using QuizCatalogServiceTestContext context = CreateContext(CreateQuestion("valid-dino", "dinosaurs", 1, "triceratops"));

        QuizCatalogSnapshot snapshot = context.Service.GetSnapshot();

        QuizSourceStatus aquarium = Assert.Single(snapshot.SourceStatuses, status => status.Source == ExplorationSourceType.Aquarium);
        Assert.True(aquarium.IsAvailable);
        Assert.Equal(15, aquarium.StoryCount);
        Assert.Equal(0, aquarium.QuestionCount);
        Assert.Equal("source-empty", aquarium.ReasonCode);
        Assert.False(string.IsNullOrWhiteSpace(aquarium.GetFriendlyMessage(LanguageCode.ZhTW)));
    }

    [Fact]
    public void GetSnapshot_rejects_missing_aquarium_related_story_reference()
    {
        QuizQuestion valid = CreateQuestion("valid-aquarium", "aquarium", 1, "clownfish");
        QuizQuestion missingAquarium = CreateQuestion("missing-aquarium", "aquarium", 2, "missing-clownfish");
        using QuizCatalogServiceTestContext context = CreateContext(valid, missingAquarium);

        QuizCatalogSnapshot snapshot = context.Service.GetSnapshot();

        QuizQuestion remaining = Assert.Single(snapshot.Questions);
        Assert.Equal("valid-aquarium", remaining.Id);
        Assert.Equal(1, snapshot.InvalidQuestionCount);
    }

    [Fact]
    public void GetSnapshot_reports_source_failure_status_friendly_message_and_sanitized_logging()
    {
        RecordingLogger<QuizCatalogService> logger = new();
        using QuizCatalogServiceTestContext context = CreateContextWithStoryPaths(
            [
                CreateQuestion("valid-dino", "dinosaurs", 1, "triceratops"),
                CreateQuestion("aquarium-unavailable", "aquarium", 1, "clownfish")
            ],
            logger,
            aquariumContentPath: "Data/not-found-aquarium.json");

        QuizCatalogSnapshot snapshot = context.Service.GetSnapshot();

        Assert.True(snapshot.HasPartialSourceFailure);
        QuizSourceStatus aquarium = Assert.Single(snapshot.SourceStatuses, status => status.Source == ExplorationSourceType.Aquarium);
        Assert.False(aquarium.IsAvailable);
        Assert.False(string.IsNullOrWhiteSpace(aquarium.GetFriendlyMessage(LanguageCode.ZhTW)));
        QuizQuestion remaining = Assert.Single(snapshot.Questions);
        Assert.Equal("valid-dino", remaining.Id);
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("source-unavailable", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(logger.Entries, entry => entry.Message.Contains("not-found-aquarium", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(logger.Entries, entry => entry.Message.Contains(TestPaths.StoryBookRoot, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Quiz_text_language_parser_and_projection_fallbacks_never_return_blank_display_text()
    {
        QuizText text = new()
        {
            ZhTW = "繁體中文",
            En = ""
        };
        using QuizCatalogServiceTestContext context = CreateContext(CreateQuestion("fallback-question", "dinosaurs", 1, "triceratops"));

        QuizQuestionView question = Assert.Single(context.Service.GetQuestionViews(QuizScope.Dinosaurs, LanguageCode.En));

        Assert.Equal("繁體中文", text.Get(LanguageCode.En));
        Assert.Equal(LanguageCode.ZhTW, LanguageCodeParser.ParseOrDefault("not-a-language"));
        Assert.False(string.IsNullOrWhiteSpace(question.PromptZhTW));
        Assert.False(string.IsNullOrWhiteSpace(question.PromptEn));
        Assert.All(question.Options, option =>
        {
            Assert.False(string.IsNullOrWhiteSpace(option.TextZhTW));
            Assert.False(string.IsNullOrWhiteSpace(option.TextEn));
        });
        Assert.Equal("恐龍", question.GetSourceLabel(LanguageCode.ZhTW));
        Assert.Equal("Dinosaurs", question.GetSourceLabel(LanguageCode.En));
        Assert.All(question.RelatedStories, story =>
        {
            Assert.False(string.IsNullOrWhiteSpace(story.GetSourceLabel(LanguageCode.ZhTW)));
            Assert.False(string.IsNullOrWhiteSpace(story.GetSourceLabel(LanguageCode.En)));
        });
    }

    private static QuizCatalogServiceTestContext CreateContext(params QuizQuestion[] questions)
    {
        return CreateContextWithStoryPaths(questions);
    }

    private static QuizCatalogServiceTestContext CreateContextFromJson(
        string json,
        RecordingLogger<QuizCatalogService>? logger = null)
    {
        string path = Path.Combine(Path.GetTempPath(), $"storybook-quiz-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);

        QuizCatalogService service = new(
            Options.Create(new QuizCatalogOptions { ContentPath = path }),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new QuizContentValidator(),
            CreateDinosaurCatalog("Data/dinosaurs.json"),
            CreateAquariumCatalog("Data/aquarium.json"),
            logger ?? new RecordingLogger<QuizCatalogService>());

        return new QuizCatalogServiceTestContext(path, service);
    }

    private static QuizCatalogServiceTestContext CreateContextWithStoryPaths(
        IReadOnlyList<QuizQuestion> questions,
        RecordingLogger<QuizCatalogService>? logger = null,
        string dinosaurContentPath = "Data/dinosaurs.json",
        string aquariumContentPath = "Data/aquarium.json")
    {
        string path = Path.Combine(Path.GetTempPath(), $"storybook-quiz-{Guid.NewGuid():N}.json");
        QuizCatalog catalog = new()
        {
            Version = 1,
            Questions = questions
        };
        string json = JsonSerializer.Serialize(catalog, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        File.WriteAllText(path, json);

        QuizCatalogService service = new(
            Options.Create(new QuizCatalogOptions { ContentPath = path }),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new QuizContentValidator(),
            CreateDinosaurCatalog(dinosaurContentPath),
            CreateAquariumCatalog(aquariumContentPath),
            logger ?? new RecordingLogger<QuizCatalogService>());

        return new QuizCatalogServiceTestContext(path, service);
    }

    private static QuizQuestion CreateQuestion(
        string id,
        string source,
        int sortOrder,
        string? relatedSlug = null,
        QuizStoryReference[]? additionalRelatedStories = null,
        string difficulty = "easy")
    {
        string slug = relatedSlug ?? (source == "aquarium" ? "clownfish" : "triceratops");
        List<QuizStoryReference> relatedStories =
        [
            new QuizStoryReference
            {
                Source = source,
                Slug = slug,
                SortOrder = 1
            }
        ];
        relatedStories.AddRange(additionalRelatedStories ?? []);

        return new QuizQuestion
        {
            Id = id,
            Source = source,
            Difficulty = difficulty,
            SortOrder = sortOrder,
            Prompt = new QuizText { ZhTW = $"題目 {id}", En = $"Question {id}" },
            Options =
            [
                new QuizAnswerOption
                {
                    Id = "one",
                    SortOrder = 1,
                    Text = new QuizText { ZhTW = "第一個答案", En = "First answer" }
                },
                new QuizAnswerOption
                {
                    Id = "two",
                    SortOrder = 2,
                    Text = new QuizText { ZhTW = "第二個答案", En = "Second answer" }
                }
            ],
            CorrectOptionId = "one",
            CorrectFeedback = new QuizText { ZhTW = "答對了", En = "Correct" },
            IncorrectFeedback = new QuizText { ZhTW = "再想想", En = "Try again" },
            Explanation = new QuizText { ZhTW = "因為故事這樣說。", En = "The story says so." },
            RelatedStories = relatedStories
        };
    }

    private sealed class QuizCatalogServiceTestContext : IDisposable
    {
        private readonly string _contentPath;

        public QuizCatalogServiceTestContext(string contentPath, QuizCatalogService service)
        {
            _contentPath = contentPath;
            Service = service;
        }

        public QuizCatalogService Service { get; }

        public void Dispose()
        {
            if (File.Exists(_contentPath))
            {
                File.Delete(_contentPath);
            }
        }
    }

    private static DinosaurCatalogService CreateDinosaurCatalog(string contentPath)
    {
        return new DinosaurCatalogService(
            Options.Create(new DinosaurCatalogOptions { ContentPath = contentPath }),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new DinosaurContentValidator(),
            new RecordingLogger<DinosaurCatalogService>());
    }

    private static AquariumCatalogService CreateAquariumCatalog(string contentPath)
    {
        return new AquariumCatalogService(
            Options.Create(new AquariumCatalogOptions { ContentPath = contentPath }),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new AquariumContentValidator(),
            new RecordingLogger<AquariumCatalogService>());
    }
}
