using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Options;
using StoryBook.Models;
using StoryBook.Pages;
using StoryBook.Services;
using StoryBook.Tests.Support;
using AquariumDetailsModel = StoryBook.Pages.Aquarium.DetailsModel;
using AquariumIndexModel = StoryBook.Pages.Aquarium.IndexModel;
using CompareIndexModel = StoryBook.Pages.Compare.IndexModel;
using DinosaurDetailsModel = StoryBook.Pages.Dinosaurs.DetailsModel;
using DinosaurIndexModel = StoryBook.Pages.Dinosaurs.IndexModel;
using ExploreIndexModel = StoryBook.Pages.Explore.IndexModel;
using HomeIndexModel = StoryBook.Pages.IndexModel;
using JourneyDetailsModel = StoryBook.Pages.Journeys.DetailsModel;
using JourneyIndexModel = StoryBook.Pages.Journeys.IndexModel;
using PassportIndexModel = StoryBook.Pages.Passport.IndexModel;
using PrivacyModel = StoryBook.Pages.PrivacyModel;
using QuizIndexModel = StoryBook.Pages.Quiz.IndexModel;

namespace StoryBook.Tests.Unit;

public sealed class PageModelCoverageTests
{
    [Fact]
    public void Home_and_privacy_pages_expose_preferences_and_handle_get()
    {
        HomeIndexModel home = AttachPageContext(new HomeIndexModel(new ThemePreferenceService()));
        PrivacyModel privacy = AttachPageContext(new PrivacyModel());

        home.OnGet();
        privacy.OnGet();

        Assert.Equal("storybook.theme", home.ThemeStorageKey);
        Assert.Equal("system", home.DefaultThemeMode);
        Assert.Equal(3, home.ThemeModes.Count);
        Assert.Equal(StatusCodes.Status200OK, privacy.Response.StatusCode);
    }

