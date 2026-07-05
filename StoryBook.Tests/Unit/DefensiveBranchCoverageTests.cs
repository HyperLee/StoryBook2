using System.Reflection;
using Microsoft.Extensions.Options;
using StoryBook.Models;
using StoryBook.Pages.Journeys;
using StoryBook.Services;
using StoryBook.Tests.Support;

namespace StoryBook.Tests.Unit;

public sealed class DefensiveBranchCoverageTests
{
    [Fact]
    public void QuizCatalogService_private_defensive_story_resolution_branches_return_empty_results()
    {
        QuizCatalogService service = CreateQuizService();

        Assert.Empty(InvokeInstance<IReadOnlyList<QuizRelatedStoryView>>(
            service,
            "ResolveRelatedStories",
            CreateQuizQuestion([])));
        Assert.Empty(InvokeInstance<IReadOnlyList<QuizRelatedStoryView>>(
            service,
            "ResolveRelatedStories",
            CreateQuizQuestion([new QuizStoryReference { Source = "space", Slug = "triceratops", SortOrder = 1 }])));
        Assert.Empty(InvokeInstance<IReadOnlyList<QuizRelatedStoryView>>(
            service,
            "ResolveRelatedStories",
            CreateQuizQuestion([new QuizStoryReference { Source = "dinosaurs", Slug = "   ", SortOrder = 1 }])));
        Assert.Empty(InvokeInstance<IReadOnlyList<QuizRelatedStoryView>>(
            service,
            "ResolveRelatedStories",
            CreateQuizQuestion(
            [
                new QuizStoryReference { Source = "dinosaurs", Slug = "triceratops", SortOrder = 1 },
                new QuizStoryReference { Source = "dinosaurs", Slug = "triceratops", SortOrder = 2 }
            ])));

        Assert.False(InvokeTryParseQuizSource("space", out ExplorationSourceType invalidSource));
        Assert.Equal(default, invalidSource);
        Assert.False(InvokeTryParseQuizSource(null, out ExplorationSourceType nullSource));
        Assert.Equal(default, nullSource);
        Assert.True(InvokeTryParseQuizSource("aquarium", out ExplorationSourceType aquariumSource));
        Assert.Equal(ExplorationSourceType.Aquarium, aquariumSource);
        Assert.True(InvokeTryParseQuizSource(" DINOSAURS ", out ExplorationSourceType dinosaurSource));
        Assert.Equal(ExplorationSourceType.Dinosaurs, dinosaurSource);
    }

    [Fact]
    public void QuizCatalogService_private_question_projection_branches_ignore_invalid_sources()
    {
        QuizCatalogService service = CreateQuizService();
        QuizQuestion validDinosaur = CreateQuizQuestion([], id: "valid-dino", source: "dinosaurs");
        QuizQuestion validAquarium = CreateQuizQuestion([], id: "valid-aquarium", source: "aquarium");
        QuizQuestion invalidSource = CreateQuizQuestion([], id: "invalid-source", source: "space");
        QuizQuestion blankId = CreateQuizQuestion([], id: "", source: "dinosaurs");

        SetPrivateField(
            service,
            "_snapshot",
            new Lazy<QuizCatalogSnapshot>(() => new QuizCatalogSnapshot(
                [validDinosaur, validAquarium, invalidSource],
                [],
                0)));

        IReadOnlyList<QuizQuestion> scopedQuestions = InvokeInstance<IReadOnlyList<QuizQuestion>>(
            service,
            "GetScopedQuestions",
            QuizScope.Dinosaurs);
        SetPrivateField(
            service,
            "_snapshot",
            new Lazy<QuizCatalogSnapshot>(() => new QuizCatalogSnapshot(
                [validDinosaur, invalidSource],
                [],
                0)));
        QuizQuestionView fallbackView = InvokeInstance<QuizQuestionView>(
            service,
            "CreateQuestionView",
            validDinosaur,
            QuizScope.Aquarium,
            LanguageCode.ZhTW);
        IReadOnlyList<QuizQuestion> sortedQuestions = InvokeStatic<IReadOnlyList<QuizQuestion>>(
            typeof(QuizCatalogService),
            "SortQuestions",
            new List<QuizQuestion> { invalidSource, validAquarium, blankId, validDinosaur });
        QuizSourceStatus dinosaurStatus = InvokeInstance<QuizSourceStatus>(
            service,
            "CreateSourceStatus",
            ExplorationSourceType.Dinosaurs,
            new List<QuizQuestion> { invalidSource, validDinosaur });

        QuizQuestion question = Assert.Single(scopedQuestions);
        Assert.Equal("valid-dino", question.Id);
        Assert.Equal("valid-dino", fallbackView.Id);
        Assert.EndsWith("questionId=valid-dino", fallbackView.NextQuestionHref, StringComparison.Ordinal);
        Assert.Equal(["valid-dino", "valid-aquarium", "invalid-source"], sortedQuestions.Select(item => item.Id));
        Assert.Equal(1, dinosaurStatus.QuestionCount);
    }

    [Fact]
    public void LearningJourneyCatalogService_private_defensive_branches_return_safe_states()
    {
        LearningJourneyCatalogService service = CreateJourneyService();

        JourneyStoryItem? invalidSourceItem = InvokeInstance<JourneyStoryItem?>(
            service,
            "TryCreateStoryItem",
            new JourneyStoryReference { Source = "space", Slug = "triceratops", SortOrder = 1 });

        Assert.Null(invalidSourceItem);
        Assert.False(InvokeTryParseJourneySource("space", out ExplorationSourceType invalidSource));
        Assert.Equal(ExplorationSourceType.Dinosaurs, invalidSource);
        Assert.False(InvokeTryParseJourneySource(null, out ExplorationSourceType nullSource));
        Assert.Equal(ExplorationSourceType.Dinosaurs, nullSource);
        Assert.True(InvokeTryParseJourneySource("aquarium", out ExplorationSourceType aquariumSource));
        Assert.Equal(ExplorationSourceType.Aquarium, aquariumSource);
        Assert.True(InvokeTryParseJourneySource(" DINOSAURS ", out ExplorationSourceType dinosaurSource));
        Assert.Equal(ExplorationSourceType.Dinosaurs, dinosaurSource);

        Assert.Equal(
            JourneyAvailabilityState.MissingRequiredText,
            InvokeAvailabilityState(CreateJourney(slug: ""), [], AvailableSources()));
        Assert.Equal(
            JourneyAvailabilityState.SourceUnavailable,
            InvokeAvailabilityState(
                CreateJourney(references:
                [
                    new JourneyStoryReference { Source = "aquarium", Slug = "shark", SortOrder = 1 },
                    new JourneyStoryReference { Source = "aquarium", Slug = "octopus", SortOrder = 2 },
                    new JourneyStoryReference { Source = "aquarium", Slug = "clownfish", SortOrder = 3 }
                ]),
                [],
                [new JourneySourceStatus { Source = ExplorationSourceType.Aquarium, IsAvailable = false }]));
        Assert.Equal(
            JourneyAvailabilityState.Available,
            InvokeAvailabilityState(CreateJourney(), CreateJourneyStoryItems(3), AvailableSources()));
        Assert.Equal(
            JourneyAvailabilityState.Available,
            InvokeAvailabilityState(
                CreateJourney(references:
                [
                    new JourneyStoryReference { Source = "space", Slug = "unknown", SortOrder = 1 }
                ]),
                CreateJourneyStoryItems(3),
                [new JourneySourceStatus { Source = ExplorationSourceType.Aquarium, IsAvailable = false }]));

        Assert.Equal("not-found", InvokeReasonCode(JourneyAvailabilityState.NotFound));
        Assert.Equal("missing-required-text", InvokeReasonCode(JourneyAvailabilityState.MissingRequiredText));
        Assert.Equal("invalid-reference", InvokeReasonCode(JourneyAvailabilityState.InvalidReference));
        Assert.Equal("available", InvokeReasonCode(JourneyAvailabilityState.Available));
        Assert.Contains("少一點說明文字", InvokeFriendlyMessage(JourneyAvailabilityState.MissingRequiredText).ZhTW);
        Assert.Contains("故事路標", InvokeFriendlyMessage(JourneyAvailabilityState.InvalidReference).ZhTW);
        Assert.Equal(string.Empty, InvokeFriendlyMessage(JourneyAvailabilityState.Available).ZhTW);
    }

    [Fact]
    public void LearningJourney_missing_text_detector_evaluates_each_required_field()
    {
        Assert.True(InvokeHasMissingRequiredText(CreateJourney(slug: "")));
        Assert.True(InvokeHasMissingRequiredText(CreateJourney(title: Text("", ""))));
        Assert.True(InvokeHasMissingRequiredText(CreateJourney(summary: Text("", ""))));
        Assert.True(InvokeHasMissingRequiredText(CreateJourney(goals: [])));
        Assert.True(InvokeHasMissingRequiredText(CreateJourney(goals: [Text("", "")])));
        Assert.True(InvokeHasMissingRequiredText(CreateJourney(minutes: 0)));
        Assert.True(InvokeHasMissingRequiredText(CreateJourney(ageGuidance: Text("", ""))));
        Assert.False(InvokeHasMissingRequiredText(CreateJourney()));
    }