    [Fact]
    public void ErrorModel_uses_trace_identifier_when_no_activity_exists_and_show_request_id_reflects_blank_state()
    {
        ErrorModel model = new()
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext
                {
                    TraceIdentifier = "trace-123"
                }
            }
        };

        Assert.False(model.ShowRequestId);

        model.OnGet();

        Assert.Equal("trace-123", model.RequestId);
        Assert.True(model.ShowRequestId);
    }

    [Fact]
    public void Dinosaur_page_models_project_catalog_search_and_detail_states()
    {
        DinosaurIndexModel index = AttachPageContext(new DinosaurIndexModel(CreateDinosaurCatalogService()));
        DinosaurDetailsModel details = AttachPageContext(new DinosaurDetailsModel(CreateDinosaurCatalogService()));
        DinosaurDetailsModel missing = AttachPageContext(new DinosaurDetailsModel(CreateDinosaurCatalogService()));

        index.OnGet();
        details.OnGet("triceratops");
        missing.OnGet("missing-dino");

        Assert.True((bool?)index.ViewData["UseDinosaurAssets"]);
        Assert.Equal(8, index.Profiles.Count);
        Assert.Equal("tyrannosaurus-rex", index.FirstProfile?.Slug);
        DinosaurSearchResult pteranodon = Assert.Single(index.SearchResults, result => result.Slug == "pteranodon");
        Assert.Equal("翼龍", pteranodon.Name);
        Assert.Equal("翼龍", pteranodon.NameZhTW);
        Assert.Equal("Pteranodon", pteranodon.NameEn);
        Assert.False(string.IsNullOrWhiteSpace(pteranodon.Summary));
        Assert.False(string.IsNullOrWhiteSpace(pteranodon.SummaryZhTW));
        Assert.False(string.IsNullOrWhiteSpace(pteranodon.SummaryEn));
        Assert.EndsWith("pteranodon-main.png", pteranodon.ImagePath, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(pteranodon.ImageAltText));
        Assert.False(string.IsNullOrWhiteSpace(pteranodon.ImageAltTextZhTW));
        Assert.False(string.IsNullOrWhiteSpace(pteranodon.ImageAltTextEn));
        Assert.Contains("Pteranodon", pteranodon.SearchText, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(pteranodon.CategoryNote));
        Assert.False(string.IsNullOrWhiteSpace(pteranodon.CategoryNoteZhTW));
        Assert.False(string.IsNullOrWhiteSpace(pteranodon.CategoryNoteEn));
        DinosaurSearchResult tyrannosaurus = Assert.Single(index.SearchResults, result => result.Slug == "tyrannosaurus-rex");
        Assert.Null(tyrannosaurus.CategoryNote);
        Assert.Null(tyrannosaurus.CategoryNoteZhTW);
        Assert.Null(tyrannosaurus.CategoryNoteEn);

        Assert.Equal("triceratops", details.Profile?.Slug);
        Assert.Equal("tyrannosaurus-rex", details.PreviousProfile?.Slug);
        Assert.Equal("stegosaurus", details.NextProfile?.Slug);
        Assert.True((bool?)details.ViewData["UseDinosaurAssets"]);
        Assert.True((bool?)details.ViewData["UsePassportAssets"]);

        Assert.True(missing.IsNotFound);
        Assert.Equal(StatusCodes.Status404NotFound, missing.Response.StatusCode);
    }

    [Fact]
    public void Aquarium_page_models_project_catalog_detail_not_found_and_load_failure_states()
    {
        AquariumIndexModel index = AttachPageContext(new AquariumIndexModel(CreateAquariumCatalogService()));
        AquariumIndexModel failedIndex = AttachPageContext(new AquariumIndexModel(CreateAquariumCatalogService("Data/missing-aquarium.json")));
        AquariumDetailsModel details = AttachPageContext(new AquariumDetailsModel(CreateAquariumCatalogService()));
        AquariumDetailsModel missing = AttachPageContext(new AquariumDetailsModel(CreateAquariumCatalogService()));
        AquariumDetailsModel failedDetails = AttachPageContext(new AquariumDetailsModel(CreateAquariumCatalogService("Data/missing-aquarium.json")));

        index.OnGet();
        failedIndex.OnGet();
        details.OnGet("clownfish");
        missing.OnGet("missing-fish");
        failedDetails.OnGet("clownfish");

        Assert.True((bool?)index.ViewData["UseAquariumAssets"]);
        Assert.Equal(15, index.Profiles.Count);
        Assert.Equal("clownfish", index.FirstProfile?.Slug);
        AquariumSearchResult clownfish = Assert.Single(index.SearchResults, result => result.Slug == "clownfish");
        Assert.Equal("小丑魚", clownfish.Name);
        Assert.Equal("珊瑚礁", clownfish.HabitatCategoryName);
        Assert.Contains("reef", clownfish.SearchText, StringComparison.OrdinalIgnoreCase);
        Assert.True(failedIndex.HasLoadFailure);

        Assert.Equal("clownfish", details.Profile?.Slug);
        Assert.Equal("coral-reef", details.HabitatCategory?.Code);
        Assert.Null(details.PreviousProfile);
        Assert.Equal("seahorse", details.NextProfile?.Slug);
        Assert.True((bool?)details.ViewData["UseAquariumAssets"]);
        Assert.True((bool?)details.ViewData["UsePassportAssets"]);

        Assert.True(missing.IsNotFound);
        Assert.Equal(StatusCodes.Status404NotFound, missing.Response.StatusCode);
        Assert.True(failedDetails.HasLoadFailure);
    }

    [Fact]
    public void Projection_page_models_copy_service_snapshots_to_public_state()
    {
        CompareIndexModel compare = AttachPageContext(new CompareIndexModel(CreateComparisonCatalogService()));
        ExploreIndexModel explore = AttachPageContext(new ExploreIndexModel(CreateExplorationCatalogService()));
        JourneyIndexModel journeys = AttachPageContext(new JourneyIndexModel(CreateLearningJourneyCatalogService()));
        PassportIndexModel passport = AttachPageContext(new PassportIndexModel(
            CreatePassportCatalogService(),
            new PassportPreferenceService(),
            new LanguagePreferenceService()));

        compare.OnGet();
        explore.OnGet();
        journeys.OnGet();
        passport.OnGet();

        Assert.True((bool?)compare.ViewData["UseCompareAssets"]);
        Assert.True(compare.HasEnoughCandidates);
        Assert.False(compare.HasPartialFailure);
        Assert.False(compare.HasAllSourcesFailed);
        Assert.Equal(23, compare.Candidates.Count);
        Assert.Equal(8, compare.FieldDefinitions.Count);
        Assert.Equal(2, compare.SourceStatuses.Count);

        Assert.True((bool?)explore.ViewData["UseExploreAssets"]);
        Assert.Equal(23, explore.Items.Count);
        Assert.NotEmpty(explore.FacetGroups);
        Assert.Equal(2, explore.SourceStatuses.Count);
        Assert.False(explore.HasPartialFailure);
        Assert.False(explore.HasAllSourcesFailed);

        Assert.True((bool?)journeys.ViewData["UseJourneyAssets"]);
        Assert.True(journeys.HasAnyAvailableJourney);
        Assert.False(journeys.HasPartialSourceFailure);
        Assert.False(journeys.HasAllSourcesFailed);
        Assert.NotEmpty(journeys.Journeys);
        Assert.Equal(2, journeys.SourceStatuses.Count);

        Assert.True((bool?)passport.ViewData["UsePassportAssets"]);
        Assert.Equal(23, passport.TotalStoryCount);
        Assert.True(passport.HasAnyStory);
        Assert.False(passport.HasPartialSourceFailure);
        Assert.False(passport.HasAllSourcesFailed);
        Assert.Equal(23, passport.Stories.Count);
        Assert.Equal(5, passport.Badges.Count);
        Assert.Equal(2, passport.SourceStatuses.Count);
        Assert.Equal("storybook.passport", passport.StorageKey);
        Assert.Equal(1, passport.StateVersion);
        Assert.Equal("storybook.language", passport.LanguageStorageKey);
    }

    [Fact]
    public void Journey_details_page_model_handles_available_and_not_found_states()
    {
        JourneyDetailsModel untouched = AttachPageContext(new JourneyDetailsModel(CreateLearningJourneyCatalogService()));
        JourneyDetailsModel available = AttachPageContext(new JourneyDetailsModel(CreateLearningJourneyCatalogService()));
        JourneyDetailsModel missing = AttachPageContext(new JourneyDetailsModel(CreateLearningJourneyCatalogService()));

        available.OnGet("clever-hunters");
        missing.OnGet("missing-trail");

        Assert.False(untouched.HasAvailableJourney);
        Assert.True((bool?)available.ViewData["UseJourneyAssets"]);
        Assert.Equal("clever-hunters", available.Journey?.Slug);
        Assert.Equal(4, available.StoryItems.Count);
        Assert.Equal("/dinosaurs/tyrannosaurus-rex", available.StartReadingHref);
        Assert.Equal(JourneyAvailabilityState.Available, available.AvailabilityStatus?.State);
        Assert.True(available.HasAvailableJourney);

        Assert.True((bool?)missing.ViewData["UseJourneyAssets"]);
        Assert.Null(missing.Journey);
        Assert.Empty(missing.StoryItems);
        Assert.Null(missing.StartReadingHref);
        Assert.Equal(JourneyAvailabilityState.NotFound, missing.AvailabilityStatus?.State);
        Assert.False(missing.HasAvailableJourney);
    }

    [Fact]
    public void QuizIndexModel_get_sets_scope_question_and_language_state()
    {
        using TempContentFile quizCatalog = TempContentFile.Write(
            """
            {
              "version": 1,
              "questions": [
                {
                  "id": "dino-one",
                  "source": "dinosaurs",
                  "difficulty": "easy",
                  "sortOrder": 1,
                  "prompt": { "zhTW": "題目", "en": "Question" },
                  "options": [
                    { "id": "one", "text": { "zhTW": "一", "en": "One" }, "sortOrder": 1 },
                    { "id": "two", "text": { "zhTW": "二", "en": "Two" }, "sortOrder": 2 }
                  ],
                  "correctOptionId": "one",
                  "correctFeedback": { "zhTW": "答對了", "en": "Correct" },
                  "incorrectFeedback": { "zhTW": "再想想", "en": "Try again" },
                  "explanation": { "zhTW": "解釋", "en": "Explanation" },
                  "relatedStories": [
                    { "source": "dinosaurs", "slug": "triceratops", "sortOrder": 1 }
                  ]
                }
              ]
            }
            """);
        QuizIndexModel initial = AttachPageContext(new QuizIndexModel(CreateQuizCatalogService(quizCatalog.Path), new LanguagePreferenceService()));
        QuizIndexModel fallback = AttachPageContext(new QuizIndexModel(CreateQuizCatalogService(quizCatalog.Path), new LanguagePreferenceService()));

        initial.OnGet(null, null);
        fallback.OnGet("bad-scope", "missing-question");

        Assert.Equal(QuizScope.All, initial.Scope);
        Assert.Equal("all", initial.ScopeCode);
        Assert.False(initial.HasScopeFallback);
        Assert.False(initial.HasQuestionFallback);
        Assert.Equal("storybook.language", initial.LanguageStorageKey);
        Assert.True(initial.HasAnyQuestion);
        Assert.False(initial.HasPartialSourceFailure);
        Assert.False(initial.HasAllSourcesFailed);
        Assert.Equal(2, initial.SourceStatuses.Count);
        Assert.Contains(initial.SourceStatuses, status => status.Source == ExplorationSourceType.Dinosaurs && status.IsAvailable);
        Assert.Contains(initial.SourceStatuses, status => status.Source == ExplorationSourceType.Aquarium && status.ReasonCode == "source-empty");
        Assert.Single(initial.QuestionsInScope);
        Assert.Equal("dino-one", initial.CurrentQuestion?.Id);
        Assert.Null(initial.AnswerResult);
        Assert.True((bool?)initial.ViewData["UseQuizAssets"]);

        Assert.Equal(QuizScope.All, fallback.Scope);
        Assert.True(fallback.HasScopeFallback);
        Assert.True(fallback.HasQuestionFallback);
        Assert.Equal("dino-one", fallback.CurrentQuestion?.Id);
        Assert.True((bool?)fallback.ViewData["UseQuizAssets"]);
    }

    [Fact]
    public void QuizIndexModel_post_handles_blank_and_scope_mismatched_question_without_question_fallback()
    {
        using TempContentFile quizCatalog = TempContentFile.Write(
            """
            {
              "version": 1,
              "questions": [
                {
                  "id": "dino-one",
                  "source": "dinosaurs",
                  "difficulty": "easy",
                  "sortOrder": 1,
                  "prompt": { "zhTW": "題目", "en": "Question" },
                  "options": [
                    { "id": "one", "text": { "zhTW": "一", "en": "One" }, "sortOrder": 1 },
                    { "id": "two", "text": { "zhTW": "二", "en": "Two" }, "sortOrder": 2 }
                  ],
                  "correctOptionId": "one",
                  "correctFeedback": { "zhTW": "答對了", "en": "Correct" },
                  "incorrectFeedback": { "zhTW": "再想想", "en": "Try again" },
                  "explanation": { "zhTW": "解釋", "en": "Explanation" },
                  "relatedStories": [
                    { "source": "dinosaurs", "slug": "triceratops", "sortOrder": 1 }
                  ]
                }
              ]
            }
            """);
        QuizIndexModel blankQuestion = AttachPageContext(new QuizIndexModel(CreateQuizCatalogService(quizCatalog.Path), new LanguagePreferenceService()));
        QuizIndexModel mismatchedScope = AttachPageContext(new QuizIndexModel(CreateQuizCatalogService(quizCatalog.Path), new LanguagePreferenceService()));

        blankQuestion.OnPostAnswer("dinosaurs", null, null);
        mismatchedScope.OnPostAnswer("aquarium", "dino-one", "one");

        Assert.False(blankQuestion.HasQuestionFallback);
        Assert.Equal("dino-one", blankQuestion.CurrentQuestion?.Id);
        Assert.NotNull(blankQuestion.AnswerResult);
        Assert.False(blankQuestion.AnswerResult.IsAnswered);

        Assert.False(mismatchedScope.HasQuestionFallback);
        Assert.Null(mismatchedScope.CurrentQuestion);
        Assert.Empty(mismatchedScope.QuestionsInScope);
        Assert.NotNull(mismatchedScope.AnswerResult);
        Assert.False(mismatchedScope.AnswerResult.IsAnswered);
    }

    [Fact]
    public void ErrorModel_prefers_current_activity_id_when_available()
    {
        using Activity activity = new("test-error");
        activity.Start();
        ErrorModel model = new()
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext
                {
                    TraceIdentifier = "trace-456"
                }
            }
        };

        model.OnGet();

        Assert.Equal(activity.Id, model.RequestId);
        Assert.True(model.ShowRequestId);
    }

    [Fact]
    public void QuizIndexModel_post_sets_question_fallback_when_posted_question_is_unknown()
    {
        using TempContentFile quizCatalog = TempContentFile.Write(
            """
            {
              "version": 1,
              "questions": [
                {
                  "id": "dino-one",
                  "source": "dinosaurs",
                  "difficulty": "easy",
                  "sortOrder": 1,
                  "prompt": { "zhTW": "題目", "en": "Question" },
                  "options": [
                    { "id": "one", "text": { "zhTW": "一", "en": "One" }, "sortOrder": 1 },
                    { "id": "two", "text": { "zhTW": "二", "en": "Two" }, "sortOrder": 2 }
                  ],
                  "correctOptionId": "one",
                  "correctFeedback": { "zhTW": "答對了", "en": "Correct" },
                  "incorrectFeedback": { "zhTW": "再想想", "en": "Try again" },
                  "explanation": { "zhTW": "解釋", "en": "Explanation" },
                  "relatedStories": [
                    { "source": "dinosaurs", "slug": "triceratops", "sortOrder": 1 }
                  ]
                }
              ]
            }
            """);
        QuizIndexModel model = new(CreateQuizCatalogService(quizCatalog.Path), new LanguagePreferenceService())
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext(),
                ViewData = new ViewDataDictionary(
                    new EmptyModelMetadataProvider(),
                    new ModelStateDictionary())
            }
        };

        model.OnPostAnswer("dinosaurs", "missing-question", "one");

        Assert.Equal(QuizScope.Dinosaurs, model.Scope);
        Assert.True(model.HasQuestionFallback);
        Assert.Equal("dino-one", model.CurrentQuestion?.Id);
        Assert.Single(model.QuestionsInScope);
        Assert.NotNull(model.AnswerResult);
        Assert.True(model.AnswerResult.IsCorrect);
        Assert.Equal("dino-one", model.AnswerResult.QuestionId);
    }

    private static T AttachPageContext<T>(T model)
        where T : PageModel
    {
        model.PageContext = new PageContext
        {
            HttpContext = new DefaultHttpContext(),
            ViewData = new ViewDataDictionary(
                new EmptyModelMetadataProvider(),
                new ModelStateDictionary())
        };

        return model;
    }

    private static DinosaurCatalogService CreateDinosaurCatalogService(string contentPath = "Data/dinosaurs.json")
    {
        return new DinosaurCatalogService(
            Options.Create(new DinosaurCatalogOptions { ContentPath = contentPath }),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new DinosaurContentValidator(),
            new RecordingLogger<DinosaurCatalogService>());
    }

    private static AquariumCatalogService CreateAquariumCatalogService(string contentPath = "Data/aquarium.json")
    {
        return new AquariumCatalogService(
            Options.Create(new AquariumCatalogOptions { ContentPath = contentPath }),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new AquariumContentValidator(),
            new RecordingLogger<AquariumCatalogService>());
    }

    private static ComparisonCatalogService CreateComparisonCatalogService()
    {
        return new ComparisonCatalogService(
            CreateDinosaurCatalogService(),
            CreateAquariumCatalogService(),
            new RecordingLogger<ComparisonCatalogService>());
    }

    private static ExplorationCatalogService CreateExplorationCatalogService()
    {
        return new ExplorationCatalogService(
            CreateDinosaurCatalogService(),
            CreateAquariumCatalogService(),
            new RecordingLogger<ExplorationCatalogService>());
    }

    private static LearningJourneyCatalogService CreateLearningJourneyCatalogService()
    {
        return new LearningJourneyCatalogService(
            Options.Create(new LearningJourneyCatalogOptions()),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new LearningJourneyContentValidator(),
            CreateDinosaurCatalogService(),
            CreateAquariumCatalogService(),
            new RecordingLogger<LearningJourneyCatalogService>());
    }

    private static PassportCatalogService CreatePassportCatalogService()
    {
        return new PassportCatalogService(
            CreateDinosaurCatalogService(),
            CreateAquariumCatalogService(),
            new PassportPreferenceService(),
            new RecordingLogger<PassportCatalogService>());
    }

    private static QuizCatalogService CreateQuizCatalogService(string quizContentPath)
    {
        IWebHostEnvironment environment = new FakeWebHostEnvironment(TestPaths.StoryBookRoot);
        DinosaurCatalogService dinosaurCatalog = new(
            Options.Create(new DinosaurCatalogOptions()),
            environment,
            new DinosaurContentValidator(),
            new RecordingLogger<DinosaurCatalogService>());
        AquariumCatalogService aquariumCatalog = new(
            Options.Create(new AquariumCatalogOptions()),
            environment,
            new AquariumContentValidator(),
            new RecordingLogger<AquariumCatalogService>());

        return new QuizCatalogService(
            Options.Create(new QuizCatalogOptions { ContentPath = quizContentPath }),
            environment,
            new QuizContentValidator(),
            dinosaurCatalog,
            aquariumCatalog,
            new RecordingLogger<QuizCatalogService>());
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
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"storybook-page-model-{Guid.NewGuid():N}.json");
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