    [Fact]
    public void Private_projection_helpers_keep_safe_fallbacks_for_unreachable_definition_edges()
    {
        ComparisonFieldDefinition definition = new()
        {
            Code = "period",
            NotApplicableTextZhTW = "不適用",
            NotApplicableTextEn = "Not applicable"
        };

        ComparisonFieldValue definitionFallback = InvokeStatic<ComparisonFieldValue>(
            typeof(ComparisonCatalogService),
            "CreateNotApplicableValue",
            new List<ComparisonFieldDefinition> { definition },
            "period",
            "",
            "");
        ComparisonFieldValue missingDefinitionFallback = InvokeStatic<ComparisonFieldValue>(
            typeof(ComparisonCatalogService),
            "CreateNotApplicableValue",
            new List<ComparisonFieldDefinition>(),
            "missing",
            "",
            "");
        string valueCode = InvokeStatic<string>(
            typeof(ExplorationCatalogService),
            "CreateValueCode",
            "",
            "Fallback Value!");

        Assert.Equal("不適用", definitionFallback.TextZhTW);
        Assert.Equal("Not applicable", definitionFallback.TextEn);
        Assert.Equal(string.Empty, missingDefinitionFallback.TextZhTW);
        Assert.Equal(string.Empty, missingDefinitionFallback.TextEn);
        Assert.Equal("fallback-value", valueCode);
    }

    [Fact]
    public void JourneyDetailsModel_availability_requires_every_available_piece()
    {
        DetailsModel model = new(CreateJourneyService());

        SetPrivateProperty(model, "Journey", CreateJourney());
        SetPrivateProperty(
            model,
            "StoryItems",
            new List<JourneyStoryItem>
            {
                new()
                {
                    StableId = "dinosaurs:triceratops"
                }
            });
        SetPrivateProperty(
            model,
            "AvailabilityStatus",
            new JourneyAvailabilityStatus
            {
                State = JourneyAvailabilityState.Available
            });
        SetPrivateProperty<string?>(model, "StartReadingHref", null);

        Assert.False(model.HasAvailableJourney);
    }

    private static QuizCatalogService CreateQuizService()
    {
        DinosaurCatalogService dinosaurCatalog = CreateDinosaurCatalog();
        AquariumCatalogService aquariumCatalog = CreateAquariumCatalog();

        return new QuizCatalogService(
            Options.Create(new QuizCatalogOptions()),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new QuizContentValidator(),
            dinosaurCatalog,
            aquariumCatalog,
            new RecordingLogger<QuizCatalogService>());
    }

    private static LearningJourneyCatalogService CreateJourneyService()
    {
        return new LearningJourneyCatalogService(
            Options.Create(new LearningJourneyCatalogOptions()),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new LearningJourneyContentValidator(),
            CreateDinosaurCatalog(),
            CreateAquariumCatalog(),
            new RecordingLogger<LearningJourneyCatalogService>());
    }

    private static DinosaurCatalogService CreateDinosaurCatalog()
    {
        return new DinosaurCatalogService(
            Options.Create(new DinosaurCatalogOptions()),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new DinosaurContentValidator(),
            new RecordingLogger<DinosaurCatalogService>());
    }

    private static AquariumCatalogService CreateAquariumCatalog()
    {
        return new AquariumCatalogService(
            Options.Create(new AquariumCatalogOptions()),
            new FakeWebHostEnvironment(TestPaths.StoryBookRoot),
            new AquariumContentValidator(),
            new RecordingLogger<AquariumCatalogService>());
    }

    private static QuizQuestion CreateQuizQuestion(IReadOnlyList<QuizStoryReference> relatedStories)
    {
        return CreateQuizQuestion(relatedStories, "question", "dinosaurs");
    }

    private static QuizQuestion CreateQuizQuestion(
        IReadOnlyList<QuizStoryReference> relatedStories,
        string id,
        string source)
    {
        return new QuizQuestion
        {
            Id = id,
            Source = source,
            Difficulty = "easy",
            SortOrder = 1,
            Prompt = new QuizText { ZhTW = "題目", En = "Question" },
            Options =
            [
                new QuizAnswerOption { Id = "one", SortOrder = 1, Text = new QuizText { ZhTW = "一", En = "One" } },
                new QuizAnswerOption { Id = "two", SortOrder = 2, Text = new QuizText { ZhTW = "二", En = "Two" } }
            ],
            CorrectOptionId = "one",
            CorrectFeedback = new QuizText { ZhTW = "答對了", En = "Correct" },
            IncorrectFeedback = new QuizText { ZhTW = "再想想", En = "Try again" },
            Explanation = new QuizText { ZhTW = "解釋", En = "Explanation" },
            RelatedStories = relatedStories
        };
    }

    private static LearningJourney CreateJourney(
        string slug = "trail",
        JourneyText? title = null,
        JourneyText? summary = null,
        List<JourneyText>? goals = null,
        int minutes = 10,
        JourneyText? ageGuidance = null,
        List<JourneyStoryReference>? references = null)
    {
        return new LearningJourney
        {
            Slug = slug,
            SortOrder = 1,
            Title = title ?? Text("旅程", "Journey"),
            Summary = summary ?? Text("摘要", "Summary"),
            LearningGoals = goals ?? [Text("目標", "Goal")],
            SuggestedReadingMinutes = minutes,
            AgeGuidance = ageGuidance ?? Text("5-7 歲", "Ages 5-7"),
            StoryReferences = references ??
            [
                new JourneyStoryReference { Source = "dinosaurs", Slug = "triceratops", SortOrder = 1 },
                new JourneyStoryReference { Source = "dinosaurs", Slug = "stegosaurus", SortOrder = 2 },
                new JourneyStoryReference { Source = "aquarium", Slug = "shark", SortOrder = 3 }
            ]
        };
    }

    private static JourneyText Text(string zhTW, string en)
    {
        return new JourneyText
        {
            ZhTW = zhTW,
            En = en
        };
    }

    private static IReadOnlyList<JourneySourceStatus> AvailableSources()
    {
        return
        [
            new JourneySourceStatus { Source = ExplorationSourceType.Dinosaurs, IsAvailable = true },
            new JourneySourceStatus { Source = ExplorationSourceType.Aquarium, IsAvailable = true }
        ];
    }

    private static IReadOnlyList<JourneyStoryItem> CreateJourneyStoryItems(int count)
    {
        return Enumerable.Range(1, count)
            .Select(index => new JourneyStoryItem
            {
                StableId = $"dinosaurs:story-{index}",
                DetailHref = $"/dinosaurs/story-{index}"
            })
            .ToList();
    }

    private static JourneyAvailabilityState InvokeAvailabilityState(
        LearningJourney journey,
        IReadOnlyList<JourneyStoryItem> items,
        IReadOnlyList<JourneySourceStatus> statuses)
    {
        return InvokeStatic<JourneyAvailabilityState>(
            typeof(LearningJourneyCatalogService),
            "GetAvailabilityState",
            journey,
            items,
            statuses);
    }

    private static JourneyText InvokeFriendlyMessage(JourneyAvailabilityState state)
    {
        return InvokeStatic<JourneyText>(typeof(LearningJourneyCatalogService), "CreateFriendlyMessage", state);
    }

    private static string InvokeReasonCode(JourneyAvailabilityState state)
    {
        return InvokeStatic<string>(typeof(LearningJourneyCatalogService), "ToReasonCode", state);
    }

    private static bool InvokeHasMissingRequiredText(LearningJourney journey)
    {
        return InvokeStatic<bool>(typeof(LearningJourneyCatalogService), "HasMissingRequiredText", journey);
    }

    private static bool InvokeTryParseQuizSource(string? value, out ExplorationSourceType source)
    {
        object?[] parameters = [value, null];
        bool result = InvokeStatic<bool>(typeof(QuizCatalogService), "TryParseSource", parameters);
        source = (ExplorationSourceType)parameters[1]!;
        return result;
    }

    private static bool InvokeTryParseJourneySource(string? value, out ExplorationSourceType source)
    {
        object?[] parameters = [value, null];
        bool result = InvokeStatic<bool>(typeof(LearningJourneyCatalogService), "TryParseSource", parameters);
        source = (ExplorationSourceType)parameters[1]!;
        return result;
    }

    private static T InvokeInstance<T>(object target, string methodName, params object?[] parameters)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(target.GetType().FullName, methodName);

        return (T)method.Invoke(target, parameters)!;
    }

    private static T InvokeStatic<T>(Type type, string methodName, params object?[] parameters)
    {
        MethodInfo method = type.GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(type.FullName, methodName);

        return (T)method.Invoke(null, parameters)!;
    }

    private static void SetPrivateProperty<T>(object target, string propertyName, T value)
    {
        PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingMemberException(target.GetType().FullName, propertyName);

        property.SetValue(target, value);
    }

    private static void SetPrivateField<T>(object target, string fieldName, T value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(target.GetType().FullName, fieldName);

        field.SetValue(target, value);
    }
}
